using System.Text;
using System.Text.Json.Nodes;
using WinUiaMcp.Setup;

namespace WinUiaMcp.Tests;

/// <summary>The setup command's config editing. Temp files only; the real client configs are never touched.</summary>
public sealed class SetupTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "winuia-setup-" + Guid.NewGuid().ToString("N"));
    private const string Exe = @"C:\Tools\WinUiaMcp.exe";

    public SetupTests() => Directory.CreateDirectory(_root);
    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private McpClient Client(string key = "mcpServers", bool type = false, string name = "mcp.json")
        => new("test", "Test", Path.Combine(_root, name), key, type, []);

    private static JsonObject Parse(string path) => (JsonObject)JsonNode.Parse(File.ReadAllText(path))!;

    [Fact]
    public void Adds_into_a_missing_file_and_creates_the_folder()
    {
        var c = new McpClient("t", "T", Path.Combine(_root, "new", "dir", "mcp.json"), "mcpServers", false, []);
        var r = ConfigEditor.Add(c, Exe);
        Assert.Equal(Outcome.Added, r.Outcome);
        var entry = Parse(c.ConfigPath)["mcpServers"]!["win-uia"]!;
        Assert.Equal(Exe, (string)entry["command"]!);
        Assert.Empty((JsonArray)entry["args"]!);
        Assert.Null(entry["type"]);
    }

    [Fact]
    public void Adds_into_an_empty_file()
    {
        var c = Client();
        File.WriteAllText(c.ConfigPath, "  \r\n");
        Assert.Equal(Outcome.Added, ConfigEditor.Add(c, Exe).Outcome);
        Assert.Equal(Exe, (string)Parse(c.ConfigPath)["mcpServers"]!["win-uia"]!["command"]!);
    }

    [Fact]
    public void Keeps_other_servers_and_other_keys_and_writes_stdio_type_where_the_client_wants_it()
    {
        var c = Client("servers", type: true);
        File.WriteAllText(c.ConfigPath, """
            { "theme": "dark", "count": 12345678901234567890, "servers": { "other": { "type": "http", "url": "https://example.test/mcp", "ümlaut": "ä" } }, "inputs": [1, 2] }
            """);
        Assert.Equal(Outcome.Added, ConfigEditor.Add(c, Exe).Outcome);
        var text = File.ReadAllText(c.ConfigPath);
        var root = Parse(c.ConfigPath);
        Assert.Equal("dark", (string)root["theme"]!);
        Assert.Contains("12345678901234567890", text);
        Assert.Contains("\"ümlaut\": \"ä\"", text);            // not escaped to \u00fc
        Assert.Equal("https://example.test/mcp", (string)root["servers"]!["other"]!["url"]!);
        Assert.Equal("stdio", (string)root["servers"]!["win-uia"]!["type"]!);
        Assert.Equal(2, ((JsonArray)root["inputs"]!).Count);
        Assert.Equal(new[] { "other", "win-uia" }, ((JsonObject)root["servers"]!).Select(p => p.Key).ToArray());
    }

    [Fact]
    public void Writes_indented_utf8_without_a_bom_and_a_backup_of_the_first_content()
    {
        var c = Client();
        const string original = "{\"a\":1}";
        File.WriteAllText(c.ConfigPath, original);
        ConfigEditor.Add(c, Exe);
        var bytes = File.ReadAllBytes(c.ConfigPath);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        Assert.Contains("\n  \"a\": 1", Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n"));
        Assert.Equal(original, File.ReadAllText(c.ConfigPath + ".winuia.bak"));
        // A second change does not replace the backup of the original.
        ConfigEditor.Add(c, @"C:\Other\WinUiaMcp.exe");
        Assert.Equal(original, File.ReadAllText(c.ConfigPath + ".winuia.bak"));
        Assert.False(File.Exists(c.ConfigPath + ".winuia.tmp"));
    }

    [Fact]
    public void Adding_twice_keeps_one_entry_and_updates_the_path()
    {
        var c = Client(type: true);
        ConfigEditor.Add(c, Exe);
        Assert.Equal(Outcome.Unchanged, ConfigEditor.Add(c, Exe).Outcome);
        var r = ConfigEditor.Add(c, @"D:\New\WinUiaMcp.exe");
        Assert.Equal(Outcome.Updated, r.Outcome);
        var servers = (JsonObject)Parse(c.ConfigPath)["mcpServers"]!;
        Assert.Single(servers);
        Assert.Equal(@"D:\New\WinUiaMcp.exe", (string)servers["win-uia"]!["command"]!);
    }

    [Fact]
    public void An_update_keeps_other_keys_of_the_entry()
    {
        var c = Client();
        File.WriteAllText(c.ConfigPath, """{ "mcpServers": { "win-uia": { "command": "C:\\Old.exe", "env": { "X": "1" } } } }""");
        Assert.Equal(Outcome.Updated, ConfigEditor.Add(c, Exe).Outcome);
        var entry = Parse(c.ConfigPath)["mcpServers"]!["win-uia"]!;
        Assert.Equal(Exe, (string)entry["command"]!);
        Assert.Equal("1", (string)entry["env"]!["X"]!);
    }

    [Fact]
    public void Reads_the_registered_path()
    {
        var c = Client();
        Assert.Equal(Registration.NoFile, ConfigEditor.Read(c).Registration);
        File.WriteAllText(c.ConfigPath, "{}");
        Assert.Equal(Registration.NoEntry, ConfigEditor.Read(c).Registration);
        ConfigEditor.Add(c, Exe);
        var s = ConfigEditor.Read(c);
        Assert.Equal(Registration.Registered, s.Registration);
        Assert.Equal(Exe, s.Command);
    }

    [Fact]
    public void Remove_deletes_only_the_win_uia_entry()
    {
        var c = Client();
        File.WriteAllText(c.ConfigPath, """{ "mcpServers": { "other": { "command": "x" }, "win-uia": { "command": "y" } }, "keep": true }""");
        Assert.Equal(Outcome.Removed, ConfigEditor.Remove(c).Outcome);
        var root = Parse(c.ConfigPath);
        Assert.True((bool)root["keep"]!);
        Assert.Equal(new[] { "other" }, ((JsonObject)root["mcpServers"]!).Select(p => p.Key).ToArray());
        Assert.Equal(Outcome.NotPresent, ConfigEditor.Remove(c).Outcome);
    }

    [Fact]
    public void Remove_from_a_missing_file_does_nothing()
    {
        var c = Client();
        Assert.Equal(Outcome.NotPresent, ConfigEditor.Remove(c).Outcome);
        Assert.False(File.Exists(c.ConfigPath));
    }

    [Theory]
    [InlineData("{ // a comment\n  \"servers\": {} }")]
    [InlineData("{ /* block */ \"servers\": {} }")]
    [InlineData("{ \"servers\": {}, }")]
    public void A_jsonc_file_is_refused_and_left_untouched(string text)
    {
        var c = Client("servers", type: true);
        File.WriteAllText(c.ConfigPath, text);
        var add = ConfigEditor.Add(c, Exe);
        Assert.True(add.Failed);
        Assert.Contains("\"win-uia\"", add.Message);             // the entry to add by hand
        Assert.Contains(Exe.Replace("\\", "\\\\"), add.Message);
        Assert.True(ConfigEditor.Remove(c).Failed);
        Assert.Equal(text, File.ReadAllText(c.ConfigPath));
        Assert.False(File.Exists(c.ConfigPath + ".winuia.bak"));
        Assert.Equal(Registration.Unreadable, ConfigEditor.Read(c).Registration);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[1, 2]")]
    [InlineData("{ \"mcpServers\": 5 }")]
    public void Broken_or_unexpected_content_is_refused_and_left_untouched(string text)
    {
        var c = Client();
        File.WriteAllText(c.ConfigPath, text);
        Assert.True(ConfigEditor.Add(c, Exe).Failed);
        Assert.Equal(text, File.ReadAllText(c.ConfigPath));
    }

    [Fact]
    public void Clients_are_found_by_their_config_file_or_folder_and_use_the_documented_keys()
    {
        var env = new SetupEnvironment(Path.Combine(_root, "u"), Path.Combine(_root, "u", "Roaming"), Path.Combine(_root, "u", "Local"));
        Directory.CreateDirectory(Path.Combine(env.UserProfile, ".cursor"));
        Directory.CreateDirectory(Path.Combine(env.AppData, "Code", "User"));
        File.WriteAllText(Path.Combine(env.UserProfile, ".claude.json"), "{}");
        var all = McpClient.All(env);
        Assert.Equal(new[] { "claude-code", "claude-desktop", "vscode", "vscode-insiders", "cursor" }, all.Select(c => c.Id).ToArray());
        Assert.Equal(new[] { "claude-code", "vscode", "cursor" }, all.Where(c => c.IsFound).Select(c => c.Id).ToArray());
        Assert.Equal("servers", all.Single(c => c.Id == "vscode").ServersKey);
        Assert.True(all.Single(c => c.Id == "claude-code").IncludeType);
        Assert.True(all.Single(c => c.Id == "vscode").IncludeType);
        Assert.False(all.Single(c => c.Id == "claude-desktop").IncludeType);
        Assert.EndsWith(Path.Combine("Claude", "claude_desktop_config.json"), all.Single(c => c.Id == "claude-desktop").ConfigPath);
        Assert.EndsWith(Path.Combine("Code - Insiders", "User", "mcp.json"), all.Single(c => c.Id == "vscode-insiders").ConfigPath);
    }

    [Fact]
    public void The_command_adds_removes_and_lists_in_a_temp_profile()
    {
        var env = new SetupEnvironment(Path.Combine(_root, "u"), Path.Combine(_root, "u", "Roaming"), Path.Combine(_root, "u", "Local"));
        Directory.CreateDirectory(Path.Combine(env.UserProfile, ".cursor"));
        var exe = Path.Combine(_root, "WinUiaMcp.exe");
        File.WriteAllText(exe, "x");
        var cursor = Path.Combine(env.UserProfile, ".cursor", "mcp.json");

        var o = new StringWriter();
        Assert.Equal(0, SetupCommand.Run(["setup", "--add", "all"], env, o, TextReader.Null, false, exe));
        Assert.Equal(exe, (string)Parse(cursor)["mcpServers"]!["win-uia"]!["command"]!);
        Assert.False(File.Exists(Path.Combine(env.AppData, "Claude", "claude_desktop_config.json")));   // not found: not created by "all"

        o = new StringWriter();
        Assert.Equal(0, SetupCommand.Run(["setup", "--list"], env, o, TextReader.Null, false, exe));
        Assert.Contains("registered: " + exe, o.ToString());

        o = new StringWriter();
        Assert.Equal(0, SetupCommand.Run(["setup", "--remove", "all"], env, o, TextReader.Null, false, exe));
        Assert.Empty((JsonObject)Parse(cursor)["mcpServers"]!);

        Assert.Equal(2, SetupCommand.Run(["setup", "--add", "nonsense"], env, new StringWriter(), TextReader.Null, false, exe));
        Assert.Equal(2, SetupCommand.Run(["setup", "--bogus"], env, new StringWriter(), TextReader.Null, false, exe));
    }

    [Fact]
    public void The_command_exits_non_zero_for_a_jsonc_config()
    {
        var env = new SetupEnvironment(Path.Combine(_root, "u"), Path.Combine(_root, "u", "Roaming"), Path.Combine(_root, "u", "Local"));
        var vs = Path.Combine(env.AppData, "Code", "User", "mcp.json");
        Directory.CreateDirectory(Path.GetDirectoryName(vs)!);
        File.WriteAllText(vs, "{ // c\n \"servers\": {} }");
        var exe = Path.Combine(_root, "WinUiaMcp.exe");
        File.WriteAllText(exe, "x");
        var o = new StringWriter();
        Assert.Equal(1, SetupCommand.Run(["setup", "--add", "vscode"], env, o, TextReader.Null, false, exe));
        Assert.Contains("\"servers\"", o.ToString());
        Assert.Equal("{ // c\n \"servers\": {} }", File.ReadAllText(vs));
    }

    [Fact]
    public void The_interactive_prompt_asks_per_client_and_honors_the_answer()
    {
        var env = new SetupEnvironment(Path.Combine(_root, "u"), Path.Combine(_root, "u", "Roaming"), Path.Combine(_root, "u", "Local"));
        Directory.CreateDirectory(Path.Combine(env.UserProfile, ".cursor"));
        Directory.CreateDirectory(Path.Combine(env.AppData, "Claude"));
        var exe = Path.Combine(_root, "WinUiaMcp.exe");
        File.WriteAllText(exe, "x");
        // Found, in order: claude-desktop, cursor. Say no to the first, yes to the second.
        var o = new StringWriter();
        Assert.Equal(0, SetupCommand.Run(["setup"], env, o, new StringReader("n\ny\n"), true, exe));
        Assert.False(File.Exists(Path.Combine(env.AppData, "Claude", "claude_desktop_config.json")));
        Assert.True(File.Exists(Path.Combine(env.UserProfile, ".cursor", "mcp.json")));
        // Not interactive: only lists.
        File.Delete(Path.Combine(env.UserProfile, ".cursor", "mcp.json"));
        SetupCommand.Run(["setup"], env, new StringWriter(), new StringReader("y\ny\n"), false, exe);
        Assert.False(File.Exists(Path.Combine(env.UserProfile, ".cursor", "mcp.json")));
    }

    [Theory]
    [InlineData(@"C:\Users\Me\Downloads\WinUiaMcp.exe", true)]
    [InlineData(@"C:\Users\Me\Downloads\sub\WinUiaMcp.exe", true)]
    [InlineData(@"C:\Users\Me\AppData\Local\Temp\x\WinUiaMcp.exe", true)]
    [InlineData(@"C:\Users\Me\AppData\Local\Programs\WinUiaMcp\WinUiaMcp.exe", false)]
    [InlineData(@"C:\Tools\WinUiaMcp.exe", false)]
    public void Downloads_and_temp_folders_are_volatile(string exe, bool volatileLocation)
    {
        var env = new SetupEnvironment(@"C:\Users\Me", @"C:\Users\Me\AppData\Roaming", @"C:\Users\Me\AppData\Local");
        Assert.Equal(volatileLocation, SetupCommand.IsVolatileLocation(exe, env, out _));
    }

    [Fact]
    public void Version_has_no_build_suffix()
        => Assert.DoesNotContain('+', SetupCommand.Version());

    [Fact]
    public void Claude_Code_config_follows_CLAUDE_CONFIG_DIR_and_defaults_to_the_profile()
    {
        var profile = Path.Combine(_root, "u");
        var second = Path.Combine(_root, "u", ".claude-b");
        Directory.CreateDirectory(second);
        var dflt = McpClient.All(new SetupEnvironment(profile, profile, profile)).Single(c => c.Id == "claude-code");
        Assert.Equal(Path.Combine(profile, ".claude.json"), dflt.ConfigPath);

        var viaVar = McpClient.All(new SetupEnvironment(profile, profile, profile, second)).Single(c => c.Id == "claude-code");
        Assert.Equal(Path.Combine(second, ".claude.json"), viaVar.ConfigPath);
        Assert.True(viaVar.IsFound);                                   // its folder exists
        Assert.False(McpClient.All(new SetupEnvironment(profile, profile, profile, Path.Combine(_root, "none"))).Single(c => c.Id == "claude-code").IsFound);
    }

    [Fact]
    public void The_claude_config_dir_option_addresses_a_second_setup()
    {
        var env = new SetupEnvironment(Path.Combine(_root, "u"), Path.Combine(_root, "u", "Roaming"), Path.Combine(_root, "u", "Local"));
        var second = Path.Combine(_root, "u", ".claude-b");
        Directory.CreateDirectory(second);
        File.WriteAllText(Path.Combine(second, ".claude.json"), "{ \"numStartups\": 3 }");
        var exe = Path.Combine(_root, "WinUiaMcp.exe");
        File.WriteAllText(exe, "x");

        var o = new StringWriter();
        Assert.Equal(0, SetupCommand.Run(["setup", "--claude-config-dir", second, "--add", "claude-code"], env, o, TextReader.Null, false, exe));
        var root = Parse(Path.Combine(second, ".claude.json"));
        Assert.Equal(3, (int)root["numStartups"]!);
        Assert.Equal("stdio", (string)root["mcpServers"]!["win-uia"]!["type"]!);
        Assert.False(File.Exists(Path.Combine(env.UserProfile, ".claude.json")));      // the default one is not touched
        Assert.Contains("claude mcp add", o.ToString());
        Assert.Contains("Restart Claude Code", o.ToString());

        o = new StringWriter();
        SetupCommand.Run(["setup", "--list", "--claude-config-dir", second], env, o, TextReader.Null, false, exe);
        Assert.Contains(Path.Combine(second, ".claude.json"), o.ToString());
        Assert.Contains("registered: " + exe, o.ToString());
    }

    [Fact]
    public void A_file_changed_between_read_and_write_is_read_again_and_the_other_change_survives()
    {
        var c = Client();
        File.WriteAllText(c.ConfigPath, "{\"session\": 1}");
        var reads = 0;
        ConfigEditor.BeforeWriteForTests = path =>
        {
            if (++reads != 1) return;
            // The client writes its own state right after we read.
            var stamp = File.GetLastWriteTimeUtc(path);
            File.WriteAllText(path, "{\"session\": 2, \"other\": true}");
            File.SetLastWriteTimeUtc(path, stamp.AddSeconds(5));
        };
        try
        {
            var r = ConfigEditor.Add(c, Exe);
            Assert.Equal(Outcome.Added, r.Outcome);
        }
        finally { ConfigEditor.BeforeWriteForTests = null; }
        Assert.Equal(2, reads);
        var root = Parse(c.ConfigPath);
        Assert.Equal(2, (int)root["session"]!);                       // the client's change was not overwritten
        Assert.True((bool)root["other"]!);
        Assert.Equal(Exe, (string)root["mcpServers"]!["win-uia"]!["command"]!);
    }

    [Fact]
    public void A_file_that_keeps_changing_is_not_written()
    {
        var c = Client();
        File.WriteAllText(c.ConfigPath, "{}");
        var n = 0;
        ConfigEditor.BeforeWriteForTests = path =>
        {
            File.WriteAllText(path, "{\"n\": " + (++n) + "}");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(n));
        };
        try
        {
            var r = ConfigEditor.Add(c, Exe);
            Assert.True(r.Failed);
            Assert.Contains("kept changing", r.Message);
        }
        finally { ConfigEditor.BeforeWriteForTests = null; }
        Assert.Equal(2, n);
        Assert.Null(Parse(c.ConfigPath)["mcpServers"]);
    }

    [Fact]
    public void Only_no_arguments_with_a_console_on_stdin_is_a_person()
    {
        Assert.False(SetupCommand.IsPerson(["setup"]));
        Assert.False(SetupCommand.IsPerson(["anything"]));
    }
}
