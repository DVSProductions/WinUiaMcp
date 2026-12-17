using System.Runtime.InteropServices;

namespace WinUiaMcp.Native;

/// <summary>
/// The one place that sends window messages. It exists because of a measured gap in UI Automation:
/// a common item Save dialog opened with a suggested file name ignores a name set through
/// ValuePattern (UIA's Win32 edit proxy uses WM_SETTEXT) and silently saves under the suggested
/// name. Replacing the edit's text with EM_SETSEL + EM_REPLACESEL (what a paste does) is honored.
/// These are edit-control messages to one named control: no keyboard or mouse input, no focus,
/// foreground or cursor change. GuardTests pins this file to exactly these two messages.
/// </summary>
internal static class EditControl
{
    private const uint EM_SETSEL = 0x00B1;
    private const uint EM_REPLACESEL = 0x00C2;
    private const uint SMTO_ABORTIFHUNG = 0x0002;
    private const uint TimeoutMs = 3000;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint SendMessageTimeoutW(nint hwnd, uint msg, nint wParam, nint lParam, uint flags, uint timeout, out nint result);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint SendMessageTimeoutW(nint hwnd, uint msg, nint wParam, string lParam, uint flags, uint timeout, out nint result);

    /// <summary>Selects all text of the edit control and replaces it with <paramref name="text"/>. False if the target did not answer.</summary>
    public static bool ReplaceAll(nint edit, string text)
    {
        if (SendMessageTimeoutW(edit, EM_SETSEL, 0, -1, SMTO_ABORTIFHUNG, TimeoutMs, out _) == 0) return false;
        // wParam TRUE: the replacement can be undone, like a user edit.
        return SendMessageTimeoutW(edit, EM_REPLACESEL, 1, text, SMTO_ABORTIFHUNG, TimeoutMs, out _) != 0;
    }
}
