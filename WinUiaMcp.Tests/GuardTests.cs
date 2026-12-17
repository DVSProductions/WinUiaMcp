using System.Text.RegularExpressions;

namespace WinUiaMcp.Tests;

/// <summary>
/// The server's promise is "patterns only": no synthetic input, no cursor, no focus or foreground
/// changes, no process killing. These scan the server sources so a later change cannot quietly add
/// one of those calls. A deliberate synthetic-input fallback would have to live in its own,
/// separately described tool and be allowed here explicitly.
/// </summary>
public class GuardTests
{
    private static readonly string ServerDir = Path.Combine(RepoRoot(), "WinUiaMcp");

    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "WinUiaMcp.slnx"))) return d.FullName;
        throw new DirectoryNotFoundException("repo root (WinUiaMcp.slnx) not found");
    }

    private static IEnumerable<(string File, int Line, string Text)> SourceLines()
    {
        foreach (var f in Directory.EnumerateFiles(ServerDir, "*.cs", SearchOption.AllDirectories))
        {
            if (f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            var lines = File.ReadAllLines(f);
            for (var i = 0; i < lines.Length; i++)
            {
                var code = lines[i];
                var comment = code.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) code = code[..comment];
                if (code.TrimStart().StartsWith("///", StringComparison.Ordinal) || code.TrimStart().StartsWith("*", StringComparison.Ordinal)) continue;
                yield return (Path.GetRelativePath(ServerDir, f), i + 1, code);
            }
        }
    }

    public static TheoryData<string> Forbidden() => new(
        @"\bSendInput\b", @"\bmouse_event\b", @"\bkeybd_event\b", @"\bSetCursorPos\b",
        @"\bSetForegroundWindow\b", @"\bBringWindowToTop\b", @"\bAttachThreadInput\b", @"\bSetActiveWindow\b",
        @"\bSetFocus\b", @"\bAllowSetForegroundWindow\b", @"\bShowWindow\b", @"\bSwitchToThisWindow\b",
        @"\bSendKeys\b", @"\bPostMessage\w*", @"\bSendMessage\w*", @"\bSetWindowPos\b",
        @"\bTerminateProcess\b", @"\.Kill\(", @"\bProcess\.Start\b");

    /// <summary>Sanctioned exception: Native/EditControl.cs may send EM_SETSEL/EM_REPLACESEL (see its comment).</summary>
    private static readonly string EditControlFile = Path.Combine("Native", "EditControl.cs");

    /// <summary>Sanctioned exceptions: Native/ControlMessages.cs may send
    /// BM_CLICK, TCM_SETCURFOCUS/TCM_GETCURSEL and posted WM_LBUTTONDOWN/UP to one named window.</summary>
    private static readonly string ControlMessagesFile = Path.Combine("Native", "ControlMessages.cs");

    private static bool MaySendMessages(string file) => file == EditControlFile || file == ControlMessagesFile;

    [Theory]
    [MemberData(nameof(Forbidden))]
    public void Server_sources_never_call(string pattern)
    {
        var rx = new Regex(pattern);
        var hits = SourceLines()
            .Where(l => rx.IsMatch(l.Text))
            .Where(l => !(MaySendMessages(l.File) && (pattern.Contains("SendMessage", StringComparison.Ordinal) || pattern.Contains("PostMessage", StringComparison.Ordinal))))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}").ToList();
        Assert.True(hits.Count == 0, "Forbidden call found:\n" + string.Join("\n", hits));
    }

    [Fact]
    public void The_edit_control_exception_sends_only_selection_and_replace_messages()
    {
        var lines = SourceLines().Where(l => l.File == EditControlFile).Select(l => l.Text).ToList();
        Assert.NotEmpty(lines);
        // The only message-like constants are EM_SETSEL, EM_REPLACESEL and the SMTO_ABORTIFHUNG flag.
        var constants = lines.SelectMany(l => Regex.Matches(l, @"0x[0-9A-Fa-f]{4}").Select(m => m.Value.ToUpperInvariant())).ToHashSet();
        Assert.Subset(new HashSet<string> { "0X00B1", "0X00C2", "0X0002" }, constants);
        // Exactly two sends, each with one of the two edit messages.
        var sends = lines.Where(l => l.Contains("SendMessageTimeoutW(", StringComparison.Ordinal) && !l.Contains("extern", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, sends.Count);
        Assert.All(sends, l => Assert.Matches(@"SendMessageTimeoutW\(edit, EM_(SETSEL|REPLACESEL),", l));
        // And nothing else in the server sends or posts messages.
        Assert.DoesNotContain(SourceLines(), l => !MaySendMessages(l.File) && Regex.IsMatch(l.Text, @"\b(SendMessage|PostMessage)\w*\("));
    }

    [Fact]
    public void The_control_message_exceptions_send_only_the_approved_messages()
    {
        var lines = SourceLines().Where(l => l.File == ControlMessagesFile).Select(l => l.Text).ToList();
        Assert.NotEmpty(lines);
        // BM_CLICK, TCM_GETCURSEL, TCM_SETCURFOCUS, WM_LBUTTONDOWN, WM_LBUTTONUP, MK_LBUTTON, SMTO_ABORTIFHUNG,
        // WM_KEYDOWN, WM_KEYUP and the three arrow keys a date/time picker is stepped with.
        var constants = lines.SelectMany(l => Regex.Matches(l, @"0x[0-9A-Fa-f]{4}").Select(m => m.Value.ToUpperInvariant())).ToHashSet();
        // And the combo box messages: WM_COMMAND, CB_GETCOUNT, CB_GETLBTEXT, CB_GETLBTEXTLEN, CB_SETCURSEL.
        Assert.Subset(new HashSet<string> { "0X00F5", "0X130B", "0X1330", "0X0201", "0X0202", "0X0001", "0X0002", "0X0100", "0X0101", "0X0026", "0X0027", "0X0028",
            "0X0111", "0X0146", "0X0148", "0X0149", "0X014E",
            // And list box selection (LB_SETSEL, LB_SETCURSEL) and WM_CONTEXTMENU.
            "0X0185", "0X0186", "0X007B",
            // Enter for native popup menus, and the right button (WM_RBUTTONDOWN/UP).
            "0X000D", "0X0204", "0X0205",
            // And UDM_GETBUDDY, which only asks an up-down control for its edit box.
            "0X046A",
            // WM_CHAR, characters typed into one document window (Word's page).
            "0X0102" }, constants);
        // Every send or post names one of the approved messages.
        var calls = lines.Where(l => Regex.IsMatch(l, @"\b(SendMessageTimeoutW|PostMessageW)\(") && !l.Contains("extern", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(calls);
        Assert.All(calls, l => Assert.Matches(@"(SendMessageTimeoutW|PostMessageW)\(\w+, (BM_CLICK|TCM_SETCURFOCUS|TCM_GETCURSEL|WM_LBUTTONDOWN|WM_LBUTTONUP|WM_RBUTTONDOWN|WM_RBUTTONUP|WM_KEYDOWN|WM_KEYUP|CB_GETCOUNT|CB_GETLBTEXTLEN|CB_GETLBTEXT|CB_SETCURSEL|WM_COMMAND|LB_SETSEL|LB_SETCURSEL|WM_CONTEXTMENU|UDM_GETBUDDY|WM_CHAR),", l));
        // Characters go one by one from the text given, never a key code.
        Assert.All(calls.Where(l => l.Contains("WM_CHAR", StringComparison.Ordinal)), l => Assert.Contains("(nint)c", l));
        // Key messages carry only the keys of the Arrow and MenuKey enums.
        Assert.All(calls.Where(l => l.Contains("WM_KEY", StringComparison.Ordinal)), l => Assert.Contains("(nint)k", l));
        // Menu keys go only to an open native popup menu.
        Assert.Contains(lines, l => l.Contains("GetClassName(menu) != \"#32768\"", StringComparison.Ordinal));
        // Never real input: nothing in the server injects it (see Server_sources_never_call), and this file posts only to the window it is given.
        Assert.DoesNotContain(lines, l => Regex.IsMatch(l, @"\b(SendInput|mouse_event|keybd_event|SetCursorPos)\b"));
    }

    [Fact]
    public void The_only_command_line_in_the_server_is_the_checked_cleanup_of_the_install_folder()
    {
        // The one sanctioned exception to "starts no programs": the uninstall leaves a RunOnce value, and Windows itself runs
        // `cmd.exe /c rmdir` at the next sign-in. Process.Start stays forbidden above; this pins where that command can be built.
        var hits = SourceLines().Where(l => l.Text.Contains("rmdir", StringComparison.OrdinalIgnoreCase)
                                          || l.Text.Contains("cmd.exe", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.NotEmpty(hits);
        Assert.All(hits, l => Assert.Equal(Path.Combine("Setup", "Installer.cs"), l.File));
        var build = hits.Where(l => l.Text.Contains("rmdir", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Single(build);
        // Built from the checked folder and nothing else: the one interpolated folder value is `checkedFolder`.
        Assert.Contains("/c rmdir /s /q \\\"{checkedFolder}\\\"", build[0].Text);
        var installer = string.Join("\n", SourceLines().Where(l => l.File == Path.Combine("Setup", "Installer.cs")).Select(l => l.Text));
        Assert.Matches(@"var checkedFolder = CheckedInstallFolder\(env, folder, out reason\);\s*if \(checkedFolder is null\) return false;", installer);
        Assert.Single(Regex.Matches(installer, @"\bcheckedFolder\s*=\s*[^=]"));          // assigned once, from the check
        // The RunOnce key is written from this one method.
        Assert.Single(Regex.Matches(installer, @"CreateSubKey\(env\.RunOnceRootKey\)"));
    }

    [Fact]
    public void The_scan_sees_the_server_sources()
    {
        // Keeps the guard honest: if the scan found nothing to scan, every theory above would pass.
        Assert.Contains(SourceLines(), l => l.Text.Contains("InvokePattern", StringComparison.Ordinal));
    }

    [Fact]
    public void Uia_auto_set_focus_is_switched_off()
    {
        // UIA moves keyboard focus to the target of a pattern call unless AutoSetFocus is FALSE.
        Assert.Contains(SourceLines(), l => Regex.IsMatch(l.Text, @"AutoSetFocus\s*=\s*0\s*;"));
    }

    [Fact]
    public void Every_tool_requires_a_target()
    {
        // Each [McpServerTool] method must build a TargetSpec (which refuses an empty target).
        var src = File.ReadAllText(Path.Combine(ServerDir, "Tools", "UiaTools.cs"));
        var tools = Regex.Matches(src, @"\[McpServerTool\(Name = ""(\w+)""").Select(m => m.Groups[1].Value).ToList();
        Assert.True(tools.Count >= 13, $"expected at least 13 tools, found {tools.Count}");
        var bodies = Regex.Split(src, @"\[McpServerTool\(").Skip(1).ToList();
        Assert.Equal(tools.Count, bodies.Count);
        for (var i = 0; i < tools.Count; i++)
            Assert.True(bodies[i].Contains("TargetSpec.Parse(", StringComparison.Ordinal), $"tool {tools[i]} does not resolve a target");
    }
}
