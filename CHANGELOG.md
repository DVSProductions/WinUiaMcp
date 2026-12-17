# Changelog

## 0.1.0

First release.

WinUiaMcp is a local MCP server (stdio) that lets an AI agent operate native Windows programs the way
an assistive tool would, through UI Automation, without touching your mouse, keyboard, focus or the
foreground window. Nothing is sent anywhere.

- **File dialogs and message boxes.** Answer Open, Save and folder dialogs with a full path, including
  Save dialogs that ignore a name set the usual way, and the "replace?" and "not found" questions that
  follow. Read and answer message boxes and task dialogs, in any Windows language (buttons can be
  addressed by id).
- **Controls.** List windows, describe a window as a short tree, find elements, and press buttons,
  menu items and links; set text, combo boxes, spin boxes, sliders and date/time pickers; select list
  and tree items and tabs; toggle check boxes; expand and collapse; read text and values; find a cell
  of a table or data grid by row and column; wait for a window or element; close a window.
- **Frameworks.** Tested against fake apps in Win32, WinForms (.NET Framework 4.5, 4.8 and .NET 10),
  WPF, MFC, wxWidgets, Qt, Avalonia, WinUI 3 and WebView2, with the limits of each documented in the
  README. Java Swing windows can be listed and closed but show nothing inside. Word, Excel and
  PowerPoint work in part.
- **Windows that are out of sight.** Minimized windows, windows hidden by the desktop manager and
  windows on another virtual desktop can be driven, with the limits listed in the README.
- **Scoped and safe.** Every call names one target (process or window) and stays inside it. The server
  starts and ends no process. A few window messages go to one named control where UI Automation cannot do
  the job; tests pin exactly which.
- **Download one file and double-click it.** `WinUiaMcp.exe` (x64 or arm64) from the GitHub Releases page installs
  itself for your user (no administrator rights), registers with your MCP clients, adds an Apps & features entry
  and can be updated by double-clicking a newer one. `WinUiaMcp.exe uninstall` (or Apps & features) removes it.
  Nothing to build. Also available through winget.
- **Setup.** `WinUiaMcp.exe setup` registers the server in Claude Code, Claude Desktop, VS Code
  (and Insiders) and Cursor, and removes it again; `--version` prints the version.
- A single self-contained file per architecture, for Windows x64 and arm64 (not code-signed).
- MIT license; the exe carries the license and the third-party notices (`--license`).
