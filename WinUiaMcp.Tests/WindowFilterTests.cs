using WinUiaMcp.Core;
using WinUiaMcp.Uia;

namespace WinUiaMcp.Tests;

public class WindowFilterTests
{
    private static ScopedWindow Sw(bool modal) =>
        new(new WindowInfo(0x100, 10, "app", "WindowsForms10.Window.8.app.0.1", "Main", 0, true, true, false), IsRoot: true, ForeignProcess: false, Modal: modal);

    [Fact]
    public void Kind_modal_matches_only_a_window_that_disables_its_owner()
    {
        // wait_for(kind=modal) used to return the app's main window at once, before any dialog opened.
        var filter = new WindowFilter(null, null, null, "modal");
        Assert.False(filter.MatchesModality(Sw(modal: false)));
        Assert.True(filter.MatchesModality(Sw(modal: true)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("any")]
    [InlineData("dialog")]
    [InlineData("message_box")]
    public void Other_kinds_ignore_modality(string? kind)
    {
        var filter = new WindowFilter(null, null, null, kind);
        Assert.True(filter.MatchesModality(Sw(modal: false)));
        Assert.True(filter.MatchesModality(Sw(modal: true)));
    }
}
