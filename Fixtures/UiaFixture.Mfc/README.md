# UiaFixture.Mfc: the fixture app in MFC

The fake app of the scenario suite (see `../CONTRACT.md`) written in C++ with MFC, using the MFC
feature pack (the `CMFC*` classes, self-drawn and accessible through MFC's own `IAccessible`
support) wherever the contract has an element of that kind. Key `mfc`, matrix order 41.

MFC is linked statically (Unicode, x64, static C runtime): the program needs no MFC DLL.

## Build

Visual Studio 2022 with the "C++ MFC for latest build tools" component, and CMake 3.20 or later:

```powershell
cmake -S Fixtures/UiaFixture.Mfc -B Fixtures/UiaFixture.Mfc/obj -G "Visual Studio 17 2022" -A x64
cmake --build Fixtures/UiaFixture.Mfc/obj --config Release
```

The program lands in `bin/Release/UiaFixture.Mfc.exe`, where `fixture.json` looks for it (`obj/` and
`bin/` are ignored). Build `--config Debug` too if the suite runs in Debug.

`CMAKE_MFC_FLAG` is not used: it makes MSBuild insist on the regular MFC libraries (MSB8041) and,
with Spectre mitigation on, on the Spectre-mitigated C runtime as well (MSB8040). Some installs carry
MFC only Spectre-mitigated, so `CMakeLists.txt` finds the
folder that has `uafxcw.lib` (regular, else `spectre`) and links from there; `afx.h` names the library.
The VS 2022 generator matters on a machine that also has a newer preview Visual Studio: CMake defaults to that one.

## Windows and the MFC classes in them

| Contract | MFC |
|---|---|
| main windows | `CFrameWndEx` (settings, controls), `CFrameWnd` (huge), a modeless `CMFCPropertySheet` (big) |
| tool bars `mainToolbar`, `mainTools` | `CMFCToolBar` with text buttons (`CMFCToolBarButton`), a drop-down and a split button (`CMFCToolBarMenuButton`), a combo box (`CMFCToolBarComboBoxButton`), an edit box (`CMFCToolBarEditBoxButton`) |
| menu bar `mainMenu` | `CMFCMenuBar` (menus open as `CMFCPopupMenu` windows) |
| status bar `statusBar` | `CMFCStatusBar`: the message pane (`ID_SEPARATOR`) holds the status text, a pane progress bar the 40 % |
| Configuration dialog, `settingsTabs` | `CMFCPropertySheet` in its tabs look (a Win32 tab control), one `CMFCPropertyPage` per page, all made with the sheet (`PSP_PREMATURE`) |
| controls window's tabs `kinds` | `CMFCTabCtrl` (self-drawn) |
| masked box | `CMFCMaskedEdit` (`DD DD DDDD` over `__.__.____`) |
| spin boxes | an edit box with `CMFCSpinButtonCtrl` arrows at its right (the edit box carries the id and the name) |
| details lists `hugeView`, `detailsView`; the grid | `CMFCListCtrl` (its header is a self-drawn `CMFCHeaderCtrl`) |
| property grid `properties` | `CMFCPropertyGridCtrl` (Name, Emissivity, Enabled, Mode; Color as `CMFCPropertyGridColorProperty`, Started as text) |
| icon-only button `iconButton` | `CMFCButton` with an image |
| context menu of `contextTarget` | `CContextMenuManager::ShowPopupMenu`, a `CMFCPopupMenu` |
| "Documents" | `CMDIFrameWnd` with two `CMDIChildWnd` documents |
| checked list | `CCheckListBox` |
| everything else | plain wrappers: `CEdit`, `CRichEditCtrl` (RICHEDIT50W), `CLinkCtrl`, `CButton`, `CComboBox`, `CListBox`, `CListCtrl` (icon view, the 100,000-row `LVS_OWNERDATA` list, which answers `LVN_ODFINDITEM`), `CTreeCtrl`, `CDateTimeCtrl`, `CMonthCalCtrl`, `CSliderCtrl`, `CProgressCtrl`; the system message box, `CColorDialog` and `CFontDialog` (the system dialogs) |

**Tabs.** The Configuration dialog is a property sheet, as an MFC app's settings dialog is: its tab
control is Windows' own (served by Windows' UIA proxy, like the WinForms fixtures on .NET Framework).
The controls window uses the feature pack's `CMFCTabCtrl`, so the suite meets that one as well.

**Data grid.** MFC has none. "Items" is a report-mode `CMFCListCtrl` with in-place editing, as MFC
apps build one: a click on a Name or Value cell opens an edit box over it, on a Mode cell a drop-down
list (Enter or leaving it commits, Escape cancels); a click on Enabled toggles it (shown as
True/False), on Action ("Run") runs the row; a header click sorts (`CMFCListCtrl::Sort`).

**Names.** A control whose name is not its own text is named through Dynamic Annotation
(`IAccPropServices::SetHwndPropStr`, `PROPID_ACC_NAME`), the Win32 way. The serial number box has no
name of its own: UIA takes it from the label before it. The sheet's Cancel button is relabeled
"Cancel" (comctl32 labels it in the system's language, "Abbrechen" on a German PC).

## Automation ids

An MFC control's UIA AutomationId is its control id, so `fixture.json` maps every contract id to a
number (`src/Ids.h` is the source). The Configuration dialog's rows follow a formula: page `p` is
`5000 + p`, row `r`'s label `10000 + 100 p + 2 r` and control one more; the map lists the default 20
pages of 12 rows. The sheet's tab control is comctl32's `0x3020` (12320), OK `1`, Cancel `2`.

Windowless items have no automation id in UIA: tool bar buttons, menu items, status bar panes and
`CMFCTabCtrl` tabs are MSAA children of their bar. `configButton`, `fileMenu`, `menuNew`, `menuOpen`,
`menuRecent`, `recentA`, `recentB`, `menuExit`, `viewMenu`, `menuGrid`, `menuZoom`, `toolRefresh`,
`toolPin`, `toolExport`, `exportCsv`, `exportTiff`, `toolRecord`, `record10`, `record60`, `statusText`,
`statusProgress`, `contextCopy` and `contextReset` are therefore not in the map (their command ids
are in `src/Ids.h`).

## Options

All of the contract's: `--tabs`, `--per-tab`, `--auto-open`, `--busy W/P` (a thread timer, so it ticks
inside modal dialogs and message boxes), `--items`, `--churn-ms`, and the accessibility faults, which
MFC's `IAccessible` support (`CWnd::EnableActiveAccessibility` and overriding `get_accName` and the
rest) makes easy:

- `--slow-ms`: the labels, buttons and check boxes of the settings, big and huge windows serve their
  own accessible object, every call `--slow-ms` late (without the option they are plain controls,
  served by Windows' proxies).
- `--hang-ms`: "Frozen label" sleeps in `get_accName` and logs `frozen-name-read`.
- `--throw`: "Broken label" fails `get_accName`, `get_accDescription` and its children with `E_FAIL`
  (C++ has no exception to throw across COM; a failed call is what a client sees).
- `--cycle`: "Cyclic pane" has one child object, "Loop item", whose child is the pane again.

## Window states

`--minimized`: each top-level window with a caption is shown minimized, without activation.
`--cloaked`: each top-level window is cloaked by DWM from its creation on, so it is laid out but never visible.
`--desktop <guid>`: each top-level window with a caption is moved to that virtual desktop when it shows.
A WinEvent hook on the UI thread (`Fixtures/Shared/target_state.h`) catches the app's own dialogs and the system's message boxes too.

## Not taking the foreground

With `--no-activate` every window shows with `SW_SHOWNOACTIVATE`, dialogs return FALSE from
`OnInitDialog` (no focus moves) and show themselves without activation; the property sheet's
template loses `WS_VISIBLE` (a callback) so comctl32 does not show and activate it. Behind that, a
thread CBT hook refuses any activation of the app's windows that could take the foreground from
another program (`AllowSetForegroundWindow` tells whether the process may set it); such refusals are
logged as `guard refused an activation of <class> <title>`, with a dialog's text after it. The system message box, color and font dialogs are
covered by the hook. No input is ever injected.

The feature pack keeps tool bar and window placement state in the registry; this app overrides
`CWinAppEx::LoadState`, `SaveState` and the placement calls, so it reads and writes none.

## What it leaves out, and what UIA cannot reach

Nothing of the contract is left out. What UI Automation cannot reach in MFC (measured) is in
`gaps.json`: the property grid's rows (`CMFCPropertyGridCtrl` reports no accessible children), the
status bar's progress pane (`CMFCStatusBar` reports no children; its name is the message pane's text),
and the tool bar's combo box (in the feature pack's flat look its combo box window stays hidden; UIA
sees only the tool bar's MSAA child "Palette").

Other MFC behavior worth knowing when reading the matrix:

- Feature-pack bars are served through MFC's `IAccessible` (UIA's MSAA proxy, framework id Win32):
  tool bar and menu items are windowless children of their bar. Their default action runs the command
  inside the UIA call (`CMFCToolBar::accDoDefaultAction` sends `WM_COMMAND`), so a button that opens a
  modal dialog holds the call, and a menu item's command leaves its menu open.
- An open `CMFCPopupMenu` shows its items twice (the popup and its menu bar child both report them),
  and UIA lists the popup under the frame as well; the menu bar reports no items while a menu is open.
- `CMFCTabCtrl` tabs offer SelectionItem, but `accSelect` is not implemented (the select fails), and
  `CMFCBaseTabCtrl::accDoDefaultAction` ("Switch") is off by one in MFC's source: child 1 activates
  the second tab, and the last tab cannot be reached.
- A property sheet's page is a child dialog that UIA's tab control proxy keeps out of the control view
  (it hangs under the selected tab item, `IsControlElement` false): its controls show, its pane does not.
- A context menu shown with `bOwnMessage` sends a click's command to its pane, but the menu's default
  action sends it to the frame; the frame handles `ID_CONTEXT_COPY` and `ID_CONTEXT_RESET`.

## Diagnostics

`UIAFIXTURE_MFC_KINDS=win32` in the environment builds the controls window's pages under a Win32 tab
control (`CTabCtrl`) instead of the `CMFCTabCtrl`, to reach the pages while a `CMFCTabCtrl` tab cannot
be selected through UI Automation. The suite does not set it.
