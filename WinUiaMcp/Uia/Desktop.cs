using System.Diagnostics;
using Interop.UIAutomationClient;
using WinUiaMcp.Core;
using WinUiaMcp.Native;

namespace WinUiaMcp.Uia;

/// <summary>Live snapshot of the top-level windows, and scope resolution against it.</summary>
internal static class Desktop
{
    public static List<WindowInfo> Snapshot()
    {
        var names = new Dictionary<int, string>();
        foreach (var p in Process.GetProcesses())
        {
            try { names[p.Id] = p.ProcessName; }
            catch (InvalidOperationException) { /* exited meanwhile */ }
            finally { p.Dispose(); }
        }

        var list = new List<WindowInfo>();
        foreach (var h in User32.EnumTopLevelWindows())
        {
            var pid = User32.GetProcessId(h);
            list.Add(new WindowInfo(
                h, pid, names.GetValueOrDefault(pid, ""), User32.GetClassName(h), User32.GetTitle(h),
                User32.GetWindow(h, User32.GW_OWNER), User32.IsWindowVisible(h), User32.IsWindowEnabled(h), User32.IsIconic(h)));
        }
        return list;
    }

    /// <summary>Resolves the target against a fresh snapshot. A child hwnd is mapped to its top-level window.</summary>
    public static Scope Resolve(TargetSpec target)
    {
        if (target.Hwnd is { } h)
        {
            if (!User32.IsWindow(h)) throw new ScopeException($"Window {Hwnd.Format(h)} does not exist (closed?).");
            var root = User32.GetAncestor(h, User32.GA_ROOT);
            if (root != 0 && root != h) target = target with { Hwnd = root };
        }
        var scope = ScopeResolver.Resolve(target, Snapshot());
        if (target.Hwnd is null && scope.Windows.Count == 0)
        {
            var running = target.ProcessId is { } pid ? ProcessExists(pid) : ProcessNameExists(target.ProcessName!);
            throw new ScopeException(running
                ? $"The target ({target}) has no top-level windows."
                : $"No running process matches the target ({target}).");
        }
        return scope;
    }

    private static bool ProcessExists(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return !p.HasExited; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    private static bool ProcessNameExists(string name)
    {
        var bare = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
        var ps = Process.GetProcessesByName(bare);
        foreach (var p in ps) p.Dispose();
        return ps.Length > 0;
    }

    public static bool IsGone(nint hwnd) => !User32.IsWindow(hwnd) || !User32.IsWindowVisible(hwnd);

    public static bool IsForeground(nint hwnd) => User32.GetForegroundWindow() == hwnd;

    public static nint Foreground() => User32.GetForegroundWindow();
}

/// <summary>
/// Element references handed to the agent ("e12"). Each remembers the top-level window it was found
/// in, so a later action can check the window is still inside the caller's target scope.
/// </summary>
internal sealed class RefRegistry
{
    public static readonly RefRegistry Instance = new();

    private const int Capacity = 20000;
    private readonly object _gate = new();
    private readonly Dictionary<string, Entry> _map = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> _order = new();
    private int _next;

    public sealed record Entry(IUIAutomationElement Element, nint Window, string Description);

    public string Add(IUIAutomationElement element, nint window, string description)
    {
        lock (_gate)
        {
            var id = "e" + (++_next);
            _map[id] = new Entry(element, window, description);
            _order.Enqueue(id);
            while (_order.Count > Capacity) _map.Remove(_order.Dequeue());
            return id;
        }
    }

    public Entry? Get(string reference)
    {
        lock (_gate) return _map.GetValueOrDefault(reference.Trim());
    }
}
