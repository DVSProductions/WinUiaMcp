using System.Reflection;

namespace WinUiaMcp.Setup;

/// <summary>
/// The command-line side of the exe: <c>--version</c> and <c>setup</c>. With no arguments the exe is the MCP server
/// and none of this runs. The code edits the clients' config files directly and starts no program.
/// </summary>
internal static class SetupCommand
{
    private const string Usage = """
        Usage:
          WinUiaMcp.exe                       run as the MCP server (stdio); this is what an MCP client starts
          WinUiaMcp.exe --version             print the version
          WinUiaMcp.exe --license             print the license and the third-party notices
          WinUiaMcp.exe uninstall [--yes]     remove win-uia from every client, the Apps & features entry and the installed files
          (double-clicking the exe, or running it with no arguments in a terminal, installs it for this user and registers it)
          WinUiaMcp.exe setup                 list the MCP clients found and whether win-uia is registered in each;
                                              on an interactive console, then ask per client whether to add it
          WinUiaMcp.exe setup --list          only list
          WinUiaMcp.exe setup --add <client|all>      register this exe as the win-uia server
          WinUiaMcp.exe setup --remove <client|all>   remove the win-uia entry
          WinUiaMcp.exe setup --claude-config-dir <folder>   address a second Claude Code setup (default: CLAUDE_CONFIG_DIR, else the user profile)
          WinUiaMcp.exe setup --install       first copy this exe to %LOCALAPPDATA%\Programs\WinUiaMcp and register that copy
        Clients: claude-code, claude-desktop, vscode, vscode-insiders, cursor
        """;

    public static bool Handles(string[] args) => args.Length > 0 && (args[0] is "setup" or "uninstall" or "--license" or "--version" or "-v" or "--help" or "-h" or "/?");

    /// <summary>No arguments and stdin not redirected: a person started the exe, not an MCP client.</summary>
    public static bool IsPerson(string[] args) => args.Length == 0 && !Console.IsInputRedirected;

    public static int RunAsPerson()
        => PersonFlow.Run(SetupEnvironment.Current(), Console.Out, Console.In, Environment.ProcessPath, waitForEnter: true);

    /// <summary>When the exe runs from the install folder, deletes leftover .old-* copies that are free now.</summary>
    public static void CleanupOldBesideThisExe()
    {
        try
        {
            var env = SetupEnvironment.Current();
            if (Installer.IsInstalledLocation(env, Environment.ProcessPath)) Installer.CleanupOld(env.InstallDirectory);
        }
        catch (Exception) { /* never let housekeeping stop the server */ }
    }

    public static string Version()
    {
        var v = typeof(SetupCommand).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? typeof(SetupCommand).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        var plus = v.IndexOf('+');
        return plus >= 0 ? v[..plus] : v;
    }

    public static int Run(string[] args)
        => Run(args, SetupEnvironment.Current(), Console.Out, Console.In, !Console.IsInputRedirected && !Console.IsOutputRedirected, Environment.ProcessPath);

    public static int Run(string[] args, SetupEnvironment env, TextWriter output, TextReader input, bool interactive, string? exePath)
    {
        if (args[0] is "--version" or "-v") { output.WriteLine($"WinUiaMcp {Version()}"); return 0; }
        if (args[0] is "--help" or "-h" or "/?") { output.WriteLine(Usage); return 0; }
        if (args[0] == "--license") { output.WriteLine(Notices.Read("LICENSE")); output.WriteLine(); output.WriteLine(Notices.Read("THIRD-PARTY-NOTICES.txt")); return 0; }
        if (args[0] == "uninstall") return Uninstall(args, env, output, input, interactive, exePath);

        string? add = null, remove = null;
        var list = false;
        var install = false;
        string? claudeDir = null;
        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--list": list = true; break;
                case "--install": install = true; break;
                case "--claude-config-dir" when i + 1 < args.Length:
                    claudeDir = Environment.ExpandEnvironmentVariables(args[++i]);
                    break;
                case "--add" or "--remove" when i + 1 < args.Length && !args[i + 1].StartsWith('-'):
                    if (args[i] == "--add") add = args[++i]; else remove = args[++i];
                    break;
                default:
                    output.WriteLine($"Unknown or incomplete option: {args[i]}");
                    output.WriteLine(Usage);
                    return 2;
            }
        }
        if (add is not null && remove is not null) { output.WriteLine("Use --add or --remove, not both."); return 2; }

        if (claudeDir is not null) env = env with { ClaudeConfigDir = claudeDir };
        var clients = McpClient.All(env);
        var found = clients.Where(c => c.IsFound).ToList();
        IReadOnlyList<McpClient> Pick(string which)
        {
            if (which.Equals("all", StringComparison.OrdinalIgnoreCase)) return found;
            var c = clients.FirstOrDefault(x => x.Id.Equals(which, StringComparison.OrdinalIgnoreCase));
            if (c is null) { output.WriteLine($"Unknown client '{which}'. Clients: {string.Join(", ", clients.Select(x => x.Id))}, all."); return []; }
            return [c];
        }

        // The exe that gets registered: this one, or with --install a copy of it in a stable folder.
        var needsExe = add is not null || (remove is null && !list && interactive && found.Count > 0);
        string? registered = exePath;
        if (needsExe)
        {
            if (!IsRegistrable(exePath, out var problem)) { output.WriteLine(problem); return 1; }
            if (install)
            {
                try { registered = Installer.Install(env, exePath!, output); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    output.WriteLine($"Could not install to {env.InstallDirectory}: {e.Message}. If a client has that copy open, close the client and try again.");
                    return 1;
                }
            }
            else if (IsVolatileLocation(exePath!, env, out var where))
            {
                output.WriteLine($"Warning: this exe is in {where}. A registration with this path breaks when the file moves or the folder is cleaned.");
                output.WriteLine("Run it again with --install to copy it to %LOCALAPPDATA%\\Programs\\WinUiaMcp\\WinUiaMcp.exe and register that copy.");
            }
        }

        if (remove is not null)
        {
            var targets = Pick(remove);
            if (targets.Count == 0) return remove.Equals("all", StringComparison.OrdinalIgnoreCase) ? Report(output, "No MCP client found.") : 2;
            var failed = false;
            foreach (var c in targets)
            {
                var r = ConfigEditor.Remove(c);
                output.WriteLine($"{c.Name,-18} {r.Message}");
                if (r.Outcome == Outcome.Removed && c.Id == "claude-code") output.WriteLine($"{"",-18} Restart Claude Code: a running one writes this file itself and can overwrite the change. `claude mcp remove` is the alternative.");
                failed |= r.Failed;
            }
            return failed ? 1 : 0;
        }

        if (add is not null)
        {
            var targets = Pick(add);
            if (targets.Count == 0) return add.Equals("all", StringComparison.OrdinalIgnoreCase) ? Report(output, "No MCP client found.") : 2;
            var failed = false;
            foreach (var c in targets) failed |= AddTo(c, registered!, output);
            return failed ? 1 : 0;
        }

        // setup / setup --list: show what is there.
        output.WriteLine($"win-uia {Version()} at {exePath}");
        output.WriteLine();
        ListClients(output, clients, exePath);

        var anyFailed = false;
        if (!list && interactive && found.Count > 0)
        {
            output.WriteLine();
            foreach (var c in found)
            {
                var s = ConfigEditor.Read(c);
                if (s.Registration == Registration.Registered && string.Equals(s.Command, registered, StringComparison.OrdinalIgnoreCase)) continue;
                output.Write($"Register win-uia in {c.Name}? [y/N] ");
                var answer = input.ReadLine()?.Trim();
                if (answer is not null && answer.StartsWith("y", StringComparison.OrdinalIgnoreCase)) anyFailed |= AddTo(c, registered!, output);
            }
        }
        return anyFailed ? 1 : 0;
    }

    internal static void ListClients(TextWriter output, IReadOnlyList<McpClient> clients, string? thisExe)
    {
        foreach (var c in clients)
        {
            var isFound = c.IsFound;
            output.WriteLine($"{c.Name,-18} {(!isFound ? "not found" : Describe(ConfigEditor.Read(c), thisExe))}");
            if (isFound) output.WriteLine($"{"",-18} {c.ConfigPath}");
        }
        if (!clients.Any(c => c.IsFound)) output.WriteLine("No MCP client found.");
    }

    private static int Uninstall(string[] args, SetupEnvironment env, TextWriter output, TextReader input, bool interactive, string? exePath)
    {
        var yes = args.Skip(1).Contains("--yes");
        if (args.Skip(1).Any(a => a != "--yes")) { output.WriteLine("Usage: WinUiaMcp.exe uninstall [--yes]"); return 2; }
        if (!yes && interactive)
        {
            output.Write("Remove win-uia from every MCP client and delete the installed files? [y/N] ");
            if (!(input.ReadLine()?.Trim().StartsWith("y", StringComparison.OrdinalIgnoreCase) ?? false)) { output.WriteLine("Nothing was changed."); return 0; }
        }
        var ok = Installer.Uninstall(env, exePath, output);
        output.WriteLine("Restart your MCP clients.");
        if (interactive && !yes) { output.Write("Press Enter to close this window. "); input.ReadLine(); }
        return ok ? 0 : 1;
    }

    private static int Report(TextWriter output, string line) { output.WriteLine(line); return 0; }

    private static bool AddTo(McpClient c, string exe, TextWriter output)
    {
        var r = ConfigEditor.Add(c, exe);
        output.WriteLine($"{c.Name,-18} {r.Message}");
        if (r.Outcome is Outcome.Added or Outcome.Updated or Outcome.Removed)
            output.WriteLine($"{"",-18} " + (c.Id == "claude-code"
                ? "Restart Claude Code: a running one writes this file itself and can overwrite the change. `claude mcp add` is the alternative."
                : $"Restart {c.Name} to load it."));
        return r.Failed;
    }

    private static string Describe(Status s, string? thisExe) => s.Registration switch
    {
        Registration.NoFile => "no config file yet, win-uia is not registered",
        Registration.NoEntry => "win-uia is not registered",
        Registration.Registered when s.Command is null => "win-uia is registered (no command found in the entry)",
        Registration.Registered => $"win-uia is registered: {s.Command}"
            + (File.Exists(s.Command) ? "" : " (that file does not exist)")
            + (string.Equals(s.Command, thisExe, StringComparison.OrdinalIgnoreCase) ? "" : " (not this exe)"),
        _ => $"cannot read the config: {s.Detail}",
    };

    private static bool IsRegistrable(string? exePath, out string problem)
    {
        problem = "";
        if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) { problem = "Cannot tell which exe is running."; return false; }
        var name = Path.GetFileName(exePath);
        if (name.Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
        { problem = "Run the published WinUiaMcp.exe directly, not through dotnet."; return false; }
        return true;
    }

    /// <summary>True when the exe is in a folder people empty or move things out of: Downloads, Desktop or a temp folder.</summary>
    internal static bool IsVolatileLocation(string exePath, SetupEnvironment env, out string where)
    {
        var full = Path.GetFullPath(exePath);
        var places = new (string Name, string? Path)[]
        {
            ("Downloads", Path.Combine(env.UserProfile, "Downloads")),
            ("the Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)),
            ("a temp folder", Path.GetTempPath()),
            ("a temp folder", Path.Combine(env.UserProfile, "AppData", "Local", "Temp")),
        };
        foreach (var (name, p) in places)
        {
            if (string.IsNullOrEmpty(p)) continue;
            var root = Path.GetFullPath(p).TrimEnd('\\') + "\\";
            if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) { where = name; return true; }
        }
        where = "";
        return false;
    }
}
