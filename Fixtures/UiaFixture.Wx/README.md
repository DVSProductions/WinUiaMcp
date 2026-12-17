# UiaFixture.Wx: the fixture app in wxWidgets

The scenario suite's fake app (see `Fixtures/CONTRACT.md`) built with **wxWidgets 3.3.3** (wxMSW,
C++, 64-bit), matrix column `wxwidgets`. It shows the four windows of the contract (`settings`,
`big`, `huge`, `controls`) with wx's own controls: wx's generic, self-drawn controls wherever the
contract has an element of that kind, and wx's wrappers of the native controls elsewhere.

## Build

wxWidgets comes from vcpkg in manifest mode (`vcpkg.json`, triplet `x64-windows`, the baseline pinned
in `vcpkg.json`). Everything vcpkg builds stays in this folder (`build/vcpkg_installed`, `.vcpkg/`),
both are ignored by git.

```powershell
pwsh Fixtures/UiaFixture.Wx/build.ps1
```

The script finds vcpkg in this order: `-VcpkgRoot <folder>`, the `VCPKG_ROOT` environment variable,
then the vcpkg of any Visual Studio 2022 edition that has the "vcpkg package manager" component
(found with `vswhere.exe`). It then runs, from this folder:

```powershell
$here = (Get-Location).Path -replace '\\', '/'
$env:VCPKG_BINARY_SOURCES = "clear;files,$here/.vcpkg/cache,readwrite"
cmake -S . -B build -G "Visual Studio 17 2022" -A x64 `
  -DCMAKE_TOOLCHAIN_FILE="<vcpkg>/scripts/buildsystems/vcpkg.cmake" -DVCPKG_TARGET_TRIPLET=x64-windows `
  "-DVCPKG_INSTALL_OPTIONS=--x-buildtrees-root=$here/.vcpkg/bt;--x-packages-root=$here/.vcpkg/pk;--downloads-root=$here/.vcpkg/dl"
cmake --build build --config Release
```

The first configure builds wxWidgets and its libraries (about 4 minutes, debug and
release); later ones take seconds. The program is `build/Release/UiaFixtureWx.exe`, with the wx and
image library DLLs copied next to it by vcpkg's app-local step. `fixture.json` points at it.

`UiaFixtureWx.exe --print-ids <file>` writes the `ids` map of `fixture.json` (generated from
`src/ids.h`); run it again and paste the result after changing an id.

## Ids

Native wx controls carry their window id as UIA AutomationId, so every control has a fixed id
(`src/ids.h`) and `fixture.json` maps each contract id to its number, e.g. `"singleLine": "3301"`.
The configuration dialog's rows are numbered `10000 + page * 100 + row * 2` (label) and `+ 1`
(control), for the default 20 pages of 12 rows. Menu items carry their command id.

## Which wx control for what

| Contract element | wx control | native or generic |
|---|---|---|
| tool bar (`settings`) | `wxToolBar` (frame tool bar), a text button with a blank icon | native `ToolbarWindow32` |
| tool bar (`controls`), drop-down and split buttons | `wxAuiToolBar`, drop-down tools; Palette and Search are a `wxChoice` and a `wxTextCtrl` on it | generic, self-drawn |
| menu bar, submenus, check item | `wxMenuBar`, `wxMenu` | native |
| status bar, progress in it | `wxStatusBar` (two fields), `wxGauge` in the second | native |
| tab controls | `wxNotebook` | native tab control, wx's own window class `_wx_SysTabCtl32` |
| check box, three-state, radio buttons, group | `wxCheckBox` (`wxCHK_3STATE`), `wxRadioButton`, `wxStaticBox` | native |
| drop-down list, editable and simple combo | `wxChoice`, `wxComboBox` (`wxCB_DROPDOWN`, `wxCB_SIMPLE`) | native |
| list box, multi-select list, checked list | `wxListBox`, `wxListBox` (`wxLB_EXTENDED`), `wxCheckListBox` | native (the checked list owner-drawn by wx) |
| spin box, decimal spin box | `wxSpinCtrl`, `wxSpinCtrlDouble` | native edit and up-down; generic composite |
| spin box of words (`domainUpDown`) | a `wxTextCtrl` with a `wxSpinButton` beside it (wx has none) | native |
| masked date | a `wxTextCtrl` that takes digits only and adds the dots (wx has no masked box) | native edit |
| text boxes, password, read only | `wxTextCtrl` (`wxTE_MULTILINE`, `wxTE_PASSWORD`, `wxTE_READONLY`) | native |
| rich text | `wxRichTextCtrl` | generic, self-drawn |
| link | `wxHyperlinkCtrl` | native `SysLink` |
| slider, progress bar | `wxSlider`, `wxGauge` | native |
| date/time pickers | `wxDatePickerCtrl` and `wxTimePickerCtrl` with the picker's own format (`DTM_SETFORMAT`) | native `SysDateTimePick32` |
| month calendar | `wxCalendarCtrl` | native month calendar, class `_wx_SysMonthCtl32` |
| details list with check boxes (`detailsView`) | `wxDataViewListCtrl`, a toggle column first | generic, self-drawn |
| icon view | `wxListCtrl` (`wxLC_ICON`) | native list view |
| virtual list (100,000 rows) | `wxDataViewCtrl` over a `wxDataViewVirtualListModel` | generic, self-drawn |
| tree with check boxes, lazy node | `wxTreeListCtrl` (`wxTL_CHECKBOX`), loaded on `wxEVT_TREELIST_ITEM_EXPANDING` | generic (a `wxDataViewCtrl` inside) |
| huge list, huge table, deep tree | `wxListBox`, `wxListCtrl` (`wxLC_REPORT`), `wxTreeCtrl` | native |
| data grid | `wxGrid`: bool, choice and a painted "Run" column | generic, self-drawn |
| property grid | `wxPropertyGrid` | generic, self-drawn |
| scrolling panels | `wxScrolledWindow` | generic window, native buttons in it |
| owner-drawn list | `wxVListBox` | generic, self-drawn |
| painted buttons, virtual buttons | a `wxWindow` that paints; a `wxWindow` whose `wxAccessible` reports three buttons | generic |
| tool window, documents | `wxFrame` (`wxFRAME_FLOAT_ON_PARENT`), `wxMDIParentFrame` with two `wxMDIChildFrame` | native MDI |
| message box, color and font dialogs | `wxMessageBox` (a task dialog), `wxColourDialog`, `wxFontDialog` | system dialogs |
| context menu | `PopupMenu` on `wxEVT_CONTEXT_MENU` | native menu |

Accessible names are set the wx way: a `wxAccessible` on the control (`FxAccessible` in
`src/main.cpp`), which wraps the accessible object wx gives the control itself (check boxes, radio
buttons, check lists, rich text) so only the name changes. A `wxGrid` and a `wxDataViewCtrl` take
their name from the window name (`SetName`), as their own accessible objects do; panes are named by
their window text. The serial number box has no name of its own: UIA takes it from its label.

## Options

`--tabs`, `--per-tab`, `--auto-open`, `--busy` (a `wxTimer` that sleeps on the UI thread, also in
modal loops), `--items`, and the fault options through `wxAccessible` (wxWidgets is built with
`wxUSE_ACCESSIBILITY`): `--slow-ms` (labels, buttons and check boxes answer late), `--hang-ms`
(the "Frozen label" sleeps in its name), `--throw` (the "Broken label" fails its name, description
and children with `E_FAIL`, what a throwing accessible object gives its caller), `--cycle` (an
accessible child that has the pane as its child) and `--churn-ms`.

`--no-activate`: main windows and the tool window show with `ShowWithoutActivating`; the fixture's
dialogs (`FxDialog`) are modal without activation (what `wxDialog::Show` does, with `SW_SHOWNA`).
The system dialogs (message boxes, color, font) are Windows' own, as in the WinForms fixture. wx's
own error and assert messages go to the `--out` log (`wx-log`, `wx-assert`) instead of a message box.

## Window states

`--minimized`: each top-level window with a caption is shown minimized, without activation.
`--cloaked`: each top-level window is cloaked by DWM from its creation on, so it is laid out but never visible.
`--desktop <guid>`: each top-level window with a caption is moved to that virtual desktop when it shows.
A WinEvent hook on the UI thread (`Fixtures/Shared/target_state.h`) catches the app's own dialogs and the system's message boxes too.

## What it leaves out or does differently

- The details list has no groups: wx's generic list has none, and a tree model would make it an
  outline. No step uses them.
- The spin box of words and the masked date are the nearest wx has (see the table).
- The link has no accessible name of its own: a `wxAccessible` on the native link (`SysLink`) makes
  UIA serve it through the MSAA proxy, which drops its Hyperlink child.
- MDI documents are shown with `ShowWithoutActivating` under `--no-activate`
  (`wxMDIChildFrame::Show` calls `BringWindowToTop`, which activates the frame).
- Closing the main window (`WM_CLOSE`) ends an open menu (`EndMenu`) and the fixture's own modal
  dialogs first, then closes once their loops have returned (wx vetoes a close while a modal dialog
  is open).
- `UIAFIXTURE_WX_NATIVE_TABS=1` in the environment makes both notebooks use the native class
  `SysTabControl32` instead of wx's `_wx_SysTabCtl32` (`wxFULL_REPAINT_ON_RESIZE`, set before
  `Create`, which reads it too early otherwise): a diagnostic switch to measure the pages behind the
  tabs with a server that switches only `SysTabControl32`, not what a wx app shows.

## What UI Automation shows of wx (measured on Windows 11, wx 3.3.3)

- A `wxAccessible` on a native control makes UIA serve that window through its MSAA proxy for some
  classes: a combo box loses ExpandCollapse and its items, a slider its RangeValue, and the named
  month calendar is an empty pane. Edit, list box, list view, check box and button keep working.
- `wxSpinCtrl` is two windows: the id and the name are on the up-down control (`msctls_updown32`),
  the edit beside it has no id; `wxSpinCtrlDouble` is a generic pane with an unnamed edit and an
  up-down inside, and takes typed text only when it loses focus or gets Enter.
- `wxChoice` and `wxComboBox` report a selection on `CBN_SELENDOK`, not on `CBN_SELCHANGE`.
- A text-only `wxToolBar` (`wxTB_NOICONS`) shows its buttons as MenuItem; with an icon they are
  Buttons. `wxAuiToolBar` shows only its child controls, none of its tools.
- `wxDataViewCtrl` (and so `wxDataViewListCtrl`, `wxTreeListCtrl`) has wx's own accessible object:
  rows are ListItem or TreeItem with SelectionItem and Invoke, named by the first text column; check
  box columns are left out (no Toggle), a selection made through it sends no
  `wxEVT_DATAVIEW_SELECTION_CHANGED`, and `wxTreeListCtrl` items are named with their check state
  ("Sensors unchecked"). The virtual list reports all 100,000 rows as children.
- `wxGrid` has wx's own accessible object: a Table whose children are all cells, headers included
  (named "Column Value Header", "Row 3, Column Value: 30"), no Grid or Table pattern.
- `wxCheckListBox`'s own accessible object reports no children: its items are not in the tree.
- `wxRichTextCtrl`, `wxPropertyGrid`, `wxVListBox` and the AUI tool bar: the rich text is an Edit
  whose value can be read but not set; the others are empty panes.
- In a window shown without activation, the first `BM_CLICK` on the control wx gives the focus to
  on activation (the first button of the settings window) is lost: the click's own `SetFocus`
  activates the window, wx moves the focus to that control, and the button cancels its click on the
  focus change. Later clicks work.
