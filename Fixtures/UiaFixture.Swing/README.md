# UiaFixture.Swing: the scenario suite's fake app in Java Swing

The contract's four windows (`settings`, `big`, `huge`, `controls`, see `Fixtures/CONTRACT.md`)
built with Swing, for the matrix column **`java-swing`**. Same titles, names, starting values and
log lines as the WinForms reference in `Fixtures/Shared`.

**The short version:** UI Automation sees a Swing app as empty windows. Every Swing window is one
Win32 window (`SunAwtFrame`, `SunAwtDialog`) with a title bar and nothing inside, with or without
the Java Access Bridge. Window-level calls work (list, wait for, modal detection, close); nothing
inside a window can be found, read or pressed through UIA. Details under "What UI Automation sees".

## Java

A JDK 21 or later, with the Java Access Bridge (the `javaaccessbridge.dll` in the JDK's `bin` folder;
Eclipse Temurin and Microsoft's build of OpenJDK both have it). Nothing is installed or registered
by the fixture: no `jabswitch`, no registry change.

`build.ps1` and the suite look for the JDK in this order: `JAVA_HOME`, then `java` / `javac` on `PATH`
(`build.ps1` also takes `-Jdk <folder>`). The suite starts the program as `{java}` in `fixture.json`,
which the harness resolves the same way: `JAVA_HOME\bin\java.exe` if it exists, else `java` on `PATH`.
The results below were measured with Temurin 21.0.13.

## Build and run

```powershell
pwsh Fixtures/UiaFixture.Swing/build.ps1        # javac --release 21 into out/ (gitignored)
pwsh scripts/run-scenarios.ps1 -Framework java-swing
```

By hand, as the suite starts it:

```powershell
& "$env:JAVA_HOME\bin\java" -Djavax.accessibility.assistive_technologies=com.sun.java.accessibility.AccessBridge `
  -cp Fixtures\UiaFixture.Swing\out uiafixture.Main controls --out swing.log --no-activate
```

The JVM option turns the Java Access Bridge on for this one process (see below); leave it out to
run without it. All options of the contract are understood: `--tabs`, `--per-tab`, `--auto-open`,
`--busy`, `--slow-ms`, `--hang-ms`, `--throw`, `--cycle`, `--churn-ms`, `--items`.

Sources (`src/uiafixture`): `Main.java` (start, close, `--busy`), `Fixture.java` (options, log,
helpers), `SettingsWindows.java` (settings, Configuration dialog, "big", "New timer event"),
`HugeFrame.java`, `ControlsFrame.java`, `Widgets.java` (the stand-ins for what Swing lacks),
`Faults.java` (the fault options).

## What UI Automation sees

Measured with the server's `describe_window` and `list_windows`, and with the suite.

**Without the Java Access Bridge** (a plain JVM): each Swing window is one top-level Win32 window,
class `SunAwtFrame` (frames) or `SunAwtDialog` (dialogs), framework id `Win32`. Its UIA tree is the
window and its title bar (served by Windows' own proxy), nothing else: Swing components are
lightweight, drawn by Java into that one window, and AWT answers no MSAA or UIA request for them.
The process also has hidden helper windows (`SunAwtToolkit`, `D3DFocusWindow`, `IME`).

**With the Java Access Bridge on for this JVM** (`-Djavax.accessibility.assistive_technologies=com.sun.java.accessibility.AccessBridge`):
`javaaccessbridge.dll` loads into the JVM and adds one hidden `#32770` window, "Access Bridge
status", its endpoint for the bridge's own window-message protocol. The UIA tree of every window is
unchanged: still the window and its title bar. The bridge is not an MSAA or UIA provider; it talks
only to clients that load `windowsaccessbridge-64.dll` (screen readers such as NVDA and JAWS).

What works through UIA regardless, because it only needs the windows:

- `list_windows`: the frame, its dialogs (owned by the frame), their titles.
- Modality: a modal Swing dialog disables its owner window (`EnableWindow`), so `list_windows`
  reports `modal: true` and `wait_for kind=modal` finds it.
- `wait_for` by title or kind, `close_window` (WM_CLOSE reaches the Swing window's close handling).

**Turning the bridge on** needs no system-wide change: the JVM option above (used in
`fixture.json`), or `assistive_technologies=com.sun.java.accessibility.AccessBridge` in
`%JAVA_HOME%\conf\accessibility.properties` (read only when `%USERPROFILE%\.accessibility.properties`
is missing or empty). `jabswitch -enable`, the usual way, is a per-user change for every Java app:
it writes `%USERPROFILE%\.accessibility.properties` and adds `oracle_javaaccessbridge` to
`HKCU\Software\Microsoft\Windows NT\CurrentVersion\Accessibility\Configuration`. Not done here.

**What a Java Access Bridge client sees** (measured with a small client over
`windowsaccessbridge-64.dll` from this JDK, never input): the whole Swing tree, with roles
(`push button`, `page tab list`, `spinbox`, ...), accessible names, descriptions, states, screen
bounds, actions, selection and editable text. Pages of a tab pane that are not selected are in the
tree too (unlike WinForms' hidden windows under UIA). Through it the fixture's own logic was
checked: buttons pressed by their accessible action, text and spin boxes set by
`setTextContents`, tabs, list items and combo items selected, and every log line came out as the
contract says (`changed singleLine=Model C`, `values decimalUpDown=45 domainUpDown=Medium`,
`changed shortDate=2026-12-24 08:30:00`, ...). Things a bridge client meets:

- **No automation ids.** `Component.setName` (where this fixture keeps the contract's ids) is not
  part of Java's `AccessibleContext` and the bridge does not pass it on. A component carries only
  its accessible name and description. An app could put an id into the accessible description, but
  screen readers read descriptions aloud, so this fixture does not.
- **Action names are localized**: a button's action is "Klicken" on a German system, not "click".
- **An action that opens a modal dialog blocks the bridge.** The bridge serves every client on one
  thread and runs an action on the event thread with `invokeAndWait`; when the action opens a modal
  dialog ("Add" on the timer page), that call returns only when the dialog closes, and until then
  the JVM answers no bridge request at all (measured: the new dialog could not even be looked up).
  The same trap as a WinForms button's UIA Invoke, but wider: a client that does not wait for the
  call gains nothing, because the bridge is busy for every request until the dialog closes.
- **Accessible names follow Swing's rules**: a button or check box is named by its text unless an
  accessible name is set; a field named by a label through `JLabel.setLabelFor` takes the label's
  text (the "Serial number:" field).

## Swing stand-ins and what is left out

Swing lacks some of the contract's controls. Each has the nearest equivalent, with the same ids
(`Component.setName`), names and log lines:

| Contract | Swing |
|---|---|
| Split button "Record" | A `JButton` whose arrow part opens a `JPopupMenu`; accessible actions "click" and "toggle popup" |
| Drop-down button "Export" | A `JButton` that opens a `JPopupMenu`, with expandable / expanded states |
| Three-state check box | A `JCheckBox` with a third state (accessible state `indeterminate`) |
| Link label | A `JLabel` with the hyperlink role and a "click" action |
| Masked text box | `JFormattedTextField` with a `MaskFormatter` `##.##.####` |
| Simple (always open) combo | A text field over an always visible `JList`, role combo box |
| Checked list | A `JList` with a check box renderer (a click or Space toggles) |
| Spin boxes, date and time pickers | `JSpinner` with number, list and date models; a date pattern without a time keeps the time |
| Month calendar | A month grid of toggle buttons with previous / next month buttons |
| List view with groups | A `JTable` with a check box column and a Group column (tables have no groups) |
| Icon view | A `JList` in horizontal wrap layout |
| Tree with check boxes, lazy children | A `JTree` with a check box renderer; the lazy node is filled in `treeWillExpand` |
| Data grid | A `JTable`: check box column, combo editor, a button column, row sorter |
| Property grid | A two-column `JTable` with category rows and per-row editors |
| MDI | `JDesktopPane` with two `JInternalFrame`s in an owned window "Documents" |
| System message box | `JOptionPane` (a Swing dialog, not a system message box: listed in `gaps.json`) |
| System color dialog | `JColorChooser` (no Win32 color fields: listed in `gaps.json`) |
| System font dialog | A small font chooser (family list, size, OK / Cancel) |
| Status bar | A panel with a label and a progress bar |

Left out: the native Win32 tool bar (the contract has it for WinForms on .NET Framework only).

The fault options are custom `AccessibleContext` subclasses: `--slow-ms` delays every accessibility
call of the fixture's labels, buttons and check boxes, `--hang-ms` sleeps on the event thread when
"Frozen label"'s name is read, `--throw` throws from "Broken label", `--cycle` gives "Cyclic pane" a
child whose child is the pane. Only a Java Access Bridge client reads them; UI Automation never
does, so under UIA they change nothing. `--busy` and `--churn-ms` are Swing timers on the event
thread.

## Starting minimized

`--minimized`: the main frame starts iconified and is not activated (`setExtendedState(Frame.ICONIFIED)` before `setVisible(true)`, `setAutoRequestFocus(false)`). Java has no window handle without JNA, so `--cloaked` and `--desktop <guid>` are not offered by Swing, and dialogs are not minimized (an owned dialog cannot be).

## No foreground, no input, clean close

- Every window and dialog (option panes, color chooser and font chooser included) gets
  `setAutoRequestFocus(false)` with `--no-activate`, so AWT neither activates it when it shows it
  nor when it raises it. Checked with a foreground watcher (`GetForegroundWindow` every 50 ms)
  while the four main windows and every dialog opened (Configuration, New timer event, Open
  project, Tool window, Documents, the question, the color chooser, the font chooser; the timer
  warning shares the question's code): no java window ever had the foreground.
  `setFocusableWindowState(false)` was not needed.
- No `java.awt.Robot`, no input of any kind.
- WM_CLOSE closes the window it reaches: a dialog closes as canceled, the main window ends the
  process (`exited`, exit code 0). While a modal dialog is open, WM_CLOSE to a window it blocks is
  dropped. The harness posts to the topmost window first, so the dialog closes before its owner's
  WM_CLOSE is handled: one round closed the app in every case measured (open modal dialogs and
  owned windows included).

## Known gaps (`gaps.json`)

Only what Swing cannot have, whatever the server does:

- `no-system-message-box`: "answer No" names the Win32 button id 7 of a system message box; Swing's
  `JOptionPane` is its own dialog.
- `no-system-color-dialog`: "set red/green/blue" and "press OK" name the Win32 color dialog's fields
  706, 707, 708 and button 1; `JColorChooser` has none of them.

Everything else that fails for this fixture fails because UI Automation cannot see inside a Swing
window, and stays failing in the matrix.

## Suite result

The current result is in the scenario matrix (`artifacts/scenarios/matrix.md`, written by
`scripts/run-scenarios.ps1`; see `docs/Development.md`).
