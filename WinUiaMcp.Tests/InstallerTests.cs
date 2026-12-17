using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.Win32;
using WinUiaMcp.Setup;

namespace WinUiaMcp.Tests;

/// <summary>The install, update and uninstall flows. Temp folders and a throwaway HKCU key only: never the real configs,
/// the real install folder or the real Apps &amp; features entry.</summary>
public sealed class InstallerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "winuia-inst-" + Guid.NewGuid().ToString("N"));
    private readonly string _regRoot = @"Software\WinUiaMcpTests\" + Guid.NewGuid().ToString("N");
    private readonly SetupEnvironment _env;
    private readonly string _source;
    private readonly List<Process> _running = [];

    public InstallerTests()
    {
        var profile = Path.Combine(_root, "u");
        _env = new SetupEnvironment(profile, Path.Combine(profile, "AppData", "Roaming"), Path.Combine(profile, "AppData", "Local"),
            null, Path.Combine(_root, "inst", "WinUiaMcp"), _regRoot, _regRoot + @"\RunOnce");
        Directory.CreateDirectory(Path.Combine(profile, ".cursor"));                  // Cursor is "found"
        Directory.CreateDirectory(Path.Combine(_root, "Downloads"));
        _source = Path.Combine(profile, "Downloads", "WinUiaMcp.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(_source)!);
        File.WriteAllText(_source, "new build");
    }

    public void Dispose()
    {
        StopRunning();
        try { Registry.CurrentUser.DeleteSubKeyTree(_regRoot, false); } catch { }
        try { using var parent = Registry.CurrentUser.OpenSubKey(@"Software\WinUiaMcpTests"); if (parent is { SubKeyCount: 0 }) { parent.Dispose(); Registry.CurrentUser.DeleteSubKey(@"Software\WinUiaMcpTests", false); } } catch { }
        try { Directory.Delete(_root, true); } catch { }
    }

    private string CursorFile => Path.Combine(_env.UserProfile, ".cursor", "mcp.json");
    private string? RunOnceValue() { using var k = Registry.CurrentUser.OpenSubKey(_regRoot + @"\RunOnce"); return k?.GetValue("WinUiaMcpUninstall") as string; }
    private RegistryValueKind RunOnceKind() { using var k = Registry.CurrentUser.OpenSubKey(_regRoot + @"\RunOnce")!; return k.GetValueKind("WinUiaMcpUninstall"); }
    private RegistryKey? Entry() => Registry.CurrentUser.OpenSubKey(_regRoot + "\\WinUiaMcp");

    /// <summary>Makes <paramref name="path"/> a really running exe (a copy of ping.exe, hidden): Windows then refuses to overwrite or
    /// delete it, but lets it be renamed, which is the case an installed copy is in while an MCP client runs it.</summary>
    private void RunAsAClient(string path)
    {
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), path, overwrite: true);
        var p = Process.Start(new ProcessStartInfo(path, "127.0.0.1 -t") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        _running.Add(p);
    }

    private void StopRunning()
    {
        foreach (var p in _running) { try { p.Kill(); p.WaitForExit(5000); } catch { } p.Dispose(); }
        _running.Clear();
    }

    private int Person(string answers, out string output, string? exe = null, SetupEnvironment? env = null)
    {
        var o = new StringWriter();
        var code = PersonFlow.Run(env ?? _env, o, new StringReader(answers), exe ?? _source, waitForEnter: true);
        output = o.ToString();
        return code;
    }

    [Fact]
    public void A_fresh_install_copies_the_exe_registers_the_clients_and_writes_the_apps_entry()
    {
        Assert.Equal(0, Person("\ny\n\n", out var o));        // Enter = install, y = register in Cursor, Enter = close
        Assert.Contains("Install win-uia", o);
        Assert.Contains("Register it in: Cursor?", o);
        Assert.Contains("Done. Restart your MCP clients.", o);
        Assert.EndsWith("Press Enter to close this window. ", o);
        Assert.Equal("new build", File.ReadAllText(_env.InstalledExe));
        Assert.Equal(_env.InstalledExe, (string)((JsonObject)JsonNode.Parse(File.ReadAllText(CursorFile))!)["mcpServers"]!["win-uia"]!["command"]!);

        using var k = Entry()!;
        Assert.Equal("WinUiaMcp", k.GetValue("DisplayName"));
        Assert.Equal(SetupCommand.Version(), k.GetValue("DisplayVersion"));
        Assert.Equal("Valentino Saitz", k.GetValue("Publisher"));
        Assert.Equal(_env.InstallDirectory, k.GetValue("InstallLocation"));
        Assert.Equal(_env.InstalledExe, k.GetValue("DisplayIcon"));
        Assert.Equal(1, k.GetValue("NoModify"));
        Assert.Equal(1, k.GetValue("NoRepair"));
        Assert.True((int)k.GetValue("EstimatedSize")! >= 1);
        Assert.Equal($"\"{_env.InstalledExe}\" uninstall", k.GetValue("UninstallString"));
    }

    [Fact]
    public void Declining_the_install_changes_nothing()
    {
        Assert.Equal(0, Person("n\n\n", out var o));
        Assert.Contains("Nothing was changed.", o);
        Assert.False(File.Exists(_env.InstalledExe));
        Assert.False(File.Exists(CursorFile));
        Assert.Null(Entry());
    }

    [Fact]
    public void A_per_client_choice_is_offered_when_the_group_answer_is_no()
    {
        Assert.Equal(0, Person("y\nn\ny\n\n", out var o));     // install, not all, Cursor yes
        Assert.Contains("Register it in Cursor?", o);
        Assert.True(File.Exists(CursorFile));
    }

    [Fact]
    public void An_update_over_a_copy_a_client_holds_renames_it_aside_and_the_old_file_is_cleaned_up_once_free()
    {
        Person("y\ny\n\n", out _);                                              // install "new build"
        File.WriteAllText(_source, "newer build");
        using (var k = Registry.CurrentUser.OpenSubKey(_regRoot + "\\WinUiaMcp", true)!) k.SetValue("DisplayVersion", "0.0.9");
        RunAsAClient(_env.InstalledExe);                                         // a client runs the installed copy
        var runningLength = new FileInfo(_env.InstalledExe).Length;

        Assert.Equal(0, Person("y\n\n", out var o));                             // update; the client is already registered
        Assert.Contains("Update it to", o);
        Assert.Contains("is in use; moved it to WinUiaMcp.exe.old-", o);
        Assert.Contains("Already registered in: Cursor", o);
        Assert.Equal("newer build", File.ReadAllText(_env.InstalledExe));
        var old = Directory.GetFiles(_env.InstallDirectory, "WinUiaMcp.exe.old-*").Single();
        Assert.Equal(runningLength, new FileInfo(old).Length);
        using (var k = Entry()!) Assert.Equal(SetupCommand.Version(), k.GetValue("DisplayVersion"));

        Assert.Equal(0, Installer.CleanupOld(_env.InstallDirectory));            // still held: stays
        Assert.True(File.Exists(old));
        StopRunning();
        Assert.Equal(1, Installer.CleanupOld(_env.InstallDirectory));            // free now: gone
        Assert.False(File.Exists(old));
    }

    [Fact]
    public void Running_from_the_install_location_offers_more_registrations_and_a_quit()
    {
        Installer.Install(_env, _source, TextWriter.Null);
        Assert.Equal(0, Person("r\ny\nq\n\n", out var o, _env.InstalledExe));
        Assert.Contains($"installed at {_env.InstalledExe}", o);
        Assert.Contains("[R]egister in more clients, [U]ninstall, or [Q]uit?", o);
        Assert.Contains("Register it in: Cursor?", o);
        Assert.True(File.Exists(CursorFile));
        Assert.NotNull(Entry());
    }

    [Fact]
    public void Uninstall_removes_the_registrations_the_entry_and_the_files_but_keeps_other_servers()
    {
        Installer.Install(_env, _source, TextWriter.Null);
        File.WriteAllText(Path.Combine(_env.InstallDirectory, "extra.txt"), "x");
        Directory.CreateDirectory(Path.GetDirectoryName(CursorFile)!);
        File.WriteAllText(CursorFile, """{ "mcpServers": { "other": { "command": "x" }, "win-uia": { "command": "y" } } }""");

        var o = new StringWriter();
        Assert.Equal(0, SetupCommand.Run(["uninstall", "--yes"], _env, o, TextReader.Null, interactive: false, exePath: _source));
        var servers = (JsonObject)((JsonObject)JsonNode.Parse(File.ReadAllText(CursorFile))!)["mcpServers"]!;
        Assert.Equal(new[] { "other" }, servers.Select(p => p.Key).ToArray());
        Assert.Null(Entry());
        Assert.False(Directory.Exists(_env.InstallDirectory));
        Assert.Contains("Removed the Apps & features entry.", o.ToString());
    }

    [Fact]
    public void Uninstall_from_the_installed_exe_renames_it_aside_and_names_the_folder()
    {
        Installer.Install(_env, _source, TextWriter.Null);
        RunAsAClient(_env.InstalledExe);                                         // this is the running exe

        var o = new StringWriter();
        Assert.Equal(0, SetupCommand.Run(["uninstall", "--yes"], _env, o, TextReader.Null, false, _env.InstalledExe));
        Assert.Null(Entry());
        Assert.False(File.Exists(_env.InstalledExe));
        var left = Directory.GetFiles(_env.InstallDirectory);
        Assert.Single(left);
        Assert.Contains("WinUiaMcp.exe.old-", left[0]);
        Assert.Contains(_env.InstallDirectory, o.ToString());
        Assert.Contains("removed at your next sign-in", o.ToString());
        Assert.Equal($"\"{Path.Combine(Environment.SystemDirectory, "cmd.exe")}\" /c rmdir /s /q \"{_env.InstallDirectory}\"", RunOnceValue());
        Assert.Equal(RegistryValueKind.String, RunOnceKind());

        StopRunning();
        Installer.CleanupOld(_env.InstallDirectory);                             // a later run or install clears it
        Assert.Empty(Directory.GetFiles(_env.InstallDirectory));
    }

    [Fact]
    public void Uninstall_leaves_a_config_with_comments_alone_and_says_so()
    {
        Installer.Install(_env, _source, TextWriter.Null);
        var text = "{ // mine\n \"mcpServers\": { \"win-uia\": { \"command\": \"y\" } } }";
        File.WriteAllText(CursorFile, text);
        var o = new StringWriter();
        Assert.Equal(1, SetupCommand.Run(["uninstall", "--yes"], _env, o, TextReader.Null, false, _source));
        Assert.Equal(text, File.ReadAllText(CursorFile));
        Assert.Contains("by hand", o.ToString());
        Assert.Null(Entry());                                                    // the rest still happened
    }

    [Fact]
    public void The_uninstall_command_asks_on_a_console_and_answering_no_changes_nothing()
    {
        Installer.Install(_env, _source, TextWriter.Null);
        Assert.Equal(0, SetupCommand.Run(["uninstall"], _env, new StringWriter(), new StringReader("n\n"), true, _source));
        Assert.NotNull(Entry());
        Assert.True(File.Exists(_env.InstalledExe));
    }

    [Fact]
    public void Setup_install_uses_the_same_install_and_writes_the_entry()
    {
        var o = new StringWriter();
        Assert.Equal(0, SetupCommand.Run(["setup", "--install", "--add", "cursor"], _env, o, TextReader.Null, false, _source));
        Assert.True(File.Exists(_env.InstalledExe));
        Assert.NotNull(Entry());
        Assert.Equal(_env.InstalledExe, (string)((JsonObject)JsonNode.Parse(File.ReadAllText(CursorFile))!)["mcpServers"]!["win-uia"]!["command"]!);
    }

    [Fact]
    public void The_license_and_the_third_party_notices_are_embedded_and_printed()
    {
        var o = new StringWriter();
        Assert.Equal(0, SetupCommand.Run(["--license"], _env, o, TextReader.Null, false, _source));
        var text = o.ToString();
        Assert.Contains("Copyright (c) 2026 Valentino Saitz", text);
        Assert.Contains("THIRD-PARTY NOTICES", text);
        Assert.Contains("ModelContextProtocol 2.2.0", text);
        Assert.Contains("Interop.UIAutomationClient", text);
        Assert.Contains("Microsoft.Extensions.Hosting", text);
        Assert.Contains("Apache License", text);
    }

    [Fact]
    public void The_install_location_is_recognized_by_path()
    {
        Assert.True(Installer.IsInstalledLocation(_env, _env.InstalledExe.ToUpperInvariant()));
        Assert.False(Installer.IsInstalledLocation(_env, _source));
        Assert.False(Installer.IsInstalledLocation(_env, null));
    }

    [Fact]
    public void Nothing_is_scheduled_when_the_whole_folder_could_be_deleted_in_place()
    {
        Installer.Install(_env, _source, TextWriter.Null);
        Assert.Equal(0, SetupCommand.Run(["uninstall", "--yes"], _env, new StringWriter(), TextReader.Null, false, _source));
        Assert.False(Directory.Exists(_env.InstallDirectory));
        Assert.Null(RunOnceValue());
    }

    [Theory]
    [InlineData(@"{root}")]                                    // a parent
    [InlineData(@"{root}\inst")]
    [InlineData(@"C:\")]                                       // a drive root
    [InlineData(@"D:\")]
    [InlineData(@"{managed}\..")]
    [InlineData(@"{managed}\..\WinUiaMcp")]                    // a .. part, even though it ends up in the same place
    [InlineData(@"{root}\inst\Other")]                         // another folder
    [InlineData(@"{managed}\sub")]                             // a child
    [InlineData(@"{managed}"" & del C:\*.* & ""x")]            // quotes and &
    [InlineData(@"{managed}&calc")]
    [InlineData(@"{managed}|x")]
    [InlineData(@"{managed}>x")]
    [InlineData(@"{managed}<x")]
    [InlineData(@"{managed}^x")]
    [InlineData(@"{managed}%TEMP%")]
    [InlineData(@"")]
    [InlineData(@"   ")]
    [InlineData("{managed}\nrmdir x")]
    [InlineData(@"\\server\share\WinUiaMcp")]
    [InlineData(@"{root}\inst\WinUiaMcp.old")]
    public void A_folder_that_is_not_exactly_the_install_folder_schedules_nothing(string template)
    {
        var folder = template.Replace("{root}", _root).Replace("{managed}", _env.InstallDirectory);
        Assert.False(Installer.ScheduleFolderRemoval(_env, folder, out var why));
        Assert.NotEmpty(why);
        Assert.Null(RunOnceValue());
        using var parent = Registry.CurrentUser.OpenSubKey(_regRoot + @"\RunOnce");
        Assert.Null(parent);                                                     // not even the key was created
    }

    [Fact]
    public void The_install_folder_itself_is_accepted_in_odd_spellings()
    {
        var m = _env.InstallDirectory;
        Assert.True(Installer.ScheduleFolderRemoval(_env, m + @"\", out _));
        Assert.True(Installer.ScheduleFolderRemoval(_env, m.ToUpperInvariant(), out _));
        Assert.Contains($"\"{m}\"", RunOnceValue());
    }

    [Fact]
    public void An_install_folder_whose_own_path_has_a_shell_character_is_never_used()
    {
        var env = _env with { InstallDir = Path.Combine(_root, "a&b", "WinUiaMcp") };
        Assert.False(Installer.ScheduleFolderRemoval(env, env.InstallDir!, out _));
        Assert.Null(RunOnceValue());
    }

    [Fact]
    public void A_pending_cleanup_is_cancelled_by_every_kind_of_install()
    {
        void Pending() { Assert.True(Installer.ScheduleFolderRemoval(_env, _env.InstallDirectory, out _)); Assert.NotNull(RunOnceValue()); }

        Pending();
        Person("y\ny\n\n", out _);                                               // fresh install through the double-click
        Assert.Null(RunOnceValue());

        Pending();
        File.WriteAllText(_source, "newer");
        using (var k = Registry.CurrentUser.OpenSubKey(_regRoot + @"\WinUiaMcp", true)!) k.SetValue("DisplayVersion", "0.0.1");
        Person("y\n\n", out _);                                                  // an update
        Assert.Null(RunOnceValue());

        Pending();
        Assert.Equal(0, SetupCommand.Run(["setup", "--install", "--add", "cursor"], _env, new StringWriter(), TextReader.Null, false, _source));
        Assert.Null(RunOnceValue());                                             // setup --install
    }

    [Fact]
    public void Uninstall_then_reinstall_before_the_next_sign_in_leaves_no_cleanup_behind()
    {
        Installer.Install(_env, _source, TextWriter.Null);
        RunAsAClient(_env.InstalledExe);
        SetupCommand.Run(["uninstall", "--yes"], _env, new StringWriter(), TextReader.Null, false, _env.InstalledExe);
        Assert.NotNull(RunOnceValue());
        StopRunning();
        Installer.Install(_env, _source, TextWriter.Null);
        Assert.Null(RunOnceValue());
        Assert.True(File.Exists(_env.InstalledExe));
    }
}
