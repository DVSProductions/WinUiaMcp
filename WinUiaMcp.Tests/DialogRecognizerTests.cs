using WinUiaMcp.Core;

namespace WinUiaMcp.Tests;

/// <summary>Recognizer rules on hand-built trees; FixtureTests runs it on trees recorded from real dialogs.</summary>
public class DialogRecognizerTests
{
    private static UiNode Open(string confirm = "Open", bool types = true) => T.N("Window", "Open", null, "#32770",
        T.N("Pane", null, null, "WorkerW",
            T.N("ToolBar", "Address: C:\\Users\\Example\\Documents", "1001", "ToolbarWindow32"),
            T.N("Edit", "Address", "41477", "Edit").V("")),
        T.N("ComboBox", "File name:", "1148", "ComboBox", T.N("Edit", "File name:", "1148", "Edit").V("")),
        types ? T.N("ComboBox", "Files of type:", "1136", "ComboBox").V("Text files (*.txt)") : T.N("Text", "spacer"),
        T.N("SplitButton", confirm, "1", "Button").P("Invoke"),
        T.N("Button", "Cancel", "2", "Button").P("Invoke")).Link();

    [Fact]
    public void Recognizes_the_open_dialog_and_its_parts()
    {
        var d = DialogRecognizer.Recognize(Open());
        Assert.Equal(DialogKind.FileOpen, d.Kind);
        Assert.Equal("Edit", d.FileNameBox!.ControlType);
        Assert.Equal("1148", d.FileNameBox.AutomationId);
        Assert.Equal("ComboBox", d.FileNameCombo!.ControlType);
        Assert.Equal("1", d.ConfirmButton!.AutomationId);
        Assert.Equal("2", d.CancelButton!.AutomationId);
        Assert.Equal("1136", d.FileTypeCombo!.AutomationId);
        Assert.Equal("C:\\Users\\Example\\Documents", d.CurrentFolder);
        Assert.True(d.IsFileDialog);
    }

    [Fact]
    public void The_address_bar_edit_is_never_taken_for_the_file_name_box()
    {
        var tree = T.N("Window", "Open", null, "#32770",
            T.N("Pane", null, null, "Address Band Root", T.N("Edit", "Address", "1001", "Edit").V("C:\\")),
            T.N("Button", "Open", "1", "Button").P("Invoke")).Link();
        var d = DialogRecognizer.Recognize(tree);
        Assert.Null(d.FileNameBox);
        Assert.NotEqual(DialogKind.FileSave, d.Kind);
    }

    [Fact]
    public void Recognizes_the_save_dialog_by_its_file_name_host()
    {
        var tree = T.N("Window", "Save As", null, "#32770",
            T.N("Pane", null, null, "DUIViewWndClassName",
                T.N("ComboBox", "File name:", "FileNameControlHost", "AppControlHost", T.N("Edit", "File name:", "1001", "Edit").V("x.txt")),
                T.N("ComboBox", "Save as type:", "FileTypeControlHost", "AppControlHost").V("Text")),
            T.N("Button", "Save", "1", "Button").P("Invoke"),
            T.N("Button", "Cancel", "2", "Button").P("Invoke")).Link();
        var d = DialogRecognizer.Recognize(tree);
        Assert.Equal(DialogKind.FileSave, d.Kind);
        Assert.Equal("1001", d.FileNameBox!.AutomationId);
        Assert.Equal("x.txt", d.FileNameBox.Value);
        Assert.Equal("FileTypeControlHost", d.FileTypeCombo!.AutomationId);
    }

    [Theory]
    [InlineData("Select Folder")]
    [InlineData("select folder")]
    [InlineData("Ordner ausw\u00e4hlen")]
    public void Recognizes_the_folder_picker_by_its_confirm_label(string label)
        => Assert.Equal(DialogKind.FolderPicker, DialogRecognizer.Recognize(Open(label, types: false)).Kind);

    [Fact]
    public void Recognizes_a_message_box()
    {
        var tree = T.N("Window", "UIA TestApp", null, "#32770",
            T.N("Image", null, "20", "Static"),
            T.N("Text", "Save changes?", "65535", "Static"),
            T.N("Button", "Yes", "6", "Button").P("Invoke"),
            T.N("Button", "No", "7", "Button").P("Invoke"),
            T.N("Button", "Cancel", "2", "Button").P("Invoke")).Link();
        var d = DialogRecognizer.Recognize(tree);
        Assert.Equal(DialogKind.MessageBox, d.Kind);
        Assert.Equal("Save changes?", d.Text);
        Assert.Equal(["Yes", "No", "Cancel"], d.Buttons.Select(b => b.Name).ToArray());
        Assert.Equal("6", DialogRecognizer.YesButton(d)!.AutomationId);
    }

    [Fact]
    public void Button_captions_are_not_part_of_the_message()
    {
        var tree = T.N("Window", "t", null, "#32770",
            T.N("Text", "Body"),
            T.N("Button", "OK", "CommandButton_1", children: [T.N("Text", "OK")]).P("Invoke")).Link();
        Assert.Equal("Body", DialogRecognizer.Recognize(tree).Text);
    }

    [Fact]
    public void A_dialog_with_inputs_is_not_a_message_box()
    {
        var tree = T.N("Window", "Find", null, "#32770",
            T.N("Text", "Find what:"),
            T.N("Edit", "Find what:", "1152", "Edit").V(""),
            T.N("Button", "Find Next", "1", "Button").P("Invoke")).Link();
        Assert.Equal(DialogKind.OtherDialog, DialogRecognizer.Recognize(tree).Kind);
    }

    [Fact]
    public void An_app_dialog_with_edit_1001_and_an_ok_button_is_not_a_file_dialog()
    {
        var tree = T.N("Window", "Rename layout", null, "#32770",
            T.N("Edit", "New name", "1001", "Edit").V("Layout 1"),
            T.N("Button", "OK", "1", "Button").P("Invoke"),
            T.N("Button", "Cancel", "2", "Button").P("Invoke")).Link();
        Assert.Equal(DialogKind.OtherDialog, DialogRecognizer.Recognize(tree).Kind);
    }

    [Fact]
    public void A_bare_file_name_edit_counts_inside_the_item_view_host()
    {
        var tree = T.N("Window", "Save As", null, "#32770",
            T.N("Pane", null, null, "DUIViewWndClassName", T.N("Edit", "File name:", "1001", "Edit").V("")),
            T.N("Button", "Save", "1", "Button").P("Invoke")).Link();
        Assert.Equal(DialogKind.FileSave, DialogRecognizer.Recognize(tree).Kind);
    }

    [Fact]
    public void Non_dialog_windows_are_not_recognized()
        => Assert.Equal(DialogKind.None, DialogRecognizer.Recognize(T.N("Window", "Sample App", null, "Avalonia-Window").Link()).Kind);

    [Theory]
    [InlineData("Address: C:\\data", "C:\\data")]
    [InlineData("Adresse: D:\\Messung 1", "D:\\Messung 1")]
    [InlineData("Address: This PC", "This PC")]
    public void Current_folder_comes_from_the_breadcrumb_toolbar(string name, string expected)
        => Assert.Equal(expected, DialogRecognizer.CurrentFolderOf([T.N("ToolBar", name, "1001", "ToolbarWindow32")]));

    [Fact]
    public void Other_toolbars_are_not_the_breadcrumb()
        => Assert.Null(DialogRecognizer.CurrentFolderOf([T.N("ToolBar", "Navigation: back", null, "UIRibbon"), T.N("ToolBar", "Address", null, "ToolbarWindow32")]));
}
