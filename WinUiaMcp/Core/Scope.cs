namespace WinUiaMcp.Core;

/// <summary>
/// What a tool call is allowed to touch: a process (by id or name) or a window handle. Every tool
/// takes one, so an agent cannot reach into the user's other applications by accident.
/// </summary>
public sealed record TargetSpec(int? ProcessId, string? ProcessName, nint? Hwnd)
{
    public static TargetSpec Parse(int? pid, string? process, string? hwnd)
    {
        if (pid is <= 0) throw new ScopeException($"pid {pid} is not a valid process id.");
        var name = string.IsNullOrWhiteSpace(process) ? null : process.Trim();
        nint? handle = null;
        if (!string.IsNullOrWhiteSpace(hwnd))
        {
            if (!Core.Hwnd.TryParse(hwnd, out var h))
                throw new ScopeException($"hwnd '{hwnd}' is not a window handle (use 0x1A2B or decimal).");
            handle = h;
        }
        if (pid is null && name is null && handle is null)
            throw new ScopeException("A target is required: pass pid, process (name, e.g. 'notepad'), or hwnd. Every call is scoped to one application.");
        return new TargetSpec(pid, name, handle);
    }

    public bool MatchesProcess(WindowInfo w)
    {
        if (ProcessId is { } pid && w.ProcessId != pid) return false;
        if (ProcessName is { } name && !ProcessNameMatches(name, w.ProcessName)) return false;
        return true;
    }

    public bool HasProcessFilter => ProcessId is not null || ProcessName is not null;

    /// <summary>Case-insensitive, with or without ".exe".</summary>
    public static bool ProcessNameMatches(string wanted, string actual)
        => string.Equals(StripExe(wanted), StripExe(actual), StringComparison.OrdinalIgnoreCase);

    private static string StripExe(string s)
    {
        s = s.Trim();
        return s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s[..^4] : s;
    }

    public override string ToString()
    {
        var parts = new List<string>();
        if (ProcessId is { } pid) parts.Add($"pid={pid}");
        if (ProcessName is { } n) parts.Add($"process={n}");
        if (Hwnd is { } h) parts.Add($"hwnd={Core.Hwnd.Format(h)}");
        return string.Join(", ", parts);
    }
}

public sealed class ScopeException(string message) : Exception(message);

/// <summary>A window inside a resolved scope, with how it got there.</summary>
public sealed record ScopedWindow(WindowInfo Window, bool IsRoot, bool ForeignProcess, bool Modal);

/// <summary>The resolved set of top-level windows a call may act on, in z-order (topmost first).</summary>
public sealed class Scope
{
    private readonly HashSet<nint> _set;

    public Scope(TargetSpec target, IReadOnlyList<ScopedWindow> windows)
    {
        Target = target;
        Windows = windows;
        _set = windows.Select(w => w.Window.Hwnd).ToHashSet();
    }

    public TargetSpec Target { get; }
    public IReadOnlyList<ScopedWindow> Windows { get; }
    public bool Contains(nint hwnd) => _set.Contains(hwnd);
    public ScopedWindow? Find(nint hwnd) => Windows.FirstOrDefault(w => w.Window.Hwnd == hwnd);

    /// <summary>Visible windows, topmost first; the ones an action may resolve elements in.</summary>
    public IEnumerable<ScopedWindow> Visible => Windows.Where(w => w.Window.Visible);
}

/// <summary>
/// Pure scoping logic over an EnumWindows snapshot. Roots are the target's own windows (all
/// top-level windows of the process, or the one named window); the scope adds every window owned
/// by a scope window, transitively, which is how a modal dialog (common file dialog, message box)
/// relates to the window that opened it.
/// </summary>
public static class ScopeResolver
{
    private const int MaxOwnerDepth = 64;

    public static Scope Resolve(TargetSpec target, IReadOnlyList<WindowInfo> allWindows)
    {
        var byHwnd = new Dictionary<nint, WindowInfo>();
        foreach (var w in allWindows) byHwnd.TryAdd(w.Hwnd, w);

        HashSet<nint> roots;
        if (target.Hwnd is { } hwnd)
        {
            if (!byHwnd.TryGetValue(hwnd, out var root))
                throw new ScopeException($"Window {Hwnd.Format(hwnd)} does not exist or is not a top-level window.");
            if (target.HasProcessFilter && !target.MatchesProcess(root))
                throw new ScopeException(
                    $"Window {Hwnd.Format(hwnd)} belongs to {root.ProcessName} (pid {root.ProcessId}), not to the target ({target}).");
            roots = [hwnd];
        }
        else
        {
            roots = allWindows.Where(target.MatchesProcess).Select(w => w.Hwnd).ToHashSet();
        }

        var rootPids = roots.Select(h => byHwnd[h].ProcessId).ToHashSet();
        var result = new List<ScopedWindow>();
        foreach (var w in allWindows)
        {
            var isRoot = roots.Contains(w.Hwnd);
            if (!isRoot && !IsOwnedByAny(w, roots, byHwnd)) continue;
            var owner = w.Owner != 0 && byHwnd.TryGetValue(w.Owner, out var o) ? o : null;
            var modal = w.Visible && owner is not null && !owner.Enabled;
            result.Add(new ScopedWindow(w, isRoot, !rootPids.Contains(w.ProcessId), modal));
        }
        return new Scope(target, result);
    }

    private static bool IsOwnedByAny(WindowInfo w, HashSet<nint> roots, Dictionary<nint, WindowInfo> byHwnd)
    {
        var current = w.Owner;
        for (var depth = 0; current != 0 && depth < MaxOwnerDepth; depth++)
        {
            if (roots.Contains(current)) return true;
            if (!byHwnd.TryGetValue(current, out var next)) return false;
            current = next.Owner;
        }
        return false;
    }
}
