# Developing WinUiaMcp

Everything needed to build the server, run its tests, and build and run the fake apps ("fixtures")
the scenario suite drives. Rules for changes are in [CONTRIBUTING.md](../CONTRIBUTING.md); how to use
the server is in the [README](../README.md).

## Layout

| Folder | What |
|---|---|
| `WinUiaMcp/` | The MCP server (.NET 10, `net10.0-windows`). |
| `WinUiaMcp.Tests/` | Unit and guard tests. No desktop needed. |
| `WinUiaMcp.Scenarios/` | The scenario suite: starts the real server over stdio and drives the fixtures. Needs an interactive desktop and opens windows on it. |
| `Fixtures/` | One fake app per UI framework, all built to the same contract ([`Fixtures/CONTRACT.md`](../Fixtures/CONTRACT.md)). |
| `WinUiaMcp.TestApp/`, `WinUiaMcp.E2E/` | A small WinForms app that opens file dialogs and message boxes, and the end-to-end test that drives the server against it. Optional, see "End-to-end test". |
| `scripts/` | `check-prerequisites.ps1`, `run-scenarios.ps1`, and `vm-e2e.ps1` (optional). |

## Check what your machine has

```powershell
pwsh scripts/check-prerequisites.ps1
```

It reports, per tool and then per fixture, what is present and what is missing. It installs nothing
and starts nothing. Its exit code is 1 only when the .NET 10 SDK is missing.

## Prerequisites

Versions below are the ones the repository was built and measured with. Where nothing is said, any
recent version of the tool should do.

| Tool | Needed for | Notes |
|---|---|---|
| **.NET 10 SDK** | the server, the tests, the suite, and every C# fixture | `dotnet --list-sdks` must show a 10.x. The repository's `global.json` selects the Microsoft.Testing.Platform runner for `dotnet test`. |
| **PowerShell 7** (`pwsh`) | the scripts | |
| **Visual Studio 2022** (any edition) with the "Desktop development with C++" workload (MSVC v143) | the Win32, MFC and wxWidgets fixtures | Must be VS 2022: the build commands use the `Visual Studio 17 2022` generator. |
| the VS component "**C++ MFC for latest v143 build tools**" | the MFC fixture | Part of the C++ workload's optional components. A Spectre-mitigated-only MFC install also works. |
| **CMake** 3.25 or later | the Win32, MFC and wxWidgets fixtures | The Win32 and MFC projects ask for 3.20, the wxWidgets one for 3.25. |
| **vcpkg** | the wxWidgets fixture | wxWidgets 3.3.3 is built from `Fixtures/UiaFixture.Wx/vcpkg.json` (manifest mode, triplet `x64-windows`, baseline pinned in the file). Use the VS component "vcpkg package manager", or your own vcpkg and set `VCPKG_ROOT`. The first build downloads and compiles wxWidgets (several minutes) and needs network access. |
| **Python 3** and **PySide6** | the Qt fixture | `python -m pip install --user PySide6`. Measured with Python 3.13 and PySide6 6.12.1. There is no build step. |
| **JDK 21** or later, with the **Java Access Bridge** | the Java Swing fixture | The JDK's `bin` folder has `javac.exe` and `javaaccessbridge.dll`; Eclipse Temurin 21 and Microsoft's OpenJDK 21 both do. A JRE has no `javac`. Set `JAVA_HOME`, or put the JDK's `bin` on `PATH`. |
| **WebView2 Runtime** (Evergreen) | the WebView2 fixture | Preinstalled on current Windows 11 and with Microsoft Edge updates. The `Microsoft.Web.WebView2` package comes from NuGet. |
| **Windows App SDK** | the WinUI 3 fixture | Nothing to install: `Microsoft.WindowsAppSDK` 2.7.2 is a NuGet package and the app is unpackaged and self-contained (the runtime is copied next to the exe, about 160 MB). The restore downloads several hundred MB. |

NuGet packages (ModelContextProtocol, xunit.v3, Avalonia 12.2, the WinUI and WebView2 packages, the
.NET Framework reference assemblies) come from nuget.org through `nuget.config`. If your system drive
is short on space, point `NUGET_PACKAGES`, `TEMP` and `TMP` at another drive before you restore.

## Build the server and run the unit tests

```powershell
dotnet build WinUiaMcp.slnx -c Release
dotnet test WinUiaMcp.Tests -c Release       # unit and guard tests, no desktop needed
```

Use `-c Release` when an MCP client holds the Debug server open: a connected client locks the exe.
The solution also builds the scenario suite and the three WinForms fixtures (below). To publish the
server as one file, see the next section.

## Build the single-file exe yourself

Users do not need this: the exe is downloaded from the GitHub Releases page (the release workflow below
builds it). To build the same file:

```powershell
dotnet publish WinUiaMcp/WinUiaMcp.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

Use `-r win-arm64` for ARM. The result is one file, about 78 MB:
`WinUiaMcp\bin\Release\net10.0-windows\win-x64\publish\WinUiaMcp.exe`. It is self-contained, so the PC
that runs it needs no .NET. A plain `dotnet build WinUiaMcp.slnx` writes
`WinUiaMcp\bin\Debug\net10.0-windows\WinUiaMcp.exe`, which needs the .NET 10 runtime. A connected MCP client
keeps its exe locked: stop the client before you build over it, or publish to another folder (`-o`).
The exe is the MCP server when started with redirected stdin (as every client does), and the interactive
setup when a person starts it (see "The `setup` command").

## Continuous integration

`.github/workflows/build.yml` runs on every push and pull request, on `windows-latest`: it builds
`WinUiaMcp.slnx`, runs `WinUiaMcp.Tests`, and runs the scenario project's harness-only tests
(`-class WinUiaMcp.Scenarios.KnownGapsTests -class WinUiaMcp.Scenarios.HarnessTests`). Those classes read the
fixture catalog and the known-gap table and open no window. **The scenario suite itself does not run
in CI**: it needs an interactive desktop and the toolchain of every fixture, so run it locally before
a change to the server.

`.github/workflows/release.yml` runs on a tag `v*` (which must equal `<Version>` in
`WinUiaMcp/WinUiaMcp.csproj`, and `CHANGELOG.md` must have a section `## <version>`: it becomes the
release's notes). It publishes the single-file exe for `win-x64` and `win-arm64`
and creates a GitHub release with the two exes (`WinUiaMcp-win-x64.exe`, `WinUiaMcp-win-arm64.exe`) and a
`SHA256SUMS.txt`. There is no zip: the exe carries the LICENSE and `THIRD-PARTY-NOTICES.txt` inside (embedded
resources, printed by `--license`). The exes are not signed. The winget manifest template is in
`packaging/winget/`.

## The `setup` command

`WinUiaMcp/Setup/` holds the command-line modes of the exe (`setup`, `--version`); with no arguments
the exe is the MCP server when stdin is redirected (every MCP client starts it so), and the interactive setup
when it is not (a double-click, or typed in a terminal). The code edits the clients' JSON config files directly and starts no
process (the guard tests forbid it). Its tests, `WinUiaMcp.Tests/SetupTests.cs`, use temp files only.
Do not run `setup --add` or `--remove` against your real configs while developing; `setup --list` only reads.

## Notices

`THIRD-PARTY-NOTICES.txt` lists the packages and the .NET runtime the exe bundles, with their licenses. Regenerate it
after a package version changes: publish for `win-x64`, then `pwsh scripts/update-third-party-notices.ps1` (it reads
`WinUiaMcp.deps.json` and the NuGet cache; the Apache-2.0 text is `packaging/licenses/Apache-2.0.txt`), and rebuild.

## Trying the installer without touching your machine

Set `WINUIAMCP_SANDBOX=<folder>` and every root the install, setup and uninstall use (user profile, app data, install folder and
the Apps & features key and the RunOnce key, which move under `HKCU\Software\WinUiaMcpTests`) lives inside that folder or key. Without it
they are the real ones. The unit tests use injected roots, never the real ones.

## Build the fixtures

Each fixture folder has a `fixture.json` that says how the suite starts it (`command`, `args`), what
it supports, and how to build it (`build`). The suite does **not** build fixtures that are outside
the solution: build the ones you want first. Where a fixture says `{Configuration}`, the suite uses
the configuration it was built in, normally Release.

| Key | Folder | Build | Needs |
|---|---|---|---|
| `net10-x64`, `netfx-x86`, `netfx45-x86` | `Fixtures/UiaFixture.Net`, `.NetFx`, `.NetFx45` | `dotnet build WinUiaMcp.slnx -c Release` (part of the solution) | .NET 10 SDK |
| `wpf-net10` | `Fixtures/UiaFixture.Wpf/Net10` | `dotnet build Fixtures/UiaFixture.Wpf/Net10 -c Release` | .NET 10 SDK |
| `wpf-netfx` | `Fixtures/UiaFixture.Wpf/NetFx` | `dotnet build Fixtures/UiaFixture.Wpf/NetFx -c Release` | .NET 10 SDK |
| `avalonia12` | `Fixtures/UiaFixture.Avalonia` | `dotnet build Fixtures/UiaFixture.Avalonia -c Release` | .NET 10 SDK |
| `winui3` | `Fixtures/UiaFixture.WinUI` | `dotnet build Fixtures/UiaFixture.WinUI -c Release` | .NET 10 SDK |
| `webview2` | `Fixtures/UiaFixture.WebView2` | `dotnet build Fixtures/UiaFixture.WebView2 -c Release` | .NET 10 SDK, WebView2 Runtime |
| `win32-native` | `Fixtures/UiaFixture.Win32` | `cmake -S Fixtures/UiaFixture.Win32 -B Fixtures/UiaFixture.Win32/build -A x64` then `cmake --build Fixtures/UiaFixture.Win32/build --config Release` | VS 2022 C++, CMake |
| `mfc` | `Fixtures/UiaFixture.Mfc` | `cmake -S Fixtures/UiaFixture.Mfc -B Fixtures/UiaFixture.Mfc/obj -G "Visual Studio 17 2022" -A x64` then `cmake --build Fixtures/UiaFixture.Mfc/obj --config Release` | VS 2022 C++ with MFC, CMake |
| `wxwidgets` | `Fixtures/UiaFixture.Wx` | `pwsh Fixtures/UiaFixture.Wx/build.ps1` | VS 2022 C++, CMake, vcpkg (found through `-VcpkgRoot`, then `VCPKG_ROOT`, then any VS 2022 edition) |
| `qt6-pyside` | `Fixtures/UiaFixture.Qt` | none | Python 3, PySide6 |
| `java-swing` | `Fixtures/UiaFixture.Swing` | `pwsh Fixtures/UiaFixture.Swing/build.ps1` | JDK 21 (found through `-Jdk`, then `JAVA_HOME`, then `PATH`) |

Notes per fixture, with more in the fixture's own `README.md`:

- **wxWidgets:** everything vcpkg builds stays inside `Fixtures/UiaFixture.Wx` (`build/`, `.vcpkg/`;
  both ignored by git). The program is `Fixtures/UiaFixture.Wx/build/Release/UiaFixtureWx.exe`.
- **Java Swing:** `fixture.json` starts it as `{java}`, which the suite resolves to
  `%JAVA_HOME%\bin\java.exe` when that exists and to `java` on `PATH` otherwise. The fixture turns the
  Java Access Bridge on for its own JVM with a command-line option; nothing is changed on the
  machine (no `jabswitch`, no registry write).
- **Qt:** run as `python -I Fixtures/UiaFixture.Qt/fixture.py`. `python` must be the one that has
  PySide6.
- **MFC:** `CMakeLists.txt` finds MFC's libraries itself, so it works with the regular or the
  Spectre-mitigated MFC install. Build `--config Debug` too if you run the suite in Debug.

## Run the scenario suite

The suite starts the real server and the fixtures and **opens windows on your desktop**, so run it
on a desktop where that is fine. It never moves the mouse or types.

```powershell
dotnet build WinUiaMcp.slnx -c Release
# build the fixtures you want, see above
pwsh scripts/run-scenarios.ps1                         # every fixture that is found, one lane per framework
pwsh scripts/run-scenarios.ps1 -Framework wpf-net10    # one framework
pwsh scripts/run-scenarios.ps1 -Framework wpf-net10 -Class ControlScenarios
pwsh scripts/run-scenarios.ps1 -State cloaked          # or minimized, desktop: targets kept out of sight
```

A fixture that is not built makes its scenarios fail when they try to start it, so name the ones you
built with `-Framework`. A whole run takes about 17 minutes for every framework.

Directly, without the lock and the lanes of the script:

```powershell
WinUiaMcp.Scenarios\bin\Release\net10.0-windows\WinUiaMcp.Scenarios.exe -noLogo
WinUiaMcp.Scenarios\bin\Release\net10.0-windows\WinUiaMcp.Scenarios.exe -noLogo -method "WinUiaMcp.Scenarios.Scenarios.Big_dialog"
```

A run that does **not** open any window, to check that the suite and its fixture catalog are intact:

```powershell
WinUiaMcp.Scenarios\bin\Release\net10.0-windows\WinUiaMcp.Scenarios.exe -noLogo -class WinUiaMcp.Scenarios.KnownGapsTests
```

What a run does:

- **Every scenario on every framework**, with a fresh server each, so a call left hanging in one
  cannot decide the next. Each scenario ends with two checks of the server's promise to disturb no
  one: "no synthetic mouse or keyboard input" (low-level hooks count injected events) and "no target
  window took the foreground" (a WinEvent hook sees each foreground change, confirmed against the real
  foreground window; an app activating a window within itself while the person keeps theirs is only
  noted). A change is recorded, not failed, and put down to the one call it happened in.
- **The apps run outside your editor's process tree.** Windows lets a process take the foreground when
  the foreground app started it, and passes that right down the process tree, so an app started by a
  suite running inside your editor could take the foreground where a user's own app could not. The
  script therefore starts `WinUiaMcp.Scenarios.Launcher` once per run through a one-off scheduled task
  (deleted at once), and the harness asks it over a named pipe to start every app. The launcher starts
  only programs under the repository or ones the script names (Python, Java, Office), and answers only
  your own user. `-InTree` starts the apps from the suite itself instead; the matrix header says which.
- **The matrix.** Every run writes `artifacts/scenarios/matrix.md` (one row per step, one column per
  framework: verdict, outcome, duration) and `matrix.jsonl` (every answer in full). With `-State`
  the matrix is also copied to `matrix-<state>.md`.
- **Known gaps.** A step listed in `WinUiaMcp.Scenarios/Harness/KnownGaps.cs` or in a fixture's
  `gaps.json` skips instead of failing, with the reason. When a fix lands the step passes and the
  run fails until its entry is removed, so the list stays true.
- **One run at a time.** `run-scenarios.ps1` takes a machine-wide lock, so two checkouts never use
  the desktop together.

Environment variables the suite reads:

| Variable | Meaning |
|---|---|
| `WINUIA_SERVER` | Path of a `WinUiaMcp.exe` to measure instead of the one just built. |
| `WINUIA_FRAMEWORKS` | Comma list of fixture keys to run. |
| `WINUIA_RESULTS` | Folder for the matrix and logs (default `artifacts/scenarios`). |
| `WINUIA_TARGET_STATE`, `WINUIA_DESKTOP` | The target state (`minimized`, `cloaked`, `desktop`) and the virtual desktop for `desktop`. `run-scenarios.ps1 -State` sets them. |
| `WINUIA_PROBE` | Path of a JSON list of tool calls for `ProbeTests`, which runs them with the guards on. How to explore a new kind of target before writing scenarios. |
| `WINUIA_OFFICE` | Set by `run-scenarios.ps1 -Office`. |
| `WINUIA_LAUNCHER` | The launcher's pipe, set by `run-scenarios.ps1`; without it the harness starts apps itself. |
| `UIAFIXTURE_TRACE_ACTIVATION` | A file the C# fixtures write to whenever one of their windows is activated or gets the focus, with the call stack (a CBT hook): how to find out which code in an app takes the foreground. |
| `JAVA_HOME` | The JDK that the Swing fixture is built and run with. |

### Office scenarios

`WinUiaMcp.Scenarios/OfficeScenarios.cs` runs only on request, one scenario at a time, because it
uses the Office installation of the person running it: `pwsh scripts/run-scenarios.ps1 -Office`
(about a minute).

- Word, Excel and PowerPoint get throwaway files the scenario writes itself, and the checks read
  the saved files back.
- Outlook is read, then gets a draft with a test subject that is closed without saving. Nothing named
  Send is ever pressed. Outlook is started only when it is not running, and closed only if the
  scenario started it.
- Teams is read, and a search is typed and cleared; it is never started or ended.

## End-to-end test in a virtual machine (optional)

This part is optional and **needs VM tooling that is not in this repository** (a way to push files
to a clean Windows VM and run a command in it). Nothing else depends on it.

`WinUiaMcp.TestApp` opens an Open, Save or folder dialog, a message box or a task dialog, owned by
its main form the way an app's own dialogs are. `WinUiaMcp.E2E` drives the real server over stdio
against it, with a "bystander" window holding the foreground, and writes the recorded dialog trees
to a `work\fixtures` folder. Fresh recordings become the `WinUiaMcp.Tests/Fixtures` set.

`scripts/vm-e2e.ps1` is the guest-side runner. It runs the E2E as a one-shot interactive scheduled
task, because guest-control processes have no desktop. The steps, with your own VM tooling:

1. Publish the three projects self-contained into one folder (the commands are in the script's
   header).
2. Zip it and copy the zip to `C:\Users\Public\uia-e2e.zip` in the VM.
3. Copy `scripts\vm-e2e.ps1` to the VM.
4. Run `& C:\Users\Public\vm-e2e.ps1` in the VM (add `-Only open,save -NoWait` to start a subset and
   poll the log).
