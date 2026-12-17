# UiaFixture.Qt: the fixture app in Qt 6 (PySide6)

The scenario suite's fake app (see `Fixtures/CONTRACT.md`) built with Qt 6 Widgets through Qt for
Python (PySide6). Qt serves UI Automation itself, through its own UIA backend in the Windows
platform plugin, the same backend a C++ Qt Widgets app uses (common in industrial and instrument
software). Matrix key: `qt6-pyside`.

## Install and run

Nothing is built. Qt comes from pip, for the user only:

```powershell
python -m pip install --user PySide6        # Python 3.13; measured with PySide6 6.12.1
python -I Fixtures/UiaFixture.Qt/fixture.py controls --out fixture.log --no-activate
pwsh scripts/run-scenarios.ps1 -Framework qt6-pyside
```

`-I` keeps the current folder and the environment out of the interpreter; `fixture.py` then adds
its own folder and the user's site-packages (where pip put PySide6), nothing else. No bytecode is
written into the folder.

## Files

- `fixture.py`: the entry point (command line, start, the main window, exit).
- `common.py`: options, the event log, `--busy`, the accessibility factory and the fault controls.
- `forms.py`: the `settings`, `big` and `huge` windows, the Configuration dialog and the "New timer
  event" dialog.
- `controls.py`: the `controls` window.
- `target_state.py`: `--minimized`, `--cloaked` and `--desktop`.

## How ids and names reach UIA

- **AutomationId** is the widget's `accessibleIdentifier` (Qt 6.9 and later). Without one, Qt builds
  the id from the `objectName` of the element and of every accessible ancestor, joined by dots, with
  the class name standing in for an unnamed object (`QApplication.controlsForm.mainMenu.fileMenu`).
  So `objectName` alone does not give the contract's ids; the fixture sets both (`common.ident`).
- **Name** is `setAccessibleName`. An unnamed field takes its name from the label whose buddy it is
  (`QLabel.setBuddy`), with the `&` removed: that is how `serialNumber` gets "Serial number:".
  Buttons, check boxes and labels are named by their text, mnemonics removed.
- Elements without a widget of their own (menu items, tab items, list, tree and table cells) carry
  no id of their own: Qt gives them their owner's chain (every tab item of a tab bar shares
  `...kinds.qt_tabwidget_tabbar`; menu items get `QApplication.controlsForm.mainMenu.fileMenu`).
  The suite addresses those by name.
- Every Qt element offers Invoke and Value, whether it does anything with them or not.
- A plain `QWidget` is an unnamed `Group`. The Configuration dialog's tab pages are a `QWidget`
  subclass that an accessibility factory (`QAccessible.installFactory`) shows as a `Pane` named by
  its title, like the tab pages of the other frameworks.

## How UIA shows Qt (measured with Qt 6.12.1)

- **Every element offers Invoke and Value**, also where pressing does nothing (labels, groups, item
  view cells, a `QLabel` link).
- **Presses**: a `QPushButton`'s Invoke clicks later (`animateClick`), so the UIA call returns at
  once even when the click opens a modal dialog. A `QToolButton`'s Invoke clicks inside the call:
  a tool bar button that opens a modal dialog holds the call, and the app answers no UIA call until
  the dialog closes (the same trap as a WinForms button, in Qt).
- **Item views** (lists, trees, tables): only the rows in view are children; rows scrolled away
  are not in the tree at all. Trees and tables offer GridPattern, whose `GetItem(row, column)`
  reaches every row (tested to row 99,999 of the virtual list); lists (`QListView`) offer no Grid,
  ItemContainer or Scroll pattern. Rows are not elements: a tree's or table's cells are direct
  children of the view, after its header cells (and, in a table, a row header per row). A cell's
  text is its Name; its Value reads empty. ValuePattern.SetValue on an editable cell sets its data
  (`setData`), past any delegate.
- **Toggle on a checkable item** (list, tree or table cell) selects the item instead of ticking it.
- **ExpandCollapse on a tree item** does nothing (it stays collapsed, `itemExpanded` is not
  emitted).
- **SelectionItem** on an item changes the view's selection, not its current item.
- **Combo boxes** (not editable): ValuePattern.SetValue is ignored; Expand opens the drop-down as a
  separate top-level popup window (class `Qt6121QWindowPopupDropShadowSaveBits`, title "python"),
  whose items can be selected but the choice is not taken (no Invoke either). An editable combo box
  takes a value.
- **Spin boxes and date/time edits**: ValuePattern.SetValue takes only a number (it is converted
  and set as the range value); a word (the domain spin box) or a date is ignored. The value reads
  back as shown, in the system's culture ("45,00").
- **Menus**: a menu bar item's Invoke does nothing; its ExpandCollapse opens the menu, a popup
  window whose items Invoke runs. A `QToolButton` drop-down (InstantPopup) opens on Invoke; a split
  button (MenuButtonPopup) offers no way to its menu (Invoke runs the button, no ExpandCollapse).
- **Table header cells** offer no Invoke (Value and SelectionItem only): a sort cannot be asked for.
- **Context menus**: a Qt widget has no window of its own, so a WM_CONTEXTMENU goes to the
  top-level window. With lParam -1 (the menu key) Qt hands the request to the window's focus
  widget, not to the element; a posted one opened no menu on the context menu target (measured).
- **Modal dialogs** disable their owner window, as in Win32.
- **Windows** are class `Qt6121QWindowIcon` (Qt's version in the name); `QMessageBox`,
  `QColorDialog` and `QFontDialog` are such Qt windows, not `#32770` dialogs.

## Options

`--tabs`, `--per-tab`, `--auto-open`, `--busy W/P` (a `QTimer` that sleeps on the UI thread; it
ticks inside modal dialogs too), `--churn-ms`, `--items`, and three that need accessibility
interfaces written in Python (`QAccessibleWidget` and `QAccessibleInterface` subclasses through the
factory):

- `--slow-ms N`: the labels, buttons and check boxes of the fixture answer every accessibility call
  N ms late (role, name, state, bounds, children, actions); press and toggle do what Qt's own do.
- `--hang-ms N`: "Frozen label" sleeps N ms on the UI thread whenever its name is read and logs
  `frozen-name-read`.
- `--cycle`: "Cyclic pane" has one child, "Loop item", whose child is the pane again.

`--throw` is left out: Qt's accessibility API is C++ without an error channel. A Python exception
in an interface method is caught by Qt for Python and an empty value returned, so the element would
be empty, not throwing.

Three keep every window out of sight (`target_state.py`, the twin of
`Fixtures/Shared/TargetState.cs`): `--minimized` shows each window with a caption minimized without
activation, `--cloaked` cloaks each top-level window from its creation on, and `--desktop <guid>`
moves each window with a caption to that virtual desktop when it shows. A WinEvent hook for the
process's own windows does it, so dialogs and message boxes follow too.

`--no-activate` sets `Qt.WA_ShowWithoutActivating` on every window and dialog (modal dialogs, the
message box, the color and font dialogs, the tool window and the MDI window). Qt then shows them
with `SW_SHOWNOACTIVATE`; menus and drop-downs are popups, which Qt never activates.

WM_CLOSE: a dialog closes as Cancel; the main window logs `exited` and ends the process at once
(`os._exit(0)`). Qt for Python's own teardown can crash once accessibility interfaces written in
Python are in Qt's cache (measured: "Fatal Python error: _PyThreadState_Attach" while the window
closed), so the fixture does not run it.

## What differs from the WinForms fixture

- **Configuration dialog**: a `QDialog`; in `big` the same dialog is the main window. Pickers are
  `QDateTimeEdit` with the format `dd.MM.yyyy HH:mm:ss`, spin boxes `QSpinBox`.
- **Modal dialogs** are `QDialog.exec()`. Qt blocks the owner itself; it does not disable the
  owner's window as Win32 does.
- **Tool bar**: `QToolBar` buttons are `QToolButton`s; Export is a `QToolButton` with a menu in
  `InstantPopup` mode (the drop-down), Record one in `MenuButtonPopup` mode (the split button).
- **Masked box**: a `QLineEdit` with the input mask `99.99.9999` (digits required, literal dots).
- **Rich text**: `QTextEdit`; **multi line**: `QPlainTextEdit`.
- **Link**: a `QLabel` with an `<a href>` link (`linkActivated`). Qt shows UIA only the label
  (Text "Open the manual"), not the link inside it.
- **Simple combo**: Qt has no always-open combo box; the nearest is an always-open list
  (`QListWidget` "Simple combo" with Alpha, Beta, Gamma).
- **Lists log their selection** (`itemSelectionChanged`), not their current item: UIA's
  SelectionItem changes only the selection of a Qt item view.
- **Multi-select list and checked list** are tall enough to show every item: Qt shows UIA only the
  rows in view of a list (as WinForms' shorter lists show all of theirs).
- **Checked list**: a `QListWidget` with checkable items.
- **Domain up-down**: a `QSpinBox` that shows words (High, Medium, Low) instead of numbers.
- **"Log values"** calls `interpretText()` on both spin boxes before it reads them, Qt's way of taking
  typed text when the app looks.
- **Dates**: `QDateEdit` with the system's short and long date formats (German short is
  `dd.MM.yy`), `QTimeEdit` (`HH:mm:ss`, with spin buttons), `QDateTimeEdit` `dd.MM.yyyy HH:mm`. A
  Qt date edit has no check box: the optional date is a check box (`optionalDate`, "Optional date")
  with a date edit beside it (`optionalDateValue`), enabled while ticked. `QCalendarWidget`.
- **Lists**: the details list view is a `QTreeWidget` with columns Serial, Model, Status and
  check boxes; its groups USB and Ethernet are expanded parent rows. Qt has no list view whose rows
  are list items with columns: its rows are tree items. The icon view is a `QListWidget` in icon
  mode. The 100,000-row virtual list is a `QTreeView` over a `QAbstractTableModel` that makes each
  row on demand. The tree with check boxes is a `QTreeWidget`; "Lazy group" is filled on
  `itemExpanded`.
- **Grid**: a `QTableWidget` (500 rows); Enabled is a checkable item, Mode a combo box delegate
  that commits at once, Action a `QPushButton` "Run" set as cell widget (`setCellWidget`) over an
  item "Run". Sorting by a header is on (no column sorted at start; the first click sorts
  ascending).
- **Properties**: Qt has no property grid. The nearest is a two-column tree (`QTreeView` over a
  `QStandardItemModel`: Property, Value) with the categories Camera and Look and the value cells
  editable in place (a text box, a decimal spin box or a drop-down list as the editor); the name
  cells are not editable. A property is two cells, its name cell and its value cell.
- **Scrolling**: a `QScrollArea`. **Odd**: the owner-drawn list is a `QListWidget` with a delegate
  that paints its items; the virtual buttons are a widget whose accessibility factory reports three
  children without objects (Python `QAccessibleInterface` + `QAccessibleActionInterface`; Qt asks
  for the action part through `interface_cast`, which hands back the C++ address of that part, and
  a null `VoidPtr` for every other part: a `None` there made Qt read garbage, and UIA answered
  RPC_E_SERVERFAULT for every pattern's availability).
- **Windows**: the tool window is a non-modal `QDialog`; "Documents" is a `QMainWindow` with a
  `QMdiArea`; the message box is a `QMessageBox` (Qt-drawn, not the system's); the color and font
  dialogs are `QColorDialog` and `QFontDialog`, which Qt draws itself on Windows (there is no
  native color or font dialog in Qt). The color dialog's Red, Green and Blue fields and its OK
  button get the ids `colorRed`, `colorGreen`, `colorBlue`, `colorOk`; `fixture.json` maps the
  system dialog's control ids (706, 707, 708, 1) to them. The context menu is a `QMenu` opened on
  `customContextMenuRequested`.
- **No native Win32 toolbar** (WinForms on .NET Framework only).
