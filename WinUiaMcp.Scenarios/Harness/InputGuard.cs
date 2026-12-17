using System.Runtime.InteropServices;

namespace WinUiaMcp.Scenarios.Harness;

/// <summary>
/// Counts synthetic mouse and keyboard events while a scenario runs, through low-level hooks.
/// Only events marked as injected count (SendInput, mouse_event, keybd_event, whoever calls them),
/// so a person using the desktop meanwhile does not. The server promises none; some of Windows' own
/// MSAA proxies implement a default action as a real mouse click (measured: the tab control's
/// "Switch" moved the cursor), so this is how a scenario notices one.
/// </summary>
public sealed class InputGuard : IDisposable
{
    private const int WH_KEYBOARD_LL = 13, WH_MOUSE_LL = 14;
    private const uint WM_QUIT = 0x0012;
    private const int LLMHF_INJECTED = 0x01, LLKHF_INJECTED = 0x10;
    private const nint WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104, WM_LBUTTONDOWN = 0x0201, WM_RBUTTONDOWN = 0x0204, WM_MBUTTONDOWN = 0x0207;

    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private uint _threadId;
    private int _mouse, _keyboard;
    private HookProc? _mouseProc, _keyboardProc;

    public InputGuard()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "input guard" };
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(5));
    }

    public int InjectedMouse => Volatile.Read(ref _mouse);
    public int InjectedKeyboard => Volatile.Read(ref _keyboard);

    /// <summary>Real (not injected) key presses and mouse-button presses: a person used the desktop
    /// meanwhile. Not a failure, but it explains one when a fixture window had their keys.</summary>
    public int RealPresses => Volatile.Read(ref _real);

    private int _real;
    private readonly List<string> _seen = [];
    private readonly List<long> _ticks = [];

    /// <summary>When each injected event came (Environment.TickCount64), to tell which call it belongs to.</summary>
    public long[] InjectedTicks { get { lock (_ticks) return [.. _ticks]; } }

    private void Note(string what)
    {
        var tick = Environment.TickCount64;
        lock (_ticks) if (_ticks.Count < 1000) _ticks.Add(tick);
        lock (_seen) if (_seen.Count < 10) _seen.Add($"{what} at {tick}");
    }

    /// <summary>The first injected events seen (message, extra info, tick), for telling their source.</summary>
    public string Seen { get { lock (_seen) return string.Join("; ", _seen); } }

    private readonly List<(long Tick, int Pid, string What)> _foregrounds = [];

    /// <summary>
    /// Every window that became the foreground window meanwhile (tick, its process, class and title). The goal is
    /// automation that disturbs no one: a target window should not even get focus. Unlike
    /// injected input, a foreground change names its process, so it is told apart exactly, also between parallel runs.
    /// </summary>
    public (long Tick, int Pid, string What)[] Foregrounds { get { lock (_foregrounds) return [.. _foregrounds]; } }

    private readonly List<(long Tick, int Pid, string What)> _activations = [];

    /// <summary>Windows that an app activated within its own thread while the foreground stayed with another window:
    /// Windows reports them as foreground changes too, but the person keeps their window and keyboard.</summary>
    public (long Tick, int Pid, string What)[] Activations { get { lock (_activations) return [.. _activations]; } }

    /// <summary>Windows marks the mouse events it makes from pen and touch input as injected, with this
    /// signature in dwExtraInfo (MI_WP_SIGNATURE); they are a person's input, not a program's.</summary>
    private const long PenOrTouchSignature = 0xFF515700;
    public bool Armed { get; private set; }

    private void Run()
    {
        _threadId = GetCurrentThreadId();
        _mouseProc = (code, w, l) =>
        {
            if (code >= 0)
            {
                var extra = (long)Marshal.ReadIntPtr(l, 24); // MSLLHOOKSTRUCT.dwExtraInfo (x64 layout)
                if ((Marshal.ReadInt32(l, 12) & LLMHF_INJECTED) != 0 && (extra & 0xFFFFFF00) != PenOrTouchSignature)
                {
                    Interlocked.Increment(ref _mouse);
                    Note($"mouse 0x{(long)w:X} extra=0x{extra:X}");
                }
                else if (w is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN) Interlocked.Increment(ref _real);
            }
            return CallNextHookEx(0, code, w, l);
        };
        _keyboardProc = (code, w, l) =>
        {
            if (code >= 0)
            {
                if ((Marshal.ReadInt32(l, 8) & LLKHF_INJECTED) != 0)
                {
                    Interlocked.Increment(ref _keyboard);
                    Note($"key 0x{Marshal.ReadInt32(l, 0):X}");
                }
                else if (w is WM_KEYDOWN or WM_SYSKEYDOWN) Interlocked.Increment(ref _real);
            }
            return CallNextHookEx(0, code, w, l);
        };
        _foregroundProc = (_, _, hwnd, _, _, _, _) =>
        {
            if (hwnd == 0) return;
            GetWindowThreadProcessId(hwnd, out var pid);
            var cls = new System.Text.StringBuilder(128);
            GetClassName(hwnd, cls, cls.Capacity);
            var title = new System.Text.StringBuilder(128);
            InternalGetWindowText(hwnd, title, title.Capacity);
            var entry = (Environment.TickCount64, (int)pid, $"{cls} \"{title}\" pid {pid}");
            // Windows raises EVENT_SYSTEM_FOREGROUND also when an app activates one of its windows within its own thread
            // while another app keeps the foreground (measured 2026-12-16: the event came, GetForegroundWindow stayed
            // with the person's window, sampled every 20 ms). Only a window that really is the foreground window counts.
            var foreground = GetForegroundWindow();
            var really = foreground != 0 && GetAncestor(foreground, GA_ROOT) == GetAncestor(hwnd, GA_ROOT);
            if (really) { lock (_foregrounds) if (_foregrounds.Count < 200) _foregrounds.Add(entry); }
            else { lock (_activations) if (_activations.Count < 200) _activations.Add(entry); }
        };
        var module = GetModuleHandle(null);
        var mouse = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, module, 0);
        var keyboard = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, module, 0);
        var foreground = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, _foregroundProc, 0, 0, WINEVENT_OUTOFCONTEXT);
        Armed = mouse != 0 && keyboard != 0;
        ForegroundArmed = foreground != 0;
        _ready.Set();
        while (GetMessage(out var msg, 0, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
        if (mouse != 0) UnhookWindowsHookEx(mouse);
        if (keyboard != 0) UnhookWindowsHookEx(keyboard);
        if (foreground != 0) UnhookWinEvent(foreground);
    }

    /// <summary>The foreground watch is on (its WinEvent hook was accepted).</summary>
    public bool ForegroundArmed { get; private set; }

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003, WINEVENT_OUTOFCONTEXT = 0, GA_ROOT = 2;

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint hwnd, uint flags);
    private WinEventProc? _foregroundProc;
    private delegate void WinEventProc(nint hook, uint eventType, nint hwnd, int idObject, int idChild, uint thread, uint time);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint min, uint max, nint module, WinEventProc proc, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint hwnd, System.Text.StringBuilder name, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int InternalGetWindowText(nint hwnd, System.Text.StringBuilder text, int max);

    public void Dispose()
    {
        if (_threadId != 0) PostThreadMessage(_threadId, WM_QUIT, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(5));
    }

    private delegate nint HookProc(int code, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG { public nint hwnd; public uint message; public nint wParam, lParam; public uint time; public int x, y; }

    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWindowsHookEx(int id, HookProc proc, nint module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint hook, int code, nint w, nint l);
    [DllImport("user32.dll")] private static extern int GetMessage(out MSG msg, nint hwnd, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] private static extern nint DispatchMessage(ref MSG msg);
    [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint thread, uint msg, nint w, nint l);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
}
