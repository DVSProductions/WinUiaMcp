using System.Runtime.InteropServices;

namespace WinUiaMcp.Native;

/// <summary>
/// The window messages the server sends to one control the caller named, where UI Automation cannot
/// do the job. The rule: a message to a window is fine,
/// real input is not. None of these goes through the system input queue: the cursor does not move,
/// the keyboard is not touched, the foreground does not change. A guard test pins the list.
/// <list type="bullet">
/// <item>BM_CLICK, posted: presses a WinForms button. UIA's Invoke runs a WinForms click inside the
/// UIA call; a click that opens a modal dialog keeps that call, and with it every UIA call into the
/// app, blocked until the dialog closes (measured on .NET Framework 4.8 and .NET 10). Posted, the click
/// runs from the app's own message loop and the dialog stays drivable.</item>
/// <item>TCM_SETCURFOCUS: switches a Win32 tab control. UIA's selection of a tab served by Windows'
/// proxy changes the highlight without telling the app, so a WinForms app on .NET Framework keeps
/// showing the old page. TCM_SETCURFOCUS sends the app its normal "tab changed" notifications.</item>
/// <item>WM_LBUTTONDOWN and WM_LBUTTONUP, posted at a point of one window: press a WinForms ToolStrip
/// item (toolbar, menu), which has no window of its own, for the same reason as BM_CLICK; and select
/// the first field of a date/time picker.</item>
/// <item>CB_GETCOUNT, CB_GETLBTEXTLEN, CB_GETLBTEXT and CB_SETCURSEL, plus the CBN_SELCHANGE notification
/// (WM_COMMAND) to its parent: picks an item of a Win32 combo box whose items UIA does not show (WinForms
/// apps built for .NET Framework 4.5, such as older line-of-business apps, expose a drop-down list's value but no items).
/// CB_SETCURSEL alone changes the selection without telling the app; the notification is what a
/// person's choice sends.</item>
/// <item>LB_SETCURSEL and LB_SETSEL, plus LBN_SELCHANGE (WM_COMMAND) to the parent: selects an item of a
/// Win32 list box that Windows' proxy serves; UIA's selection there tells the app nothing (measured:
/// WinForms on .NET Framework, owner-drawn and multi-select lists).</item>
/// <item>WM_CONTEXTMENU, posted to one window: opens its context menu the way the keyboard's menu key
/// does (UIA has no pattern for it).</item>
/// <item>WM_KEYDOWN and WM_KEYUP of the arrow keys, posted to a date/time picker: UIA's ValuePattern does not set a WinForms picker, and DTM_SETSYSTEMTIME changes only
/// its display. Posted keys go to that one window, not through the keyboard.</item>
/// <item>WM_KEYDOWN and WM_KEYUP of Down and Enter, posted only to an open native popup menu
/// (#32768): Windows' menu proxy carries out UIA's Invoke on a menu item as a REAL mouse click (measured
/// 2026-12-15: two cursor moves and a button press during one invoke). The menu's own keys choose the
/// item instead.</item>
/// <item>WM_CONTEXTMENU at a screen point, posted to the window that draws an element without a window of
/// its own (Qt, WPF): with lParam -1 the app opens the menu of whatever has keyboard focus, not the
/// element's.</item>
/// <item>WM_COMMAND BN_CLICKED, posted to a native push button's parent: what the button sends when clicked,
/// without the click's focus change (in a background wxWidgets window that change cancelled the click).</item>
/// <item>CBN_SELENDOK after CBN_SELCHANGE: a person's choice in a combo box sends both, and wxWidgets reports
/// a choice only on the second.</item>
/// <item>UDM_GETBUDDY: asks an up-down control which edit box it steps (a question, it changes nothing).</item>
/// <item>WM_CHAR, posted to a document window that has a window of its own and offers UIA only its text (Word's
/// page, _WwG): the characters of a value, typed over the selection UIA's TextPattern made. Messages to that one
/// window; the keyboard is not touched.</item>
/// <item>WM_CHAR and then Enter (WM_KEYDOWN/UP), posted to Excel's sheet window (EXCEL7) after UIA selected the cell:
/// Excel's ValuePattern on a cell answers and reads back the new value, but the workbook never gets it (measured
/// 2026-12-15: the saved file kept the old value, and Excel did not ask to save).</item>
/// <item>WM_RBUTTONDOWN and WM_RBUTTONUP, posted at a point of one window: Avalonia ignores WM_CONTEXTMENU
/// and opens a context menu on the right button's release.</item>
/// </list>
/// </summary>
internal static class ControlMessages
{
    private const uint BM_CLICK = 0x00F5;
    private const uint TCM_GETCURSEL = 0x130B;
    private const uint TCM_SETCURFOCUS = 0x1330;
    private const uint WM_LBUTTONDOWN = 0x0201;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_COMMAND = 0x0111;
    private const uint WM_CONTEXTMENU = 0x007B;
    private const uint LB_SETSEL = 0x0185;
    private const uint LB_SETCURSEL = 0x0186;
    private const int LBN_SELCHANGE = 1;
    private const uint CB_GETCOUNT = 0x0146;
    private const uint CB_GETLBTEXT = 0x0148;
    private const uint CB_GETLBTEXTLEN = 0x0149;
    private const uint CB_SETCURSEL = 0x014E;
    private const int CBN_SELCHANGE = 1;
    private const int CBN_SELENDOK = 9;
    private const int BN_CLICKED = 0;
    private const uint UDM_GETBUDDY = 0x046A;
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_KEYUP = 0x0101;
    private const uint WM_CHAR = 0x0102;
    private const nint MK_LBUTTON = 0x0001;
    private const uint WM_RBUTTONDOWN = 0x0204;
    private const uint WM_RBUTTONUP = 0x0205;
    private const nint MK_RBUTTON = 0x0002;
    private const uint SMTO_ABORTIFHUNG = 0x0002;

    /// <summary>Posts BM_CLICK to a button window; false when the window refused the post.</summary>
    public static bool PostButtonClick(nint button) => PostMessageW(button, BM_CLICK, 0, 0);

    /// <summary>Posts to a native push button's parent the notification a click on it sends (WM_COMMAND, BN_CLICKED),
    /// without the focus change a click makes; false when there is no parent or it refused the post.</summary>
    public static bool PostButtonCommand(nint button)
    {
        var parent = GetParent(button);
        var command = (nint)((BN_CLICKED << 16) | (ushort)GetDlgCtrlID(button));
        return parent != 0 && PostMessageW(parent, WM_COMMAND, command, button);
    }

    /// <summary>The edit box an up-down control (msctls_updown32) steps, or 0 when it has none or did not answer.</summary>
    public static nint UpDownBuddy(nint upDown)
        => SendMessageTimeoutW(upDown, UDM_GETBUDDY, 0, 0, SMTO_ABORTIFHUNG, 3000, out var buddy) == 0 ? 0 : buddy;

    /// <summary>
    /// Selects tab <paramref name="index"/> of a Win32 tab control the way a click does (with
    /// notifications) and returns the selection read back, or -1 if the control did not answer in time.
    /// </summary>
    public static int SelectTab(nint tabControl, int index)
    {
        if (SendMessageTimeoutW(tabControl, TCM_SETCURFOCUS, index, 0, SMTO_ABORTIFHUNG, 3000, out _) == 0) return -1;
        return SendMessageTimeoutW(tabControl, TCM_GETCURSEL, 0, 0, SMTO_ABORTIFHUNG, 3000, out var selected) == 0 ? -1 : (int)selected;
    }

    /// <summary>Posts a left-button press and release at a screen point, in the coordinates of <paramref name="window"/>.</summary>
    public static bool PostLeftClick(nint window, int screenX, int screenY)
    {
        if (!ToClient(window, screenX, screenY, out var p)) return false;
        var at = (nint)(((int)(ushort)p.Y << 16) | (ushort)p.X);
        return PostMessageW(window, WM_LBUTTONDOWN, MK_LBUTTON, at) && PostMessageW(window, WM_LBUTTONUP, 0, at);
    }

    /// <summary>The item texts of a Win32 combo box that keeps its strings, or null when it does not answer.
    /// Windows copies the text across processes for these messages.</summary>
    public static List<string>? ComboItems(nint combo)
    {
        if (SendMessageTimeoutW(combo, CB_GETCOUNT, 0, 0, SMTO_ABORTIFHUNG, 3000, out var count) == 0 || count < 0) return null;
        var items = new List<string>();
        for (var i = 0; i < (int)count; i++)
        {
            if (SendMessageTimeoutW(combo, CB_GETLBTEXTLEN, i, 0, SMTO_ABORTIFHUNG, 3000, out var length) == 0 || length < 0) return null;
            var buffer = new char[(int)length + 1];
            if (SendMessageTimeoutW(combo, CB_GETLBTEXT, i, buffer, SMTO_ABORTIFHUNG, 3000, out var copied) == 0 || copied < 0) return null;
            items.Add(new string(buffer, 0, (int)copied));
        }
        return items;
    }

    /// <summary>Selects item <paramref name="index"/> of a Win32 combo box and tells its parent, as a
    /// person's choice does. False when the combo box or its parent did not answer.</summary>
    public static bool SelectComboItem(nint combo, int index)
    {
        if (SendMessageTimeoutW(combo, CB_SETCURSEL, index, 0, SMTO_ABORTIFHUNG, 3000, out var selected) == 0 || (int)selected != index) return false;
        var parent = GetParent(combo);
        if (parent == 0) return false;
        // A person's choice sends both: CBN_SELCHANGE as the selection moves, CBN_SELENDOK as it is taken
        // (wxWidgets reports a choice only on CBN_SELENDOK; WinForms raises SelectionChangeCommitted on it).
        var change = (nint)((CBN_SELCHANGE << 16) | (ushort)GetDlgCtrlID(combo));
        var taken = (nint)((CBN_SELENDOK << 16) | (ushort)GetDlgCtrlID(combo));
        return SendMessageTimeoutW(parent, WM_COMMAND, change, combo, SMTO_ABORTIFHUNG, 3000, out _) != 0
               && SendMessageTimeoutW(parent, WM_COMMAND, taken, combo, SMTO_ABORTIFHUNG, 3000, out _) != 0;
    }

    /// <summary>
    /// Selects item <paramref name="index"/> of a Win32 list box and tells its parent, as a person's click
    /// does. In a multi-select list box <paramref name="mode"/> "add" and "remove" change only that item;
    /// "select" makes it the only selected item.
    /// </summary>
    public static bool SelectListItem(nint list, int index, bool multiSelect, string mode)
    {
        nint result;
        if (!multiSelect)
        {
            if (mode == "remove") return false;
            if (SendMessageTimeoutW(list, LB_SETCURSEL, index, 0, SMTO_ABORTIFHUNG, 3000, out result) == 0 || (int)result != index) return false;
        }
        else
        {
            if (mode == "select" && SendMessageTimeoutW(list, LB_SETSEL, 0, -1, SMTO_ABORTIFHUNG, 3000, out _) == 0) return false;
            if (SendMessageTimeoutW(list, LB_SETSEL, mode == "remove" ? 0 : 1, index, SMTO_ABORTIFHUNG, 3000, out result) == 0 || (int)result < 0) return false;
        }
        var parent = GetParent(list);
        var command = (nint)((LBN_SELCHANGE << 16) | (ushort)GetDlgCtrlID(list));
        return parent != 0 && SendMessageTimeoutW(parent, WM_COMMAND, command, list, SMTO_ABORTIFHUNG, 3000, out _) != 0;
    }

    /// <summary>Asks a window for its context menu, as the keyboard's menu key does (lParam -1: at the window).</summary>
    public static bool PostContextMenu(nint window) => PostMessageW(window, WM_CONTEXTMENU, window, -1);

    /// <summary>Asks a window for the context menu of what it shows at a screen point, as a right click there does.</summary>
    public static bool PostContextMenuAt(nint window, int screenX, int screenY)
        => PostMessageW(window, WM_CONTEXTMENU, window, (nint)(((int)(ushort)screenY << 16) | (ushort)screenX));

    /// <summary>Posts a right-button press and release at a screen point, in the coordinates of <paramref name="window"/>.</summary>
    public static bool PostRightClick(nint window, int screenX, int screenY)
    {
        if (!ToClient(window, screenX, screenY, out var p)) return false;
        var at = (nint)(((int)(ushort)p.Y << 16) | (ushort)p.X);
        return PostMessageW(window, WM_RBUTTONDOWN, MK_RBUTTON, at) && PostMessageW(window, WM_RBUTTONUP, 0, at);
    }

    /// <summary>
    /// Posts the characters of <paramref name="text"/> to one window as WM_CHAR, in order (a line break as one
    /// carriage return, the way Enter types it). False when the window refused a post.
    /// </summary>
    public static bool PostChars(nint window, string text)
    {
        var typed = text.Replace("\r\n", "\r").Replace('\n', '\r');
        foreach (var c in typed)
            if (!PostMessageW(window, WM_CHAR, (nint)c, 1)) return false;
        return true;
    }

    /// <summary>Posts a press and release of Enter to one window: commits what <see cref="PostChars"/> typed into an
    /// Excel sheet (Excel then moves to the next cell, as with a person's Enter).</summary>
    public static bool PostEnter(nint window)
    {
        const MenuKey k = MenuKey.Return;
        return PostMessageW(window, WM_KEYDOWN, (nint)k, 1) && PostMessageW(window, WM_KEYUP, (nint)k, unchecked((nint)(1 | (3u << 30))));
    }

    /// <summary>The keys an open native popup menu is driven with.</summary>
    public enum MenuKey : ushort { Return = 0x000D, Down = 0x0028 }

    /// <summary>
    /// Posts a press and release of each key to an open native popup menu window (class #32768), in order;
    /// false for any other window. The menu's own loop reads them as it reads the keyboard.
    /// </summary>
    public static bool PostMenuKeys(nint menu, IEnumerable<MenuKey> keys)
    {
        if (User32.GetClassName(menu) != "#32768") return false;
        var down = (nint)1;
        var up = unchecked((nint)(1 | (3u << 30)));
        foreach (var k in keys)
        {
            if (!PostMessageW(menu, WM_KEYDOWN, (nint)k, down) || !PostMessageW(menu, WM_KEYUP, (nint)k, up)) return false;
            Thread.Sleep(30);
        }
        return true;
    }

    /// <summary>The arrow keys a date/time picker is stepped with.</summary>
    public enum Arrow : ushort { Up = 0x0026, Right = 0x0027, Down = 0x0028 }

    /// <summary>Posts a press and release of each arrow key to one window, in order.</summary>
    public static bool PostArrows(nint window, IEnumerable<Arrow> keys)
    {
        var down = (nint)1;                        // repeat count 1
        var up = unchecked((nint)(1 | (3u << 30)));  // repeat count 1, previous state down, transition up
        foreach (var k in keys)
            if (!PostMessageW(window, WM_KEYDOWN, (nint)k, down) || !PostMessageW(window, WM_KEYUP, (nint)k, up)) return false;
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    /// <summary>A screen point in <paramref name="window"/>'s client coordinates; for a minimized window whose framework
    /// reports where the window would be restored, in the restored client area (<see cref="User32.RestoredClientPoint"/>).</summary>
    private static bool ToClient(nint window, int screenX, int screenY, out POINT p)
    {
        if (User32.RestoredClientPoint(window, screenX, screenY) is { } restored)
        {
            p = new POINT { X = restored.X, Y = restored.Y };
            return true;
        }
        p = new POINT { X = screenX, Y = screenY };
        return ScreenToClient(window, ref p);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessageW(nint hwnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SendMessageTimeoutW(nint hwnd, uint msg, nint wParam, nint lParam, uint flags, uint timeoutMs, out nint result);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint SendMessageTimeoutW(nint hwnd, uint msg, nint wParam, char[] lParam, uint flags, uint timeoutMs, out nint result);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(nint hwnd, ref POINT point);

    [DllImport("user32.dll")]
    private static extern nint GetParent(nint hwnd);

    [DllImport("user32.dll")]
    private static extern int GetDlgCtrlID(nint hwnd);
}
