namespace WinUiaMcp.Core;

/// <summary>
/// One top-level window as seen by EnumWindows (z-order, topmost first). Plain data so the
/// scoping logic can be tested without a desktop.
/// </summary>
public sealed record WindowInfo(
    nint Hwnd,
    int ProcessId,
    string ProcessName,
    string ClassName,
    string Title,
    nint Owner,
    bool Visible,
    bool Enabled,
    bool Minimized)
{
    /// <summary>The class of standard dialogs: common file dialogs, message boxes, task dialogs.</summary>
    public const string DialogClass = "#32770";

    public bool IsDialogClass => ClassName == DialogClass;
}

public static class Hwnd
{
    public static string Format(nint hwnd) => "0x" + ((long)hwnd).ToString("X");

    /// <summary>Parses "0x1A2B", "1A2B" with a hex prefix, or a decimal handle.</summary>
    public static bool TryParse(string? text, out nint hwnd)
    {
        hwnd = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();
        long value;
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (!long.TryParse(s.AsSpan(2), System.Globalization.NumberStyles.HexNumber, null, out value)) return false;
        }
        else if (!long.TryParse(s, out value)) return false;
        if (value == 0) return false;
        hwnd = (nint)value;
        return true;
    }
}
