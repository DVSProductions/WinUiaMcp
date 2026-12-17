using System.Runtime.InteropServices;
using System.Text;

namespace WinUiaMcp.Native;

/// <summary>
/// Read-only Win32 window queries. Nothing in here changes focus, the foreground window, the
/// cursor or any window state; the guard test in WinUiaMcp.Tests keeps it that way.
/// </summary>
internal static class User32
{
    public delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    public const uint GW_OWNER = 4;
    public const uint GA_ROOT = 2;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")]
    public static extern int GetClassName(nint hwnd, StringBuilder buffer, int maxCount);

    // InternalGetWindowText never sends WM_GETTEXT, so a hung target cannot block us.
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int InternalGetWindowText(nint hwnd, StringBuilder buffer, int maxCount);

    [DllImport("user32.dll")]
    public static extern nint GetWindow(nint hwnd, uint command);

    [DllImport("user32.dll")]
    public static extern nint GetAncestor(nint hwnd, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowEnabled(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsIconic(nint hwnd);

    /// <summary>Read only: reported as diagnostics, never changed.</summary>
    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    public const uint GW_HWNDNEXT = 2, GW_CHILD = 5;

    /// <summary>The window's direct child windows, in z order (visible or not).</summary>
    public static List<nint> DirectChildren(nint hwnd)
    {
        var list = new List<nint>();
        for (var c = GetWindow(hwnd, GW_CHILD); c != 0 && list.Count < 10000; c = GetWindow(c, GW_HWNDNEXT)) list.Add(c);
        return list;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);

    /// <summary>Whether DWM keeps the window from being drawn (DWMWA_CLOAKED): cloaked by its app, or by the shell
    /// because it is on another virtual desktop.</summary>
    public static bool IsCloaked(nint hwnd) => DwmGetWindowAttribute(hwnd, 14, out var cloaked, sizeof(int)) == 0 && cloaked != 0;

    /// <summary>Whether the window is out of sight: minimized, cloaked, or on another virtual desktop.</summary>
    public static bool OutOfSight(nint hwnd) => IsIconic(hwnd) || IsCloaked(hwnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint hwnd, int index);

    /// <summary>The window's style bits (GWL_STYLE); 0 if the window is gone.</summary>
    public static int GetStyle(nint hwnd) => GetWindowLong(hwnd, -16);

    public static string GetClassName(nint hwnd)
    {
        var sb = new StringBuilder(256);
        return GetClassName(hwnd, sb, sb.Capacity) > 0 ? sb.ToString() : "";
    }

    public static string GetTitle(nint hwnd)
    {
        var sb = new StringBuilder(512);
        return InternalGetWindowText(hwnd, sb, sb.Capacity) > 0 ? sb.ToString() : "";
    }

    public static int GetProcessId(nint hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        return (int)pid;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumChildWindows(nint parent, EnumWindowsProc callback, nint lParam);

    /// <summary>
    /// The processes, other than the window's own, that own a child window inside it: WebView2's browser
    /// (msedgewebview2.exe) draws a page in a child window of the app's, and every element of the page
    /// reports the browser's process id.
    /// </summary>
    public static HashSet<int> EmbeddedProcesses(nint hwnd)
    {
        var own = GetProcessId(hwnd);
        var set = new HashSet<int>();
        EnumWindowsProc visit = (h, _) =>
        {
            var pid = GetProcessId(h);
            if (pid != 0 && pid != own) set.Add(pid);
            return true;
        };
        EnumChildWindows(hwnd, visit, 0);
        GC.KeepAlive(visit);
        return set;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out RECT rect);

    /// <summary>
    /// A screen point in the client coordinates of <paramref name="window"/> as it would be restored, when its
    /// top-level window is minimized and the point lies outside it; null otherwise (convert it as it is). A minimized
    /// window sits at -32000,-32000 without a client area, while a framework may keep reporting its elements where
    /// the window would be restored (Qt: its root at the restored client area, measured 2026-12-15). The restored
    /// client area is the restored placement less the frame of the window's style; a child window's offset inside
    /// its top-level window stays valid while minimized. The server runs DPI-unaware, as its coordinates do.
    /// </summary>
    public static (int X, int Y)? RestoredClientPoint(nint window, int screenX, int screenY)
    {
        var root = GetAncestor(window, GA_ROOT);
        if (root == 0 || !IsIconic(root) || !GetWindowRect(root, out var now)
            || (screenX >= now.Left && screenX < now.Right && screenY >= now.Top && screenY < now.Bottom))
            return null;
        // A child window of the minimized window (a native date picker, a link) reports where it really is, near
        // -32000: converted as it is, the point lands inside it. Only a point that misses the window is a restored one.
        var asIs = new POINT { X = screenX, Y = screenY };
        if (ScreenToClient(window, ref asIs) && GetClientRect(window, out var client)
            && asIs.X >= 0 && asIs.Y >= 0 && asIs.X < client.Right && asIs.Y < client.Bottom)
            return null;
        var placement = new WINDOWPLACEMENT { Length = Marshal.SizeOf<WINDOWPLACEMENT>() };
        if (!GetWindowPlacement(root, ref placement)) return null;
        var style = GetWindowLong(root, -16) & ~WsMinimize;
        var exStyle = GetWindowLong(root, -20);
        int dx = 0, dy = 0;
        // The placement is in workspace coordinates (from the primary monitor's work area), except a tool window's.
        if ((exStyle & WsExToolWindow) == 0)
        {
            var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
            var primary = MonitorFromPoint(new POINT(), 1); // MONITOR_DEFAULTTOPRIMARY
            if (primary != 0 && GetMonitorInfoW(primary, ref info))
            {
                dx = info.Work.Left - info.Monitor.Left;
                dy = info.Work.Top - info.Monitor.Top;
            }
        }
        var frame = new RECT();
        if (!AdjustWindowRectEx(ref frame, style, GetMenu(root) != 0, exStyle)) return null;
        var inRoot = new POINT();
        if (window != root) MapWindowPoints(window, root, ref inRoot, 1);
        return (screenX - (placement.Normal.Left + dx - frame.Left) - inRoot.X,
                screenY - (placement.Normal.Top + dy - frame.Top) - inRoot.Y);
    }

    private const int WsMinimize = 1 << 29, WsExToolWindow = 1 << 7;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPLACEMENT { public int Length, Flags, ShowCmd; public POINT MinPosition, MaxPosition; public RECT Normal; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public int Size; public RECT Monitor, Work; public int Flags; }

    [DllImport("user32.dll")]
    private static extern int MapWindowPoints(nint from, nint to, ref POINT points, int count);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(nint hwnd, ref POINT point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint hwnd, out RECT rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowPlacement(nint hwnd, ref WINDOWPLACEMENT placement);

    [DllImport("user32.dll")]
    private static extern nint GetMenu(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AdjustWindowRectEx(ref RECT rect, int style, [MarshalAs(UnmanagedType.Bool)] bool menu, int exStyle);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MONITORINFO info);

    /// <summary>The child window (any depth) of class <paramref name="className"/> whose area holds the screen point,
    /// or 0. Excel's sheet windows (EXCEL7): one per open workbook window.</summary>
    public static nint ChildOfClassAt(nint parent, string className, int x, int y)
    {
        nint found = 0;
        EnumWindowsProc visit = (h, _) =>
        {
            if (GetClassName(h) == className && GetWindowRect(h, out var r) && x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom)
            {
                found = h;
                return false;
            }
            return true;
        };
        EnumChildWindows(parent, visit, 0);
        GC.KeepAlive(visit);
        return found;
    }

    /// <summary>The class names of a window's child windows, at any depth (at most 200).</summary>
    public static List<string> ChildClassNames(nint hwnd)
    {
        var names = new List<string>();
        EnumWindowsProc visit = (h, _) =>
        {
            names.Add(GetClassName(h));
            return names.Count < 200;
        };
        EnumChildWindows(hwnd, visit, 0);
        GC.KeepAlive(visit);
        return names;
    }

    public static List<nint> EnumTopLevelWindows()
    {
        var list = new List<nint>();
        EnumWindows((h, _) => { list.Add(h); return true; }, 0);
        return list;
    }
}
