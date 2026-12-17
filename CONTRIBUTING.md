# Contributing to WinUiaMcp

Thank you for helping. The server's whole value is a promise: it operates other people's programs
without disturbing the person at the desk. These rules protect that promise. Read them before you
change the server.

Build, test and fixture setup: [docs/Development.md](docs/Development.md).

## The rules

### 1. No injected input

The server never moves the mouse, types on the keyboard or sends any input that goes through the
system's input queue. A change must not add a call to any of: `SendInput`, `mouse_event`,
`keybd_event`, `SetCursorPos`, `SendKeys`, or anything that does the same thing under another name
(for example `Robot`-style helpers or a library that wraps them).

### 2. No focus or foreground change

The server never changes which window is in the foreground and never moves keyboard focus.
That rules out `SetForegroundWindow`, `BringWindowToTop`, `AttachThreadInput`, `SetActiveWindow`,
`SetFocus`, `AllowSetForegroundWindow`, `SwitchToThisWindow`, `ShowWindow` and `SetWindowPos`.
UI Automation's own `AutoSetFocus` must stay switched off (`Uia_auto_set_focus_is_switched_off`
checks it); otherwise UIA moves focus on every pattern call.

Be careful with the MSAA default action: some of Windows' own proxies carry it out as a real mouse
click. It is not used on elements those proxies serve.

### 3. Every call is scoped to one target

Every tool takes a target (`pid`, `process` or `hwnd`) and stays inside that process's windows and
the windows they own. A new tool must resolve its target with `TargetSpec.Parse(...)`, which refuses
an empty target (`Every_tool_requires_a_target` checks every `[McpServerTool]`). Element refs are
bound to their window and refused outside the target. Nothing may search the whole desktop.

### 4. Window messages: one named window, and only approved messages

UI Automation cannot do everything, so the server may post or send a window message, but only:

- to **one window the caller named** (a control found inside the target, never a broadcast and never
  `HWND_BROADCAST` or the desktop);
- from **`WinUiaMcp/Native/EditControl.cs` or `WinUiaMcp/Native/ControlMessages.cs`**, the only two
  files where `SendMessage` and `PostMessage` may appear at all;
- with a message that `WinUiaMcp.Tests/GuardTests.cs` approves. That test lists the allowed message
  constants and the allowed call shapes (`The_edit_control_exception_sends_only_selection_and_replace_messages`,
  `The_control_message_exceptions_send_only_the_approved_messages`). Characters go one at a time from
  the text given, key messages carry only the arrow and menu keys of the server's own enums, and menu
  keys go only to an open native popup menu.

A message is approved only when it is the narrowest thing that works. To add one:

1. Show, with a measurement on a real framework, that UI Automation cannot do the job, and say why
   (what the app did, what the call returned).
2. Make the message reach one named window and nothing else. A posted message does not use the
   input queue and does not move the cursor; check that the scenario suite's input guard still sees
   no injected input and no foreground change.
3. Add the message to the allowed lists in `GuardTests.cs` in the same change, with a comment that
   names the control and the framework it is for. A message the guard does not list fails the build.
4. Describe it in the README's list of window messages.

### 5. The server starts and kills nothing

No `Process.Start`, no `Kill`, no `TerminateProcess`. There is **one sanctioned exception, and it is not a call in our code**: a running exe cannot
delete itself, so `uninstall` writes one `RunOnce` value, `WinUiaMcpUninstall`, and Windows runs `cmd.exe /c rmdir /s /q "<install folder>"` at
the next sign-in. It is built in one place (`Installer.ScheduleFolderRemoval`), only from the install folder the installer manages
(checked after `GetFullPath`: never a parent, a drive root, a `..` path, or a path with quotes or `&|<>^%`), is cancelled by every install,
and `GuardTests` pins that `rmdir` and `cmd.exe` appear nowhere else. Do not add other commands to it. The only way the server closes anything is
`close_window` on a window the caller named by hwnd, through WindowPattern, which is a normal close
request.

### 6. `setup` edits files and starts nothing

The `setup` command changes other programs' config files. It must keep every other key and value,
back up a file before its first change, and refuse (not rewrite) a file it cannot round-trip, such as
one with comments. Tests use temp files only, never a real config.

### 7. A read-only field is refused

`set_value` does not write to a read-only field, also where a lower-level setter would.

## Guard tests

`WinUiaMcp.Tests/GuardTests.cs` scans the server source for forbidden calls and pins the approved
messages. The scenario suite adds a second, runtime check: during every scenario it counts injected
mouse and keyboard events (low-level hooks) and foreground changes (a WinEvent hook).

**A new guard test must fail on a mutant before it is trusted.** A guard that has never failed may
be guarding nothing: a pattern with a typo, a scan that finds no files, an assertion that is always
true. For every guard test you add or change:

1. Write the test and see it pass on the correct code.
2. Break the code on purpose in the way the guard is meant to catch (add the forbidden call, add a
   message the list does not allow, drop the target check), and see the test **fail** and name the
   offending line.
3. Revert the mutant, and see it pass again.

Say in the pull request that you did this and what the mutant was. `The_scan_sees_the_server_sources`
exists for the same reason: if the scan found nothing to scan, every forbidden-call test would
pass.

## The scenario suite

`WinUiaMcp.Scenarios` runs the real server against the fixture apps and records one verdict per step
in `artifacts/scenarios/matrix.md`. A change to the server is judged by it.

**A failing step is either fixed or listed as a known gap with its measured reason. Nothing else.**

- If the fixture is wrong, fix the fixture. If the server is wrong, fix the server. Do not change
  the server or the suite just to make a step pass.
- If the step cannot pass, add it to `WinUiaMcp.Scenarios/Harness/KnownGaps.cs` (or to the
  fixture's `gaps.json` when it is that framework's own limit, such as Swing having no system
  message box). Each entry needs an `id`, the scenario, the step, the frameworks it holds for, and a
  `why` that states what was **measured**: what the app or UI Automation did, not a guess. Give the
  date or the version where it matters.
- Use a gap only for what the framework cannot have or what UI Automation cannot reach there. A
  fixture bug is never a gap.
- When a fix lands, the step passes and the run fails ("fixed") until its gap entry is removed, so
  the list stays true. Remove the entry in the same change.
- Update the README's limitations when a gap appears or disappears.

## Adding a framework

A framework is one folder under `Fixtures/` with its source, a `fixture.json`, an optional
`gaps.json` and a `README.md`. Nothing outside the folder is edited: not the suite, not the server,
not the solution file. The full recipe is [Fixtures/CONTRACT.md](Fixtures/CONTRACT.md), "Adding a
framework". The short version:

1. Build the contract's windows (`settings`, `big`, `huge`, `controls`) with the same titles,
   automation ids, names, starting values and log lines. The WinForms code in `Fixtures/Shared` is
   the reference: when CONTRACT.md and that code disagree, the code wins.
2. Write `fixture.json`: `key`, `title`, `command` and `args` (a path relative to the folder, with
   `{Configuration}`, or a program on `PATH` or `{java}`; `{Folder}` in `args`), `scenarios`,
   `options`, `ids` where the framework's ids differ, `order`, and `build`. A scenario or option it
   does not list is skipped for it, not failed.
3. List in `gaps.json` the steps that cannot pass, with the measured reason.
4. Write the README: what it is, how to build it, what it leaves out.
5. Keep build output out of git (`bin/`, `obj/` are already ignored; add a `.gitignore` in the folder
   for anything else). Do not hard-code paths from your machine: find a toolchain through an
   environment variable or `vswhere`, and say in the README how.
6. Run it: `pwsh scripts/run-scenarios.ps1 -Framework <key>`.

A fixture must also keep the same promise as the server:

- Never inject input (no `SendInput`, `keybd_event`, `mouse_event`, `SetCursorPos`,
  `SetForegroundWindow`). The suite counts injected input during every server call.
- Never take the foreground with `--no-activate`, in the main window or in a dialog.
- Close cleanly on `WM_CLOSE`; the harness closes fixtures that way and kills them only afterward.
- Stay one small app: the contract, nothing more.

## Style

- American English, plain direct sentences, in code, comments and documentation. No em dashes.
- State what was measured, and on what (framework, Windows or Office version). A claim about how a
  framework behaves needs a measurement behind it.
- Keep a change small and say which rule above it touches, if any.

## Before you open a pull request

```powershell
dotnet build WinUiaMcp.slnx -c Release
dotnet test WinUiaMcp.Tests -c Release
```

Both must pass. If you changed the server's behavior, also run the scenarios for the frameworks
your change can affect, and include the matrix rows that changed. Do not run the suite while
someone else uses the desktop and does not expect windows to open: it opens and closes fake apps.
