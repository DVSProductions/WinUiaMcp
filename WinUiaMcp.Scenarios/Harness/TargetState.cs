using Microsoft.Win32;

namespace WinUiaMcp.Scenarios.Harness;

/// <summary>
/// Targets out of sight: the state every fixture of a run is kept in, from
/// WINUIA_TARGET_STATE: "minimized", "cloaked" or "desktop" (on another virtual desktop: WINUIA_DESKTOP names it, else
/// the last of Windows' desktops that is not the current one). Empty: on screen, as before.
/// </summary>
public static class TargetState
{
    public static string? Kind => Environment.GetEnvironmentVariable("WINUIA_TARGET_STATE") is { Length: > 0 } s ? s : null;

    /// <summary>The fixture option for the state ("--minimized", "--cloaked", "--desktop").</summary>
    public static string? Option => Kind is { } k ? "--" + k : null;

    /// <summary>The arguments a fixture gets for the state.</summary>
    public static string[] Arguments() => Kind switch
    {
        null => [],
        "desktop" => ["--desktop", Desktop() ?? throw new InvalidOperationException("WINUIA_TARGET_STATE=desktop needs a second virtual desktop (or WINUIA_DESKTOP)")],
        var k => ["--" + k],
    };

    /// <summary>The virtual desktop the fixtures go to: WINUIA_DESKTOP, else the last one Windows lists that is not current.</summary>
    public static string? Desktop()
    {
        if (Environment.GetEnvironmentVariable("WINUIA_DESKTOP") is { Length: > 0 } d) return d;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops");
        if (key?.GetValue("VirtualDesktopIDs") is not byte[] ids || key.GetValue("CurrentVirtualDesktop") is not byte[] current) return null;
        var now = new Guid(current);
        return Enumerable.Range(0, ids.Length / 16).Select(i => new Guid(ids.AsSpan(i * 16, 16))).LastOrDefault(g => g != now) is { } other && other != Guid.Empty
            ? other.ToString()
            : null;
    }
}
