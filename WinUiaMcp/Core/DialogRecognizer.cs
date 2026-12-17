namespace WinUiaMcp.Core;

public enum DialogKind
{
    None,
    FileOpen,
    FileSave,
    FolderPicker,
    LegacyFolderBrowser,
    MessageBox,
    OtherDialog,
}

public sealed record DialogInfo(
    DialogKind Kind,
    string? Title,
    UiNode? FileNameBox,
    UiNode? FileNameCombo,
    UiNode? ConfirmButton,
    UiNode? CancelButton,
    UiNode? FileTypeCombo,
    string? CurrentFolder,
    string? Text,
    IReadOnlyList<UiNode> Buttons)
{
    public bool IsFileDialog => Kind is DialogKind.FileOpen or DialogKind.FileSave or DialogKind.FolderPicker or DialogKind.LegacyFolderBrowser;
}

/// <summary>
/// Recognizes standard Windows dialogs from a captured tree, by language-independent control ids
/// where they exist:
/// <list type="bullet">
/// <item>Common item dialog (Vista and later, still the Windows 11 Open/Save/folder picker): class
/// #32770. The file-name box is a ComboBox with an Edit inside: id 1148 in Open and the folder
/// picker, id "FileNameControlHost" (Edit id 1001) in Save. A bare Edit with one of those ids
/// counts only inside the dialog's item-view host or next to a file-type combo. The confirm button is id 1 (a Button or
/// a SplitButton), Cancel is id 2, the type filter is a ComboBox id 1136 or "FileTypeControlHost".</item>
/// <item>Legacy SHBrowseForFolder: #32770 with a tree and OK (id 1), optionally an edit box.</item>
/// <item>Message box and task dialog: #32770 with text and buttons and no input controls.</item>
/// </list>
/// The folder picker (FOS_PICKFOLDERS) has no combo: its "Folder:" box is a plain Edit id 1152
/// directly under the dialog. Every common item dialog hosts its views in a DUIViewWndClassName
/// pane; that is what tells it from the legacy Browse For Folder box, which also has a tree.
/// An Open-style dialog is also taken as a folder picker by its confirm label (English and German
/// known) or by the caller's expectation.
/// </summary>
public static class DialogRecognizer
{
    public static readonly string[] FileNameComboIds = ["1148", "FileNameControlHost"];
    public static readonly string[] FileNameEditIds = ["1148", "1001"];
    public const string FolderEditId = "1152";
    public const string ItemDialogHostClass = "DUIViewWndClassName";
    public static readonly string[] FileTypeComboIds = ["1136", "FileTypeControlHost"];
    public const string ConfirmId = "1";
    public const string CancelId = "2";

    /// <summary>Confirm-button labels of the folder picker (exact, ignoring case and mnemonics).</summary>
    public static readonly string[] FolderConfirmLabels = ["Select Folder", "Ordner ausw\u00e4hlen"];

    private static readonly HashSet<string> InputTypes = new(StringComparer.OrdinalIgnoreCase)
        { "Edit", "ComboBox", "List", "Tree", "DataGrid", "Table", "Document", "Spinner", "Slider" };

    private static bool IsButton(UiNode n) => n.Is("Button") || n.Is("SplitButton");

    public static DialogInfo Recognize(UiNode window)
    {
        var title = window.Name;
        if (!string.Equals(window.ClassName, WindowInfo.DialogClass, StringComparison.Ordinal))
            return new DialogInfo(DialogKind.None, title, null, null, null, null, null, null, null, []);

        var all = window.Descendants().ToList();
        var itemDialog = all.Any(n => n.ClassName == ItemDialogHostClass);
        var confirm = all.FirstOrDefault(n => IsButton(n) && n.AutomationId == ConfirmId);
        var cancel = all.FirstOrDefault(n => IsButton(n) && n.AutomationId == CancelId);
        var combo = all.FirstOrDefault(n => n.Is("ComboBox") && FileNameComboIds.Contains(n.AutomationId));
        var types = all.FirstOrDefault(n => n.Is("ComboBox") && FileTypeComboIds.Contains(n.AutomationId));
        // A bare Edit with a file-name id only counts inside the dialog's own item-view host, or
        // next to a file-type combo: ids like 1001 are common in ordinary app dialogs too.
        var edit = combo?.Descendants().FirstOrDefault(n => n.Is("Edit"))
                   ?? all.FirstOrDefault(n => n.Is("Edit") && FileNameEditIds.Contains(n.AutomationId) && !InsideAddressBar(n)
                                              && (types is not null || n.Ancestors().Any(a => a.ClassName is ItemDialogHostClass or "FloatNotifySink")));
        // The folder picker's "Folder:" box: Edit 1152 as a direct child of a common item dialog.
        var folderEdit = edit is null && combo is null && itemDialog
            ? window.Children.FirstOrDefault(n => n.Is("Edit") && n.AutomationId == FolderEditId)
            : null;
        edit ??= folderEdit;
        var box = edit ?? (combo is not null && combo.Has("Value") ? combo : null);
        var folder = CurrentFolderOf(all);
        var visibleButtons = all.Where(n => IsButton(n) && !n.IsOffscreen).ToList();

        if (box is not null && confirm is not null)
        {
            DialogKind kind;
            if (combo?.AutomationId == "FileNameControlHost" || edit?.AutomationId == "1001")
                kind = DialogKind.FileSave;
            else if (folderEdit is not null || IsFolderConfirmLabel(confirm.Name))
                kind = DialogKind.FolderPicker;
            else
                kind = DialogKind.FileOpen;
            return new DialogInfo(kind, title, box, combo, confirm, cancel, types, folder, null,
                new[] { confirm, cancel }.OfType<UiNode>().ToList());
        }

        if (!itemDialog && confirm is not null && all.Any(n => n.Is("Tree")))
        {
            // Only a real Win32 Edit: a shell item's "Name" property also has a ValuePattern, and
            // setting it would rename the file.
            var legacyEdit = all.FirstOrDefault(n => n.Is("Edit") && n.Has("Value") && n.ClassName == "Edit" && n.NativeWindowHandle != 0);
            return new DialogInfo(DialogKind.LegacyFolderBrowser, title, legacyEdit, null, confirm, cancel, null, null,
                TextOf(all), new[] { confirm, cancel }.OfType<UiNode>().ToList());
        }

        var text = TextOf(all);
        var hasInput = all.Any(n => InputTypes.Contains(n.ControlType) && !n.IsOffscreen);
        if (visibleButtons.Count > 0 && !string.IsNullOrWhiteSpace(text) && !hasInput)
            return new DialogInfo(DialogKind.MessageBox, title, null, null, confirm, cancel, null, null, text, visibleButtons);

        return new DialogInfo(DialogKind.OtherDialog, title, null, null, confirm, cancel, null, null, text, visibleButtons);
    }

    /// <summary>
    /// A modal window an app draws itself (Qt's QMessageBox, Avalonia, Java, Office's NUIDialog): a message box when it
    /// has text and buttons and nothing to type into, another dialog when it has buttons and fields (Office's "save your
    /// changes?" prompt carries a file name box). The title bar's own buttons do not count. Office leaves the outer
    /// window untitled and names the inner one.
    /// </summary>
    public static DialogInfo RecognizeDrawn(UiNode window)
    {
        var all = window.Descendants().Where(n => !n.Ancestors().Any(a => a.Is("TitleBar"))).ToList();
        var text = TextOf(all);
        var buttons = all.Where(n => IsButton(n) && !n.IsOffscreen && !n.Is("TitleBar")).ToList();
        var hasInput = all.Any(n => InputTypes.Contains(n.ControlType) && !n.IsOffscreen);
        var kind = buttons.Count == 0 ? DialogKind.None
            : !string.IsNullOrWhiteSpace(text) && !hasInput ? DialogKind.MessageBox
            : DialogKind.OtherDialog;
        var title = !string.IsNullOrEmpty(window.Name) ? window.Name : all.FirstOrDefault(n => n.Is("Window") && !string.IsNullOrEmpty(n.Name))?.Name;
        return new DialogInfo(kind, title, null, null, null, null, null, null, text, buttons);
    }

    public static bool IsFolderConfirmLabel(string? label)
        => label is not null && FolderConfirmLabels.Any(l => string.Equals(Selector.Normalize(label), l, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The breadcrumb toolbar is named "Address: C:\path" (localized prefix, e.g. "Adresse: ").
    /// Returns the part after the first ": ", or null if no such toolbar was captured.
    /// </summary>
    public static string? CurrentFolderOf(IEnumerable<UiNode> nodes)
    {
        foreach (var n in nodes)
        {
            if (!n.Is("ToolBar") || string.IsNullOrEmpty(n.Name)) continue;
            if (!string.Equals(n.ClassName, "ToolbarWindow32", StringComparison.OrdinalIgnoreCase)) continue;
            var i = n.Name.IndexOf(": ", StringComparison.Ordinal);
            if (i <= 0 || i + 2 >= n.Name.Length) continue;
            var rest = n.Name[(i + 2)..].Trim();
            if (rest.Length > 0) return rest;
        }
        return null;
    }

    private static bool InsideAddressBar(UiNode n)
        => n.Ancestors().Any(a => a.ClassName is "Address Band Root" or "Breadcrumb Parent" or "ComboBoxEx32");

    /// <summary>The dialog's message: static text, top to bottom, without the labels of input controls.</summary>
    public static string? TextOf(IEnumerable<UiNode> nodes)
    {
        var lines = nodes
            .Where(n => n.Is("Text") && !string.IsNullOrWhiteSpace(n.Name) && !n.IsOffscreen)
            .Where(n => !n.Ancestors().Any(IsButton))
            .Select(n => n.Name!.Trim())
            .Distinct()
            .ToList();
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    /// <summary>A "replace the existing file?" prompt answers with Yes: id 6 (IDYES) or the task dialog's CommandButton_6.</summary>
    public static UiNode? YesButton(DialogInfo prompt)
        => prompt.Buttons.FirstOrDefault(b => b.AutomationId is "6" or "CommandButton_6");
}
