# UiaFixture.WinUI: the fixture app in WinUI 3

The scenario suite's fake app (see `../CONTRACT.md`) built with WinUI 3 on the Windows App SDK:
the same four windows (`settings`, `big`, `huge`, `controls`) with the contract's automation ids,
names, starting values and log lines. Matrix key `winui3`.

## Build

```powershell
dotnet build Fixtures/UiaFixture.WinUI -c Release
```

- .NET 10, `net10.0-windows10.0.19041.0`, x64, `Microsoft.WindowsAppSDK` 2.7.2 (the newest stable
  on 2026-12-15; it worked as is).
- Unpackaged (`WindowsPackageType=None`) and self-contained (`WindowsAppSDKSelfContained=true`): the
  Windows App SDK runtime is copied next to the exe (about 160 MB in `bin`), nothing is installed on
  the machine. .NET 10 itself is the machine's (framework-dependent).
- The data grid is `CommunityToolkit.WinUI.UI.Controls.DataGrid` 7.1.2 (WinUI 3 has no data grid);
  built for Windows App SDK 1.0, it runs on 2.7.2 unpackaged.
- Not in the solution: the suite finds it through `fixture.json`.
- The output is `bin/Release/net10.0-windows10.0.19041.0/win-x64/UiaFixture.WinUI.exe`.
- The restore downloads the Windows App SDK packages (several hundred MB, the AI and ML packages
  included). With a full C: drive, restore with `NUGET_PACKAGES`, `NUGET_HTTP_CACHE_PATH`,
  `NUGET_SCRATCH`, `TEMP` and `TMP` on another drive.

## How it is built

- Our own `Main` (`DISABLE_XAML_GENERATED_MAIN`): the command line comes from
  `Environment.GetCommandLineArgs()`, parsed before WinUI starts; `App.xaml` only loads the WinUI
  control styles. Every window is built in code.
- Ids and names: `AutomationProperties.AutomationId` and `AutomationProperties.Name`.
- Windows: `Microsoft.UI.Xaml.Window`, sized and placed through its `AppWindow` (in DIPs times the
  window's DPI). Owned windows get their owner through the Win32 owner (`GWLP_HWNDPARENT`); the
  modal one through `OverlappedPresenter.CreateForDialog()` with `IsModal = true`, which disables
  the owner while it shows.

### --no-activate

- Windows are shown with `AppWindow.Show(false)` instead of `Window.Activate()`: the content loads
  and UI Automation sees it all without the window ever being activated.
- That alone is not enough. WinUI moves keyboard focus into a ContentDialog or flyout when it opens,
  and focus set in a window that is not active activates it; a process that may take the
  foreground (one started while the person at the desk is idle may) then takes it. Measured: a
  ContentDialog opened by the app's own timer took the foreground. The native dialogs (message
  box, color, font) activate themselves when they open.
- So with `--no-activate` the windows also get `WS_EX_NOACTIVATE`, and a CBT hook on the UI thread
  (`SetWindowsHookEx(WH_CBT)` for this thread only; it injects nothing) refuses every activation of
  the app's windows. The fixture never calls SetForegroundWindow, SetFocus on another process, or
  any input injection.

## What stands in for what

| Contract | WinUI 3 |
|---|---|
| Configuration dialog (modal, owned) | `ContentDialog` over the main window: in-window, no window of its own (see below) |
| "New timer event" (modal over the dialog) | a modal owned `Window` (a second ContentDialog cannot open while one is open) |
| "Open project" dialog | `ContentDialog` |
| tool bar | `CommandBar` (`AppBarButton`, `AppBarToggleButton`, and `DropDownButton`, `SplitButton`, `ComboBox`, `TextBox` in `AppBarElementContainer`s) |
| menu bar | `MenuBar`, `MenuFlyoutSubItem`, `ToggleMenuFlyoutItem` |
| status bar | a Grid whose peer is a StatusBar, with a TextBlock and a ProgressBar |
| tab control | `TabView` (no close or add buttons). Its page content is a pane named like the page. Only the selected page's content exists |
| date/time picker `dd.MM.yyyy HH:mm:ss` | a `CalendarDatePicker` (the contract's id and name, format `dd.MM.yyyy`) and a `TimePicker` beside it (`<id>time` / `startTime`, `endTime`, `customTime`): WinUI has no date-and-time picker, and its TimePicker has no seconds |
| spin box | `NumberBox` with inline spin buttons |
| masked text box | a `TextBox` that refuses text not fitting the mask (`BeforeTextChanging`) |
| rich text box | `RichEditBox` |
| link | `HyperlinkButton` |
| label for `serialNumber` | a TextBlock set as the box's `AutomationProperties.LabeledBy` |
| group of radio buttons | `RadioButtons` |
| editable combo | `ComboBox` with `IsEditable` |
| simple combo | `ListBox` (WinUI has no always-open combo) |
| checked list box | `ListView` with `SelectionMode=Multiple` (a check box per item; checked = selected) |
| domain up-down | a `TextBox` with up and down `RepeatButton`s stepping through the words |
| track bar | `Slider` |
| long date | `DatePicker` (separate day, month and year selectors) |
| optional date | a `CheckBox` "Optional date" (`optionalDate`) that switches a `CalendarDatePicker` on |
| month calendar | `CalendarView` |
| details list view, virtual list, huge table | a `ListView` with a header row and an item template with one cell per column, filled on `ContainerContentChanging`; the virtual list's source is an `IList` of 100,000 rows made on demand |
| list view check boxes | a `CheckBox` in each row's first column (the check is not the selection) |
| groups USB / Ethernet | a grouped `CollectionViewSource` |
| icon view | `GridView` |
| tree with check boxes | `TreeView` with `SelectionMode=Multiple`: a check box per node, the checked nodes are its `SelectedNodes` and log `checkTree.checked`; the contract's single selection is the node last invoked (`ItemInvoked`) |
| lazily loaded node | a "(loading)" child replaced in `TreeView.Expanding` |
| data grid | Community Toolkit `DataGrid`, bound two-way; sorting handled in `Sorting` |
| property grid | a settings form grouped Camera / Look, each editor named like its property; text fields commit on focus loss or Enter, as a two-way binding of `TextBox.Text` does |
| scrolling panel | `ScrollViewer` |
| owner-drawn list | a `ListView` whose item template draws a color swatch |
| painted buttons | a Grid drawing three faces, its peer reports no children |
| virtual buttons | a Grid whose peer reports three peers without elements (custom `AutomationPeer` with Invoke) |
| mnemonic | `AccessKey="S"`; the name is "Save settings" |
| MDI | a "Documents" window with the two documents side by side, each a pane named "Document n" |
| message box, color and font dialogs | the system ones (`MessageBoxW`, `ChooseColorW`, `ChooseFontW`) owned by the main window |
| context menu | `ContextFlyout` (a `MenuFlyout`) on a pane |

### Options

All the contract's options: `--tabs`, `--per-tab`, `--auto-open`, `--busy` (a `DispatcherQueue`
timer that sleeps on the UI thread), `--churn-ms`, `--items`, and the accessibility faults through
custom automation peers: `--slow-ms` (labels, buttons and check boxes the fixture makes: a
`SlowButton`, `SlowCheckBox` and a label control whose peers sleep; TextBlock is sealed, so a slow
label is a ContentControl with a Text peer), `--hang-ms` ("Frozen label"), `--throw` ("Broken
label": name, help text and children throw) and `--cycle` ("Cyclic pane": its child peer reports
the pane as its child). The ContentDialog's own OK and Cancel are template parts and are not slow.

## What it leaves out (gaps.json)

- **Writing a RichEditBox**: it offers UIA only the read-only TextPattern, no ValuePattern, and has
  no window of its own for edit messages.
- **Cells by column in the list views**: WinUI 3 has no list view with columns; the columns are an
  item template, so UIA shows no table (no Grid or Table pattern, no header items).
- **A single date-and-time value**: the date picker and the time picker are two controls, so one
  value set on the date picker cannot carry the time (`app has date and time`, the Configuration
  dialog's `app has the date`, the timer event's times).
- **A selected tree node besides the ticks**: in multiple selection mode (the only way a WinUI
  TreeView shows check boxes) the ticks are the selection; UIA's Select ticks a node.

Not in the contract, logged to tell what a selection reached: `changed hugeList=<item>` and
`changed deepTree=<node>` in the huge window (WinUI recycles item containers, and an answer can
name another item than the one selected).

## How UIA shows WinUI 3 (measured on this fixture)

- The top-level window is `WinUIDesktopWin32WindowClass`; the content has no windows of its own,
  only a `Microsoft.UI.Content.DesktopChildSiteBridge` child. Popups (menus, flyouts, the
  ContentDialog's smoke layer) are UIA `Window` elements of class `Popup`; MenuFlyouts and
  ContextFlyouts are windowed popups (a top-level window of their own).
- **ContentDialog**: a UIA `Window` "Configuration" of class `Popup` with WindowPattern
  `IsModal=true`, inside the main window's tree; no top-level window, and the main window stays
  enabled. Its buttons are template parts (`PrimaryButton`, `CloseButton`; the fixture renames them
  `okButton`, `cancelButton`).
- **A modal Window** (`OverlappedPresenter.IsModal`) is a real owned top-level window and disables
  its owner, like a Win32 modal dialog.
- **A button's Click runs inside the UIA Invoke call** (a window the click closed was gone when
  Invoke returned). A click that opens a native modal loop (MessageBoxW, ChooseColorW) keeps that
  call open, and until the dialog closes the process answers no UIA call at all, not even for the
  native dialog's own window (UIA_E_TIMEOUT). WinUI elements have no window to post a click to.
- **Items repeat their name in a Text child**: a ListViewItem, TreeViewItem, MenuFlyoutItem,
  TabViewItem, DataGrid header and a header-labelled NumberBox each contain a `Text` element with
  the same name as the item.
- Elements without a peer are not in the tree at all: a Grid, StackPanel or Border shows up only
  through its children (the fixture gives the panes that need a name a peer of their own).
- The tab strip of a TabView is a ListView: tabs beyond its width are `offscreen`, the last ones
  are virtualized (not in the tree until scrolled to), and only the selected tab's content exists.
- `x:Name` is the automation id when none is set (template parts show up as `InputBox`,
  `FlyoutButton`, `EditableText`, `DateText`, `TextBlock`).
- NumberBox: a `Spinner` with an inner `Edit` ("<name> Minimum0 Maximum10000", id `InputBox`) and
  two spin buttons named in the system language ("Anstieg", "Verringerung"). Text set into the edit
  is taken only when the box commits it (focus loss or Enter).
- Editable ComboBox: `ValuePattern.SetValue` on the ComboBox fails with "Operation is not valid due
  to the current state of the object"; its inner `Edit` (`EditableText`) takes the value and the app
  hears of it.
- CalendarDatePicker: a `Button` with Invoke and a read-only Value (with invisible left-to-right
  marks around the date parts: "‎15‎.‎06‎.‎2026"). DatePicker and TimePicker: a `Group` with one
  `FlyoutButton` (Invoke) whose name carries the value ("Zeitauswahl Time only ‎08‎:‎30"); their values
  are set only in the flyout's looping selectors. CalendarView: a `Calendar` with a read-only Value
  and Selection; its days are `DataItem`s with SelectionItem (the trailing days of the next month
  repeat the numbers 1 to 11).
- ProgressBar, Slider and NumberBox offer RangeValue, not Value.
- Toolkit DataGrid: a `DataGrid` with all 500 rows as children (unrealized rows have no cell
  names); column headers are `HeaderItem`s with Invoke (sorting), cells `DataGridCell` with
  SelectionItem (a check box column's cell is a `CheckBox` named "True"/"False" without Toggle; the
  Run button is a `Button` child of its cell).
- The TreeView in multiple mode: TreeItems with Invoke, SelectionItem and ExpandCollapse, no
  Toggle; Select ticks the node.
- UIA's `IUIAutomationElement3::ShowContextMenu` opens a WinUI ContextFlyout; a posted
  WM_CONTEXTMENU does not.
- A ListView item that is not realized has a name only if the list returns the same object for it
  every time (the virtual rows are made on first read and kept for that reason).
- Inside the ContentDialog everything the settings scenarios do works when addressed by pid
  (measured by hand): toggle, set a text box, select a combo item and a tab, Add (the modal timer
  window opens, `wait_for title="New timer event"` finds it as `modal`), the timer window's fields,
  and OK. Only the NumberBoxes keep their old values (text set into their inner edit is not
  committed) and the date pickers cannot be set.
