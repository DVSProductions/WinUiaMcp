# UiaFixture.Avalonia: the fixture app in Avalonia 12

The scenario suite's fake app (see [`../CONTRACT.md`](../CONTRACT.md)) built with **Avalonia 12.2.0**
and its Fluent theme on .NET 10, 64-bit, a current Avalonia desktop app. Matrix
column `avalonia12`.

Avalonia draws every control itself: a window is one native HWND, and everything inside it is an
element of Avalonia's own UI Automation provider (`Avalonia.Win32`'s automation nodes over the
controls' `AutomationPeer`s). Nothing inside a window has a window handle or a Win32 class.

## Build and run

```powershell
dotnet build Fixtures/UiaFixture.Avalonia -c Release
pwsh scripts/run-scenarios.ps1 -Framework avalonia12
```

Packages (all from nuget.org): `Avalonia`, `Avalonia.Desktop`,
`Avalonia.Themes.Fluent` 12.2.0 and `Avalonia.Controls.DataGrid` 12.1.2. The UI is built in code (no
XAML), one file per window family:

| File | What |
|---|---|
| `Program.cs` | Entry point, options, the app (Fluent theme, DataGrid theme), `--busy` |
| `Options.cs` | Command line and the `--out` log, as in `Fixtures/Shared` |
| `Ui.cs` | Window base (`ShowActivated = false` with `--no-activate`), helpers, the message dialog |
| `Faults.cs` | The fault options as custom automation peers |
| `SettingsWindows.cs` | Window "settings", the Configuration dialog (also window "big"), "New timer event" |
| `HugeWindow.cs` | Window "huge" |
| `ControlsWindow.cs` | Window "controls" with its dialogs |
| `DateTimeField.cs` | The date/time picker (`CalendarDatePicker` with a format) |

Every option of the contract is supported: `--tabs`, `--per-tab`, `--auto-open`, `--busy`,
`--slow-ms`, `--hang-ms`, `--throw`, `--cycle`, `--churn-ms`, `--items`, `--out`, `--no-activate`.

## How the contract maps to Avalonia

- **Ids and names**: `AutomationProperties.AutomationId` and `AutomationProperties.Name`. A layout
  panel that the contract names (tool bar, status bar, panes) gets
  `AutomationProperties.ControlTypeOverride` and `IsControlElementOverride`, since Avalonia hides
  panels from UIA otherwise.
- **Tab pages**: an Avalonia `TabItem` is the tab and holds the page's content; the page itself is
  a `ScrollViewer` named by its title and carrying the page id (`page00`, `textPage`, ...), so UIA
  shows `TabItem "General"` and `Pane "General" id=page00` as in WinForms. Only the selected page's
  content is in the visual tree, and so in UIA.
- **Dialogs** are owned windows shown with `ShowDialog(owner)`, awaited: Avalonia disables the
  owner, runs no nested loop, and the click handler that opened the dialog returns at once.
- **`--no-activate`**: every window, dialogs included, has `ShowActivated = false`.
- **Fault options** use Avalonia's accessibility hook, a control's `OnCreateAutomationPeer`:
  `--slow-ms` on labels (`TextBlock`), buttons and check boxes delays every `...Core` call of their
  peers; `--hang-ms` blocks in the label's `GetNameCore`; `--throw` throws from `GetNameCore`,
  `GetHelpTextCore` and `GetChildrenCore`; `--cycle` gives a pane a peer without a control whose
  child is the pane again. `--busy` and `--churn-ms` are `DispatcherTimer`s on the UI thread.
- **Date/time pickers** (`dd.MM.yyyy HH:mm:ss`): `CalendarDatePicker` with a custom format. It keeps
  the time of the text; a format without the time keeps the time of day of its value, as a WinForms
  picker does.
- **Startup changes are not logged**: Avalonia raises `TextChanged` once more when a text box is
  first attached, with the text it already had. Text changes are logged only when the text really
  changes, and no `changed ...` line is written before the main window is shown.

## Nearest equivalents (Avalonia has no such control)

| Contract | In this fixture |
|---|---|
| tool bar, status bar | a `StackPanel` / `DockPanel` shown to UIA as ToolBar / StatusBar |
| tool bar drop-down and split button | `DropDownButton` and `SplitButton` with a `MenuFlyout` |
| masked text box | Avalonia's `MaskedTextBox` (mask `00\.00\.0000`) |
| rich text box | a read-only `SelectableTextBlock` with a bold run; core Avalonia has no editable rich text box (it is in the commercial Accelerate packages) |
| link | `HyperlinkButton` |
| simple (always open) combo box | a `ListBox` |
| checked list box | a `ListBox` whose items are check boxes |
| domain up-down | a `ButtonSpinner` around a text box |
| time with spin buttons | `TimePicker` (24 h, seconds) |
| optional date (picker with a check box) | a check box (`optionalDate`) that enables a date picker beside it (`optionalDatePicker`) |
| details list view, virtual list | Avalonia 12's `TableView` (a list box with columns; no groups, so "USB"/"Ethernet" are left out) |
| icon view | a `ListBox` with a `WrapPanel` |
| tree with check boxes | a `TreeView` whose items' headers are check boxes |
| data grid | `DataGrid` (Avalonia.Controls.DataGrid); the Mode column is a template column with a combo box |
| property grid | a form with one editor per property under its category, each editor named by its property (`propName`, ...); changes are committed as they are made |
| owner-drawn list | a `ListBox` whose item template paints its text |
| MDI | a "Documents" window with the two documents side by side, both open |
| system message box | an owned modal window titled "UIA Fixture" with Yes and No |
| system color dialog | an owned modal window "Color" with Red, Green and Blue spin boxes; `fixture.json` maps the system dialog's ids 706, 707, 708 and 1 to them |
| system font dialog | an owned modal window "Font" with the installed families and a size |
| context menu | a `ContextMenu` on a pane |

## Left out

- The native Win32 tool bar (WinForms on .NET Framework only, by the contract).
- The "USB"/"Ethernet" groups of the details list view (`TableView` has no groups; no step uses them).

Steps that cannot pass because of what Avalonia does not have are listed in `gaps.json`: the rich
text box, the system message box, and editing and sorting in Avalonia's `DataGrid` (its cells and
column headers offer UIA no pattern; a check box column shows a disabled check box until the cell
is edited).

## How UIA shows Avalonia 12 (measured with this fixture)

- The FrameworkId is `Avalonia`; nothing inside a window has a window handle; the
  class name is the Avalonia control's type (`Button`, `TextBox`, the fixture's own `FixtureButton`).
- Only what is in the visual tree is in UIA: the selected tab's page, and the realized items of a
  virtualized list (`ListBox`, `TableView`, `DataGrid` rows). Avalonia implements neither
  ItemContainerPattern nor VirtualizedItemPattern, so an item out of view cannot be looked up.
- Names: a `ListBoxItem` takes its content's name (a list of check boxes shows each name twice: the
  item and the check box); a `TreeViewItem` has no name (its header text is a child Text element);
  a `TableView` row is a DataItem named by all its cells joined with spaces, and its column headers
  are plain Text; a button's access key stays in its name (`_Save settings`), while a `Label`'s is
  stripped; a `SplitButton` shows its inner primary button as a second element with the same name.
- Patterns: `NumericUpDown` is a Spinner with RangeValue only (its inner TextBox has Value); a
  `CalendarDatePicker` is a Button with Invoke, Value and ExpandCollapse and takes any text its
  format parses (long German dates too); `TimePicker` is a Custom element with Value; a non-editable
  `ComboBox` has a read-only Value; `Calendar` has a read-only Value and day buttons with Invoke and
  SelectionItem; `ProgressBar` and `Slider` have RangeValue only; `RadioButton` has SelectionItem and
  Toggle, `ToggleButton` Toggle (as a Button); a `GroupBox` is not a control element; DataGrid rows
  are unnamed DataItems, cells Custom elements without patterns, column headers HeaderItems without
  patterns.
- A peer that throws from its name drops out: with `--throw`, the server's tree has no element for
  the broken label at all (no error either), and the rest of the window works.
- Avalonia ignores WM_CONTEXTMENU. UIA's `ShowContextMenu` (IUIAutomationElement3) opens a
  control's `ContextMenu`, and its items can be invoked, but opening it makes the app's window the
  foreground window (measured; `Focusable = false` on the menu did not prevent it).
