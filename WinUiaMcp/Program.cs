using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WinUiaMcp.Setup;
using WinUiaMcp.Tools;

// `--version` and `setup` are command-line modes of the same exe; with no arguments it is the MCP server below.
if (SetupCommand.Handles(args)) return SetupCommand.Run(args);
// Started by a person (double-click, or typed in a terminal: stdin is not redirected), not by an MCP client: set up instead.
if (SetupCommand.IsPerson(args)) return SetupCommand.RunAsPerson();

// stdout is the JSON-RPC channel; send any stray Console.Write* to stderr so it cannot corrupt frames.
Console.SetOut(Console.Error);

// Best effort: a copy a client held while an update replaced it was renamed to *.old-*; delete it now that it may be free.
SetupCommand.CleanupOldBesideThisExe();

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Logging.SetMinimumLevel(LogLevel.Warning);

builder.Services
    .AddMcpServer(o =>
    {
        o.ServerInfo = new() { Name = "win-uia", Version = typeof(UiaTools).Assembly.GetName().Version?.ToString(3) ?? "0.1.0" };
        o.ServerInstructions =
            "Drives native Windows UI (common file dialogs, message boxes, Win32/WinForms/WPF/Avalonia controls) through UI Automation patterns, " +
            "plus a few window messages to one named control where UI Automation cannot do the job (WinForms buttons and toolbars, Win32 tabs, Save dialog names). " +
            "Never the real mouse or keyboard, no focus or foreground changes, so the user can keep working. " +
            "Every call needs a target (pid, process or hwnd) and stays inside it. " +
            "Typical flow: list_windows(process=...) to see the app's windows and any open dialog; " +
            "file_dialog(process=..., path=<full path>) to answer an Open/Save/folder dialog; " +
            "message_box(process=..., button='OK') for a message box; " +
            "describe_window / find_elements to get refs, then invoke / set_value / select / toggle / expand_collapse / read_text. " +
            "wait_for waits for a window or element to appear or go away.";
    })
    .WithStdioServerTransport()
    .WithToolsFromAssembly(typeof(UiaTools).Assembly);

await builder.Build().RunAsync();
return 0;
