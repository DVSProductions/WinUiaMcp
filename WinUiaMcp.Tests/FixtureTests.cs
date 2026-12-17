using WinUiaMcp.Core;

namespace WinUiaMcp.Tests;

/// <summary>
/// The recognizer, formatter and selectors on UI Automation trees recorded from real dialogs
/// (describe_window format=json). Recorded by WinUiaMcp.E2E in a clean test VM: Windows 11
/// Home 10.0.26200 with a German UI (de-DE), dialogs owned by WinUiaMcp.TestApp, lists capped at 3
/// items. Re-record with scripts/vm-e2e.ps1 and copy work\fixtures\*.json into Fixtures.
/// German labels are on purpose: recognition must not depend on them. The folder `uia-e2e` in the paths is the
/// E2E run's work folder (created by scripts/vm-e2e.ps1 in the guest).
/// </summary>
public class FixtureTests
{
    private static UiNode Load(string name)
        => UiNode.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".json")));

    [Fact]
    public void Open_dialog_windows_11()
    {
        var d = DialogRecognizer.Recognize(Load("open"));
        Assert.Equal(DialogKind.FileOpen, d.Kind);
        // The file-name box is the Edit inside the ComboBox, both id 1148.
        Assert.Equal(("Edit", "1148", "Edit"), (d.FileNameBox!.ControlType, d.FileNameBox.AutomationId, d.FileNameBox.ClassName));
        Assert.Equal(("ComboBox", "1148"), (d.FileNameCombo!.ControlType, d.FileNameCombo.AutomationId));
        Assert.Same(d.FileNameCombo, d.FileNameBox.Parent);
        Assert.NotEqual(0, d.FileNameBox.NativeWindowHandle); // a real Win32 Edit, so EM_REPLACESEL can reach it
        Assert.Equal(("1", "\u00d6ffnen"), (d.ConfirmButton!.AutomationId, d.ConfirmButton.Name));
        Assert.Equal("2", d.CancelButton!.AutomationId);
        Assert.Equal("Text files (*.txt)", d.FileTypeCombo!.Value);
        Assert.Equal(@"C:\Users\Public\uia-e2e\work\files", d.CurrentFolder);
    }

    [Fact]
    public void Open_dialog_without_filter_has_no_type_combo_and_is_still_open()
    {
        var d = DialogRecognizer.Recognize(Load("open_nofilter"));
        Assert.Equal(DialogKind.FileOpen, d.Kind);
        Assert.Null(d.FileTypeCombo);
        Assert.Equal("1148", d.FileNameBox!.AutomationId);
    }

    [Fact]
    public void Save_dialog_windows_11()
    {
        var d = DialogRecognizer.Recognize(Load("save"));
        Assert.Equal(DialogKind.FileSave, d.Kind);
        Assert.Equal(("Edit", "1001", "suggested"), (d.FileNameBox!.ControlType, d.FileNameBox.AutomationId, d.FileNameBox.Value));
        Assert.Equal(("FileNameControlHost", "AppControlHost"), (d.FileNameCombo!.AutomationId, d.FileNameCombo.ClassName));
        Assert.Equal("FileTypeControlHost", d.FileTypeCombo!.AutomationId);
        Assert.Equal(("1", "Speichern"), (d.ConfirmButton!.AutomationId, d.ConfirmButton.Name));
        Assert.Equal(@"C:\Users\Public\uia-e2e\work\files", d.CurrentFolder);
    }

    [Fact]
    public void Folder_picker_windows_11_is_a_bare_edit_1152_not_the_legacy_browser()
    {
        var root = Load("folder");
        // Every common item dialog has the navigation tree; it must not make this "legacy".
        Assert.Contains(root.Descendants(), n => n.Is("Tree"));
        var d = DialogRecognizer.Recognize(root);
        Assert.Equal(DialogKind.FolderPicker, d.Kind);
        Assert.Null(d.FileNameCombo);
        Assert.Equal(("Edit", "1152", "Edit"), (d.FileNameBox!.ControlType, d.FileNameBox.AutomationId, d.FileNameBox.ClassName));
        Assert.Same(root, d.FileNameBox.Parent);
        Assert.Equal("Ordner ausw\u00e4hlen", d.ConfirmButton!.Name);
        Assert.Equal(@"C:\Users\Public\uia-e2e\work", d.CurrentFolder);
    }

    [Fact]
    public void Message_box_text_and_buttons()
    {
        var d = DialogRecognizer.Recognize(Load("msgbox"));
        Assert.Equal(DialogKind.MessageBox, d.Kind);
        Assert.Equal("Save changes to the layout before closing?", d.Text);
        Assert.Equal(["6", "7", "2"], d.Buttons.Select(b => b.AutomationId).ToArray());
        Assert.Equal(["Ja", "Nein", "Abbrechen"], d.Buttons.Select(b => b.Name).ToArray());
    }

    [Fact]
    public void Task_dialog_text_and_buttons()
    {
        var d = DialogRecognizer.Recognize(Load("taskdialog"));
        Assert.Equal(DialogKind.MessageBox, d.Kind);
        Assert.Equal("The camera disconnected.\nReconnect now or keep working offline.", d.Text);
        Assert.Contains(d.Buttons, b => b.Name == "Work offline" && b.AutomationId == "CommandButton_101");
    }

    [Fact]
    public void Replace_prompt_answers_yes_by_id()
    {
        var d = DialogRecognizer.Recognize(Load("save_replace_prompt"));
        Assert.Equal(DialogKind.MessageBox, d.Kind);
        Assert.Contains("existing.txt", d.Text);
        Assert.Equal(("CommandButton_6", "Ja"), (DialogRecognizer.YesButton(d)!.AutomationId, DialogRecognizer.YesButton(d)!.Name));
    }

    [Fact]
    public void File_not_found_prompt_is_a_message_box_with_one_button()
    {
        var d = DialogRecognizer.Recognize(Load("open_missing_prompt"));
        Assert.Equal(DialogKind.MessageBox, d.Kind);
        Assert.Contains("does-not-exist.txt", d.Text);
        Assert.Equal("CommandButton_1", Assert.Single(d.Buttons).AutomationId);
        Assert.Null(DialogRecognizer.YesButton(d));
    }

    [Fact]
    public void An_app_window_is_not_a_dialog()
        => Assert.Equal(DialogKind.None, DialogRecognizer.Recognize(Load("form")).Kind);

    [Theory]
    [InlineData("open")]
    [InlineData("save")]
    [InlineData("folder")]
    public void Trimmed_outline_keeps_the_controls_and_drops_the_noise(string name)
    {
        var root = Load(name);
        var text = TreeFormatter.Format(root, new FormatOptions());
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.True(lines.Length < root.SelfAndDescendants().Count(), "trimming removed nothing");
        Assert.DoesNotContain(lines, l => l.Contains("- ScrollBar") || l.Contains("- Thumb") || l.Contains("- TitleBar"));
        Assert.DoesNotContain(lines, l => l.TrimStart().StartsWith("- Pane class=", StringComparison.Ordinal)); // unnamed panes folded
        Assert.Contains(lines, l => l.Contains("Button \"Abbrechen\" id=2 {Invoke}"));
        Assert.Contains(lines, l => l.Contains(" id=1 ") && l.Contains("{Invoke}"));
        Assert.Contains(lines, l => l.Contains("Edit \"") && (l.Contains("id=1148") || l.Contains("id=1001") || l.Contains("id=1152")));
        // The printed-node enumeration (used to hand out refs) agrees with the outline.
        Assert.Equal(lines.Count(l => !l.TrimStart().StartsWith("- ...", StringComparison.Ordinal)),
            TreeFormatter.PrintedNodes(root, new FormatOptions()).Count());
    }

    [Fact]
    public void Offscreen_items_are_hidden_by_default_and_shown_on_request()
    {
        var root = Load("save");
        Assert.Contains(root.Descendants(), n => n.IsOffscreen);
        var trimmed = TreeFormatter.Format(root, new FormatOptions());
        var full = TreeFormatter.Format(root, new FormatOptions(IncludeOffscreen: true));
        Assert.DoesNotContain(" offscreen", trimmed);
        Assert.Contains(" offscreen", full);
    }

    [Fact]
    public void Folder_view_items_have_small_integer_ids_so_button_1_needs_its_control_type()
    {
        // Folder view items carry ids "0", "1", ...: pressing "the button with id 1" needs the
        // control type too. file_dialog and the recognizer always include it.
        var root = Load("save");
        Assert.Single(new Selector(AutomationId: "1", ControlType: "Button").FindAll(root));
        Assert.Contains(new Selector(AutomationId: "0").FindAll(root), n => n.Is("ListItem"));
    }

    [Fact]
    public void Real_trees_round_trip_through_json()
    {
        var root = Load("open");
        var again = UiNode.FromJson(root.ToJson());
        Assert.Equal(root.SelfAndDescendants().Count(), again.SelfAndDescendants().Count());
        Assert.Equal(DialogRecognizer.Recognize(root).Kind, DialogRecognizer.Recognize(again).Kind);
    }
}
