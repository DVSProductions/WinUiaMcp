using WinUiaMcp.Scenarios.Harness;

namespace WinUiaMcp.Scenarios;

/// <summary>The known-gap table itself (no fixture needed).</summary>
public class KnownGapsTests
{
    [Theory]
    [InlineData("netfx-x86", true)]
    [InlineData("netfx45-x86", true)]
    [InlineData("net10-x64", true)]
    [InlineData("wpf-net10", false)]   // a WPF masked box takes the text: that is no gap there
    [InlineData("avalonia12", false)]
    public void A_gap_can_name_several_frameworks(string framework, bool known)
        => Assert.Equal(known, KnownGaps.Find("controls-text", "app has the masked date", framework) is not null);

    [Fact]
    public void A_star_gap_applies_everywhere()
        => Assert.NotNull(KnownGaps.Find("controls-odd", "find a self-painted button", "qt6-pyside"));

    [Theory]
    [InlineData(null, false)]
    [InlineData("minimized", true)]
    [InlineData("cloaked", false)]
    [InlineData("desktop", false)]
    public void A_state_gap_applies_only_in_its_state(string? state, bool known)
        => Assert.Equal(known, KnownGaps.Find("controls-bars", "open the File menu", "net10-x64", state) is not null);

    [Theory]
    [InlineData(null, true)]
    [InlineData("minimized", true)]
    [InlineData("cloaked", false)]
    public void A_gap_can_hold_on_screen_and_in_some_states(string? state, bool known)
        => Assert.Equal(known, KnownGaps.Find("hung-element-10s", "find a good element", "win32-native", state) is not null);

    [Fact]
    public void A_gap_without_a_state_holds_in_every_state()
        => Assert.NotNull(KnownGaps.Find("hung-element-10s", "find a good element", "wpf-net10", "cloaked"));
}
