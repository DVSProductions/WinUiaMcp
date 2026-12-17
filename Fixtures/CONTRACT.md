# The fixture contract

Every framework's fake app ("fixture") shows the same windows, with the same names, starting
values and log lines, so that `WinUiaMcp.Scenarios` runs the same scenarios against each and the
matrix gains one column per framework. The WinForms fixture in `Fixtures/Shared` is the reference
implementation: when this file and that code disagree, the code wins. Read it.

## Adding a framework

A framework is one folder under `Fixtures/` (e.g. `Fixtures/UiaFixture.Wpf/`) with:

- **The source** of the app, built by whatever the framework needs.
- **`fixture.json`**, which is how the suite finds it:

  ```json
  {
    "key": "wpf-net10",
    "title": "WPF on .NET 10, 64-bit",
    "command": "bin/{Configuration}/net10.0-windows/UiaFixture.Wpf.exe",
    "args": [],
    "scenarios": ["settings", "big", "huge", "controls"],
    "options": ["--tabs", "--per-tab", "--auto-open", "--busy", "--items"],
    "ids": {},
    "order": 20,
    "build": "dotnet build Fixtures/UiaFixture.Wpf -c Release"
  }
  ```

  - `command` is a path relative to the folder (`{Configuration}` becomes Release or Debug), or a
    program on PATH such as `python`, with `args` before the scenario (`{Folder}` is the fixture
    folder): `"command": "python", "args": ["-I", "{Folder}/fixture.py"]`.
  - `scenarios` lists the windows it has; `options` the options it understands besides `--out` and
    `--no-activate`. A scenario or option it does not list is skipped for it, not failed.
  - `ids` maps the contract's automation ids to the framework's, where they differ. Native Win32, MFC
    and wxWidgets controls carry their numeric control id as UIA automation id:
    `{ "singleLine": "1001", "okButton": "1" }`. Every id this file names must be in the map then.
    The map also translates the button a `message_box` step names: the contract names Win32's ids
    (`"7"` for No), so a message box the framework draws itself maps `"7"` to its No button's label
    or automation id (`{ "7": "No" }` for Qt and Avalonia).
- **`gaps.json`** (optional): this framework's known gaps, steps that cannot pass and why:

  ```json
  [ { "id": "no-mdi", "scenario": "controls-windows", "step": "type in the second document",
      "why": "WPF has no MDI; the documents are two tabs of a window." } ]
  ```

  A listed step is recorded as "gap", not failed. Use it only for what the framework cannot have or
  what UIA cannot reach there (measured), never for a fixture bug.
- **`README.md`**: what it is, how to build it, what it leaves out.

Nothing outside the folder is edited: not the suite, not the server, not the solution file (a .NET
fixture may be built on its own). Build output stays out of git (`bin/`, `obj/` are ignored; add a
`.gitignore` in the folder for anything else).

## Command line

```
<command> [args] <scenario> --out <log file> --no-activate [options]
```

- `scenario`: `settings`, `big`, `huge` or `controls`.
- `--out <file>`: append one line per event, `"<ms since start> <event>"`, UTF-8 (see Log lines).
  Several writes may race: open, append, close per line, retry on a sharing error.
- `--no-activate`: no window of the app takes the foreground, dialogs included (the suite runs next
  to a person at work). Open windows without activating them.
- Options, where the framework can have them (list those you support in `fixture.json`):
  `--tabs N` (default 20), `--per-tab N` (default 12), `--auto-open MS` (the app opens the
  Configuration dialog itself after MS ms), `--busy W/P` (the UI thread sleeps W ms every P ms, on its
  own message loop, also while a modal dialog is open), `--slow-ms N` (labels, buttons and check boxes
  answer every accessibility request N ms late), `--hang-ms N` (one label, "Frozen label", blocks the
  UI thread N ms whenever its accessible name is read, and logs `frozen-name-read`), `--throw` (one
  label, "Broken label", throws from its accessible name and children), `--cycle` (a pane "Cyclic pane"
  whose accessible child has the pane as its child), `--churn-ms N` (a panel "Churn panel" adds a label
  "Churn N" and removes its oldest, keeping 30), `--items N` (the huge list's items, default 10000).
  The fault options need the framework's accessibility hooks; `--busy` needs only a timer.
- Target states, for a fixture that can: `--minimized` (every window with a caption is shown
  minimized, without activation), `--cloaked` (every top-level window is cloaked by DWM from its
  creation on: laid out, never drawn) and `--desktop <guid>` (every window with a caption is moved to
  that virtual desktop as it shows). Dialogs and message boxes follow, so the hook must see the
  process's own windows as they are created and shown (a WinEvent hook for EVENT_OBJECT_CREATE and
  EVENT_OBJECT_SHOW, out of context, on the UI thread). Shared helpers: `Fixtures/Shared/TargetState.cs`
  (C#), `Fixtures/Shared/target_state.h` (C++); the Qt fixture's `target_state.py`. Java Swing has only
  `--minimized` (no window handle without JNA).

On start, log `started <scenario> <key> pid=<pid>`; once the main window is shown,
`shown <window title>`; on exit, `exited`.

## Names

- **Automation id**: the id this file gives in `code` (`singleLine`), set as the element's UIA
  AutomationId (WinForms `Name`, WPF and Avalonia `AutomationProperties.AutomationId`, WinUI the same,
  HTML `id`, Qt `objectName` where Qt maps it, Win32 the control id through `ids`).
- **Name**: the element's UIA Name, exactly as given ("Single line"). For a labelled input it is
  the label text: set it as the accessible name (WPF `AutomationProperties.Name`, HTML `aria-label`,
  Qt `setAccessibleName`) unless this file says the name must come from the label by itself.
- **Window titles**: `UIA Fixture: <scenario> (<key>)` for main windows; dialogs as given.
- Values are logged culture-invariant: numbers with `.`, dates `yyyy-MM-dd HH:mm:ss`, booleans
  `True`/`False`. What the app *shows* follows the system culture (on a German PC: German), as a real
  app's would.

## Window "settings"

The main window, about 640 x 400, at the screen's top left area:

- A **tool bar** (`mainToolbar`) with one text button **"Configuration"** (`configButton`): opens
  the Configuration dialog.
- Button **"Open settings"** (`openSettings`): opens the Configuration dialog from its click handler.
- Button **"Open settings later"** (`openSettingsLater`): starts a 300 ms timer that opens the dialog
  (so no click handler is running when it opens).
- Button **"Freeze UI 15 s"** (`freezeButton`): logs `freeze-start`, blocks the UI thread 15 s, logs
  `freeze-end`.
- Text **"Ready"** (`statusLabel`): after the dialog closes, `Settings closed: OK` or `... Cancel`.
- The fault controls of the options, in a row below.
- WinForms on .NET Framework only: a native Win32 tool bar with "Native toolbar button"
  (`native-toolbar Native toolbar button`). Other frameworks leave it out.

Opening the dialog logs `settings-open <toolbar|button|later|auto>`; it is modal, owned by the main
window, title **"Configuration"**; when it closes, `settings-closed <OK|Cancel>`.

### The Configuration dialog (also window "big")

In scenario `big` the same content is the main window itself (title `UIA Fixture: big (<key>)`, not
modal, with the fault controls on its first page).

- A **tab control** (`settingsTabs`) with `--tabs` pages (`page00`, `page01`, ...). Page titles:
  General, Measure Area, Temperature Profile, Alarms, Process Interface, Snapshots, Text Export,
  Recording, Layout, Extended, then "Page 12", "Page 13", ... (number = position, two digits). The
  page at position min(10, tabs-1) is instead **"Trig. Recording / Snapshots"**.
- Every other page has `--per-tab` rows. Row r (0-based) on page p: a label (`p{pp}r{rr}label`) and
  a control (`p{pp}r{rr}control`, two digits each), kind by r % 6:

  | r % 6 | Label text | Control | Starting value |
  |---|---|---|---|
  | 0 | Option {r+1} | check box "Enable option {r+1}" | off |
  | 1 | Mode {r+1} | drop-down list: Mode A ... Mode E | Mode A |
  | 2 | Value {r+1} | spin box 0..10000 | r |
  | 3 | Name {r+1} | text box | "Text {r+1}" |
  | 4 | Time {r+1} | date/time picker, format `dd.MM.yyyy HH:mm:ss` | now |
  | 5 | Action {r+1} | button "Apply {r+1}" | logs `apply p{pp}r{rr}` |

  Each control's Name is `{Label text} ({Page title})`, e.g. "Mode 2 (General)".
- The **timer page**: text "Time controlled recording / snapshotting events" (`timerTitle`), a list
  **"Timer events"** (`timerEvents`) and buttons **"Add"** (`addEvent`), **"Remove"** (`removeEvent`,
  removes the selected event), **"Remove all"** (`removeAllEvents`).
- Buttons **"OK"** (`okButton`) and **"Cancel"** (`cancelButton`). OK logs
  `settings-ok events=<the events joined by |>`, then `settings-values <id>=<value>;...` for the first
  page's controls (check box `on`/`off`, list: the item, spin box: the number, text box: the text,
  picker: `yyyy-MM-dd HH:mm:ss`; labels and buttons are left out), and closes with OK. Cancel logs
  `settings-cancel` and closes with Cancel. Enter is OK, Escape is Cancel.

### The "New timer event" dialog (Add)

Modal over the Configuration dialog, title **"New timer event"**. Add logs `timer-dialog-open`.

| Element | Id | Name | Starting value |
|---|---|---|---|
| drop-down list: Start recording, Take a snapshot | `eventCombo` | Event | Start recording |
| picker `dd.MM.yyyy HH:mm:ss` | `startPicker` | Start time | now |
| picker `dd.MM.yyyy HH:mm:ss` | `endPicker` | End time | now + 1 min |
| check box "Recording duration" | `durationCheck` | | off |
| spin box 1..100000 | `durationValue` | Duration | 10 |
| drop-down list: seconds, minutes, hours, days | `durationUnit` | Duration unit | seconds |
| check box "Repeat any" | `repeatCheck` | | off |
| spin box 1..100000 | `repeatValue` | Repeat | 1 |
| drop-down list: seconds, minutes, hours, days, weeks | `repeatUnit` | Repeat unit | days |
| buttons "OK", "Cancel" | `timerOk`, `timerCancel` | | |

OK: if "Repeat any" is on and the repeat interval is longer than end minus start, a message box
"Estimated EventTime > Timespan EndTime - StartTime ! Check Repeat Setting" (title "Timer event")
and the dialog stays. Else the event text
`<event>; <start yyyy-MM-dd HH:mm:ss> to <end yyyy-MM-dd HH:mm:ss>; duration <N unit|none>; repeat <N unit|none>`
goes into "Timer events", the dialog closes and the app logs `timer-ok <that text>`. Cancel logs
`timer-cancel`.

## Window "huge"

Title `UIA Fixture: huge (<key>)`, about 1000 x 700:

- List **"Huge list"** (`hugeList`): `--items` items "Item 00001", "Item 00002", ...
- Table (details list view) **"Huge view"** (`hugeView`): columns Row, Value, State; items/2 rows
  "Row 00001", ... with Value i*3 and State on (even) / off.
- Tree **"Deep tree"** (`deepTree`), fully expanded: a chain "Level 01" > "Level 02" > ... > "Level 40",
  then 200 top-level siblings "Sibling 001" ... "Sibling 200".
- Panel **"Button panel"** (`buttonPanel`, scrolls): 1,500 buttons "Button 0001" ... (`button0001`
  ...), then **"Last button"** (`lastButton`, logs `last-button`).
- The fault controls below.

## Window "controls"

Title `UIA Fixture: controls (<key>)`, about 1100 x 760: a menu bar, a tool bar, a status bar and a
tab control (`kinds`, changing the page logs `changed kinds=<page title>`) with nine pages. Every
change of a value logs **`changed <id>=<value>`** (that exact form; the scenarios wait for it).

**Menu bar** (`mainMenu`). Every menu item's click logs `menu <id>`.

- **File** (`fileMenu`): **New** (`menuNew`, sets the status text to "New project"), **Open
  project...** (`menuOpen`, opens a modal "Open project" dialog: text box "Project name"
  (`projectName`, "default.cfg"), OK (`projectOk`) / Cancel (`projectCancel`); then
  `changed openProject=<name>` or `changed openProject=canceled`), **Recent** (`menuRecent`, submenu:
  "project-a.cfg" `recentA`, "project-b.cfg" `recentB`), a separator, **Exit** (`menuExit`, logs only).
- **View** (`viewMenu`): **Show grid** (`menuGrid`, checkable: `changed menuGrid=True|False`), **Zoom**
  (`menuZoom`, submenu "50 %", "100 %", "200 %": `changed zoom=<text>`).

**Tool bar** (`mainTools`), text buttons: **Refresh** (`toolRefresh`, status text "Refreshed"), **Pin**
(`toolPin`, a toggle: `changed toolPin=True|False`), a drop-down button **Export** (`toolExport`,
items "CSV" `exportCsv`, "TIFF" `exportTiff`), a split button **Record** (`toolRecord`: its button
part logs `tool record`; its drop-down "Record 10 s" `record10`, "Record 60 s" `record60`), a
drop-down list **"Palette"** (`toolPalette`: Iron, Rainbow, Gray; Iron; `changed toolPalette=<item>`),
a text box **"Search"** (`toolSearch`: `changed toolSearch=<text>`).

**Status bar** (`statusBar`): text **"Ready"** (`statusText`; each change also logs
`changed statusText=<text>`), a progress bar at 40 % (`statusProgress`).

Pages (title, id) and their elements (id, Name = the row label unless stated, starting value, log):

1. **Text** (`textPage`):
   - text box "Single line" (`singleLine`, "Model A"): `changed singleLine=<text>`
   - multi-line text box "Multi line" (`multiLine`, "line 1/line 2/line 3" on three lines):
     `changed multiLine=<lines joined by |>`
   - masked text box "Masked date" (`maskedDate`, mask `00.00.0000` with literal dots, "15.06.2026"):
     `changed maskedDate=<text>`
   - rich text "Rich text" (`richText`, "Plain and bold text." with "bold" in bold): `changed richText=<text>`
   - password box "Password" (`password`, "secret"): `changed password=length <n>`
   - read-only text box "Read only" (`readOnly`, "fixed value")
   - link "Open the manual" (`manualLink`): logs `link manual`
   - a label "Serial number:" then a text box (`serialNumber`, empty) **with no accessible name of
     its own** (its UIA name must come from the label, as the framework does it):
     `changed serialNumber=<text>`
2. **Choices** (`choicesPage`):
   - three-state check box "Three-state", text "Use reference" (`threeState`, unchecked):
     `changed threeState=<Unchecked|Checked|Indeterminate>`
   - group "Unit" (`unitGroup`) with radio buttons "Celsius" (`unitCelsius`, selected), "Fahrenheit"
     (`unitFahrenheit`), "Kelvin" (`unitKelvin`): `changed unit=<name>` when one becomes selected
   - editable combo box "Editable combo" (`editableCombo`: Model A, Model B, Model C; "Model A"):
     `changed editableCombo=<text>`
   - drop-down list "List combo" (`listCombo`: Low, Medium, High; Medium): `changed listCombo=<item>`
   - simple (always open) combo box "Simple combo" (`simpleCombo`: Alpha, Beta, Gamma; none):
     `changed simpleCombo=<item>`
   - multi-select list "Multi-select list" (`multiList`: Channel 1 ... Channel 8):
     `changed multiList=<selected joined by |>`
   - check-box list "Checked list" (`checkedList`: Alarm 1 ... Alarm 5): `changed checkedList=<checked joined by |>`
   - spin box of words "Domain up-down" (`domainUpDown`: High, Medium, Low; Low):
     `changed domainUpDown=<item>`
   - decimal spin box "Decimal up-down" (`decimalUpDown`, 0..1000, two decimals, 12.5):
     `changed decimalUpDown=<value>`
   - slider "Track bar" (`trackBar`, 0..100, 30): `changed trackBar=<value>`
   - progress bar "Progress" (`progressBar`, 65 %)
   - button "Log values" (`logValues`, no accessible name of its own): logs
     `values decimalUpDown=<value> domainUpDown=<text>` (what the app reads when it looks; a spin
     box may take typed text only then)
3. **Dates** (`datesPage`), all starting at 2026-06-15 08:30:00; each picker logs
   `changed <id>=<yyyy-MM-dd HH:mm:ss>` (`unchecked` when an optional picker is unticked):
   - "Short date" (`shortDate`, short date format), "Long date" (`longDate`, long date format, with
     day and month names), "Time only" (`timeOnly`, time with spin buttons), "Custom" (`customDate`,
     `dd.MM.yyyy HH:mm`), "Optional date" (`optionalDate`, short date with a check box, unticked)
   - month calendar "Calendar" (`calendar`, 2026-06-15 selected): `changed calendar=<yyyy-MM-dd>`
4. **Lists** (`listsPage`):
   - details list view **"Cameras"** (`detailsView`, with check boxes, columns Serial, Model, Status,
     groups "USB" and "Ethernet"): 200 rows "Camera 001" ... with Model "Model B" when i % 3 == 0 else
     "Model A", Status "connected" when even else "offline", group Ethernet when i % 4 == 0;
     selection: `changed detailsView=<row>`; check: `changed detailsView.checked=<row>=<True|False>`
   - icon view **"Icons"** (`iconView`): "Icon 01" ... "Icon 30"; `changed iconView=<item>`
   - virtual list **"Virtual rows"** (`virtualView`, details, columns Row and Value, 100,000 rows made
     on demand: "Row 000001" ..., Value (i*7) % 1000 for 0-based i): `changed virtualView=<row>`
   - tree with check boxes **"Channels"** (`checkTree`): "Sensors" (children "Sensor A", "Sensor B"),
     "Lazy group" (one placeholder child "(loading)", replaced on first expand by "Lazy item 1..3",
     logging `tree loaded lazy`), and a chain "Level 1" > ... > "Level 5"; collapsed.
     Selection: `changed checkTree=<path, parts joined by \>`;
     check: `changed checkTree.checked=<node text>=<True|False>`
5. **Grid** (`gridPage`): a data grid **"Items"** (`grid`) filling the page, columns Name (text),
   Enabled (check box), Mode (drop-down: Auto, Manual, Off), Value (text), Action (button "Run"); 500
   rows "Item 001" ... with Enabled = (i even), Mode Auto, Value i*10. A committed cell change logs
   `changed grid[<row name>,<column>]=<value>`; Run logs `grid run <row name>`; sorting by a header
   logs `changed grid.sort=<column> <Ascending|Descending>`.
6. **Properties** (`propertiesPage`): a property grid (or the framework's equivalent) **"Properties"**
   (`properties`) over an object with Camera: Name ("Model A"), Emissivity (0.95), Enabled (True), Mode
   (Auto / Manual / Off); Look: Color (Red), Started (2026-06-15 08:30). A committed change logs
   `changed prop.<property>=<value>`.
7. **Scrolling** (`scrollPage`): a scrolling panel "Scrolling panel" (`scrollPanel`, about 420 x 220)
   with buttons "Button 01" ... "Button 59" (`scrollButton01` ...) stacked 32 px apart, logging
   `scroll button <n>`, and below them **"Far button"** (`farButton`, logs `far button`), out of view.
8. **Odd** (`oddPage`):
   - an owner-drawn list "Owner-drawn list" (`ownerDrawnList`: Red, Green, Blue): `changed ownerDrawnList=<item>`
   - **"Painted buttons"** (`paintedButtons`): one control painting three buttons One, Two, Three with
     **no accessibility** for them (a click on one logs `painted <One|Two|Three>`)
   - **"Virtual buttons"** (`virtualButtons`): one control whose accessibility reports three
     pressable children "Virtual 1..3" without windows or elements of their own; pressing logs `virtual <n>`
   - an icon-only button (`iconButton`, no text, no accessible name): logs `icon button`
   - two buttons with the same text "Apply" (`applyLeft`, `applyRight`, no accessible names):
     `apply left` / `apply right`
   - a disabled button "Disabled action" (`disabledButton`), a hidden button "Hidden action"
     (`hiddenButton`), a button "&Save settings" with a mnemonic (`mnemonicButton`, logs `save settings`)
9. **Windows** (`windowsPage`), a button per row; row labels (the buttons' Names) Modeless, MDI,
   Message box, Color dialog, Font dialog, and Context menu for the pane:
   - "Open tool window" (`openModeless`): a non-modal owned window "Tool window" with text box "Note"
     (`toolNote`: `changed toolNote=<text>`) and button "Close" (`toolClose`); logs `tool window open`,
     closing logs `tool window closed`
   - "Open documents" (`openMdi`): a window "Documents" (MDI where the framework has it) with documents
     "Document 1" and "Document 2", each a multi-line text box "Document text" (`documentText1`,
     `documentText2`: `changed document<n>=<text>`); logs `mdi open`
   - "Ask a question" (`openMessageBox`): the system message box "Discard the changes?" (title
     "UIA Fixture", Yes/No): `changed messageBox=<Yes|No>`
   - "Choose color" (`openColor`): the system color dialog, full, starting red:
     `changed color=<#RRGGBB>` or `canceled`
   - "Choose font" (`openFont`): the system font dialog: `changed font=<name> <size>` or `canceled`
   - a pane "Context menu target" (`contextTarget`) whose context menu has "Copy value"
     (`contextCopy`) and "Reset" (`contextReset`), logging `menu <id>`

A framework without one of these (no MDI, no masked box, no property grid, no system color dialog)
builds the nearest equivalent with the same ids and log lines, or leaves it out and lists the
steps that cannot pass in `gaps.json` with the reason.

## Running the suite for a fixture

```powershell
dotnet build WinUiaMcp.slnx -c Release            # the server and the suite
<build the fixture as its fixture.json says>
pwsh scripts/run-scenarios.ps1 -Framework <key>   # waits its turn: one run on the desktop at a time
pwsh scripts/run-scenarios.ps1 -Framework <key> -Class ControlScenarios
pwsh scripts/run-scenarios.ps1 -Framework <key> -State cloaked   # or minimized, desktop
```

The runner starts the fixtures through `WinUiaMcp.Scenarios.Launcher`, outside VS Code's process tree (an
app started inside it may take the foreground, a user's own app may not); `-InTree` starts them from the
suite itself. A fixture's command must therefore resolve to a program under the repository, or one the
runner allows (Python, Java and Office, found on PATH or named absolutely in `fixture.json`).

With `-State`, every fixture of the run gets that option (`desktop`: the last virtual desktop that is
not the current one, or `WINUIA_DESKTOP`); a fixture whose `fixture.json` does not list the option is
skipped. The matrix is also copied to `matrix-<state>.md`.

The matrix is `artifacts/scenarios/matrix.md`, every answer in `matrix.jsonl`, the fixture logs
`artifacts/scenarios/fixture-*.log`. A failing step is either a fixture bug (fix the fixture) or
something the server cannot do (report it with the step, the server's answer and what the app
logged). Never change the server or the suite to make a step pass.

## Rules for fixtures

- Never inject input: no SendInput, keybd_event, mouse_event, SetCursorPos, SetForegroundWindow. The
  suite counts injected input during every server call; a fixture must not produce any.
- Never take the foreground with `--no-activate` (main window and dialogs).
- Close cleanly on WM_CLOSE (the harness closes fixtures that way, and kills them only after that).
- Keep it one small app: the contract, nothing more.
