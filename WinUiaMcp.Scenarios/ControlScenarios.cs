using WinUiaMcp.Scenarios.Harness;
using static WinUiaMcp.Scenarios.Harness.ScenarioRun;

namespace WinUiaMcp.Scenarios;

/// <summary>
/// Every kind of UI element (the fixture's "controls" window, one tab page per family),
/// driven the way an agent would. Each change is checked in the app's own log ("changed id=value").
/// Steps that use a tool the server does not have yet (find_cell, context menus) fail until it does.
/// </summary>
public class ControlScenarios
{
    public static TheoryData<string> Frameworks => Scenarios.Frameworks;

    private static readonly TimeSpan AppWait = TimeSpan.FromSeconds(5);

    private static async Task<FixtureApp> Open(ScenarioRun run, string page)
    {
        var app = run.App("controls");
        await run.Require("show the " + page + " page", "select", A(("pid", app.Pid), ("name", page), ("control_type", "TabItem")));
        return app;
    }

    /// <summary>The app logged exactly this change.</summary>
    private static void Changed(ScenarioRun run, FixtureApp app, string step, string id, string value)
    {
        var line = "changed " + id + "=" + value;
        run.ExpectApp(step, app.WaitExact(line, run.AppWait(AppWait)), app.Event("changed " + id + "=") ?? "no change of " + id + " logged");
    }

    /// <summary>The app logged exactly this line.</summary>
    private static void Logged(ScenarioRun run, FixtureApp app, string step, string line)
        => run.ExpectApp(step, app.WaitExact(line, run.AppWait(AppWait)), string.Join(", ", app.Events().TakeLast(3)));

    private static string? RefOf(CallResult r)
    {
        if (r.IsError) return null;
        var j = r.Json;
        if (j.TryGetProperty("ref", out var direct)) return direct.GetString();
        if (j.TryGetProperty("elements", out var els) && els.GetArrayLength() > 0) return els[0].GetProperty("ref").GetString();
        if (j.TryGetProperty("element", out var el) && el.TryGetProperty("ref", out var r2)) return r2.GetString();
        if (j.TryGetProperty("cell", out var cell) && cell.TryGetProperty("ref", out var r3)) return r3.GetString();
        return null;
    }

    // ------------------------------------------------------------------ bars

    [Theory, MemberData(nameof(Frameworks))]
    public async Task Menus_tool_bar_and_status_bar(string fw)
    {
        await using var run = await StartAsync("controls-bars", fw);
        var app = run.App("controls");
        var pid = ("pid", (object?)app.Pid);

        await run.Expect("open the File menu", "invoke", A(pid, ("name", "File"), ("control_type", "MenuItem")));
        await run.Expect("press New in it", "invoke", A(pid, ("name", "New"), ("control_type", "MenuItem")));
        Logged(run, app, "app ran New", "menu menuNew");
        await run.Expect("read the status bar", "find_elements", A(pid, ("name", "New project")), r => CountOf(r) == 1);

        await run.Expect("open File again", "invoke", A(pid, ("name", "File"), ("control_type", "MenuItem")));
        await run.Expect("open its Recent submenu", "invoke", A(pid, ("name", "Recent"), ("control_type", "MenuItem")));
        await run.Expect("press project-b.cfg", "invoke", A(pid, ("name", "project-b.cfg")));
        Logged(run, app, "app opened project-b", "menu recentB");

        await run.Expect("open the View menu", "invoke", A(pid, ("name", "View"), ("control_type", "MenuItem")));
        await run.Expect("tick Show grid", "invoke", A(pid, ("name", "Show grid")));
        Changed(run, app, "app shows the grid", "menuGrid", "True");

        await run.Expect("press Refresh", "invoke", A(pid, ("name", "Refresh"), ("control_type", "Button")));
        Changed(run, app, "app refreshed", "statusText", "Refreshed");
        await run.Expect("press the Pin toggle", "invoke", A(pid, ("name", "Pin")));
        Changed(run, app, "app pinned", "toolPin", "True");
        await run.Expect("open the Export drop-down", "invoke", A(pid, ("name", "Export")));
        await run.Expect("press TIFF", "invoke", A(pid, ("name", "TIFF")));
        Logged(run, app, "app exported TIFF", "menu exportTiff");
        await run.Expect("press the Record split button", "invoke", A(pid, ("name", "Record")));
        Logged(run, app, "app recorded", "tool record");
        await run.Expect("open the Record drop-down", "expand_collapse", A(pid, ("name", "Record"), ("action", "expand")));
        await run.Expect("press Record 60 s", "invoke", A(pid, ("name", "Record 60 s")));
        Logged(run, app, "app recorded 60 s", "menu record60");
        await run.Expect("choose a palette", "select", A(pid, ("name", "Palette"), ("control_type", "ComboBox"), ("item", "Rainbow")));
        Changed(run, app, "app has the palette", "toolPalette", "Rainbow");
        await run.Expect("type a search", "set_value", A(pid, ("name", "Search"), ("control_type", "Edit"), ("value", "Mod")), r => r.Status == "set");
        Changed(run, app, "app has the search", "toolSearch", "Mod");
        await run.Expect("read the progress", "find_elements", A(pid, ("control_type", "ProgressBar")), r => r.Text.Contains("40"));
        run.Verdict();
    }

    // ------------------------------------------------------------------ text

    [Theory, MemberData(nameof(Frameworks))]
    public async Task Text_fields(string fw)
    {
        await using var run = await StartAsync("controls-text", fw);
        var app = await Open(run, "Text");
        var pid = ("pid", (object?)app.Pid);
        await run.Expect("set a single line", "set_value", A(pid, ("automation_id", "singleLine"), ("value", "Model C")), r => r.Status == "set");
        Changed(run, app, "app has it", "singleLine", "Model C");
        await run.Expect("set several lines", "set_value", A(pid, ("automation_id", "multiLine"), ("value", "first\r\nsecond")), r => r.Status == "set");
        Changed(run, app, "app has the lines", "multiLine", "first|second");
        await run.Expect("set a masked date", "set_value", A(pid, ("automation_id", "maskedDate"), ("value", "24.12.2026")));
        Changed(run, app, "app has the masked date", "maskedDate", "24.12.2026");
        await run.Expect("read rich text", "read_text", A(pid, ("automation_id", "richText")), r => r.Text.Contains("Plain and bold text."));
        await run.Expect("set rich text", "set_value", A(pid, ("automation_id", "richText"), ("value", "Rich and new.")));
        Changed(run, app, "app has the rich text", "richText", "Rich and new.");
        await run.Expect("set a password", "set_value", A(pid, ("automation_id", "password"), ("value", "hunter2")));
        Changed(run, app, "app has the password", "password", "length 7");
        await run.Expect("a read-only field refuses", "set_value", A(pid, ("automation_id", "readOnly"), ("value", "x")),
            r => r.IsError && r.Text.Contains("read", StringComparison.OrdinalIgnoreCase));
        await run.Expect("press a link", "invoke", A(pid, ("name", "Open the manual")));
        Logged(run, app, "app followed the link", "link manual");
        await run.Expect("find a field by its label", "set_value", A(pid, ("name", "Serial number:"), ("control_type", "Edit"), ("value", "20114358")), r => r.Status == "set");
        Changed(run, app, "app has the serial number", "serialNumber", "20114358");
        run.Verdict();
    }

    // ------------------------------------------------------------------ choices

    [Theory, MemberData(nameof(Frameworks))]
    public async Task Choices(string fw)
    {
        await using var run = await StartAsync("controls-choices", fw);
        var app = await Open(run, "Choices");
        var pid = ("pid", (object?)app.Pid);
        await run.Expect("tick a three-state box", "toggle", A(pid, ("automation_id", "threeState"), ("state", "On")));
        Changed(run, app, "app has it checked", "threeState", "Checked");
        await run.Expect("pick a radio button", "select", A(pid, ("name", "Kelvin"), ("control_type", "RadioButton")));
        Changed(run, app, "app has the unit", "unit", "Kelvin");
        await run.Expect("type into an editable combo", "set_value", A(pid, ("automation_id", "editableCombo"), ("value", "Model B2")));
        Changed(run, app, "app has the typed text", "editableCombo", "Model B2");
        await run.Expect("choose in a drop-down list", "select", A(pid, ("automation_id", "listCombo"), ("item", "High")));
        Changed(run, app, "app has the choice", "listCombo", "High");
        await run.Expect("choose in a simple combo", "select", A(pid, ("automation_id", "simpleCombo"), ("item", "Gamma")));
        Changed(run, app, "app has the simple choice", "simpleCombo", "Gamma");
        await run.Expect("select in a multi-select list", "select", A(pid, ("automation_id", "multiList"), ("item", "Channel 2")));
        await run.Expect("add a second selection", "select", A(pid, ("automation_id", "multiList"), ("item", "Channel 5"), ("mode", "add")));
        Changed(run, app, "app has both", "multiList", "Channel 2|Channel 5");
        await run.Expect("tick an item of a checked list", "toggle", A(pid, ("name", "Alarm 3"), ("state", "On")));
        Changed(run, app, "app has the item checked", "checkedList", "Alarm 3");
        await run.Expect("set a domain up-down", "set_value", A(pid, ("automation_id", "domainUpDown"), ("value", "Medium")), r => r.Status == "set");
        await run.Expect("set a decimal up-down", "set_value", A(pid, ("automation_id", "decimalUpDown"), ("value", "45")), r => r.Status == "set");
        await run.Expect("let the app read its values", "invoke", A(pid, ("automation_id", "logValues")));
        Logged(run, app, "app reads both", "values decimalUpDown=45 domainUpDown=Medium");
        await run.Expect("move a track bar", "set_value", A(pid, ("automation_id", "trackBar"), ("value", "70")));
        Changed(run, app, "app has the position", "trackBar", "70");
        await run.Expect("read a progress bar", "find_elements", A(pid, ("automation_id", "progressBar")), r => r.Text.Contains("65"));
        run.Verdict();
    }

    // ------------------------------------------------------------------ dates

    [Theory, MemberData(nameof(Frameworks))]
    public async Task Dates(string fw)
    {
        await using var run = await StartAsync("controls-dates", fw);
        var app = await Open(run, "Dates");
        var pid = ("pid", (object?)app.Pid);
        await run.Expect("set a short date", "set_value", A(pid, ("automation_id", "shortDate"), ("value", "24.12.2026")), r => r.Status == "set");
        Changed(run, app, "app has the date", "shortDate", "2026-12-24 08:30:00");
        await run.Expect("set a time with spin buttons", "set_value", A(pid, ("automation_id", "timeOnly"), ("value", "17:45:00")), r => r.Status == "set");
        Changed(run, app, "app has the time", "timeOnly", "2026-06-15 17:45:00");
        await run.Expect("set a custom format", "set_value", A(pid, ("automation_id", "customDate"), ("value", "24.12.2026 18:30")), r => r.Status == "set");
        Changed(run, app, "app has date and time", "customDate", "2026-12-24 18:30:00");
        await run.Expect("set a long date", "set_value", A(pid, ("automation_id", "longDate"), ("value", "Donnerstag, 24. Dezember 2026")), r => r.Status == "set");
        await run.Expect("tick an optional date", "toggle", A(pid, ("automation_id", "optionalDate"), ("state", "On")));
        run.ExpectApp("app has the date ticked", app.WaitEvent("changed optionalDate=2", run.AppWait(AppWait)), app.Event("changed optionalDate=") ?? "no change logged");
        await run.Expect("pick a day in a calendar", "set_value", A(pid, ("automation_id", "calendar"), ("value", "20.06.2026")));
        Changed(run, app, "app has the day", "calendar", "2026-06-20");
        run.Verdict();
    }

    // ------------------------------------------------------------------ lists

    [Theory, MemberData(nameof(Frameworks))]
    public async Task Lists_and_trees(string fw)
    {
        await using var run = await StartAsync("controls-lists", fw);
        var app = await Open(run, "Lists");
        var pid = ("pid", (object?)app.Pid);
        await run.Expect("select row 150 of a list view", "select", A(pid, ("automation_id", "detailsView"), ("item", "Camera 150")));
        Changed(run, app, "app has the row", "detailsView", "Camera 150");
        await run.Expect("tick a row's check box", "toggle", A(pid, ("name", "Camera 002"), ("control_type", "ListItem"), ("state", "On")));
        Changed(run, app, "app has it ticked", "detailsView.checked", "Camera 002=True");
        await run.Expect("read a cell of row 150", "find_cell", A(pid, ("automation_id", "detailsView"), ("row", "Camera 150"), ("column", "Model")), r => r.Text.Contains("Model B"));
        await run.Expect("select in an icon view", "select", A(pid, ("automation_id", "iconView"), ("item", "Icon 25")));
        Changed(run, app, "app has the icon", "iconView", "Icon 25");
        await run.Expect("select row 99,999 of a virtual list", "select", A(pid, ("automation_id", "virtualView"), ("item", "Row 099999")));
        Changed(run, app, "app has the virtual row", "virtualView", "Row 099999");
        await run.Expect("expand a lazily loaded node", "expand_collapse", A(pid, ("name", "Lazy group"), ("action", "expand")));
        Logged(run, app, "app loaded the children", "tree loaded lazy");
        await run.Expect("select a loaded child", "select", A(pid, ("name", "Lazy item 2")));
        Changed(run, app, "app has the child", "checkTree", "Lazy group\\Lazy item 2");
        await run.Expect("expand Sensors", "expand_collapse", A(pid, ("name", "Sensors"), ("action", "expand")));
        await run.Expect("tick a node's check box", "toggle", A(pid, ("name", "Sensor B"), ("state", "On")));
        Changed(run, app, "app has the node ticked", "checkTree.checked", "Sensor B=True");
        run.Verdict();
    }

    // ------------------------------------------------------------------ grid and properties

    [Theory, MemberData(nameof(Frameworks))]
    public async Task Data_grid(string fw)
    {
        await using var run = await StartAsync("controls-grid", fw);
        var app = await Open(run, "Grid");
        var pid = ("pid", (object?)app.Pid);
        var value = await run.Expect("find the Value cell of Item 250", "find_cell", A(pid, ("automation_id", "grid"), ("row", "Item 250"), ("column", "Value")), r => RefOf(r) is not null);
        await run.Expect("edit it", "set_value", A(pid, ("ref", RefOf(value)), ("value", "999")));
        Changed(run, app, "app has the value", "grid[Item 250,Value]", "999");
        var enabled = await run.Expect("find the Enabled cell of Item 003", "find_cell", A(pid, ("automation_id", "grid"), ("row", "Item 003"), ("column", "Enabled")), r => RefOf(r) is not null);
        await run.Expect("tick it", "toggle", A(pid, ("ref", RefOf(enabled)), ("state", "On")));
        Changed(run, app, "app has it ticked", "grid[Item 003,Enabled]", "True");
        var mode = await run.Expect("find the Mode cell of Item 004", "find_cell", A(pid, ("automation_id", "grid"), ("row", "Item 004"), ("column", "Mode")), r => RefOf(r) is not null);
        await run.Expect("choose Manual in it", "select", A(pid, ("ref", RefOf(mode)), ("item", "Manual")));
        Changed(run, app, "app has the mode", "grid[Item 004,Mode]", "Manual");
        var action = await run.Expect("find the Action cell of Item 005", "find_cell", A(pid, ("automation_id", "grid"), ("row", "Item 005"), ("column", "Action")), r => RefOf(r) is not null);
        await run.Expect("press its button", "invoke", A(pid, ("ref", RefOf(action))));
        Logged(run, app, "app ran Item 005", "grid run Item 005");
        // WinForms shows a column header as a Header; WPF, Avalonia, WinUI and the native list view as a HeaderItem.
        var header = await run.Probe("find the Value column's header", "find_elements", A(pid, ("name", "Value"), ("control_type", "Header")));
        var headerType = !header.IsError && CountOf(header) > 0 ? "Header" : "HeaderItem";
        await run.Expect("sort by Value", "invoke", A(pid, ("name", "Value"), ("control_type", headerType)));
        Changed(run, app, "app sorted", "grid.sort", "Value Ascending");
        run.Verdict();
    }

    [Theory, MemberData(nameof(Frameworks))]
    public async Task Property_grid(string fw)
    {
        await using var run = await StartAsync("controls-properties", fw);
        var app = await Open(run, "Properties");
        var pid = ("pid", (object?)app.Pid);
        await run.Expect("set a text property", "set_value", A(pid, ("name", "Name"), ("value", "Model D")));
        Changed(run, app, "app has the name", "prop.Name", "Model D");
        await run.Expect("set a number property", "set_value", A(pid, ("name", "Emissivity"), ("value", "0,9")));
        Changed(run, app, "app has the emissivity", "prop.Emissivity", "0.9");
        await run.Expect("set a choice property", "set_value", A(pid, ("name", "Mode"), ("value", "Manual")));
        Changed(run, app, "app has the mode", "prop.Mode", "Manual");
        await run.Expect("set a yes/no property", "set_value", A(pid, ("name", "Enabled"), ("value", "False")));
        Changed(run, app, "app has it off", "prop.Enabled", "False");
        run.Verdict();
    }

    // ------------------------------------------------------------------ scrolling, odd ones

    [Theory, MemberData(nameof(Frameworks))]
    public async Task Scrolled_away_and_odd_elements(string fw)
    {
        await using var run = await StartAsync("controls-odd", fw);
        var app = await Open(run, "Scrolling");
        var pid = ("pid", (object?)app.Pid);
        await run.Expect("press a button scrolled out of view", "invoke", A(pid, ("name", "Far button")));
        Logged(run, app, "app got it", "far button");

        await run.Require("show the Odd page", "select", A(pid, ("name", "Odd"), ("control_type", "TabItem")));
        await run.Expect("select in an owner-drawn list", "select", A(pid, ("automation_id", "ownerDrawnList"), ("item", "Blue")));
        Changed(run, app, "app has the color", "ownerDrawnList", "Blue");
        await run.Expect("press a button without a window", "invoke", A(pid, ("name", "Virtual 2")));
        Logged(run, app, "app got it", "virtual 2");
        await run.Expect("find a self-painted button", "find_elements", A(pid, ("name", "Two")), r => CountOf(r) == 1);
        await run.Expect("press an icon-only button by its id", "invoke", A(pid, ("automation_id", "iconButton")));
        Logged(run, app, "app got the icon press", "icon button");
        await run.Expect("two buttons share a name", "invoke", A(pid, ("name", "Apply"), ("control_type", "Button")),
            r => r.IsError && r.Text.Contains("2 elements match"));
        await run.Expect("press the second by index", "invoke", A(pid, ("name", "Apply"), ("control_type", "Button"), ("index", 1)));
        Logged(run, app, "app got the right one", "apply right");
        await run.Expect("a disabled button refuses", "invoke", A(pid, ("name", "Disabled action")), r => r.IsError && r.Text.Contains("disabled"));
        await run.Expect("a hidden button is not there", "find_elements", A(pid, ("name", "Hidden action")), r => CountOf(r) == 0);
        await run.Expect("press a button with a mnemonic", "invoke", A(pid, ("name", "Save settings")));
        Logged(run, app, "app saved", "save settings");
        run.Verdict();
    }

    // ------------------------------------------------------------------ windows

    [Theory, MemberData(nameof(Frameworks))]
    public async Task Other_windows(string fw)
    {
        await using var run = await StartAsync("controls-windows", fw);
        var app = await Open(run, "Windows");
        var pid = ("pid", (object?)app.Pid);

        await run.Expect("open a tool window", "invoke", A(pid, ("automation_id", "openModeless")));
        var tool = HwndOf(await run.Expect("wait for it", "wait_for", A(pid, ("title", "Tool window"), ("timeout_ms", 5000))));
        await run.Expect("type in it", "set_value", A(("hwnd", tool), ("name", "Note"), ("value", "checked")));
        Changed(run, app, "app has the note", "toolNote", "checked");
        await run.Expect("close it with its button", "invoke", A(("hwnd", tool), ("automation_id", "toolClose")));
        Logged(run, app, "app closed it", "tool window closed");

        await run.Expect("open MDI documents", "invoke", A(pid, ("automation_id", "openMdi")));
        var mdi = HwndOf(await run.Expect("wait for them", "wait_for", A(pid, ("title", "Documents"), ("timeout_ms", 5000))));
        await run.Expect("type in the second document", "set_value", A(("hwnd", mdi), ("automation_id", "documentText2"), ("value", "edited")));
        Changed(run, app, "app has the document", "document2", "edited");

        await run.Expect("ask the question", "invoke", A(pid, ("automation_id", "openMessageBox")));
        await run.Expect("answer No", "message_box", A(pid, ("button", "7"), ("timeout_ms", 5000)), r => r.Status == "answered");
        Changed(run, app, "app has the answer", "messageBox", "No");

        await run.Expect("open the color dialog", "invoke", A(pid, ("automation_id", "openColor")));
        // The color dialog's own field (id 706, red), not just any modal window: the message box may still be closing.
        await run.Expect("wait for it", "wait_for", A(pid, ("automation_id", "706"), ("timeout_ms", 5000)));
        await run.Expect("set red", "set_value", A(pid, ("automation_id", "706"), ("value", "0")));
        await run.Expect("set green", "set_value", A(pid, ("automation_id", "707"), ("value", "128")));
        await run.Expect("set blue", "set_value", A(pid, ("automation_id", "708"), ("value", "255")));
        await run.Expect("press OK", "invoke", A(pid, ("automation_id", "1"), ("control_type", "Button")));
        Changed(run, app, "app has the color", "color", "#0080FF");

        await run.Expect("open the context menu", "invoke", A(pid, ("automation_id", "contextTarget"), ("context_menu", true)));
        await run.Expect("press Reset in it", "invoke", A(pid, ("name", "Reset"), ("control_type", "MenuItem")));
        Logged(run, app, "app reset", "menu contextReset");
        run.Verdict();
    }
}
