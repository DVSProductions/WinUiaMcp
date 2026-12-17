# UiaFixture.Wpf: the fixture app in WPF

The fake app of `Fixtures/CONTRACT.md` written in WPF, so the scenario suite (`WinUiaMcp.Scenarios`)
measures the server against WPF's own UI Automation providers (its automation peers) next to the
WinForms fixtures. It has all four windows (`settings`, `big`, `huge`, `controls`) and every option.

One source tree (`src/`, code-only WPF: no XAML, so both builds compile the same files), built twice:

| Folder | Key | Build | Runtime |
|---|---|---|---|
| `Net10/` | `wpf-net10` (order 20) | `UiaFixture.Wpf.exe` | .NET 10, 64-bit |
| `NetFx/` | `wpf-netfx` (order 21) | `UiaFixture.Wpf.NetFx.exe` | .NET Framework 4.8, 32-bit |

Each folder has its own `fixture.json` and `gaps.json`. No packages: WPF, plus WinForms for the
common color and font dialogs (`UseWindowsForms`).

## Build and run

```powershell
dotnet build WinUiaMcp.slnx -c Release                 # the server and the suite
dotnet build Fixtures/UiaFixture.Wpf/Net10 -c Release   # wpf-net10
dotnet build Fixtures/UiaFixture.Wpf/NetFx -c Release   # wpf-netfx
pwsh scripts/run-scenarios.ps1 -Framework wpf-net10
pwsh scripts/run-scenarios.ps1 -Framework wpf-netfx
```

The fixture is not in the solution. By hand:
`Net10\bin\Release\net10.0-windows\UiaFixture.Wpf.exe controls --out C:\Temp\wpf.log --no-activate`.

## How the contract maps to WPF

- **Ids and names**: `AutomationProperties.AutomationId` and `AutomationProperties.Name`; window
  titles and log lines as the contract gives them. The app follows the system culture
  (`FrameworkElement.Language` is set from it; WPF would show en-US otherwise).
- **Tab pages**: each page's content is a `ScrollViewer` named after the page with the page's id
  (`page00`, `textPage`, ...), as WinForms' `TabPage` is a pane. WPF builds only the selected page's
  content, so UIA shows only that page's controls, like WinForms.
- **Modal dialogs**: `ShowDialog` with `Owner` set; OK is `IsDefault`, Cancel `IsCancel`. With
  `--no-activate` every window, dialogs included, opens with `ShowActivated = false`.
- **Faults**, through automation peers:
  - `--slow-ms`: labels, buttons and check boxes (`FixtureLabel`, `FixtureButton`, `FixtureCheckBox`)
    have peers whose every `*Core` method and `GetPattern` sleeps first.
  - `--hang-ms`: "Frozen label"'s peer sleeps in `GetNameCore` and logs `frozen-name-read`.
  - `--throw`: "Broken label"'s peer throws from `GetNameCore`, `GetHelpTextCore` and
    `GetChildrenCore`. If WPF reads the name itself (it does after a layout pass when a client
    listens to property changes), the app logs `broken-read-by-wpf` and goes on.
  - `--cycle`: not a peer. WPF keeps a parent link per peer, sets it when it asks a peer for its
    children, and walks those links itself (to find a peer's fragment root it follows them up to the
    top, with no limit), so a peer cycle would hang the app. The pane is a hosted child window
    (`HwndHost`) with a raw UIA provider: an unnamed pane, "Cyclic pane" (`cyclicPane`) inside it, its
    child "Loop item", whose child is "Cyclic pane" again (same runtime id). The cycle must stay
    below the window's own element: one through it made UIA list the window's siblings, other
    programs' windows included, as the loop's children.
  - `--busy` (a `DispatcherTimer` that sleeps) and `--churn-ms` (a timer that adds a label "Churn N"
    and removes the oldest, keeping 30) need no peers.
- **Common dialogs**: the message boxes are WPF's (`MessageBox.Show(owner, ...)`, the system
  message box); the color and font dialogs are WinForms' `ColorDialog` and `FontDialog`, owned by the
  window's handle.

## What WPF does not have, and what stands in

| Contract | In WPF |
|---|---|
| Numeric and domain up-down, date/time pickers with a time or a custom format | `SpinBox`: a text box with up and down buttons, shown to UIA as a Spinner with a Value pattern (a number also RangeValue), its edit and buttons as children. A number or a word is taken when the app reads it, on Enter or when focus leaves, as WinForms' spin boxes; a date and time as soon as it parses |
| Masked text box | `MaskedTextBox`: a text box that keeps the mask `00.00.0000`; a text set from outside is taken when it fits the mask |
| Simple (always open) combo box | a list box |
| Checked list box | a list box whose item template is a check box (the usual WPF build) |
| List view with check boxes and groups | a `ListView` with a `GridView`, a check box column and grouping |
| Icon view | a list box with a wrap panel |
| Virtual list view | a virtualizing `ListView` over a list that makes each of its 100,000 rows when asked |
| Tree with check boxes | a `TreeView` whose item template is a check box; the lazy node loads on expand |
| Data grid | WPF's `DataGrid`; check box and drop-down cells commit at once |
| Property grid | a property form: folding categories (`Expander`), painted property names (no peer, as a property grid paints them) and one editor per property, named after it; a text value is taken on Enter or when focus leaves |
| Optional date picker (with a check box) | `OptionalDatePicker`: a check box and a `DatePicker`, shown to UIA as one element with Toggle and Value |
| Owner-drawn list | a list box whose item template draws a color swatch |
| Tool bar drop-down button | a button that opens a menu below it |
| Tool bar split button | `SplitButton`: one SplitButton element with Invoke (the button part) and ExpandCollapse (its menu) |
| Self-painted buttons, windowless accessible children | a `FrameworkElement` that paints three buttons (a pane, no children); one whose peer reports three Button children with Invoke |
| Context menu target pane | a `Border` with a Pane peer (`PaneBorder`) and a `ContextMenu` |
| MDI | the window "Documents" shows its two documents side by side (tiled), each in a group box |
| Native Win32 tool bar | left out (WinForms on .NET Framework only) |

## How UIA shows WPF (measured with this fixture)

- **Text children with the parent's name.** Content shown through a template is a `TextBlock`, and
  WPF makes it a control element: a button "OK" has a child Text "OK", a menu item "TIFF" a child
  Text "TIFF", a label "Ready" a child Text "Ready". A check box in an item template gives three
  elements of one name: the list or tree item (named by its data item), the CheckBox and its Text.
- **Menus**: a top-level or submenu item with children has ExpandCollapse only, no Invoke; a leaf
  item has Invoke (a checkable one also Toggle). Submenu items exist in UIA only while their menu is
  open; open menus and context menus are popup windows owned by the main window.
- **Lists**: a `ListView` with a `GridView` shows its rows as DataItem, not ListItem; list boxes are
  virtualizing, so only realized items are children (the list's ItemContainer pattern finds the rest).
- **DataGrid**: column headers are HeaderItem inside a Header; each row (DataItem) starts with its row
  header (a HeaderItem) before the cells, so a row's n-th child is not the n-th column. Rows are
  virtualized. A cell is Custom with Invoke and Value; a check box or button in a cell is a child of it.
- **Combo boxes**: a non-editable ComboBox has Selection and ExpandCollapse, no Value; an editable one
  has Value and its edit `PART_EditableTextBox` as a child.
- **Range controls**: Slider and ProgressBar have RangeValue only (no Value).
- **RichTextBox**: Text pattern only (read, no write).
- **Collapsed elements** are not in the tree; unselected tab pages' content neither.
- **Menus need the mouse.** A WPF menu bar's submenu opens only if the menu can take mouse capture
  (`MenuBase.IsMenuMode`); for a window the mouse is not over, WPF then reads the cursor position
  (`HwndMouseInputProvider.CaptureMouse`), which fails while the workstation is locked. So on a
  locked desktop, ExpandCollapse.Expand on "File" succeeds but the menu reads Collapsed right after,
  and none of its items can be reached (measured 2026-12-15). Context menus and the tool bar's
  drop-downs (popups) open either way.
- **WM_CONTEXTMENU** posted with lParam -1 (the keyboard's menu key) opens the context menu of the
  element with keyboard focus, not of an element a client names: WPF elements have no windows.

## Gaps

`Net10/gaps.json` and `NetFx/gaps.json` list the steps WPF cannot pass and why. What the server
cannot do yet in WPF is not listed there: those steps fail in the matrix.
