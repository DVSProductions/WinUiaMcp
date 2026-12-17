using System.Globalization;
using WinUiaMcp.Core;
using WinUiaMcp.Uia;

namespace WinUiaMcp.Tests;

/// <summary>The rules added for the other frameworks (values as measured on their fixtures).</summary>
public class FrameworkRuleTests
{
    [Theory]
    [InlineData("_Save settings", "Save settings")]   // Avalonia keeps the access-key marker in a button's name
    [InlineData("Save _settings", "Save settings")]
    [InlineData("&Open", "Open")]                       // Win32 mnemonic
    [InlineData("OPEN", "open")]
    public void Names_match_without_their_access_key(string actual, string wanted)
        => Assert.True(Selector.NameEquals(actual, wanted));

    [Theory]
    [InlineData("file__name", "file_name")]           // "__" is a literal underscore
    [InlineData("snake_case_name", "snakecase_name")] // only the first marker is an access key
    public void Underscores_that_are_not_access_keys_stay(string actual, string wanted)
        => Assert.True(Selector.NameEquals(actual, wanted));

    [Theory]
    [InlineData("Save", "_Save settings")]
    [InlineData("snake_case", "snakecase_")]
    public void Different_names_do_not_match(string actual, string wanted)
        => Assert.False(Selector.NameEquals(actual, wanted));

    [Fact]
    public void A_selector_finds_an_Avalonia_button_by_its_plain_name()
        => Assert.True(new Selector(Name: "Save settings").Matches(new UiNode { ControlType = "Button", Name = "_Save settings" }));

    [Theory]
    [InlineData("first\nsecond", "first\r\nsecond")] // Qt keeps "\n"
    [InlineData("first\rsecond", "first\r\nsecond")] // WinUI keeps "\r"
    [InlineData("45.00", "45")]                        // a Qt spin box in English
    [InlineData("Model C", "Model C")]
    public void A_value_read_back_another_way_is_the_same(string readBack, string written)
        => Assert.True(Automator.SameValue(readBack, written));

    /// <summary>The app shows numbers in the user's culture, and the server reads them in it: on a German PC
    /// "45,00" is 45. Run under German on purpose, so the test does not depend on the culture of the machine.</summary>
    [Theory]
    [InlineData("45,00", "45")]                        // a Qt spin box in German
    [InlineData("12.5", "12,5")]
    public void A_number_in_the_users_culture_is_the_same(string readBack, string written)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try { Assert.True(Automator.SameValue(readBack, written)); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Theory]
    [InlineData(null, "x")]
    [InlineData("first second", "first\r\nsecond")]
    [InlineData("46", "45")]
    [InlineData("24.12.2026", "24.12.2025")]
    public void A_different_value_is_not_the_same(string? readBack, string written)
        => Assert.False(Automator.SameValue(readBack, written));

    [Theory]
    [InlineData("True", true)] [InlineData("on", true)] [InlineData("1", true)] [InlineData("Checked", true)]
    [InlineData("False", false)] [InlineData("Off", false)] [InlineData("0", false)]
    [InlineData("maybe", null)] [InlineData("", null)]
    public void A_check_box_value_reads_as_on_or_off(string value, bool? on)
        => Assert.Equal(on, Automator.ParseOnOff(value));

    [Theory]
    [InlineData(0x50010000, "Push")]   // BS_PUSHBUTTON, visible child
    [InlineData(0x50010001, "Push")]   // BS_DEFPUSHBUTTON
    [InlineData(0x5001000C, "Push")]   // BS_SPLITBUTTON
    [InlineData(0x5001000E, "Push")]   // BS_COMMANDLINK
    [InlineData(0x50010003, "Check")]  // BS_AUTOCHECKBOX
    [InlineData(0x50010006, "Check")]  // BS_AUTO3STATE
    [InlineData(0x50010009, "Check")]  // BS_AUTORADIOBUTTON
    [InlineData(0x50000007, null)]                          // BS_GROUPBOX
    [InlineData(0x5001000B, null)]                          // BS_OWNERDRAW
    public void A_native_button_is_pressed_by_its_kind(int style, string? kind)
        => Assert.Equal(kind, Automator.NativeButtonKindOfStyle(style)?.ToString());

    [Theory]
    [InlineData(1, -1, 4, 2)]   // nothing highlighted (opened by a click): the first Down highlights the first item
    [InlineData(0, -1, 4, 1)]
    [InlineData(2, 0, 4, 2)]    // the first item highlighted (opened by the keyboard)
    [InlineData(0, 0, 4, 0)]
    [InlineData(0, 3, 4, 1)]    // from the last item the highlight wraps to the first
    [InlineData(1, 2, 4, 3)]
    public void Menu_keys_count_from_the_highlighted_item(int position, int highlighted, int count, int downs)
        => Assert.Equal(downs, Automator.MenuDowns(position, highlighted, count));

    private static UiNode Window(params UiNode[] children) => new UiNode { ControlType = "Window", Name = "UIA Fixture", Children = [.. children] }.Link();

    [Fact]
    public void A_message_box_an_app_draws_itself_is_recognized()
    {
        var box = Window(
            new UiNode { ControlType = "TitleBar", Children = [new UiNode { ControlType = "Button", Name = "Schließen" }] },
            new UiNode { ControlType = "Text", Name = "Delete the recording?" },
            new UiNode { ControlType = "Button", Name = "Yes", AutomationId = "qt_msgbox_yes" },
            new UiNode { ControlType = "Button", Name = "No", AutomationId = "qt_msgbox_no" });
        var info = DialogRecognizer.RecognizeDrawn(box);
        Assert.Equal(DialogKind.MessageBox, info.Kind);
        Assert.Equal(["Yes", "No"], info.Buttons.Select(b => b.Name));   // not the title bar's Close
    }

    [Fact]
    public void A_drawn_window_with_a_field_is_another_dialog()
    {
        // Office's "save your changes?" prompt: a question, a file name box, and buttons.
        var prompt = new UiNode { ControlType = "Window", Children =
        [
            new UiNode { ControlType = "Window", Name = "Ihre Änderungen an dieser Datei speichern?", Children =
            [
                new UiNode { ControlType = "Text", Name = "Ihre Änderungen an dieser Datei speichern?" },
                new UiNode { ControlType = "Edit", Name = "Dateiname" },
                new UiNode { ControlType = "Button", Name = "Speichern" },
                new UiNode { ControlType = "Button", Name = "Nicht speichern" },
            ] },
        ] }.Link();
        var info = DialogRecognizer.RecognizeDrawn(prompt);
        Assert.Equal(DialogKind.OtherDialog, info.Kind);
        Assert.Equal("Ihre Änderungen an dieser Datei speichern?", info.Title);
        Assert.Equal(["Speichern", "Nicht speichern"], info.Buttons.Select(b => b.Name));
    }

    [Fact]
    public void A_drawn_window_without_buttons_is_no_dialog()
        => Assert.Equal(DialogKind.None, DialogRecognizer.RecognizeDrawn(Window(new UiNode { ControlType = "Text", Name = "Working" })).Kind);
}
