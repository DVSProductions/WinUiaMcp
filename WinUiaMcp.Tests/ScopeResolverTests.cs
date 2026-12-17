using WinUiaMcp.Core;

namespace WinUiaMcp.Tests;

public class ScopeResolverTests
{
    // z-order, topmost first, as EnumWindows returns them
    private static readonly WindowInfo Dialog = W(0x300, 10, "SampleApp", "#32770", "Open", owner: 0x100);
    private static readonly WindowInfo Replace = W(0x310, 10, "SampleApp", "#32770", "Confirm Save As", owner: 0x300);
    private static readonly WindowInfo Editor = W(0x200, 20, "notepad", "Notepad", "notes.txt");
    private static readonly WindowInfo EditorDialog = W(0x210, 20, "notepad", "#32770", "Save As", owner: 0x200);
    private static readonly WindowInfo Main = W(0x100, 10, "SampleApp", "Avalonia-Window", "Sample App", enabled: false);
    private static readonly WindowInfo Hidden = W(0x110, 10, "SampleApp", "Parking", "", visible: false);
    private static readonly WindowInfo Foreign = W(0x400, 30, "helper", "HelperClass", "Helper", owner: 0x100);
    private static readonly WindowInfo Second = W(0x500, 11, "SampleApp", "Avalonia-Window", "Second instance");

    private static readonly WindowInfo[] Desktop = [Dialog, Replace, Editor, EditorDialog, Main, Hidden, Foreign, Second];

    private static WindowInfo W(nint h, int pid, string process, string cls, string title, nint owner = 0, bool visible = true, bool enabled = true)
        => new(h, pid, process, cls, title, owner, visible, enabled, false);

    private static nint[] Hwnds(Scope s) => s.Windows.Select(w => w.Window.Hwnd).ToArray();

    [Fact]
    public void A_target_is_required()
    {
        var e = Assert.Throws<ScopeException>(() => TargetSpec.Parse(null, null, null));
        Assert.Contains("target is required", e.Message);
        Assert.Throws<ScopeException>(() => TargetSpec.Parse(null, "  ", ""));
    }

    [Theory]
    [InlineData("0x300", 0x300)]
    [InlineData("0X1a2B", 0x1A2B)]
    [InlineData("768", 768)]
    public void Hwnd_parses_hex_and_decimal(string text, long expected)
    {
        Assert.True(Hwnd.TryParse(text, out var h));
        Assert.Equal((nint)expected, h);
    }

    [Theory]
    [InlineData("0x")]
    [InlineData("zz")]
    [InlineData("0")]
    public void Hwnd_rejects_garbage(string text) => Assert.False(Hwnd.TryParse(text, out _));

    [Fact]
    public void Pid_scope_holds_only_that_process_and_its_owned_windows_in_z_order()
    {
        var s = ScopeResolver.Resolve(new TargetSpec(10, null, null), Desktop);
        Assert.Equal([0x300, 0x310, 0x100, 0x110, 0x400], Hwnds(s));
        Assert.DoesNotContain(s.Windows, w => w.Window.ProcessId == 20);
        Assert.DoesNotContain(s.Windows, w => w.Window.Hwnd == 0x500); // another instance, other pid
    }

    [Fact]
    public void A_window_owned_by_the_target_in_another_process_is_included_and_flagged()
    {
        var s = ScopeResolver.Resolve(new TargetSpec(10, null, null), Desktop);
        var f = s.Find(0x400)!;
        Assert.True(f.ForeignProcess);
        Assert.False(s.Find(0x300)!.ForeignProcess);
    }

    [Theory]
    [InlineData("SampleApp")]
    [InlineData("sampleapp")]
    [InlineData("SampleApp.exe")]
    [InlineData("  SAMPLEAPP.EXE ")]
    public void Process_name_matches_case_insensitively_with_or_without_exe(string name)
    {
        var s = ScopeResolver.Resolve(new TargetSpec(null, name, null), Desktop);
        Assert.Contains(s.Windows, w => w.Window.Hwnd == 0x100);
        Assert.Contains(s.Windows, w => w.Window.Hwnd == 0x500); // both instances match by name
        Assert.DoesNotContain(s.Windows, w => w.Window.ProcessName == "notepad");
    }

    [Fact]
    public void Process_name_does_not_match_a_prefix()
    {
        var s = ScopeResolver.Resolve(new TargetSpec(null, "Sample", null), Desktop);
        Assert.Empty(s.Windows);
    }

    [Fact]
    public void Hwnd_scope_is_that_window_plus_its_owned_dialogs_transitively()
    {
        var s = ScopeResolver.Resolve(new TargetSpec(null, null, 0x100), Desktop);
        Assert.Equal([0x300, 0x310, 0x100, 0x400], Hwnds(s));
        Assert.True(s.Find(0x100)!.IsRoot);
        Assert.False(s.Find(0x300)!.IsRoot);
    }

    [Fact]
    public void Hwnd_scope_of_a_dialog_does_not_reach_its_owner()
    {
        var s = ScopeResolver.Resolve(new TargetSpec(null, null, 0x300), Desktop);
        Assert.Equal([0x300, 0x310], Hwnds(s));
    }

    [Fact]
    public void Hwnd_with_a_mismatching_process_is_refused()
    {
        var e = Assert.Throws<ScopeException>(() => ScopeResolver.Resolve(new TargetSpec(10, null, 0x200), Desktop));
        Assert.Contains("not to the target", e.Message);
        Assert.Throws<ScopeException>(() => ScopeResolver.Resolve(new TargetSpec(null, "SampleApp", 0x210), Desktop));
    }

    [Fact]
    public void Hwnd_with_a_matching_process_is_accepted()
    {
        var s = ScopeResolver.Resolve(new TargetSpec(10, "SampleApp", 0x300), Desktop);
        Assert.Equal([0x300, 0x310], Hwnds(s));
    }

    [Fact]
    public void Unknown_hwnd_is_refused()
        => Assert.Throws<ScopeException>(() => ScopeResolver.Resolve(new TargetSpec(null, null, 0x999), Desktop));

    [Fact]
    public void A_dialog_is_modal_when_its_owner_is_disabled()
    {
        var s = ScopeResolver.Resolve(new TargetSpec(10, null, null), Desktop);
        Assert.True(s.Find(0x300)!.Modal);     // owner 0x100 is disabled
        Assert.False(s.Find(0x310)!.Modal);    // owner 0x300 is enabled
        Assert.False(s.Find(0x100)!.Modal);    // no owner
    }

    [Fact]
    public void Owner_cycles_do_not_hang()
    {
        WindowInfo[] cyclic = [W(1, 5, "x", "c", "a", owner: 2), W(2, 5, "x", "c", "b", owner: 1), W(3, 6, "y", "c", "c", owner: 1)];
        var s = ScopeResolver.Resolve(new TargetSpec(6, null, null), cyclic);
        Assert.Equal([(nint)3], Hwnds(s));
    }

    [Fact]
    public void Visible_excludes_hidden_windows()
    {
        var s = ScopeResolver.Resolve(new TargetSpec(10, null, null), Desktop);
        Assert.DoesNotContain(s.Visible, w => w.Window.Hwnd == 0x110);
        Assert.True(s.Contains(0x110));
    }
}
