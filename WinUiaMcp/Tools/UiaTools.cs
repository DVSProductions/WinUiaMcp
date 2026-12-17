using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using WinUiaMcp.Core;
using WinUiaMcp.Uia;

namespace WinUiaMcp.Tools;

/// <summary>
/// MCP tool entry points. Every tool takes a target (pid, process or hwnd) and works only inside
/// it. Results are JSON text (describe_window: an indented outline). Nothing writes to stdout,
/// which is the JSON-RPC channel.
/// </summary>
[McpServerToolType]
internal static class UiaTools
{
    private const string PidDesc = "Target process id. Pass pid, process or hwnd (at least one); every call is confined to that target.";
    private const string ProcessDesc = "Target process name, e.g. 'MyApp' or 'notepad.exe' (case-insensitive, .exe optional). All matching processes form the target.";
    private const string HwndDesc = "Target window handle (0x1A2B or decimal) from list_windows. Alone, the target is that window plus the windows it owns (its dialogs); with pid/process it must belong to that process and narrows the call to that window.";
    private const string RefDesc = "Element ref from describe_window or find_elements (e.g. 'e12'). Alternatively give a selector.";
    private const string AutomationIdDesc = "Selector: UIA AutomationId, exact (Win32 controls use their control id, e.g. '1' = OK/Open/Save, '2' = Cancel).";
    private const string NameDesc = "Selector: element name, exact (case-insensitive, '&' mnemonics and a WPF/Avalonia '_' access key ignored).";
    private const string NameContainsDesc = "Selector: substring of the element name (case-insensitive).";
    private const string ControlTypeDesc = "Selector: UIA control type, e.g. Button, Edit, ComboBox, ListItem, TreeItem, CheckBox, Text, Window.";
    private const string ClassNameDesc = "Selector: Win32/framework class name, exact (case-insensitive).";
    private const string IndexDesc = "When a selector matches several elements, pick this one (0-based, in search order: topmost window first).";

    private static readonly Automator Ops = new();

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // ---------------------------------------------------------------- read-only

    [McpServerTool(Name = "list_windows", ReadOnly = true, Idempotent = true, OpenWorld = false),
     Description("List the top-level windows of a target process (or of a window and the dialogs it owns), topmost first: hwnd, pid, process, class, title, owner, visible, enabled, modal (owner disabled by it), dialog (#32770), kind (file_open, file_save, folder_picker, message_box, dialog), foreground. A native file dialog or message box is a separate top-level window owned by the app window; this is how to find it.")]
    public static Task<CallToolResult> ListWindows(
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description("Also list hidden windows.")] bool include_hidden = false,
        [Description("Recognize the kind of #32770 dialogs (reads their UI tree; slightly slower).")] bool recognize = true,
        CancellationToken ct = default)
        => Run(() => Ops.ListWindows(TargetSpec.Parse(pid, process, hwnd), include_hidden, recognize), ct);

    [McpServerTool(Name = "describe_window", ReadOnly = true, OpenWorld = false),
     Description("Describe a window as a trimmed UI Automation tree: one line per element with a ref ([e12]), control type, name, automation id, class, supported patterns {Invoke,Value,...}, value, state. Unnamed layout panes are folded away; scroll bars and title bars are dropped; lists are capped. Without hwnd it describes the target's topmost enabled window (the open modal dialog, if any). Refs stay valid for actions until the element disappears.")]
    public static Task<CallToolResult> DescribeWindow(
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description("Maximum tree depth.")] int max_depth = 30,
        [Description("Maximum number of elements captured.")] int max_nodes = 300,
        [Description("Maximum children captured per list, tree, table or menu.")] int max_list_items = 40,
        [Description("Include offscreen (scrolled-away or hidden) elements.")] bool include_offscreen = false,
        [Description("'text' (outline, default) or 'json' (the raw captured tree, all fields).")] string format = "text",
        CancellationToken ct = default)
        => Run(() =>
        {
            var target = TargetSpec.Parse(pid, process, hwnd);
            var capture = new CaptureOptions(Clamp(max_depth, 1, 60), Clamp(max_nodes, 1, 5000), Clamp(max_list_items, 0, 2000), !include_offscreen);
            return Ops.Describe(target, capture, new FormatOptions(include_offscreen), string.Equals(format, "json", StringComparison.OrdinalIgnoreCase));
        }, ct);

    [McpServerTool(Name = "find_elements", ReadOnly = true, OpenWorld = false),
     Description("Find elements in the target's visible windows (topmost first) by selector; all given selector fields must match. Returns refs plus control type, name, automation id, patterns and value.")]
    public static Task<CallToolResult> FindElements(
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description(AutomationIdDesc)] string? automation_id = null,
        [Description(NameDesc)] string? name = null,
        [Description(NameContainsDesc)] string? name_contains = null,
        [Description(ControlTypeDesc)] string? control_type = null,
        [Description(ClassNameDesc)] string? class_name = null,
        [Description("Maximum results.")] int max_results = 20,
        CancellationToken ct = default)
        => Run(() =>
        {
            var selector = Selector.FromArgs(automation_id, name, name_contains, control_type, class_name)
                           ?? throw new ToolException("Give at least one selector field.");
            return Ops.Find(TargetSpec.Parse(pid, process, hwnd), selector, Clamp(max_results, 1, 500));
        }, ct);

    [McpServerTool(Name = "read_text", ReadOnly = true, OpenWorld = false),
     Description("Read text. With an element (ref or selector): its name, value (ValuePattern), document text (TextPattern), description. Without one: the window's static text (e.g. a message box's message), input field values and button labels.")]
    public static Task<CallToolResult> ReadText(
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description(RefDesc)] string? @ref = null,
        [Description(AutomationIdDesc)] string? automation_id = null,
        [Description(NameDesc)] string? name = null,
        [Description(NameContainsDesc)] string? name_contains = null,
        [Description(ControlTypeDesc)] string? control_type = null,
        [Description(ClassNameDesc)] string? class_name = null,
        [Description(IndexDesc)] int? index = null,
        [Description("Maximum characters per text field.")] int max_length = 4000,
        CancellationToken ct = default)
        => Run(() => Ops.ReadText(TargetSpec.Parse(pid, process, hwnd), @ref,
            Selector.FromArgs(automation_id, name, name_contains, control_type, class_name), index, Clamp(max_length, 16, 200000)), ct);

    [McpServerTool(Name = "wait_for", ReadOnly = true, OpenWorld = false),
     Description("Wait until a window (optionally an element inside it) appears in the target, or with gone=true until it is gone. Window filters: title, title_contains, class_name, kind (any, dialog, modal, file_dialog, file_open, file_save, folder_picker, message_box). Element filters: the selector fields. Polls every 250 ms up to timeout_ms.")]
    public static Task<CallToolResult> WaitFor(
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description("Window title, exact (case-insensitive).")] string? title = null,
        [Description("Substring of the window title.")] string? title_contains = null,
        [Description("Window class, e.g. '#32770' for standard dialogs.")] string? window_class = null,
        [Description("Window kind: any, dialog, modal, file_dialog, file_open, file_save, folder_picker, message_box.")] string? kind = null,
        [Description(AutomationIdDesc)] string? automation_id = null,
        [Description(NameDesc)] string? name = null,
        [Description(NameContainsDesc)] string? name_contains = null,
        [Description(ControlTypeDesc)] string? control_type = null,
        [Description(ClassNameDesc)] string? class_name = null,
        [Description("Wait for disappearance instead.")] bool gone = false,
        [Description("Timeout in milliseconds (max 120000).")] int timeout_ms = 10000,
        CancellationToken ct = default)
        => Run(() =>
        {
            var k = string.IsNullOrWhiteSpace(kind) ? null : kind.Trim().ToLowerInvariant();
            if (k is not null && !WindowFilter.Kinds.Contains(k))
                throw new ToolException($"kind must be one of {string.Join(", ", WindowFilter.Kinds)}.");
            var filter = new WindowFilter(Empty(title), Empty(title_contains), Empty(window_class), k);
            return Ops.WaitFor(TargetSpec.Parse(pid, process, hwnd), filter,
                Selector.FromArgs(automation_id, name, name_contains, control_type, class_name), gone, Clamp(timeout_ms, 0, 120000), ct);
        }, ct, Clamp(timeout_ms, 0, 120000));

    // ---------------------------------------------------------------- actions

    [McpServerTool(Name = "invoke", Destructive = false, OpenWorld = false),
     Description("Press a button, menu item or link. Through UI Automation (InvokePattern; for elements without it TogglePattern, SelectionItemPattern or the MSAA default action), except for WinForms buttons and WinForms toolbar or menu items: those get a posted click message (BM_CLICK, or a mouse-button message to their toolbar window), because WinForms runs a UIA click inside the call and a click that opens a dialog would block the app until the dialog closes. Never the real mouse or keyboard, no focus change. If a UIA press opens a modal window the call returns 'invoked_pending'; after a posted click, wait_for(kind=modal) finds the dialog.")]
    public static Task<CallToolResult> Invoke(
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description(RefDesc)] string? @ref = null,
        [Description(AutomationIdDesc)] string? automation_id = null,
        [Description(NameDesc)] string? name = null,
        [Description(NameContainsDesc)] string? name_contains = null,
        [Description(ControlTypeDesc)] string? control_type = null,
        [Description(ClassNameDesc)] string? class_name = null,
        [Description(IndexDesc)] int? index = null,
        [Description("Open the element's context menu instead of pressing it (posts WM_CONTEXTMENU to its window, as the keyboard's menu key does); then invoke an item of the menu.")] bool context_menu = false,
        CancellationToken ct = default)
        => Run(() => Ops.Invoke(TargetSpec.Parse(pid, process, hwnd), @ref,
            Selector.FromArgs(automation_id, name, name_contains, control_type, class_name), index, context_menu), ct);

    [McpServerTool(Name = "set_value", Destructive = false, OpenWorld = false),
     Description("Set the value of an edit box, editable combo box, spin box, slider or date/time picker. A Win32 edit box gets its text the way a paste does (EM_SETSEL + EM_REPLACESEL), so the app is told of the change; other elements get ValuePattern.SetValue (for a combo box or spin box without its own value: the Edit inside it); a date/time picker is stepped field by field with posted arrow keys. A read-only field is refused. No keystrokes on the real keyboard, no focus change. Returns the value read back.")]
    public static Task<CallToolResult> SetValue(
        [Description("The new value.")] string value,
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description(RefDesc)] string? @ref = null,
        [Description(AutomationIdDesc)] string? automation_id = null,
        [Description(NameDesc)] string? name = null,
        [Description(NameContainsDesc)] string? name_contains = null,
        [Description(ControlTypeDesc)] string? control_type = null,
        [Description(ClassNameDesc)] string? class_name = null,
        [Description(IndexDesc)] int? index = null,
        [Description("auto (default): the edit-control messages for a Win32 edit box, ValuePattern otherwise. uia: ValuePattern.SetValue only (a Win32 multi-line edit box then does not tell the app). edit_message: insist on EM_SETSEL + EM_REPLACESEL (Win32 edit boxes only).")] string method = "auto",
        CancellationToken ct = default)
        => Run(() =>
        {
            var m = (method ?? "auto").Trim().ToLowerInvariant();
            if (m is not ("auto" or "uia" or "edit_message")) throw new ToolException("method must be auto, uia or edit_message.");
            return Ops.SetValue(TargetSpec.Parse(pid, process, hwnd), @ref,
                Selector.FromArgs(automation_id, name, name_contains, control_type, class_name), index, value ?? "", m);
        }, ct);

    [McpServerTool(Name = "find_cell", ReadOnly = true, OpenWorld = false),
     Description("Find one cell of a table, list view or data grid by a value in its row and the header of its column, e.g. row='Item 250', column='Value'. Name the table with ref or a selector. Returns the cell's ref and value; act on it with set_value, toggle, select or invoke. Works where cell names are useless (a WinForms data grid names its cells by row number, localized).")]
    public static Task<CallToolResult> FindCell(
        [Description("A value shown in the wanted row (e.g. its first column).")] string row,
        [Description("The header text of the wanted column.")] string column,
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description(RefDesc + " (the table)")] string? @ref = null,
        [Description(AutomationIdDesc)] string? automation_id = null,
        [Description(NameDesc)] string? name = null,
        [Description(NameContainsDesc)] string? name_contains = null,
        [Description(ControlTypeDesc)] string? control_type = null,
        [Description(ClassNameDesc)] string? class_name = null,
        [Description(IndexDesc)] int? index = null,
        CancellationToken ct = default)
        => Run(() => Ops.FindCell(TargetSpec.Parse(pid, process, hwnd), @ref,
            Selector.FromArgs(automation_id, name, name_contains, control_type, class_name), index, row ?? "", column ?? ""), ct);

    [McpServerTool(Name = "select", Destructive = false, OpenWorld = false),
     Description("Select an item through SelectionItemPattern. Either name the item element itself, or name a container (combo box, list, tree, tab) and pass item= with the item's name; a collapsed combo box is expanded (ExpandCollapsePattern) to reach its items and collapsed again. A tab of a Win32 tab control that Windows' proxy serves (e.g. WinForms on .NET Framework) is switched with TCM_SETCURFOCUS instead, so the app really shows its page. Controls on a tab page that is not selected are not in the UI Automation tree: select the tab first.")]
    public static Task<CallToolResult> Select(
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description(RefDesc)] string? @ref = null,
        [Description(AutomationIdDesc)] string? automation_id = null,
        [Description(NameDesc)] string? name = null,
        [Description(NameContainsDesc)] string? name_contains = null,
        [Description(ControlTypeDesc)] string? control_type = null,
        [Description(ClassNameDesc)] string? class_name = null,
        [Description(IndexDesc)] int? index = null,
        [Description("Name of the item to select inside the named container.")] string? item = null,
        [Description("select (replace the selection, default), add, or remove.")] string mode = "select",
        CancellationToken ct = default)
        => Run(() =>
        {
            var m = (mode ?? "select").Trim().ToLowerInvariant();
            if (m is not ("select" or "add" or "remove")) throw new ToolException("mode must be select, add or remove.");
            return Ops.Select(TargetSpec.Parse(pid, process, hwnd), @ref,
                Selector.FromArgs(automation_id, name, name_contains, control_type, class_name), index, item, m);
        }, ct);

    [McpServerTool(Name = "toggle", Destructive = false, OpenWorld = false),
     Description("Toggle a check box or toggle button through TogglePattern. With state='On' or 'Off' it toggles until that state is reached.")]
    public static Task<CallToolResult> Toggle(
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description(RefDesc)] string? @ref = null,
        [Description(AutomationIdDesc)] string? automation_id = null,
        [Description(NameDesc)] string? name = null,
        [Description(NameContainsDesc)] string? name_contains = null,
        [Description(ControlTypeDesc)] string? control_type = null,
        [Description(ClassNameDesc)] string? class_name = null,
        [Description(IndexDesc)] int? index = null,
        [Description("Wanted state: On, Off or Indeterminate. Omit to toggle once.")] string? state = null,
        CancellationToken ct = default)
        => Run(() => Ops.Toggle(TargetSpec.Parse(pid, process, hwnd), @ref,
            Selector.FromArgs(automation_id, name, name_contains, control_type, class_name), index, state), ct);

    [McpServerTool(Name = "expand_collapse", Destructive = false, OpenWorld = false),
     Description("Expand or collapse a combo box, tree item, menu or expander through ExpandCollapsePattern.")]
    public static Task<CallToolResult> ExpandCollapse(
        [Description("expand or collapse.")] string action,
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc)] string? hwnd = null,
        [Description(RefDesc)] string? @ref = null,
        [Description(AutomationIdDesc)] string? automation_id = null,
        [Description(NameDesc)] string? name = null,
        [Description(NameContainsDesc)] string? name_contains = null,
        [Description(ControlTypeDesc)] string? control_type = null,
        [Description(ClassNameDesc)] string? class_name = null,
        [Description(IndexDesc)] int? index = null,
        CancellationToken ct = default)
        => Run(() =>
        {
            var a = (action ?? "").Trim().ToLowerInvariant();
            if (a is not ("expand" or "collapse")) throw new ToolException("action must be expand or collapse.");
            return Ops.ExpandCollapse(TargetSpec.Parse(pid, process, hwnd), @ref,
                Selector.FromArgs(automation_id, name, name_contains, control_type, class_name), index, a == "expand");
        }, ct);

    [McpServerTool(Name = "close_window", Destructive = true, OpenWorld = false),
     Description("Close one window the caller names by hwnd, through WindowPattern.Close (a normal close request; the app may ask to save). Never kills a process. For a native file dialog or message box prefer its Cancel button (file_dialog action=cancel, message_box button=Cancel): closing a native modal this way can leave its owner window disabled.")]
    public static Task<CallToolResult> CloseWindow(
        [Description("The window to close (0x1A2B or decimal), from list_windows. Required.")] string hwnd,
        [Description("Optional cross-check: the window must belong to this process id.")] int? pid = null,
        [Description("Optional cross-check: the window must belong to this process name.")] string? process = null,
        CancellationToken ct = default)
        => Run(() =>
        {
            if (!Hwnd.TryParse(hwnd, out var h)) throw new ToolException($"hwnd '{hwnd}' is not a window handle.");
            return Ops.CloseWindow(TargetSpec.Parse(pid, process, hwnd), h);
        }, ct);

    // ---------------------------------------------------------------- high level

    [McpServerTool(Name = "file_dialog", Destructive = false, OpenWorld = false),
     Description("Drive a native Windows file dialog (common item dialog: Open, Save, folder picker; also the legacy Browse For Folder box with an edit field) opened by the target, without mouse, keyboard, focus or cursor changes. confirm: puts the full path into the file-name box (on Windows 11 the Edit inside the File name combo box) through ValuePattern and commits it with the edit-control messages EM_SETSEL + EM_REPLACESEL (a Save dialog with a suggested name ignores a UIA-only value; name_method=uia skips this), checks it reads back, presses Open/Save/Select Folder (button id 1) through InvokePattern, and waits until the dialog closes. If the dialog asks something (file exists, file not found) it returns status 'prompt' with the question; overwrite=true answers Yes to a Save dialog's replace prompt. cancel: presses Cancel. inspect: reports kind, title, current folder and the file-name box. Waits up to timeout_ms for the dialog to appear.")]
    public static Task<CallToolResult> FileDialog(
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc + " May be the dialog itself.")] string? hwnd = null,
        [Description("confirm (default), cancel, or inspect.")] string action = "confirm",
        [Description("Full path of the file or folder to pick (required for confirm, except a folder picker, where empty selects the current folder).")] string? path = null,
        [Description("any (default), open, save, or folder. 'folder' also treats an Open-style dialog as a folder picker.")] string expect = "any",
        [Description("Save dialogs: answer Yes when asked to replace an existing file.")] bool overwrite = false,
        [Description("auto (default): set the name through ValuePattern, then commit it with EM_SETSEL + EM_REPLACESEL on the file-name Edit, because a Save dialog with a suggested name otherwise keeps the suggestion. uia: ValuePattern only.")] string name_method = "auto",
        [Description("How long to wait for the dialog to appear, in milliseconds (max 120000).")] int timeout_ms = 10000,
        CancellationToken ct = default)
        => Run(() =>
        {
            var m = (name_method ?? "auto").Trim().ToLowerInvariant();
            if (m is not ("auto" or "uia")) throw new ToolException("name_method must be auto or uia.");
            return Ops.FileDialog(TargetSpec.Parse(pid, process, hwnd), action, path, expect, overwrite, m == "uia", Clamp(timeout_ms, 0, 120000), ct);
        }, ct, Clamp(timeout_ms, 0, 120000));

    [McpServerTool(Name = "message_box", Destructive = false, OpenWorld = false),
     Description("Find a message box or other simple #32770 dialog of the target (MessageBox, task dialog, a file dialog's 'replace?' prompt), or a modal window the app draws itself with text and buttons (Qt, Avalonia, Java), and return its title, text and buttons; with button= press that button (by label, case-insensitive, or automation id) through InvokePattern and wait for it to close.")]
    public static Task<CallToolResult> MessageBox(
        [Description(PidDesc)] int? pid = null,
        [Description(ProcessDesc)] string? process = null,
        [Description(HwndDesc + " May be the message box itself.")] string? hwnd = null,
        [Description("Button to press, e.g. 'OK', 'Yes', 'No', 'Cancel' (or its automation id). Omit to only read.")] string? button = null,
        [Description("How long to wait for the dialog to appear, in milliseconds (max 120000).")] int timeout_ms = 3000,
        CancellationToken ct = default)
        => Run(() => Ops.MessageBox(TargetSpec.Parse(pid, process, hwnd), button, Clamp(timeout_ms, 0, 120000), ct), ct, Clamp(timeout_ms, 0, 120000));

    // ---------------------------------------------------------------- plumbing

    private static int Clamp(int v, int min, int max) => Math.Min(max, Math.Max(min, v));

    private static string? Empty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;

    /// <summary>Runs an operation off the request thread and maps failures to a readable tool error.</summary>
    /// <summary>
    /// How long a call may take before its caller hears back anyway (plus the call's own wait). UI
    /// Automation bounds each cross-process transaction, not a whole operation: one search through a
    /// 5,000-row list view of a 32-bit WinForms app ran for days (measured 2026-12-11). Such a call
    /// cannot be cancelled; it finishes in the background, and the answer says so.
    /// </summary>
    internal static readonly TimeSpan CallLimit = TimeSpan.FromSeconds(60);

    private static async Task<CallToolResult> Run(Func<object> op, CancellationToken ct, int waitsMs = 0)
    {
        try
        {
            var work = Task.Run(op, ct);
            var limit = CallLimit + TimeSpan.FromMilliseconds(waitsMs);
            if (await Task.WhenAny(work, Task.Delay(limit, ct)).ConfigureAwait(false) != work)
            {
                ct.ThrowIfCancellationRequested();
                _ = work.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                return Error($"The app did not finish answering within {limit.TotalSeconds:0} s. UI Automation keeps working on this call " +
                             "in the background (it cannot be stopped), so the app may answer slowly until it is done. Narrow the call: " +
                             "target the dialog's hwnd, add control_type or automation_id, or lower max_nodes.");
            }
            var result = await work.ConfigureAwait(false);
            var text = result as string ?? JsonSerializer.Serialize(result, Json);
            return new CallToolResult { Content = [new TextContentBlock { Text = text }] };
        }
        catch (Exception e) when (e is ToolException or ScopeException or ArgumentException)
        {
            return Error(e.Message);
        }
        catch (COMException e)
        {
            return Error("UI Automation call failed: " + Automator.DescribeHResult(e));
        }
        catch (OperationCanceledException)
        {
            return Error("Canceled.");
        }
        catch (Exception e)
        {
            return Error($"{e.GetType().Name}: {e.Message}");
        }
    }

    private static CallToolResult Error(string message)
        => new() { IsError = true, Content = [new TextContentBlock { Text = message }] };
}
