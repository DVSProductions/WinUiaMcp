using WinUiaMcp.Core;
using WinUiaMcp.Uia;
using WinUiaMcp.Native;

namespace WinUiaMcp.Tests;

/// <summary>Which elements get a window message instead of a UIA pattern (values as measured on the fixtures).</summary>
public class ControlRuleTests
{
    private static UiNode N(string type, string? framework, string? cls, long hwnd) =>
        new() { ControlType = type, FrameworkId = framework, ClassName = cls, NativeWindowHandle = hwnd };

    [Theory]
    [InlineData("Button", "WindowsForms10.BUTTON.app.0.141b42a_r7_ad1")]   // .NET Framework 4.8
    [InlineData("Button", "WindowsForms10.Button.app.0.2360855_r3_ad1")]   // .NET 10
    [InlineData("CheckBox", "WindowsForms10.BUTTON.app.0.141b42a_r7_ad1")]
    [InlineData("RadioButton", "WindowsForms10.Button.app.0.2360855_r3_ad1")]
    public void A_WinForms_button_window_is_pressed_with_BM_CLICK(string type, string cls)
        => Assert.True(Automator.IsWinFormsButtonWindow(N(type, "WinForm", cls, 0x1234)));

    [Fact]
    public void Everything_else_keeps_its_UIA_pattern()
    {
        Assert.False(Automator.IsWinFormsButtonWindow(N("Button", null, null, 0)));                               // a ToolStrip item: no window
        Assert.False(Automator.IsWinFormsButtonWindow(N("Button", "Win32", "Button", 0x1234)));                   // a native dialog button
        Assert.False(Automator.IsWinFormsButtonWindow(N("Button", "WPF", "Button", 0)));                         // WPF
        Assert.False(Automator.IsWinFormsButtonWindow(N("Edit", "WinForm", "WindowsForms10.EDIT.app.0.1", 0x1234)));
        Assert.False(Automator.IsWinFormsButtonWindow(N("Pane", "WinForm", "WindowsForms10.Window.8.app.0.1", 0x1234)));
    }

    [Theory]
    [InlineData(null, true)]       // a tab item of a .NET Framework WinForms tab control
    [InlineData("Win32", true)]    // a native Win32 control
    [InlineData("WinForm", false)] // served by WinForms itself (.NET 10)
    [InlineData("WPF", false)]
    [InlineData("Avalonia", false)]
    public void Windows_proxies_are_recognized_by_their_framework_id(string? framework, bool proxy)
        => Assert.Equal(proxy, Automator.IsServedByWindowsProxy(N("TabItem", framework, null, 0)));
}

/// <summary>How set_value steps a date/time picker: its numeric fields and the arrow keys between two values.</summary>
public class DatePickerTests
{
    [Theory]
    [InlineData("24.12.2026 18:30:00", new[] { 24, 12, 2026, 18, 30, 0 })]
    [InlineData("2026-12-24", new[] { 2026, 12, 24 })]
    [InlineData("08:05", new[] { 8, 5 })]
    public void Numeric_fields_are_read_in_order(string text, int[] fields) => Assert.Equal(fields, Automator.DateFields(text));

    [Theory]
    [InlineData("Thursday, 24 December 2026")]
    [InlineData("6:30 PM")]
    [InlineData("")]
    [InlineData(null)]
    public void Names_and_AM_PM_are_refused(string? text) => Assert.Null(Automator.DateFields(text));

    [Fact]
    public void Each_field_moves_by_its_difference_then_right()
    {
        // 11.12.2026 16:48 -> 13.10.2026 16:50: day +2, month -2, year 0, hour 0, minute +2.
        var keys = Automator.PickerKeys([11, 12, 2026, 16, 48], [13, 10, 2026, 16, 50]);
        var U = ControlMessages.Arrow.Up; var D = ControlMessages.Arrow.Down; var R = ControlMessages.Arrow.Right;
        Assert.Equal([U, U, R, D, D, R, R, R, U, U], keys);
    }
}

/// <summary>Telling a list that Windows' proxy serves from one the app serves, by UIA's provider description.</summary>
public class ProviderDescriptionTests
{
    [Fact]
    public void A_list_view_of_WinForms_on_NET_Framework_is_served_by_Windows_proxy()
    {
        // Measured on the controls fixture (.NET Framework 4.8).
        const string netfx = "[pid:33024,providerId:0x2080E1A Main:Nested [pid:98756,providerId:0x2080E1A Main(parent link):Microsoft: ListView Proxy (unmanaged:UIAutomationCore.dll)]; Nonclient:Microsoft: Non-Client Proxy (unmanaged:uiautomationcore.dll); Hwnd(parent link):Microsoft: HWND Proxy (unmanaged:uiautomationcore.dll)]";
        Assert.True(Automator.IsWindowsProxyDescription(netfx));
    }

    [Fact]
    public void The_frame_proxies_around_an_app_served_list_do_not_count()
    {
        const string appServed = "[pid:4711,providerId:0x1F0A Main:Nested [pid:4711,providerId:0x1F0A Main:System.Windows.Forms (managed:System.Windows.Forms.dll)]; Nonclient:Microsoft: Non-Client Proxy (unmanaged:uiautomationcore.dll); Hwnd(parent link):Microsoft: HWND Proxy (unmanaged:uiautomationcore.dll)]";
        Assert.False(Automator.IsWindowsProxyDescription(appServed));
    }
}
