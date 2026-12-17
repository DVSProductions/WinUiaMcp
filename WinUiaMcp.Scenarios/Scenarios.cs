using WinUiaMcp.Scenarios.Harness;
using static WinUiaMcp.Scenarios.Harness.ScenarioRun;

namespace WinUiaMcp.Scenarios;

/// <summary>
/// The server against the fixture apps, each scenario on .NET Framework 4.8 x86 WinForms and on .NET 10 WinForms. Every step lands in artifacts/scenarios/matrix.md.
/// </summary>
public class Scenarios
{
    /// <summary>Every fixture under Fixtures/ (fixture.json), in matrix order; WINUIA_FRAMEWORKS narrows a run.</summary>
    public static TheoryData<string> Frameworks => new(FixtureCatalog.All.Select(f => f.Key));

    private const string TimerPage = "Trig. Recording / Snapshots";

    /// <summary>How long a scenario waits for a modal dialog to appear. The native fixtures build theirs from about 250
    /// windows (about 2 s alone); started outside VS Code's process tree, as a user's apps are, they run without the
    /// foreground's scheduling boost and took over 10 s under the load of all lanes (measured 2026-12-16).</summary>
    private const int DialogWaitMs = 30000;

    // ------------------------------------------------------------------ dialogs and modality

    /// <summary>The Configuration dialog opened by the app itself (a timer), so no UIA call is held
    /// open while it shows: every kind of control on it, and that the app really got each value.</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public async Task Dialog_opened_by_the_app(string fw)
    {
        await using var run = await StartAsync("dialog-opened-by-app", fw);
        var app = run.App("settings");
        await run.Expect("describe the main window", "describe_window", A(("pid", app.Pid)), r => r.Text.Contains("Open settings later"));
        await run.Expect("invoke a button that opens the dialog a moment later", "invoke", A(("pid", app.Pid), ("name", "Open settings later")), r => r.Status == "invoked");
        var dlg = HwndOf(await run.Require("wait for the dialog", "wait_for", A(("pid", app.Pid), ("kind", "modal"), ("timeout_ms", DialogWaitMs))));
        await run.Expect("describe the dialog", "describe_window", A(("hwnd", dlg)), r => r.Text.Contains(TimerPage));
        await run.Expect("find a control on a page that is not selected", "find_elements", A(("hwnd", dlg), ("name", "Action 12 (Page 20)")), r => CountOf(r) == 1);
        await run.Expect("toggle a check box", "toggle", A(("hwnd", dlg), ("name", "Option 1 (General)"), ("state", "On")));
        await run.Expect("set a text box", "set_value", A(("hwnd", dlg), ("name", "Name 4 (General)"), ("control_type", "Edit"), ("value", "Model A")), r => Value(r) == "Model A");
        await run.Expect("select a combo box item", "select", A(("hwnd", dlg), ("name", "Mode 2 (General)"), ("control_type", "ComboBox"), ("item", "Mode C")));
        await run.Expect("set a numeric up-down", "set_value", A(("hwnd", dlg), ("automation_id", "p00r02control"), ("value", "42")), r => r.Status == "set");
        await run.Expect("set a date/time picker", "set_value", A(("hwnd", dlg), ("name", "Time 5 (General)"), ("value", "24.12.2026 18:30:00")), r => r.Status == "set");
        await run.Expect("select a tab", "select", A(("hwnd", dlg), ("name", TimerPage), ("control_type", "TabItem")));
        await run.Expect("find a control on the selected page", "find_elements", A(("hwnd", dlg), ("name", "Add"), ("control_type", "Button")), r => CountOf(r) == 1);
        await run.Expect("press OK", "invoke", A(("hwnd", dlg), ("name", "OK"), ("control_type", "Button")), r => r.Status == "invoked");
        app.WaitEvent("settings-values", TimeSpan.FromSeconds(5));
        var values = app.Event("settings-values") ?? "(dialog not closed with OK)";
        run.ExpectApp("app has the check box on", values.Contains("p00r00control=on"), values);
        run.ExpectApp("app has the text", values.Contains("p00r03control=Model A"), values);
        run.ExpectApp("app has the combo item", values.Contains("p00r01control=Mode C"), values);
        run.ExpectApp("app has the number", values.Contains("p00r02control=42"), values);
        run.ExpectApp("app has the date", values.Contains("p00r04control=2026-12-24 18:30:00"), values);
        run.Verdict();
    }

    /// <summary>A common case: a toolbar button whose click opens the modal dialog.</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public Task Toolbar_button_that_opens_a_modal_dialog(string fw) => ModalByInvoke(fw, "modal-by-toolbar-button", "Configuration");

    /// <summary>The same with a plain (Win32 BUTTON) WinForms button.</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public Task Button_that_opens_a_modal_dialog(string fw) => ModalByInvoke(fw, "modal-by-button", "Open settings");

    private static async Task ModalByInvoke(string fw, string scenario, string button)
    {
        await using var run = await StartAsync(scenario, fw);
        var app = run.App("settings");
        var press = await run.Probe("invoke the button", "invoke", A(("pid", app.Pid), ("name", button), ("control_type", "Button")));
        var dlg = HwndOf(await run.Require("wait for the dialog", "wait_for", A(("pid", app.Pid), ("kind", "modal"), ("timeout_ms", DialogWaitMs))));
        run.Check("the invoke returns at once", press, press.Status == "invoked");
        await run.Expect("describe the dialog", "describe_window", A(("hwnd", dlg)), r => r.Text.Contains(TimerPage));
        await run.Expect("find a control in the dialog", "find_elements", A(("hwnd", dlg), ("name", "Option 1 (General)")), r => CountOf(r) == 1);
        // Does the stuck call poison the server for every target, or only for this app?
        var other = run.AppOn(fw == "net10-x64" ? "netfx-x86" : "net10-x64", "settings");
        await run.Expect("describe another app meanwhile", "describe_window", A(("pid", other.Pid)), r => r.Text.Contains("Open settings later"));
        await run.Expect("press Cancel in the dialog", "invoke", A(("hwnd", dlg), ("name", "Cancel"), ("control_type", "Button")));
        run.ExpectApp("app closed the dialog", app.WaitEvent("settings-closed", TimeSpan.FromSeconds(5)), app.Event("settings-closed") ?? "dialog still open");
        run.Verdict();
    }

    /// <summary>A timer-event flow: a modal dialog (opened by the app) whose Add button opens a
    /// second modal dialog, filled in and confirmed; the app must end up with the event.</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public async Task Nested_modal_dialog_timer_event(string fw)
    {
        await using var run = await StartAsync("nested-modal-timer-event", fw);
        var app = run.App("settings", "--auto-open", "200");
        var dlg = HwndOf(await run.Require("wait for the dialog", "wait_for", A(("pid", app.Pid), ("kind", "modal"), ("timeout_ms", DialogWaitMs))));
        await run.Expect("select the timer tab", "select", A(("hwnd", dlg), ("name", TimerPage), ("control_type", "TabItem")));
        var add = await run.Probe("invoke Add", "invoke", A(("hwnd", dlg), ("name", "Add"), ("control_type", "Button")));
        var t = HwndOf(await run.Require("wait for the timer dialog", "wait_for", A(("pid", app.Pid), ("title", "New timer event"), ("timeout_ms", 10000))));
        run.Check("the Add invoke returns at once", add, add.Status == "invoked");
        await run.Expect("describe the timer dialog", "describe_window", A(("hwnd", t)), r => r.Text.Contains("Repeat any"));
        await run.Expect("choose Take a snapshot", "select", A(("hwnd", t), ("name", "Event"), ("control_type", "ComboBox"), ("item", "Take a snapshot")));
        await run.Expect("set the start time", "set_value", A(("hwnd", t), ("automation_id", "startPicker"), ("value", "24.12.2026 18:00:00")), r => r.Status == "set");
        await run.Expect("set the end time", "set_value", A(("hwnd", t), ("automation_id", "endPicker"), ("value", "24.12.2026 18:05:00")), r => r.Status == "set");
        await run.Expect("tick Repeat any", "toggle", A(("hwnd", t), ("name", "Repeat any"), ("state", "On")));
        await run.Expect("set the repeat interval", "set_value", A(("hwnd", t), ("automation_id", "repeatValue"), ("value", "20")), r => r.Status == "set");
        await run.Expect("choose seconds", "select", A(("hwnd", t), ("name", "Repeat unit"), ("control_type", "ComboBox"), ("item", "seconds")));
        await run.Expect("press OK in the timer dialog", "invoke", A(("hwnd", t), ("name", "OK"), ("control_type", "Button")), r => r.Status == "invoked");
        app.WaitEvent("timer-ok", TimeSpan.FromSeconds(5));
        var timer = app.Event("timer-ok") ?? app.Event("timer-cancel") ?? "(timer dialog still open)";
        run.ExpectApp("app has the event", timer == "timer-ok Take a snapshot; 2026-12-24 18:00:00 to 2026-12-24 18:05:00; duration none; repeat 20 seconds", timer);
        await run.Expect("press OK in the dialog", "invoke", A(("hwnd", dlg), ("name", "OK"), ("control_type", "Button")), r => r.Status == "invoked");
        run.ExpectApp("app kept the event", app.WaitEvent("settings-ok", TimeSpan.FromSeconds(5)) && app.Event("settings-ok")!.Contains("Take a snapshot"), app.Event("settings-ok") ?? "dialog still open");
        run.Verdict();
    }

    /// <summary>A button of the native Win32 toolbar (.NET Framework only), served by Windows' own UIA proxy:
    /// the press must reach the app without a synthetic mouse click.</summary>
    [Fact]
    public async Task Native_toolbar_button()
    {
        await using var run = await StartAsync("native-toolbar-button", "netfx-x86");
        var app = run.App("settings");
        await run.Expect("find the button", "find_elements", A(("pid", app.Pid), ("name", "Native toolbar button")), r => CountOf(r) == 1);
        await run.Expect("invoke it", "invoke", A(("pid", app.Pid), ("name", "Native toolbar button")), r => r.Status == "invoked");
        run.ExpectApp("app got the press", app.WaitEvent("native-toolbar", TimeSpan.FromSeconds(5)), string.Join(", ", app.Events().TakeLast(2)));
        run.Verdict();
    }

    // ------------------------------------------------------------------ size and speed

    [Theory, MemberData(nameof(Frameworks))]
    public Task Big_dialog(string fw) => BigDialog(fw, "big-dialog");

    /// <summary>The UI thread works 40 ms of every 50 (like a live picture painted on it).</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public Task Big_dialog_busy_ui_thread(string fw) => BigDialog(fw, "big-dialog-busy-ui", "--busy", "40/50");

    /// <summary>Labels, buttons and check boxes answer every accessibility call 10 ms late.</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public Task Big_dialog_slow_accessibility(string fw) => BigDialog(fw, "big-dialog-slow-accessibility", "--slow-ms", "10");

    private static async Task BigDialog(string fw, string scenario, params string[] options)
    {
        await using var run = await StartAsync(scenario, fw);
        var app = run.App("big", options);
        await run.Expect("describe (default limits)", "describe_window", A(("pid", app.Pid)), r => r.Text.Contains(TimerPage), maxMs: 10000);
        await run.Expect("describe everything", "describe_window", A(("pid", app.Pid), ("max_nodes", 5000), ("max_list_items", 2000), ("include_offscreen", true)), r => r.Text.Contains("Action 12 (General)") && r.Text.Contains("Page 20"), maxMs: 20000);
        await run.Expect("find every tab", "find_elements", A(("pid", app.Pid), ("control_type", "TabItem"), ("max_results", 50)), r => CountOf(r) == 20, maxMs: 10000);
        await run.Expect("find every button", "find_elements", A(("pid", app.Pid), ("control_type", "Button"), ("max_results", 500)), r => CountOf(r) >= 3, maxMs: 10000);
        await run.Expect("select the last tab", "select", A(("pid", app.Pid), ("name", "Page 20"), ("control_type", "TabItem")), maxMs: 10000);
        await run.Expect("the app shows the last page", "describe_window", A(("pid", app.Pid)), r => r.Text.Contains("Pane \"Page 20\""), maxMs: 10000);
        await run.Expect("find a control on it by name", "find_elements", A(("pid", app.Pid), ("name", "Action 12 (Page 20)")), r => CountOf(r) == 1, maxMs: 10000);
        await run.Expect("find a control on it by automation id", "find_elements", A(("pid", app.Pid), ("automation_id", "p19r11control")), r => CountOf(r) == 1, maxMs: 10000);
        await run.Expect("invoke a button on it", "invoke", A(("pid", app.Pid), ("name", "Action 12 (Page 20)")), r => r.Status == "invoked", maxMs: 10000);
        run.ExpectApp("app got the press", app.WaitEvent("apply p19r11", TimeSpan.FromSeconds(5)), string.Join(", ", app.Events().TakeLast(3)));
        run.Verdict();
    }

    /// <summary>Bounds of 30 s: listing the 1,500 buttons of one panel takes UIA about 18 s in a 32-bit
    /// WinForms app (12 s on .NET 10); the matrix shows the measured times.</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public async Task Huge_window(string fw)
    {
        const long bound = 30000;
        await using var run = await StartAsync("huge-window", fw);
        var app = run.App("huge");
        await run.Expect("describe (default limits)", "describe_window", A(("pid", app.Pid)), r => r.Text.Contains("Huge list"), maxMs: bound);
        await run.Expect("find the last of 1,500 buttons", "find_elements", A(("pid", app.Pid), ("name", "Last button")), r => CountOf(r) == 1, maxMs: bound);
        await run.Expect("invoke it", "invoke", A(("pid", app.Pid), ("name", "Last button")), r => r.Status == "invoked", maxMs: bound);
        run.ExpectApp("app got the press", app.WaitEvent("last-button", TimeSpan.FromSeconds(5)), string.Join(", ", app.Events().TakeLast(3)));
        await run.Expect("select item 9,999 of a 10,000-item list", "select", A(("pid", app.Pid), ("name", "Huge list"), ("control_type", "List"), ("item", "Item 09999")), maxMs: bound);
        await run.Expect("select the deepest tree node", "select", A(("pid", app.Pid), ("name", "Level 40"), ("control_type", "TreeItem")), maxMs: bound);
        run.Verdict();
    }

    // ------------------------------------------------------------------ broken and hung targets

    /// <summary>One label's accessible name takes 3 s (below the server's 6 s UIA timeout).</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public Task Slow_element(string fw) => OneBadElement(fw, "slow-element-3s", "--hang-ms", "3000");

    /// <summary>One label's accessible name takes 10 s (above the server's 6 s UIA timeout).</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public Task Hung_element(string fw) => OneBadElement(fw, "hung-element-10s", "--hang-ms", "10000");

    /// <summary>One label throws from its accessible name and children.</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public Task Throwing_element(string fw) => OneBadElement(fw, "throwing-element", "--throw");

    /// <summary>A pane whose accessible child has the pane as its child: an endless tree.</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public Task Cyclic_tree(string fw) => OneBadElement(fw, "cyclic-tree", "--cycle");

    /// <summary>A panel adds a label and removes its oldest every 20 ms.</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public Task Churning_controls(string fw) => OneBadElement(fw, "churning-controls", "--churn-ms", "20");

    /// <summary>The rest of the window must stay usable around one bad element.</summary>
    private static async Task OneBadElement(string fw, string scenario, params string[] options)
    {
        await using var run = await StartAsync(scenario, fw);
        var app = run.App("settings", options);
        await run.Expect("list windows", "list_windows", A(("pid", app.Pid)), r => CountOf(r) >= 1, maxMs: 3000);
        // Within the server's own capture budget (20 s), with the good elements in it.
        await run.Expect("describe the window", "describe_window", A(("pid", app.Pid)), r => r.Text.Contains("Open settings later"), maxMs: 25000, limit: TimeSpan.FromSeconds(60));
        await run.Expect("find a good element", "find_elements", A(("pid", app.Pid), ("name", "Open settings later")), r => CountOf(r) == 1, maxMs: 12000, limit: TimeSpan.FromSeconds(60));
        await run.Expect("find a missing element", "find_elements", A(("pid", app.Pid), ("name", "No such element")), r => CountOf(r) == 0, maxMs: 12000, limit: TimeSpan.FromSeconds(60));
        await run.Expect("invoke a good element", "invoke", A(("pid", app.Pid), ("name", "Open settings later")), r => r.Status == "invoked", maxMs: 12000, limit: TimeSpan.FromSeconds(60));
        run.ExpectApp("app got the press", app.WaitEvent("settings-open later", TimeSpan.FromSeconds(15)), string.Join(", ", app.Events().TakeLast(3)));
        run.Verdict();
    }

    /// <summary>The app's UI thread blocks for 15 s: calls must come back in bounded time with a clear
    /// answer, and the server must work again once the app does.</summary>
    [Theory, MemberData(nameof(Frameworks))]
    public async Task Frozen_ui_thread(string fw)
    {
        await using var run = await StartAsync("frozen-ui-thread", fw);
        var app = run.App("settings");
        await run.Probe("invoke Freeze UI 15 s", "invoke", A(("pid", app.Pid), ("name", "Freeze UI 15 s")));
        run.ExpectApp("app is frozen", app.WaitEvent("freeze-start", TimeSpan.FromSeconds(5)), string.Join(", ", app.Events().TakeLast(2)));
        await run.Expect("list windows while frozen", "list_windows", A(("pid", app.Pid)), r => CountOf(r) >= 1, maxMs: 3000);
        await run.Expect("describe while frozen answers in time", "describe_window", A(("pid", app.Pid)), r => r.Ms <= 8000, maxMs: 8000);
        await run.Expect("find while frozen answers in time", "find_elements", A(("pid", app.Pid), ("name", "Open settings")), r => r.Ms <= 8000, maxMs: 8000);
        run.ExpectApp("app thaws", app.WaitEvent("freeze-end", TimeSpan.FromSeconds(30)), string.Join(", ", app.Events().TakeLast(2)));
        await run.Expect("describe after the freeze", "describe_window", A(("pid", app.Pid)), r => r.Text.Contains("Open settings later"));
        await run.Expect("invoke after the freeze", "invoke", A(("pid", app.Pid), ("name", "Open settings later")), r => r.Status == "invoked");
        run.Verdict();
    }
}
