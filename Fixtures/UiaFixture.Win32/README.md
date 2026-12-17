# UiaFixture.Win32: the native Win32 fixture

The fake app of the scenario suite (see [`../CONTRACT.md`](../CONTRACT.md)) as a native Win32
program: C++, the plain Windows API and common controls v6, no framework. Every control is a real
Win32 control, so Windows' own UI Automation proxies serve it (FrameworkId `Win32`). Matrix column
`win32-native`, 64-bit.

## Build

Visual Studio 2022 (MSVC v143) and CMake 3.20 or later, from the repository root:

```powershell
cmake -S Fixtures/UiaFixture.Win32 -B Fixtures/UiaFixture.Win32/build -A x64
cmake --build Fixtures/UiaFixture.Win32/build --config Release
pwsh scripts/run-scenarios.ps1 -Framework win32-native
```

The exe lands in `build/Release/UiaFixture.Win32.exe` (static runtime, no redistributable needed);
`build/` is ignored. The suite does not build it.

## What it holds

All four windows of the contract, with the same titles, names, starting values and log lines:

- **settings**: a main window with a native tool bar (one button "Configuration"), the buttons, the
  status label and the fault controls. The Configuration dialog is a real dialog (`#32770`), modal
  through the app's own modal loop (the owner is disabled, as `DialogBox` does), with a tab control
  whose pages are child dialogs (see "Names and ids" for their class), and the nested "New timer
  event" dialog with its `MessageBox`.
- **big**: the same dialog as the main window (modeless).
- **huge**: a list box with `--items` items, a report list view with items/2 rows, a tree view
  (40 levels deep, then 200 siblings, all expanded) and a scrolling panel of 1,500 buttons.
- **controls**: a menu bar (`SetMenu`, with submenus and a checkable item), a tool bar (a check
  button, a whole drop-down button, a split button, a drop-down list and an edit inside it), a
  status bar with a progress bar in its second part, and a tab control with the nine pages:
  - Text: edits (single line, multi-line, password, read-only), a rich edit (`RICHEDIT50W`, "bold"
    in bold), a SysLink, and an edit named only by the label before it.
  - Choices: a three-state check box, radio buttons in a group box, combo boxes (drop-down,
    drop-down list, simple), a multi-select list box, a list view with check boxes as the checked
    list, edits with up-down buddies as the domain and decimal spin boxes (the app maps the arrows to
    words and to steps of 1.00), a track bar, a progress bar, "Log values".
  - Dates: date/time pickers (short date, long date, time with spin buttons, a custom format,
    `DTS_SHOWNONE` unticked) and a month calendar.
  - Lists: a report list view with check boxes and groups (200 rows), an icon view, an owner-data
    list view of 100,000 rows (`LVS_OWNERDATA`), a tree view with check boxes and a lazily loaded
    node (`TVN_ITEMEXPANDING`).
  - Grid: a report list view as the table (500 rows), sorted by a header click
    (`LVN_COLUMNCLICK`), with in-place editing the way native apps do it: a click on an Enabled cell
    switches it, a click on an Action cell runs it, a double click on a Name or Value cell opens an
    edit over it and on a Mode cell a drop-down list (Enter or leaving it commits).
  - Properties: a note only (no property grid in Win32).
  - Scrolling: a scrolling panel with 59 buttons and "Far button" out of view.
  - Odd: an owner-drawn list box (`LBS_OWNERDRAWFIXED | LBS_HASSTRINGS`), three self-painted buttons
    with no accessibility, a window whose own `IAccessible` reports three windowless buttons, an
    icon-only button (`BS_ICON`), two buttons "Apply", a disabled, a hidden and a mnemonic button.
  - Windows: a modeless owned dialog, a real MDI frame (`MDICLIENT`) with two documents,
    `MessageBox`, `ChooseColor`, `ChooseFont`, and a pane whose `WM_CONTEXTMENU` opens a
    `TrackPopupMenu` menu.

Options: `--tabs`, `--per-tab`, `--auto-open`, `--busy` (a thread timer that sleeps on the UI
thread, so it also runs inside modal loops, message boxes and menus), `--items`, `--churn-ms`, and
the accessibility faults, each an `IAccessible` of the app's own that answers `WM_GETOBJECT` for
one window: `--hang-ms` (a label's name blocks the UI thread), `--throw` (a label's name,
description and children fail with `E_FAIL`), `--cycle` (a pane whose child has the pane as its
child), `--slow-ms` (labels, buttons and check boxes of the settings and big windows answer every
call late; that wrapper delegates to Windows' own MSAA object, so those controls are served by
UIA's MSAA proxy instead of its Win32 proxies while the option is on).

## Names and ids

- **Automation ids** are the numeric control ids, as Win32 has them; `fixture.json` maps every
  contract id to its number (`"singleLine": "1001"`, `"okButton": "1"`). The generated ids are
  mapped for the default `--tabs 20 --per-tab 12` (`p{pp}r{rr}label` = 10000 + 200 p + 2 r, the
  control one more; `page{pp}` = 300 + p) and for the 1,500 buttons of "huge" (`button{nnnn}` =
  2000 + n). OK and Cancel are `1` and `2` (IDOK, IDCANCEL) in every dialog.
- Items of a popup menu show their command id (`menuNew` = 701, `contextReset` = 711,
  `exportTiff` = 713, ...); the menu bar itself is `MenuBar` (`mainMenu`).
- **Not mapped**, because UIA shows no automation id for them: tool bar buttons (`configButton`,
  `toolRefresh`, `toolPin`, `toolExport`, `toolRecord`), the menu bar's items (`fileMenu`,
  `viewMenu`), the status bar's text part (`statusText`) and tab items. Not verified, so not mapped:
  the items that open a submenu (`menuRecent`, `menuZoom`; they carry ids 732 and 733), because a
  native menu cannot be opened through UIA while the app is in the background.
- **Names** come the Win32 way: an edit, combo box, list, list view, tree, track bar, progress bar
  or date/time picker takes the text of the static label right before it in z-order; a button or
  check box its own text. Where the contract names a control otherwise, the fixture sets the name
  by Dynamic Annotation (`IAccPropServices::SetHwndPropStr`, `PROPID_ACC_NAME`), which UIA's Win32
  proxies honor:
  - the Configuration dialog's rows ("Mode 2 (General)": the label reads "Mode 2"; the check
    box's text is "Enable option 1", the button's "Apply 12"), its pages, "Timer events";
  - the timer dialog's "Duration", "Duration unit", "Repeat", "Repeat unit" (no label of their own);
  - lists without a label: "Huge list", "Huge view", "Deep tree", "Button panel", "Cameras",
    "Icons", "Virtual rows", "Channels", "Items", "Scrolling panel", "Churn panel", "Document text";
  - "Palette" and "Search" in the tool bar, "Three-state" (its text reads "Use reference"),
    "Calendar" (UIA names a month calendar "Calendar control", localized, not after its label),
    "Context menu target", and the Windows page's buttons, named after their rows ("Modeless",
    "MDI", ...) while their text reads "Open tool window", ...;
  - not annotated, as the contract asks: the serial number edit (named by its label "Serial
    number:"), "Log values", the two "Apply" buttons and the icon-only button.
- Tab pages are dialogs of a window class of their own (`UiaFixturePage`, `DefDlgProc`), not
  `#32770`: UIA leaves a child `#32770` dialog out of its control view and lifts its controls into
  the tab control, so a page would never show as `Pane "Page 20"`.

## How UI Automation shows these controls (measured, Windows 11, German UI)

- A tool bar button without an image (`I_IMAGENONE`, text only) is a `MenuItem`; with an image it
  is a `Button`, so every tool bar button here has a stock image beside its text. A check button is
  a `CheckBox`, a `BTNS_DROPDOWN` button a `SplitButton` without ExpandCollapse. Tool bar buttons
  have no automation id.
- Invoke on a check button sends the command (`WM_COMMAND`) without changing its checked state; on a
  `BTNS_WHOLEDROPDOWN` button it sends `WM_COMMAND` too, not the `TBN_DROPDOWN` a click sends.
- The menu bar is `MenuBar` (automation id `MenuBar`, named "Anwendungsmenü"); its items offer
  only ExpandCollapse, whose Expand fails in a window without the foreground. Items of a popup
  menu carry their command id as automation id; their Invoke is a real mouse click (the input guard
  saw two injected moves and a left click) or, in another run, did nothing. Posted `WM_KEYDOWN`
  (Down, Enter) to the menu window (`#32768`) choose an item without any input.
- A multi-line edit is a `Document`, not an `Edit`; `WM_SETTEXT` (ValuePattern) sends it no
  `EN_CHANGE`.
- A SysLink is a `Pane` named after its text, with a `Hyperlink` child of the same name. Invoke on
  the `Hyperlink` is a real mouse click (two injected moves and a left click).
- A date/time picker is a `Pane` without ValuePattern; its MSAA value is the shown text, and with a
  label before it the label is its name. A month calendar shows day cells (`DataItem` with Invoke),
  but that Invoke selects nothing; Legacy SetValue is not implemented.
- A report list view shows each row's first cell as a `Text` child named like the row (so the
  checked list is a list view in list mode); column headers are `HeaderItem`, whose Invoke fails in
  a window without the foreground; cells have no patterns but LegacyIAccessible.
- A progress bar or track bar shows no value in the server's element listing (no ValuePattern).
- Invoke on a button does not wait for the click's handler: it returned after about 1 s when the
  click opened a modal dialog and after about 6 s when the click blocked the UI thread for 15 s.

## Without activation

With `--no-activate` the windows are shown with `SW_SHOWNOACTIVATE` and the app's dialogs run its
own modal loop (a dialog shown by `DialogBox` activates itself). The system's own dialogs
(`MessageBox`, `ChooseColor`, `ChooseFont`) and the dialog manager would still activate their
windows: a thread-local `WH_CBT` hook refuses every activation (`HCBT_ACTIVATE`) that is not a
person's click while another program has the foreground, and logs the first refusal per window as
`activation-blocked <class> "<title>"`. Measured: UIA's Invoke on a native button activates the
button's window (the button takes the focus on its posted click); the hook refuses it and the
click still reaches the app.

## Window states

`--minimized`: each top-level window with a caption is shown minimized, without activation.
`--cloaked`: each top-level window is cloaked by DWM from its creation on, so it is laid out but never visible.
`--desktop <guid>`: each top-level window with a caption is moved to that virtual desktop when it shows.
A WinEvent hook on the UI thread (`Fixtures/Shared/target_state.h`) catches the app's own dialogs and the system's message boxes too.

## What it leaves out

- The masked text box (Win32 has none): the row is missing; `gaps.json` lists the step.
- The property grid (Win32 has none): the Properties page holds a note; `gaps.json` lists the steps.
- The WinForms-only native tool bar button of the settings window (`native-toolbar`): this whole
  app is native.
