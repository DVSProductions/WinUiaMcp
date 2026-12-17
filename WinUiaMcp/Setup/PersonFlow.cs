namespace WinUiaMcp.Setup;

/// <summary>
/// What a double-click does: install (or update) for this user and register with the MCP clients, or, when the exe already runs
/// from the install location, show where it is registered and offer more registrations or an uninstall.
/// </summary>
internal static class PersonFlow
{
    public static int Run(SetupEnvironment env, TextWriter output, TextReader input, string? exePath, bool waitForEnter)
    {
        var code = 0;
        output.WriteLine($"WinUiaMcp {SetupCommand.Version()}");
        output.WriteLine("This program is an MCP server: your AI client (Claude Code, Claude Desktop, VS Code, Cursor) starts it.");
        output.WriteLine("Nothing is sent anywhere, and nothing is changed without your answer.");
        output.WriteLine();
        if (exePath is null || !File.Exists(exePath)) { output.WriteLine("Cannot tell which exe is running."); code = 1; }
        else if (Installer.IsInstalledLocation(env, exePath)) code = Manage(env, output, input, exePath);
        else code = Install(env, output, input, exePath);
        if (waitForEnter)
        {
            output.WriteLine();
            output.Write("Press Enter to close this window. ");
            input.ReadLine();
        }
        return code;
    }

    private static int Install(SetupEnvironment env, TextWriter output, TextReader input, string exePath)
    {
        var version = SetupCommand.Version();
        var installed = Installer.InstalledVersion(env);
        bool go;
        if (installed is null) go = Ask(output, input, $"Install win-uia {version} for this user? [Y/n] ", defaultYes: true);
        else if (installed == version) go = Ask(output, input, $"win-uia {version} is already installed. Install this copy over it? [y/N] ", defaultYes: false);
        else go = Ask(output, input, $"win-uia {installed} is installed. Update it to {version}? [Y/n] ", defaultYes: true);
        if (!go) { output.WriteLine("Nothing was changed."); return 0; }

        string target;
        try { target = Installer.Install(env, exePath, output); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            output.WriteLine($"Could not install to {env.InstallDirectory}: {e.Message}");
            return 1;
        }
        var failed = RegisterMore(env, output, input, target);
        output.WriteLine();
        output.WriteLine("Done. Restart your MCP clients.");
        return failed ? 1 : 0;
    }

    private static int Manage(SetupEnvironment env, TextWriter output, TextReader input, string exePath)
    {
        output.WriteLine($"win-uia {SetupCommand.Version()} is installed at {exePath}");
        output.WriteLine();
        var clients = McpClient.All(env);
        SetupCommand.ListClients(output, clients, exePath);
        var failed = false;
        while (true)
        {
            output.WriteLine();
            output.Write("[R]egister in more clients, [U]ninstall, or [Q]uit? ");
            var a = input.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(a) || a.StartsWith("q", StringComparison.OrdinalIgnoreCase)) break;
            if (a.StartsWith("r", StringComparison.OrdinalIgnoreCase)) failed |= RegisterMore(env, output, input, exePath);
            else if (a.StartsWith("u", StringComparison.OrdinalIgnoreCase))
            {
                if (!Ask(output, input, "Remove win-uia from every client and uninstall it? [y/N] ", defaultYes: false)) continue;
                failed |= !Installer.Uninstall(env, exePath, output);
                output.WriteLine("Restart your MCP clients.");
                break;
            }
        }
        return failed ? 1 : 0;
    }

    /// <summary>Registers <paramref name="exe"/> in the clients found that do not have it yet: one question for all, then per client.</summary>
    private static bool RegisterMore(SetupEnvironment env, TextWriter output, TextReader input, string exe)
    {
        var failed = false;
        var found = McpClient.All(env).Where(c => c.IsFound).ToList();
        var todo = found.Where(c => !(ConfigEditor.Read(c) is { Registration: Registration.Registered } s
                                      && string.Equals(s.Command, exe, StringComparison.OrdinalIgnoreCase))).ToList();
        if (found.Count == 0) { output.WriteLine("No MCP client found. The README shows the entry to add by hand."); return false; }
        if (todo.Count == 0) { output.WriteLine($"Already registered in: {string.Join(", ", found.Select(c => c.Name))}."); return false; }

        var chosen = new List<McpClient>();
        if (Ask(output, input, $"Register it in: {string.Join(", ", todo.Select(c => c.Name))}? [Y/n] ", defaultYes: true)) chosen = todo;
        else foreach (var c in todo) if (Ask(output, input, $"Register it in {c.Name}? [y/N] ", defaultYes: false)) chosen.Add(c);

        foreach (var c in chosen)
        {
            var r = ConfigEditor.Add(c, exe);
            output.WriteLine($"{c.Name,-18} {r.Message}");
            if (c.Id == "claude-code" && !r.Failed)
                output.WriteLine($"{"",-18} A running Claude Code writes this file itself and can overwrite the change; restart it, and `claude mcp add` is the alternative.");
            failed |= r.Failed;
        }
        return failed;
    }

    private static bool Ask(TextWriter output, TextReader input, string question, bool defaultYes)
    {
        output.Write(question);
        var a = input.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(a)) return defaultYes;
        return a.StartsWith("y", StringComparison.OrdinalIgnoreCase);
    }
}
