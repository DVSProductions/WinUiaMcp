namespace WinUiaMcp.Setup;

/// <summary>Where a user's profile and roaming application data are. Tests point these at temp folders.</summary>
internal sealed record SetupEnvironment(string UserProfile, string AppData, string LocalAppData, string? ClaudeConfigDir = null,
    string? InstallDir = null, string? UninstallRoot = null, string? RunOnceRoot = null)
{
    /// <summary>Where the exe is installed for this user.</summary>
    public string InstallDirectory => InstallDir ?? Path.Combine(LocalAppData, "Programs", "WinUiaMcp");
    public string InstalledExe => Path.Combine(InstallDirectory, "WinUiaMcp.exe");

    /// <summary>The HKCU key whose subkey "WinUiaMcp" is the Apps &amp; features entry.</summary>
    public string UninstallRootKey => UninstallRoot ?? @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    /// <summary>The HKCU key whose values Windows runs once at the next sign-in. Injected in tests and the sandbox, never the real one there.</summary>
    public string RunOnceRootKey => RunOnceRoot ?? @"Software\Microsoft\Windows\CurrentVersion\RunOnce";

    /// <summary>The install folder the installer manages, as it would be without any injection.</summary>
    public string ManagedInstallDirectory => InstallDir ?? Path.Combine(LocalAppData, "Programs", "WinUiaMcp");

    /// <summary>Set WINUIAMCP_SANDBOX to a folder to make every root (profile, app data, install folder, uninstall key) a throwaway
    /// one inside it, for trying the whole flow without touching the real ones.</summary>
    public static SetupEnvironment Current()
    {
        if (Environment.GetEnvironmentVariable("WINUIAMCP_SANDBOX") is { Length: > 0 } box)
        {
            var profile = Path.Combine(Path.GetFullPath(box), "profile");
            var id = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(profile)))[..8];
            return new(profile, Path.Combine(profile, "AppData", "Roaming"), Path.Combine(profile, "AppData", "Local"), null,
                null, @"Software\WinUiaMcpTests\sandbox-" + id, @"Software\WinUiaMcpTests\sandbox-" + id + "-RunOnce");
        }
        return new(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } d ? d : null);
    }

    /// <summary>The folder with Claude Code's .claude.json: CLAUDE_CONFIG_DIR (or --claude-config-dir) when given,
    /// else the user profile, where the file sits next to the .claude folder.</summary>
    public string ClaudeCodeDir => string.IsNullOrWhiteSpace(ClaudeConfigDir) ? UserProfile : Path.GetFullPath(ClaudeConfigDir);
}

/// <summary>One MCP client the setup command knows: its config file and the shape of its server entry.</summary>
/// <param name="Id">The name used on the command line.</param>
/// <param name="ServersKey">The top-level key that holds the servers ("mcpServers" or "servers").</param>
/// <param name="IncludeType">Whether the entry carries <c>"type": "stdio"</c>.</param>
/// <param name="Markers">The client counts as found when any of these files or folders exists.</param>
internal sealed record McpClient(string Id, string Name, string ConfigPath, string ServersKey, bool IncludeType, string[] Markers)
{
    public const string ServerName = "win-uia";

    public bool IsFound => File.Exists(ConfigPath) || Markers.Any(m => File.Exists(m) || Directory.Exists(m));

    public static IReadOnlyList<McpClient> All(SetupEnvironment env) =>
    [
        new("claude-code", "Claude Code", Path.Combine(env.ClaudeCodeDir, ".claude.json"), "mcpServers", true,
            string.IsNullOrWhiteSpace(env.ClaudeConfigDir) ? [Path.Combine(env.UserProfile, ".claude")] : [env.ClaudeCodeDir]),
        new("claude-desktop", "Claude Desktop", Path.Combine(env.AppData, "Claude", "claude_desktop_config.json"), "mcpServers", false,
            [Path.Combine(env.AppData, "Claude")]),
        new("vscode", "VS Code", Path.Combine(env.AppData, "Code", "User", "mcp.json"), "servers", true,
            [Path.Combine(env.AppData, "Code", "User")]),
        new("vscode-insiders", "VS Code Insiders", Path.Combine(env.AppData, "Code - Insiders", "User", "mcp.json"), "servers", true,
            [Path.Combine(env.AppData, "Code - Insiders", "User")]),
        new("cursor", "Cursor", Path.Combine(env.UserProfile, ".cursor", "mcp.json"), "mcpServers", false,
            [Path.Combine(env.UserProfile, ".cursor")]),
    ];
}
