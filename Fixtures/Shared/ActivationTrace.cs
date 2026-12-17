using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace UiaFixtureShared
{
    /// <summary>
    /// Activation trace: with UIAFIXTURE_TRACE_ACTIVATION=&lt;file&gt; set, logs who activates a window of the
    /// fixture or gives one the keyboard focus, with the managed call stack at that moment. A CBT hook on the UI thread is
    /// called synchronously before Windows activates a window (HCBT_ACTIVATE) or moves the focus (HCBT_SETFOCUS), from
    /// inside the call that asked for it, so the stack names the framework code behind a foreground change. Off by
    /// default; shared by the C# fixtures.
    /// </summary>
    public static class ActivationTrace
    {
        private static HookProc? _proc;
        private static string? _file;

        public static void InstallFromEnvironment()
        {
            _file = Environment.GetEnvironmentVariable("UIAFIXTURE_TRACE_ACTIVATION");
            if (string.IsNullOrEmpty(_file)) return;
            _proc = OnHook;
            SetWindowsHookEx(WH_CBT, _proc, IntPtr.Zero, GetCurrentThreadId());
        }

        private static IntPtr OnHook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code == HCBT_ACTIVATE || code == HCBT_SETFOCUS)
            {
                try
                {
                    var title = new StringBuilder(256);
                    GetWindowText(wParam, title, title.Capacity);
                    var cls = new StringBuilder(256);
                    GetClassName(wParam, cls, cls.Capacity);
                    var root = GetAncestor(wParam, 2);
                    var entry = string.Format("{0} {1} 0x{2:X} class={3} \"{4}\" root=0x{5:X} foreground=0x{6:X}{7}{8}{7}",
                        Environment.TickCount, code == HCBT_ACTIVATE ? "ACTIVATE" : "SETFOCUS", wParam.ToInt64(), cls, title,
                        root.ToInt64(), GetForegroundWindow().ToInt64(), Environment.NewLine, new StackTrace(1, false));
                    System.IO.File.AppendAllText(_file!, entry);
                }
                catch (Exception) { /* tracing must never break the fixture */ }
            }
            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        private const int WH_CBT = 5, HCBT_ACTIVATE = 5, HCBT_SETFOCUS = 9;

        private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    }
}
