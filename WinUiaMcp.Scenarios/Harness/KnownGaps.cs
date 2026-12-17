namespace WinUiaMcp.Scenarios.Harness;

/// <summary>A failure the suite knows about: the step still runs and is recorded, but skips instead of failing.
/// <paramref name="State"/>: only while the targets are in one of these states, separated by commas ("onscreen", "minimized", "cloaked", "desktop"); null in every state.</summary>
public sealed record Gap(string Id, string Scenario, string Step, string Framework, string Why, string? State = null);

/// <summary>
/// The server's known gaps, one entry per scenario step (and framework, or "*"). When a fix lands,
/// the step passes and the run fails until its entry is removed here.
/// </summary>
public static class KnownGaps
{
    private const string UnselectedTabPage =
        "Controls on a tab page that is not selected are hidden windows, and UIA leaves hidden windows out of its tree " +
        "(control and raw view alike). The agent has to select the tab first; the server could say so when a search finds nothing.";

    private const string HungElement =
        "On .NET 10 (and in apps built for .NET Framework 4.5) WinForms asks the element's own accessible object, and every read of its name blocks the app's UI thread " +
        "for 10 s, longer than UIA's timeout. The server now marks it ([did not answer]) and says a search timed out instead of " +
        "reporting no match, but the app answers no one until the block ends, and each new read blocks it again. " +
        "(.NET Framework 4.8 reads the label's window text instead and is not affected; an app built for 4.5, with " +
        "WinForms' legacy accessibility, asks the accessible object like .NET 10.)";

    private const string MaskedBox =
        "A WinForms MaskedTextBox keeps its own text: it ignores WM_SETTEXT and the paste messages (the native edit shows the new text, " +
        "the app keeps the old one). Only typed characters reach it; posting WM_CHAR would, not done yet.";

    private const string Calendar =
        "No route sets a month calendar: .NET Framework shows UIA no day cells, a value set through UIA changes nothing, and " +
        "MCM_SETCURSEL takes a pointer that cannot cross processes. Keys would, after a click on its Today line gives it focus; not done yet.";

    private const string PropertyGrid =
        "A property grid's value set through UIA, or pasted into its editor, is not committed (no PropertyValueChanged; the property " +
        "reads back unchanged). A posted Enter to the editor did not commit either (measured on .NET Framework 4.8). The WPF and WinUI " +
        "fixtures' property forms commit a typed text the same way, on Enter or when the field loses focus.";

    private const string LongDate =
        "Date pickers that show names (weekday, month) are refused with their format named; numeric pickers are set.";

    private const string Painted =
        "A control that paints its own buttons without accessibility shows UIA one empty pane. Only a click at a position would reach " +
        "them, which needs a picture of the window first (the server has no screenshot yet).";

    private const string LegacySplitDropDown =
        "In an app built for .NET Framework 4.5 a tool bar split button's drop-down opens (posted click on its arrow) but shows UIA no items.";

    private const string VirtualList =
        "Row 99,999 of a 100,000-row virtual list in a .NET Framework app: UIA offers no lookup there and could only find it by having " +
        "the app produce every row (minutes, the app frozen). The server refuses that and says so; .NET 10's list finds it at once.";

    /// <summary>The WinForms builds: their masked box, long-date picker and property grid are what these gaps are about.</summary>
    private const string WinForms = "netfx-x86,netfx45-x86,net10-x64";

    /// <summary>Where a name read that blocks the app's UI thread for 10 s holds every search: every framework whose
    /// app answers UIA on its UI thread (each measured), not WinForms on .NET Framework 4.8.</summary>
    private const string BlockingAnswer = "net10-x64,netfx45-x86,wpf-net10,wpf-netfx,avalonia12,win32-native,mfc,wxwidgets,qt6-pyside,winui3";

    /// <summary>The same, for the search that finds nothing: it answers in time where the search runs in parts that
    /// skip the frozen element's subtree (measured on WinUI, Qt, MFC and wxWidgets).</summary>
    private const string BlockingMissing = "net10-x64,netfx45-x86,wpf-net10,wpf-netfx,avalonia12,win32-native";

    /// <summary>Where the frozen element is a window of its own (Win32, MFC, wxWidgets, WinForms built for .NET
    /// Framework 4.5), a cloaked window or one on another desktop answers every call in about 10 s, in time: each of its
    /// child windows is asked on its own there, so only the frozen one waits, and it returns. On screen and minimized,
    /// one call for all children times out with it (measured in both states, twice, 2026-12-15).</summary>
    private const string FrozenOwnWindow = "netfx45-x86,win32-native,mfc,wxwidgets";

    private const string ShownOrMinimized = "onscreen,minimized";

    private const string MinimizedWinFormsBars =
        "A minimized WinForms form is laid out at zero size: its menu bar shows UIA no items and its tool bar no buttons (they " +
        "move to the overflow), so neither can be pressed, and a posted click on a tool bar button hits nothing. The same form " +
        "cloaked or on another virtual desktop keeps its layout, and everything works there (measured 2026-12-15).";

    private const string MinimizedPopups =
        "A minimized window opens no popup: Avalonia's and WebView2's context menus and WinUI's menu flyouts do not appear " +
        "(no popup window at all after the request, measured on Avalonia), so their items cannot be pressed. Cloaked or on " +
        "another virtual desktop they open and work (measured 2026-12-15).";

    private const string MinimizedChromium =
        "WebView2 in a minimized window: the page is hidden to Chromium, and its accessibility tree did not follow the page's " +
        "changes (a churning panel, a field's label). Cloaked or on another virtual desktop it works as on screen (measured 2026-12-15).";

    /// <summary>The controls-bars steps that a minimized WinForms form loses (.NET Framework 4.8 and .NET 10: menu bar and
    /// tool bar; .NET Framework 4.5's legacy menus still answer, its tool bar does not).</summary>
    private static readonly string[] WinFormsBarSteps =
    [
        "open the File menu", "press New in it", "app ran New", "read the status bar", "open File again", "open its Recent submenu",
        "press project-b.cfg", "app opened project-b", "open the View menu", "tick Show grid", "app shows the grid",
    ];

    private static readonly string[] WinFormsToolBarSteps =
    [
        "press Refresh", "app refreshed", "press the Pin toggle", "app pinned", "open the Export drop-down", "press TIFF", "app exported TIFF",
        "press the Record split button", "app recorded", "open the Record drop-down", "press Record 60 s", "app recorded 60 s",
        "choose a palette", "app has the palette", "type a search", "app has the search",
    ];

    /// <summary>What .NET Framework 4.5's build loses minimized (its Export drop-down and Record 60 s already fail as known gaps, or pass).</summary>
    private static readonly string[] LegacyToolBarSteps =
    [
        "press Refresh", "app refreshed", "press the Pin toggle", "app pinned", "open the Export drop-down", "press the Record split button",
        "app recorded", "open the Record drop-down", "choose a palette", "app has the palette", "type a search", "app has the search",
    ];

    private static readonly string[] WinUIMenuSteps =
    [
        "press New in it", "app ran New", "read the status bar", "open its Recent submenu", "press project-b.cfg", "app opened project-b",
        "tick Show grid", "app shows the grid", "press TIFF", "app exported TIFF", "press Record 60 s", "app recorded 60 s",
    ];

    private static string Except(string list, string removed)
        => string.Join(',', list.Split(',').Except(removed.Split(',')));

    /// <summary>Native date/time pickers (SysDateTimePick32): WinForms, Win32, MFC, wxWidgets.</summary>
    private const string NativePickers = WinForms + ",win32-native,mfc,wxwidgets";

    /// <summary>Lists that Windows' list view proxy serves (a 100,000-row virtual list there cannot be looked up).</summary>
    private const string ProxyVirtualLists = "netfx-x86,netfx45-x86,win32-native,mfc";

    /// <summary>Property editors that commit a typed text only on Enter or when the field loses focus, like the
    /// WinForms grid (the WPF and WinUI fixtures' property forms are built that way).</summary>
    private const string CommitOnEnter = WinForms + ",wpf-net10,wpf-netfx,winui3";

    private const string PowerPointSlides =
        "PowerPoint (16.0.20625) shows UI Automation nothing of its slides: its document window has no child windows, and the " +
        "control and raw views below it are empty, while the slides look normal on screen and the ribbon works. Not the screen " +
        "reader flag: with SPI_SETSCREENREADER on before PowerPoint started, nothing changed (measured once). " +
        "PowerPoint probably builds the slide tree only when the slide area has keyboard focus, which the server never gives.";

    private const string OutlookBody =
        "Outlook's mail body offers UIA only its text. The route that types into Word's page (TextPattern selection, then " +
        "WM_CHAR) crashed Outlook's editor (Office 16.0.20625, 2026-12-15), so it runs only in Word.";

    public static readonly Gap[] All =
    [
        new("powerpoint-slides", "office-powerpoint", "find the slide's placeholders", "powerpoint", PowerPointSlides),
        new("outlook-body", "office-outlook", "type its body", "outlook", OutlookBody),
        new("virtual-list", "controls-lists", "select row 99,999 of a virtual list", ProxyVirtualLists, VirtualList),
        new("virtual-list", "controls-lists", "app has the virtual row", ProxyVirtualLists, VirtualList),
        new("masked-box", "controls-text", "app has the masked date", WinForms + ",mfc", MaskedBox),
        new("calendar", "controls-dates", "app has the day", "*", Calendar),
        new("long-date", "controls-dates", "set a long date", NativePickers, LongDate),
        new("property-grid", "controls-properties", "app has the name", CommitOnEnter, PropertyGrid),
        new("property-grid", "controls-properties", "app has the emissivity", CommitOnEnter, PropertyGrid),
        new("property-grid", "controls-properties", "app has the mode", WinForms, PropertyGrid),
        new("property-grid", "controls-properties", "app has it off", WinForms, PropertyGrid),
        new("self-painted", "controls-odd", "find a self-painted button", "*", Painted),
        new("legacy-split-drop-down", "controls-bars", "press Record 60 s", "netfx45-x86", LegacySplitDropDown),
        new("legacy-split-drop-down", "controls-bars", "app recorded 60 s", "netfx45-x86", LegacySplitDropDown),
        new("unselected-tab-page", "dialog-opened-by-app", "find a control on a page that is not selected", "*", UnselectedTabPage),
        new("hung-element", "hung-element-10s", "describe the window", "net10-x64", HungElement, ShownOrMinimized),
        new("hung-element", "hung-element-10s", "find a good element", Except(BlockingAnswer, FrozenOwnWindow), HungElement),
        new("hung-element", "hung-element-10s", "find a good element", FrozenOwnWindow, HungElement, ShownOrMinimized),
        new("hung-element", "hung-element-10s", "find a missing element", Except(BlockingMissing, FrozenOwnWindow), HungElement),
        new("hung-element", "hung-element-10s", "find a missing element", "netfx45-x86,win32-native", HungElement, ShownOrMinimized),
        new("hung-element", "hung-element-10s", "invoke a good element", Except(BlockingAnswer, FrozenOwnWindow), HungElement),
        new("hung-element", "hung-element-10s", "invoke a good element", FrozenOwnWindow, HungElement, ShownOrMinimized),
        new("hung-element", "hung-element-10s", "app got the press", Except(BlockingAnswer, FrozenOwnWindow), HungElement),
        new("hung-element", "hung-element-10s", "app got the press", FrozenOwnWindow, HungElement, ShownOrMinimized),
        // Minimized only.
        .. WinFormsBarSteps.Concat(WinFormsToolBarSteps).Select(s => new Gap("minimized-winforms-bars", "controls-bars", s, "netfx-x86,net10-x64", MinimizedWinFormsBars, "minimized")),
        .. LegacyToolBarSteps.Select(s => new Gap("minimized-winforms-bars", "controls-bars", s, "netfx45-x86", MinimizedWinFormsBars, "minimized")),
        new("minimized-winforms-bars", "modal-by-toolbar-button", "wait for the dialog", WinForms, MinimizedWinFormsBars, "minimized"),
        new("minimized-popups", "controls-windows", "press Reset in it", "avalonia12,webview2", MinimizedPopups, "minimized"),
        new("minimized-popups", "controls-windows", "app reset", "avalonia12,webview2", MinimizedPopups, "minimized"),
        .. WinUIMenuSteps.Select(s => new Gap("minimized-popups", "controls-bars", s, "winui3", MinimizedPopups, "minimized")),
        new("minimized-chromium", "churning-controls", "describe the window", "webview2", MinimizedChromium, "minimized"),
        new("minimized-chromium", "controls-text", "find a field by its label", "webview2", MinimizedChromium, "minimized"),
    ];

    private static readonly Lazy<Gap[]> FromFixtures = new(() => FixtureCatalog.Gaps().ToArray());

    /// <summary>A gap listed here, or in the framework's own Fixtures/&lt;folder&gt;/gaps.json. Framework is "*",
    /// one key, or keys separated by commas.</summary>
    public static Gap? Find(string scenario, string step, string framework) => Find(scenario, step, framework, TargetState.Kind);

    /// <summary>The same, for the targets kept in <paramref name="state"/> (null: on screen).</summary>
    public static Gap? Find(string scenario, string step, string framework, string? state)
        => All.Concat(FromFixtures.Value).FirstOrDefault(g => g.Scenario == scenario && (g.Step == step || g.Step == "*")
                                                              && (g.Framework == "*" || g.Framework.Split(',').Contains(framework))
                                                              && (g.State is null || g.State.Split(',').Contains(state ?? "onscreen")));
}
