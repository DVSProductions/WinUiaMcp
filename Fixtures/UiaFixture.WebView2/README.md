# UiaFixture.WebView2: the fixture app as a web UI (key `webview2`)

The contract's fake app (see `../CONTRACT.md`) built the way web-based desktop apps are: HTML pages
in Chromium, here WebView2 (the Evergreen runtime, Edge 158 when measured), with a thin native
host. UI Automation sees Chromium's accessibility tree, as in Electron apps and other WebView2 hosts.

## Build and run

```powershell
dotnet build Fixtures/UiaFixture.WebView2 -c Release
pwsh scripts/run-scenarios.ps1 -Framework webview2
```

It is not in the solution; `fixture.json` points the suite at
`bin/Release/net10.0-windows/UiaFixture.WebView2.exe`. It needs the WebView2 Evergreen runtime.
WebView2 keeps its user data in `WebView2Data` next to the exe (build output, ignored by git), not in
the user's profile.

## How it is built

- **Host: WinForms on .NET 10, 64-bit.** One `HostForm` per window, filled by the WinForms WebView2
  control. WinForms because it gives everything the contract asks of a window with the least code:
  `ShowWithoutActivation` for `--no-activate` (dialogs included), `ShowDialog(owner)` for a real
  modal window (the owner is disabled meanwhile), a `Timer` on the UI thread for `--busy`, and a
  normal close on WM_CLOSE. The window titles are the host's.
- **Pages:** `web/` is mapped to `https://uiafixture.example/` (`SetVirtualHostNameToFolderMapping`),
  one page per window: `settings.html`, `config.html` (the Configuration dialog and the `big`
  window), `huge.html`, `controls.html` + `controls.js`, `tool.html`, `documents.html`;
  `fixture.js` holds what they share. The options reach a page in its query string.
- **Names:** element `id` is the UIA AutomationId, `aria-label` the Name where the contract gives a
  name that the element's text is not. Native elements first (`input`, `select`, `textarea`,
  `button`, `progress`, `dialog`, date and time inputs, range), ARIA roles where HTML has none
  (menubar, menu, toolbar, tablist, tree, grid, listbox).
- **The log:** a page sends `{t: "log", e: "<event>"}` through `chrome.webview.postMessage`; the host
  writes the line (`<ms> <event>`, append and close per line). `started`, `shown` (once the main
  window's page is built and has said so), `exited`, `settings-open/closed`, the freeze and the tool
  window lines are written by the host itself.
- **Windows:**
  - The Configuration dialog (`settings`) is a **second host window**, modal and owned, its own
    WebView2 with `config.html`, as an Electron app opens a modal `BrowserWindow` with a parent.
    UIA sees a real top-level window titled "Configuration" whose owner is disabled, so
    `wait_for(kind=modal)` and everything after it work as with a native dialog. The in-page kind of
    modal is covered by the others below.
  - "New timer event" (in the Configuration page) and "Open project" (controls) are **in-page
    `<dialog>` elements opened with `showModal()`**. They are no windows: UIA shows each as an
    element of control type Window inside the page's Document, and Chromium hides the rest of the
    page from the tree while one is open (`aria-modal` behavior). A search for a top-level window by
    that title finds nothing.
  - Tool window and "Documents" are host windows too (owned, not modal). HTML has no MDI: "Documents"
    is one window with two regions "Document 1" and "Document 2", each with its text box.
  - The system message boxes, the color dialog and the font dialog are the host's (`MessageBox`,
    `ColorDialog`, `FontDialog`), opened when the page asks, as Electron's `dialog` module does. A
    web `<input type=color>` in WebView2 opens Edge's own color popup (a window of the browser
    process that shows UIA only empty panes), not the system dialog; it is used only as the color
    editor of the property list.
- **Equivalents where HTML has no such control:** masked box = text input formatted by script;
  rich text = `contenteditable` with `role=textbox`; editable combo = input with a `datalist`;
  simple combo = an always-open list box (`select size=3`); domain up-down = text input with
  `role=spinbutton`; long date = the same date input (no long-date picker exists); optional date =
  a check box (`optionalDate`) plus the date it enables (`optionalDateValue`); month calendar = an
  ARIA grid of days; details list view = an ARIA grid with a check box column and two row groups;
  icon view = a listbox; virtual list = an ARIA grid that keeps only the rows in view in the page
  (`aria-rowcount` 100,001), as web apps virtualize; tree with check boxes = ARIA tree items with
  `aria-checked`; data grid = an ARIA grid with editors in its cells and sortable headers; property
  grid = a two-column grid of names and editors, in categories; painted buttons = a `<canvas>`;
  virtual buttons = a `<canvas>` whose fallback content holds three buttons; mnemonic = `accesskey`;
  split button = the button and its arrow side by side ("Record options").
- **Options:** `--tabs`, `--per-tab`, `--auto-open` (the host opens the dialog after the page is
  ready), `--items`, `--churn-ms` (a DOM panel), and `--busy W/P`, which runs on **both** sides: the
  host's UI thread sleeps W ms every P ms (also inside a modal dialog's loop), and every page's main
  thread runs a busy loop for W ms every P ms. "Freeze UI 15 s" blocks both for 15 s as well (the
  host logs `freeze-start` and `freeze-end`).
- **Left out:** `--slow-ms`, `--hang-ms`, `--throw`, `--cycle`. They need the framework's own
  accessibility objects; Chromium answers UIA from its browser process, out of the page's reach.

## What UIA sees of it (measured with runtime 158.0.4370, SDK package 1.0.4370.26)

- The web content belongs to **another process**: the host window (pid of the fixture) contains a
  `Chrome_WidgetWin_1` child window of `msedgewebview2.exe`, and every element below it reports the
  browser process's pid. A tool that keeps only elements of the target pid sees the host's frame
  and nothing of the page.
- Chromium builds its accessibility tree on the **first UIA request**: the first read of a new
  window can return the frame without the page, and the first action right after can be lost.
- Control types: menu bar items with a submenu have ExpandCollapse but no Invoke; a
  `menuitemcheckbox` is a CheckBox; a toggle button (`aria-pressed`) has Toggle and no Invoke; an
  `<output>` is a StatusBar; a tab panel is a Pane named by its tab; an in-page `<dialog>` is a
  Window element; grid and table rows and **column headers are DataItem** (no Header or HeaderItem);
  a date or time input is an Edit (time only: a Group) with Spinner children for its fields, its
  value in ISO form (`2026-06-15`), field names localized by the browser ("Tag", "Monat");
  a number input's value is shown in the system's culture (`12,50`).
- Actions: Invoke, Toggle and SelectionItem.Select arrive in the page as a click on the element;
  Expand of an ARIA element arrives as an ArrowRight key; ValuePattern.SetValue fires `input` and
  `change` on text inputs, text areas, number and range inputs, but sets a `contenteditable` region
  without an `input` event, empties a number input given a localized number (`0,9`), and is
  accepted and ignored on date and time inputs (their fields' RangeValue too). A collapsed `<select>`
  shows no options, and Expand does not open it in a window that is not active.
  `IUIAutomationElement3.ShowContextMenu` raises the page's `contextmenu` event.
