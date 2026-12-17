# WinUiaMcp: let an AI agent operate native Windows UI without touching your desktop

WinUiaMcp is a local MCP server (stdio) that lets agents such as Claude Code operate native Windows
programs through **UI Automation control patterns**. It is built above all for the windows that
other automation cannot reach: the common file dialogs (Open, Save, folder picker) and the message
boxes an app opens. Those are separate native windows, so an automation client that lives inside
the app cannot see them. It also drives the controls of Win32, WinForms, WPF, MFC, Avalonia, Qt,
WinUI 3, wxWidgets and WebView2 apps.

It works next to a person using the same desktop. It never moves the mouse, never types on the
keyboard, never changes the foreground window and never steals keyboard focus. The end-to-end test
checks this on every dialog flow: a "bystander" window keeps the foreground and the cursor stays
where it was.

Local only: nothing is sent anywhere, and there is no telemetry.

## Requirements

- Windows 10 or Windows 11, 64-bit (x64 or ARM64). Nothing else to install: the download is one
  self-contained exe.
- The server must run in the **interactive desktop session**, as a child of the MCP client. UI
  Automation cannot see another session's desktop.
- An app that runs **elevated** (as administrator) cannot be driven by a server that is not
  elevated (UIPI). Start the client, and so the server, elevated to drive it.

## Install

Download `WinUiaMcp.exe` for your PC (x64, or arm64 for ARM PCs such as Copilot+ laptops) from the
[Releases page](https://github.com/DVSProductions/WinUiaMcp/releases) and double-click it. A window opens and:

1. says what the program is and asks "Install win-uia for this user?";
2. copies the exe to `%LOCALAPPDATA%\Programs\WinUiaMcp` (no administrator rights needed);
3. finds your MCP clients (Claude Code, Claude Desktop, VS Code, Cursor) and asks once whether to
   register it in all of them, or lets you choose per client;
4. adds an entry to Windows' Apps & features, so you can uninstall it like any app;
5. says "Done. Restart your MCP clients." and waits for Enter.

You can delete the downloaded file afterward. Download a newer version and double-click it to update:
the installed copy is replaced (even while a client runs it), and the registrations already point there.
Double-click the installed exe again to see where it is registered, register it in more clients, or
uninstall.

The exe is not code-signed yet, so Windows SmartScreen may warn on the first start: choose "More
info", then "Run anyway". Each release lists the SHA-256 of the exes in `SHA256SUMS.txt`.

**With winget:**

```powershell
winget install DVSProductions.WinUiaMcp
winuiamcp setup
```

## Uninstall

Remove "WinUiaMcp" in Windows Settings, Apps, Installed apps, or run `WinUiaMcp.exe uninstall`. It
removes the win-uia entry from every MCP client's config (a file with comments is left alone and the
entry to delete is printed), the Apps & features entry and the installed files. Windows does not let
a program delete itself while it runs, so the running exe is renamed to `WinUiaMcp.exe.old-<number>`,
and the uninstall leaves one standard Windows "run once" entry (`HKCU\...\RunOnce\WinUiaMcpUninstall`) that
deletes the install folder at your next sign-in. That is the one time WinUiaMcp has Windows start another
program, `cmd.exe /c rmdir /s /q "%LOCALAPPDATA%\Programs\WinUiaMcp"`, and it only ever names that folder. If you
install again before then, the entry is removed first. With winget: `winget uninstall DVSProductions.WinUiaMcp`.

To build it yourself instead, see [docs/Development.md](docs/Development.md).

## Register it with your MCP client

### The easy way: `setup`

The double-click install does this for you (see Install); `setup` is the same from a terminal, for scripts and for the winget install. It edits the clients' config files directly and starts no other program.

```powershell
WinUiaMcp.exe setup                  # list the clients found; on a console, then ask per client (y/n)
                                     # (the same as a double-click)
WinUiaMcp.exe setup --list           # only list, and show the path each client has registered
WinUiaMcp.exe setup --add all        # register in every client found
WinUiaMcp.exe setup --add cursor     # or one: claude-code, claude-desktop, vscode, vscode-insiders, cursor
WinUiaMcp.exe setup --remove all     # remove the win-uia entry again
WinUiaMcp.exe setup --install        # install (copy to the install folder, Apps & features entry), then register that copy
```

| Client | File | Key |
|---|---|---|
| Claude Code | `%USERPROFILE%\.claude.json` (`%CLAUDE_CONFIG_DIR%\.claude.json` when set) | `mcpServers` (with `"type": "stdio"`) |
| Claude Desktop | `%APPDATA%\Claude\claude_desktop_config.json` | `mcpServers` |
| VS Code, VS Code Insiders | `%APPDATA%\Code\User\mcp.json` (`Code - Insiders`) | `servers` (with `"type": "stdio"`) |
| Cursor | `%USERPROFILE%\.cursor\mcp.json` | `mcpServers` |

- A client counts as found when its config file or its config folder exists.
- The registered path is the exe you run. If it sits in Downloads, the Desktop or a temp folder,
  `setup` warns that the path breaks when the file moves, and `--install` copies it to
  `%LOCALAPPDATA%\Programs\WinUiaMcp\WinUiaMcp.exe` and registers that copy.
- Every other key and value in the file is kept. Before its first change, a file is copied to
  `<name>.winuia.bak`. Adding twice leaves one entry and updates its path.
- A file with comments or trailing commas (VS Code's `mcp.json` may have them) is **not rewritten**.
  `setup` prints the entry to add by hand and exits with a non-zero code. A file that is not valid
  JSON is refused the same way.
- Restart the client afterward.
- **Claude Code writes `.claude.json` itself while it runs** (session state), so an edit made at that
  moment can be overwritten, or can overwrite Claude Code's own change. `setup` keeps its edit as short
  as possible (read, change and replace in one go, and it reads again once if the file changed in
  between, and writes nothing if it keeps changing). Still, close Claude Code first, or run
  `claude mcp add --scope user win-uia -- "C:\path\to\WinUiaMcp.exe"` instead, and restart it
  afterward.
- **Claude Code's config folder.** When the `CLAUDE_CONFIG_DIR` environment variable is set, Claude
  Code's `.claude.json` is inside that folder, and `setup` uses it. To address a second setup
  explicitly, add `--claude-config-dir <folder>`, for example
  `WinUiaMcp.exe setup --list --claude-config-dir %USERPROFILE%\.claude-b`.
- Not covered: VS Code profiles other than the default, and a workspace's own `.vscode/mcp.json`.
  Use the manual entries below for those.

`WinUiaMcp.exe --version` prints the version.

### By hand

Use the full path of the exe in place of `C:\path\to\WinUiaMcp.exe`. The server's name is `win-uia`.
Restart the client after you edit its configuration.

**Claude Code**

```powershell
claude mcp add --scope user win-uia -- "C:\path\to\WinUiaMcp.exe"
```

Or add it to the top-level `mcpServers` key of `~/.claude.json` yourself:

```json
"win-uia": {
  "type": "stdio",
  "command": "C:\\path\\to\\WinUiaMcp.exe",
  "args": []
}
```

**Claude Desktop**: `%APPDATA%\Claude\claude_desktop_config.json` (Settings, Developer, Edit Config):

```json
{
  "mcpServers": {
    "win-uia": {
      "command": "C:\\path\\to\\WinUiaMcp.exe",
      "args": []
    }
  }
}
```

**VS Code**: `.vscode/mcp.json` in a workspace (or "MCP: Open User Configuration"):

```json
{
  "servers": {
    "win-uia": {
      "type": "stdio",
      "command": "C:\\path\\to\\WinUiaMcp.exe",
      "args": []
    }
  }
}
```

**Cursor**: `~/.cursor/mcp.json` (all projects) or `.cursor/mcp.json` (one project):

```json
{
  "mcpServers": {
    "win-uia": {
      "command": "C:\\path\\to\\WinUiaMcp.exe",
      "args": []
    }
  }
}
```

## What it will not do

- **No real input, ever.** The line is real input versus window messages. The server never moves
  the mouse, never types on the keyboard, never changes the foreground window and never steals
  keyboard focus: no SendInput, mouse_event, keybd_event, SetCursorPos, SetForegroundWindow or
  SetFocus. A message posted or sent to one window the caller named is not real input: it does not
  go through the system's input queue and reaches nothing else.
- **Every call is scoped.** Each tool needs a target:
  - `pid`, or `process` (the name, with or without `.exe`): that process's top-level windows plus
    every window they own, transitively. The owned windows are its dialogs.
  - `hwnd`: that window plus the windows it owns.
  - `hwnd` together with `pid`/`process`: the window must belong to that process.

  Inside those windows, a call may also act on the elements of a process that owns a child window
  of one of them: a WebView2 app's page is drawn by `msedgewebview2.exe` in a child window of the
  app's, and every element of the page reports the browser's process id. Elements are still found
  only by searching from the target's own windows.

  Element refs remember their window and are refused outside the current target. Element searches
  skip disabled windows: while a modal dialog is open, its owner is disabled.
- **It never kills anything.** The server starts no process and terminates none (the one thing Windows runs for it, at your next sign-in, is the uninstall's folder cleanup described under Uninstall). The only way to
  close something is `close_window` on a window the caller names by hwnd, which sends a normal
  close request through WindowPattern.
- **It does not write to read-only fields**, also where MSAA's value setter would write them anyway.

## How it acts

**Patterns first.** Actions use InvokePattern, ValuePattern, SelectionItemPattern,
ExpandCollapsePattern, TogglePattern and WindowPattern. Elements without Invoke fall back to
Toggle, SelectionItem or the MSAA default action.

- The client turns off UIA's own `AutoSetFocus`. Otherwise UIA moves keyboard focus to the target
  of every pattern call.
- The MSAA default action is **not** used on elements that Windows' own proxies serve (no framework
  id, or `Win32`): some of those proxies carry out a default action as a real mouse click.
  Measured: the tab control's "Switch" moved the cursor and changed the foreground.

**Window messages where UI Automation cannot do the job.** Each goes to one control the caller
named. All of them live in `WinUiaMcp/Native/EditControl.cs` and `WinUiaMcp/Native/ControlMessages.cs`,
and a guard test pins exactly these messages:

- **EM_SETSEL + EM_REPLACESEL** (Save dialogs). A Save dialog opened with a suggested file name
  ignores a name set through ValuePattern and silently saves under the suggestion (measured on
  Windows 11: ValuePattern on the edit, on the combo and WM_SETTEXT are all ignored). The
  edit-control messages are what a paste does. Pass `name_method=uia` to skip them; the same
  mechanism is offered as `set_value method=edit_message`.
- **BM_CLICK, posted** (WinForms buttons, check boxes, radio buttons). WinForms runs a click inside
  the UIA Invoke call. When the click opens a modal dialog, the call stays open as long as the
  dialog, and the app answers no UIA call at all until it closes: describe, find and Cancel time
  out, from any client. Measured on .NET Framework 4.8 and .NET 10. Posted, the click runs from the
  app's own message loop.
- **WM_LBUTTONDOWN + WM_LBUTTONUP, posted to a toolbar window** (WinForms ToolStrip items: toolbars
  and menus). These items have no window of their own, and their Invoke has the same problem as a
  button's. The messages go to the toolbar's window at the item's position; the cursor does not
  move.
- **TCM_SETCURFOCUS** (tabs of a Win32 tab control that Windows' proxy serves, e.g. WinForms on
  .NET Framework). UIA's selection there changes the highlight without telling the app, so the app
  keeps showing the old page. TCM_SETCURFOCUS sends the app its normal "tab changed" notifications,
  and the server reads the selection back.
- **CB_GETCOUNT, CB_GETLBTEXT, CB_SETCURSEL and the CBN_SELCHANGE notification** (combo boxes whose
  items UIA does not show). A WinForms app built for .NET Framework 4.5 keeps WinForms' legacy
  accessibility: a drop-down list shows its value but neither its items nor an expand pattern.
  `select` falls back to reading the items and selecting by these messages, and tells the parent
  the way a person's choice does.
- **LB_SETCURSEL / LB_SETSEL and the LBN_SELCHANGE notification** (list boxes served by Windows'
  proxy: owner-drawn and multi-select lists in WinForms on .NET Framework). UIA's selection there
  tells the app nothing.
- **WM_CONTEXTMENU, posted** (`invoke context_menu=true`): opens a control's context menu the way
  the keyboard's menu key does. UIA has no pattern for it.
- **A posted click on the first field and posted arrow keys** (date/time pickers). No UIA route
  sets a WinForms picker: its ValuePattern reads back unchanged, and DTM_SETSYSTEMTIME changes only
  the display. The click gives the picker focus inside its own app (the foreground stays where it
  is); the keys step each field to the value given in the picker's own format, and the value is
  read back.
- **Native popup menus** (`#32768`, from TrackPopupMenu): posted Down and Enter, sent only to the
  open menu window, counted from the item highlighted now. Windows' menu proxy carries out Invoke
  as a REAL mouse click: two cursor moves and a button press during one invoke, seen by the input
  guard.
- **SysLink links**: a posted click on the link, for the same reason (seen on Win32 and MFC).
- **Column headers of native list views** (Win32, MFC): a posted click on the header window. The
  header proxy's Invoke is a real mouse click too (four cursor moves per invoke).
- **Qt tool buttons**: a posted click on the Qt window. Qt runs a QToolButton's click inside the
  UIA call, so a dialog it opens blocked every later call.
- **Native tool bars** (ToolbarWindow32, MFC's feature-pack bars): a posted click on the button.
  The proxy's Invoke neither toggles a check button nor opens a drop-down, and MFC's bars run the
  command inside the UIA call.
- **Native push buttons** (Win32, MFC, wxWidgets): WM_COMMAND BN_CLICKED, posted to the button's
  parent, which is what a click sends. A click focuses the button first, and in a background
  wxWidgets window that focus change cancelled the click. Check boxes and radio buttons get a
  posted BM_CLICK.
- **CBN_SELENDOK** after CBN_SELCHANGE: a person's choice sends both, and wxWidgets reports a
  choice only on the second.
- **UDM_GETBUDDY**: asks a native up-down control which edit box it steps (wxWidgets names the
  up-down, not the box); the number then goes into that box the way a paste does.
- **Self-drawn tabs** (MFC's CMFCTabCtrl): a posted click on the tab, where UIA's selection fails.
- **Word's page** (`_WwG`): its whole text is selected through UIA's TextPattern, and the value is
  posted to that window as WM_CHAR. Word offers UIA no value to set. Only in Word itself: in
  Outlook's mail editor the same selection crashed Outlook.
- **Excel cells**: the cell is selected through UIA, then WM_CHAR and Enter are posted to the sheet
  window (EXCEL7). Excel's own ValuePattern on a cell answers and reads back the new value, but the
  workbook never gets it: the saved file kept the old one.
- **Context menus of windowless elements** (Avalonia, Qt, WPF, WebView2): a posted right-button
  press and release at the element. With lParam -1 an app opens the menu of whatever has keyboard
  focus, and at a position these frameworks ignore WM_CONTEXTMENU. A windowless item of a native
  control gets WM_CONTEXTMENU at its position.

**Guard tests** (`WinUiaMcp.Tests/GuardTests.cs`) scan the server source and fail on any of:
SendInput, mouse_event, keybd_event, SetCursorPos, SetForegroundWindow, BringWindowToTop,
AttachThreadInput, SetActiveWindow, SetFocus, ShowWindow, SendKeys, PostMessage, SendMessage
(outside the two message files, and there only with the messages listed above), SetWindowPos,
TerminateProcess, Kill and Process.Start. They also check that `AutoSetFocus` stays off and that
every tool resolves a target. A separate scenario suite runs the real server against fake apps and
counts injected mouse and keyboard events and foreground changes during every scenario; see
[docs/Development.md](docs/Development.md).

## Tools

| Tool | What it does |
|---|---|
| `list_windows` | The target's top-level windows, topmost first. For each: hwnd, pid, process, class, title, owner, visible/enabled/minimized, modal (its owner is disabled), dialog (#32770), recognized kind (`file_open`, `file_save`, `folder_picker`, `message_box`, `dialog`), foreground. |
| `describe_window` | A trimmed UIA tree of one window, one line per element: `[e12] Button "Save" id=1 {Invoke}`. Unnamed layout panes are folded away, scroll bars and title bars dropped, lists capped. Without an hwnd it shows the topmost enabled window, so the open modal dialog if there is one. A window that is not on screen (minimized, cloaked, another virtual desktop) is shown whole, with a note; a browser that wakes its accessibility only at the first request (WebView2, Teams) is read again. `format=json` returns the raw captured tree. |
| `find_elements` | Search by `automation_id`, `name`, `name_contains`, `control_type`, `class_name`. A name matches without its `&` mnemonic or its WPF/Avalonia `_` access key. Returns refs; a progress bar's or slider's value is its range value. |
| `invoke` | Press a button, menu item or link. WinForms buttons, native buttons, tool bar items, native popup menu items and links get a posted message (see above). A menu item with a submenu is expanded. A data grid cell is pressed through the one button inside it. Returns `invoked_pending` if a UIA press opened a modal loop. `context_menu=true` opens the element's context menu instead. When several elements share the name, the one that can be pressed is taken (WPF and WinUI repeat a name on the text inside an element); among nested ones, the outermost. |
| `find_cell` | One cell of a table, list view or data grid by a value in its row and its column's header (`row='Item 250', column='Value'`). Returns the cell's ref for `set_value`, `toggle`, `select` or `invoke`. Cell names are of no use there (a WinForms data grid names cells by row number, localized). |
| `set_value` | Set an edit box, combo box, spin box, slider or date/time picker. A Win32 edit box (single or multi-line) gets its text the way a paste does (EM_REPLACESEL), so the app hears of it; others get ValuePattern.SetValue (a combo box or spin box: the edit inside it). A check box takes `True`/`On` or `False`/`Off` (toggled), a combo box that takes no text gets the item selected, a number box or slider without a text value gets RangeValuePattern. A read-only field is refused. Returns the value read back; another line ending or number format of the same value counts as set. |
| `select` | SelectionItemPattern. Pass the item itself, or a container plus `item=<name>`; a collapsed combo is expanded and collapsed again. `mode` is select, add or remove. Where UIA's selection tells the app nothing (Win32 tabs, list boxes and combo boxes served by Windows' proxies, WinForms radio buttons) the server sends what a click sends. An item of a long list is looked up by the list itself (ItemContainerPattern). |
| `toggle` | TogglePattern, optionally to a wanted state (`On`/`Off`); a date/time picker's check box gets a posted click, a True/False cell without the pattern its Invoke, a data grid cell or list item the check box inside it, and an item whose check is its selection (a WinUI list in multiple mode) is added to or removed from the selection. |
| `expand_collapse` | ExpandCollapsePattern; a WinForms or native tool bar drop-down or split button gets a posted click on its arrow. |
| `read_text` | An element's name, value, TextPattern text and description. For a whole window: its static text (the message of a message box), its field values and its button labels. |
| `wait_for` | Wait for a window (by title, class or kind: dialog, modal, file_dialog, file_open, file_save, folder_picker, message_box) or for an element inside one to appear. With `gone=true`, wait for it to go away. `kind=modal` also finds a dialog drawn inside its window (WinUI's ContentDialog, `in_window: true`). |
| `close_window` | WindowPattern.Close on one named hwnd. Warns if the owner is left disabled; for native modals, prefer their Cancel button. |
| `file_dialog` | The high-level dialog tool, described below. |
| `message_box` | Find a message box or task dialog (including a file dialog's "replace?" or "not found" prompt), or a modal window an app draws itself with text and buttons (Qt, Avalonia, Java), and return its title, text and buttons. With `button=` (a label or an automation id such as `7` for No; a task dialog's `CommandButton_7` answers to `7` too), press that button. |

### `file_dialog`

`file_dialog(process=..., path=<full path>)` finds the target's file dialog, waiting up to
`timeout_ms` for it to appear. It then:

1. Puts the path into the file-name box.
2. Commits the name with EM_REPLACESEL (see above).
3. Checks that the box reads back the path.
4. Presses the confirm button through InvokePattern.
5. Waits for the dialog to close.

Other modes: `action=cancel` presses Cancel, and `action=inspect` reports the dialog's kind, title,
current folder and file-name box. `expect=open|save|folder` makes it check what it finds.

If the dialog asks a question, the result is `status=prompt` with the question's text and buttons;
answer it with `message_box`. Typical questions are "file exists, replace?" and "file not found".
For the replace question, `overwrite=true` answers Yes by itself.

How the dialogs are recognized, by control id, not by (localized) label:

| Dialog | File-name box | Confirm / Cancel |
|---|---|---|
| Open (common item dialog) | ComboBox `1148` (class ComboBox), Edit `1148` inside | Button `1` "Open", `2` |
| Save | ComboBox `FileNameControlHost` (AppControlHost), Edit `1001` inside | Button `1` "Save", `2` |
| Folder picker (FOS_PICKFOLDERS) | plain Edit `1152` directly under the dialog, no combo | Button `1` "Select Folder", `2` |
| Legacy Browse For Folder | tree plus optional edit; no `DUIViewWndClassName` host | `1` OK, `2` |
| Prompts (replace? / not found) | task dialog: Text `ContentText`, buttons `CommandButton_6` (Yes), `_7` (No), `_1` (OK) | |

All common item dialogs host their views in a `DUIViewWndClassName` pane. The current folder is
read from the breadcrumb toolbar, named `Address: C:\...` or, in German, `Adresse: ...`.

## Limitations

- **Controls on a tab page that is not selected are invisible.** They are hidden windows, and UIA
  leaves hidden windows out of its tree (control and raw view alike). Select the tab first; a
  search that finds nothing names the unselected tabs.
- **Date/time pickers that show names** (weekday, month name, AM/PM, e.g. "Montag, 14. Dezember
  2026") are not set; numeric pickers ("24.12.2026 18:30:00", "10:05:00") are. Give the value in the
  picker's own format; the error names the format it shows.
- **A spin box that ignores a value on its outer element** (legacy WinForms accessibility) gets it
  in the edit inside, automatically. A WinForms spin box takes typed text when the app next reads
  its value (or focus leaves it), as with a person's typing.
- **Not reachable yet** (each is a known gap of the scenario suite, with its reason in
  `WinUiaMcp.Scenarios/Harness/KnownGaps.cs`): a WinForms masked text box (it takes only typed
  characters), a month calendar, values in a property grid (not committed), self-painted controls
  without accessibility, the items of a tool bar split button's drop-down in apps built for .NET
  Framework 4.5, and an item deep in a huge virtual list of a .NET Framework app.
- **Per framework** (measured with the scenario suite):
  - **Java Swing** shows UIA nothing inside its windows. The Java Access Bridge is not a UIA
    provider; windows, modality and closing still work.
  - **WinUI 3** runs a button's click inside the UIA call. A click that opens a native dialog
    (MessageBoxW) blocks UIA until the dialog closes, and a posted click does not reach WinUI.
    ContentDialogs do not block.
  - **Lists without ItemContainerPattern** (Avalonia, Qt, WinUI's list views) show UIA only the
    rows on screen; a row further down cannot be found by name.
  - **Native menu bars** (Win32, wxWidgets) open only for the foreground window.
  - **Grid editors that open on a click** (native list views, MFC, Avalonia's and WinUI's data
    grids) and date pickers of Qt and WinUI cannot be set yet.
- **Microsoft Office** (measured with Office 16.0.20625):
  - **PowerPoint** shows UIA nothing of its slides (no child windows, empty control and raw views).
    The ribbon works.
  - **Outlook's mail body** has no route: typing as in Word crashed Outlook's editor. The subject
    and the address fields work.
  - **Every Office app takes the foreground** when it starts, and Word's dialogs when they open.
- **Targets out of sight.** A window that is cloaked or on another virtual desktop is driven as on
  screen. Windows' UIA proxy leaves the child windows of such a window out of its tree; the server
  adds them back from the windows themselves. A **minimized** window works too, with less:
  - WinForms lays a minimized form out at zero size, so its menu bar and tool bar cannot be used;
  - Avalonia's, WinUI's and WebView2's menus and context menus do not open while minimized;
  - a WebView2 page in a minimized window stops updating its accessibility tree.

  So keep a target cloaked or on another virtual desktop rather than minimized where you can.
- **The foreground stays with you.** The server never activates anything. Apps do activate their own
  windows (WinForms moves the focus into a page on every tab change, a dialog's owner is activated when
  the dialog closes), but Windows does not let an app you started yourself take the foreground from you
  that way, so you keep your window and keyboard while it works. (An app started by the program you are
  working in may take it: Windows passes that right down the process tree.)
- **Every call answers within 60 s** (plus its own `timeout_ms` for `wait_for`, `file_dialog` and
  `message_box`). UI Automation bounds each cross-process transaction, not a whole operation: one
  search through a 5,000-row list view of a 32-bit WinForms app ran for days. A UIA call cannot be
  stopped, so past the limit it finishes in the background and the answer says so; the app may
  answer slowly until then.
- **Lists longer than 5,000 rows are not searched through** by name: the app would have to produce
  every row (a 100,000-row virtual list in a .NET Framework app froze it). `select(item=...)` on
  the list looks the item up directly where the list can (ItemContainerPattern); the answer names
  lists that were skipped.
- **Searches walk the window level by level** instead of one UIA search call over the whole tree.
  They skip the children of buttons, edits and check boxes and search lists, trees and tables last,
  each on its own and within a few seconds, so a big list does not hold up finding a button. An
  item in a list is found by its name, wherever it is in the list.
- **An element that blocks its app's UI thread** freezes the app for every client on every read.
  The server returns the rest of the tree with that element marked `[did not answer: ...]`, and a
  search that timed out says so instead of reporting no match.
- **Labels are localized; ids are not.** The tools match names case-insensitively. To press a
  message box button on a non-English system, use its automation id (`6`/`7` or
  `CommandButton_6`/`CommandButton_7` for Yes/No).
- **Folder picker detection.** The modern picker is recognized by its Edit `1152`. An Open-style
  dialog is treated as a folder picker only by its confirm label (English and German are known) or
  with `expect=folder`.
- **Multi-select Open is not driven.** `path` is a single file.
- **Elevated targets** cannot be driven from a non-elevated server (UIPI).
- **One desktop.** The server works on the session it runs in.

## Developing and contributing

- **License:** MIT, see [LICENSE](LICENSE). The exe carries it and the notices of the .NET runtime and
  the packages it bundles inside: `WinUiaMcp.exe --license` prints them ([THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)).

- [CONTRIBUTING.md](CONTRIBUTING.md): the rules every change must keep.
- [docs/Development.md](docs/Development.md): everything needed to build the server, run the tests
  and build and run the fixture apps and the scenario suite. `pwsh scripts/check-prerequisites.ps1`
  reports what your machine has and lacks.
- [Fixtures/CONTRACT.md](Fixtures/CONTRACT.md): the fake app every framework builds, and how to add
  a framework.
