using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace WinUiaMcp.E2E;

/// <summary>
/// End-to-end check of the MCP server against WinUiaMcp.TestApp, over the real stdio protocol.
/// Must run in an interactive desktop session (UI Automation needs the desktop); in the test VM it
/// is started through a scheduled task by scripts/vm-e2e.ps1. A "bystander" window holds the
/// foreground while the server works, so the run also proves that the server neither steals the
/// foreground nor moves the cursor. Test harness only: the foreground forcing below never ships.
///   WinUiaMcp.E2E.exe --server WinUiaMcp.exe --app WinUiaMcp.TestApp.exe --work DIR [--only a,b]
/// </summary>
internal static class Program
{
    private static readonly StringBuilder Report = new();
    private static int _passed, _failed;
    private static McpClient _client = null!;
    private static string _app = "", _work = "", _fixtures = "";
    private static nint _bystander;

    private static async Task<int> Main(string[] args)
    {
        string Arg(string n, string? d = null)
        {
            var i = Array.IndexOf(args, n);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : d ?? throw new ArgumentException("missing " + n);
        }
        var server = Path.GetFullPath(Arg("--server"));
        _app = Path.GetFullPath(Arg("--app"));
        _work = Path.GetFullPath(Arg("--work"));
        var only = Arg("--only", "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _fixtures = Path.Combine(_work, "fixtures");
        Directory.CreateDirectory(_fixtures);
        var files = Path.Combine(_work, "files");
        Directory.CreateDirectory(Path.Combine(files, "sub folder"));
        File.WriteAllText(Path.Combine(files, "a.txt"), "a");
        File.WriteAllText(Path.Combine(files, "existing.txt"), "old");

        Log($"E2E start {DateTime.Now:s} on {Environment.MachineName}, OS {Environment.OSVersion}");
        _client = await McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "win-uia",
            Command = server,
        }));

        var bystander = StartApp("bystander", out _);
        _bystander = WaitMainWindow(bystander);
        Log($"bystander hwnd 0x{_bystander:X}");

        var scenarios = new (string Name, Func<Task> Run)[]
        {
            ("tools", Tools),
            ("scope", ScopeRules),
            ("open", () => OpenFile("open", "open")),
            ("open-nofilter", () => OpenFile("open-nofilter", "open_nofilter")),
            ("open-missing", OpenMissing),
            ("save", SaveNew),
            ("save-existing-prompt", SaveExistingPrompt),
            ("save-overwrite", SaveOverwrite),
            ("folder", Folder),
            ("cancel", Cancel),
            ("msgbox", MsgBox),
            ("taskdialog", TaskDlg),
            ("form", FormControls),
            ("save-suggested", SaveSuggested),
        };
        foreach (var (name, run) in scenarios)
        {
            if (only.Count > 0 && !only.Contains(name)) continue;
            Log($"--- {name}");
            try { await run(); }
            catch (Exception e) { Fail(name, "exception: " + e); }
        }

        try { bystander.Kill(); } catch { }
        await _client.DisposeAsync();
        Log($"=== {_passed} passed, {_failed} failed");
        File.WriteAllText(Path.Combine(_work, "report.txt"), Report.ToString());
        return _failed == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------ scenarios

    private static async Task Tools()
    {
        var tools = await _client.ListToolsAsync();
        var names = tools.Select(t => t.Name).OrderBy(n => n).ToList();
        Log("tools: " + string.Join(", ", names));
        string[] expected = ["close_window", "describe_window", "expand_collapse", "file_dialog", "find_elements", "invoke", "list_windows", "message_box", "read_text", "select", "set_value", "toggle", "wait_for"];
        Check("tools", expected.All(names.Contains), "all expected tools listed");
    }

    private static async Task ScopeRules()
    {
        var (err, text) = await Call("list_windows", new());
        Check("scope", err && text.Contains("target is required"), "a call without a target is refused: " + text);

        var app = StartApp("form", out _);
        var appHwnd = WaitMainWindow(app);
        // The bystander window is not part of the test app's process: refused.
        (err, text) = await Call("invoke", new() { ["pid"] = app.Id, ["hwnd"] = Hex(_bystander), ["name"] = "Apply" });
        Check("scope", err && text.Contains("not to the target"), "hwnd of another process with pid is refused: " + text);
        // A ref taken in the bystander cannot be used against the test app.
        var (_, found) = await Call("find_elements", new() { ["hwnd"] = Hex(_bystander), ["name"] = "Apply" });
        var r = JsonDocument.Parse(found).RootElement.GetProperty("elements")[0].GetProperty("ref").GetString();
        (err, text) = await Call("invoke", new() { ["pid"] = app.Id, ["ref"] = r });
        Check("scope", err && text.Contains("not in the target scope"), "ref from another window is refused: " + text);
        // list_windows of the test app shows only its windows.
        (_, text) = await Call("list_windows", new() { ["pid"] = app.Id });
        var windows = JsonDocument.Parse(text).RootElement.GetProperty("windows");
        Check("scope", windows.EnumerateArray().All(w => w.GetProperty("pid").GetInt32() == app.Id), "list_windows(pid) lists only that process");
        (err, text) = await Call("close_window", new() { ["hwnd"] = Hex(appHwnd), ["pid"] = app.Id });
        Check("scope", !err && app.WaitForExit(5000), "close_window closed the named window: " + text);
    }

    private static async Task OpenFile(string mode, string fixture)
    {
        var path = Path.Combine(_work, "files", "a.txt");
        var app = StartApp(mode, out var outFile, "--dir", Path.Combine(_work, "files"));
        var dialog = await WaitDialog(app, "file_open");
        await SaveFixture(dialog, fixture);
        var (_, inspect) = await Call("file_dialog", new() { ["pid"] = app.Id, ["action"] = "inspect" });
        Log("inspect: " + inspect);
        var guard = Guard.Begin(_bystander);
        var (err, text) = await Call("file_dialog", new() { ["pid"] = app.Id, ["path"] = path });
        guard.End(mode);
        Check(mode, !err && text.Contains("\"confirmed\""), "file_dialog confirm: " + text);
        Check(mode, WaitResult(outFile) == "OK|" + path, "app received the path");
    }

    private static async Task OpenMissing()
    {
        var path = Path.Combine(_work, "files", "does-not-exist.txt");
        var app = StartApp("open", out var outFile, "--dir", Path.Combine(_work, "files"));
        await WaitDialog(app, "file_open");
        var (err, text) = await Call("file_dialog", new() { ["pid"] = app.Id, ["path"] = path });
        Check("open-missing", !err && text.Contains("\"prompt\""), "a missing file yields a prompt: " + text);
        if (!err && text.Contains("\"prompt\""))
        {
            var prompt = JsonDocument.Parse(text).RootElement.GetProperty("prompt");
            var promptHwnd = prompt.GetProperty("hwnd").GetString()!;
            await SaveFixture(promptHwnd, "open_missing_prompt");
            var ok = prompt.GetProperty("buttons")[0].GetProperty("automation_id").GetString(); // its only button, localized label
            (err, text) = await Call("message_box", new() { ["hwnd"] = promptHwnd, ["button"] = ok });
            Check("open-missing", !err, "prompt answered: " + text);
        }
        (err, text) = await Call("file_dialog", new() { ["pid"] = app.Id, ["action"] = "cancel" });
        Check("open-missing", !err && WaitResult(outFile) == "CANCEL", "dialog canceled afterwards: " + text);
    }

    private static async Task SaveNew()
    {
        var path = Path.Combine(_work, "files", "new-" + DateTime.Now.Ticks + ".txt");
        var app = StartApp("save", out var outFile, "--dir", Path.Combine(_work, "files"), "--file", "suggested.txt");
        var dialog = await WaitDialog(app, "file_save");
        await SaveFixture(dialog, "save");
        var guard = Guard.Begin(_bystander);
        var (err, text) = await Call("file_dialog", new() { ["pid"] = app.Id, ["path"] = path, ["expect"] = "save" });
        guard.End("save");
        Check("save", !err && text.Contains("\"confirmed\""), "file_dialog confirm: " + text);
        Check("save", WaitResult(outFile) == "OK|" + path, "app received the new path");
    }

    private static async Task SaveExistingPrompt()
    {
        var path = Path.Combine(_work, "files", "existing.txt");
        var app = StartApp("save", out var outFile, "--dir", Path.Combine(_work, "files"));
        await WaitDialog(app, "file_save");
        var (err, text) = await Call("file_dialog", new() { ["pid"] = app.Id, ["path"] = path });
        Check("save-existing-prompt", !err && text.Contains("\"prompt\""), "an existing file yields the replace prompt: " + text);
        if (!err && text.Contains("\"prompt\""))
        {
            var prompt = JsonDocument.Parse(text).RootElement.GetProperty("prompt");
            var promptHwnd = prompt.GetProperty("hwnd").GetString()!;
            await SaveFixture(promptHwnd, "save_replace_prompt");
            // Button labels are localized (the test VM runs German Windows); answer No by its id.
            var no = prompt.GetProperty("buttons").EnumerateArray()
                .Select(b => b.GetProperty("automation_id").GetString())
                .First(id => id is "7" or "CommandButton_7");
            (err, text) = await Call("message_box", new() { ["pid"] = app.Id, ["hwnd"] = promptHwnd, ["button"] = no });
            Check("save-existing-prompt", !err, "answered No: " + text);
        }
        (err, text) = await Call("file_dialog", new() { ["pid"] = app.Id, ["action"] = "cancel" });
        Check("save-existing-prompt", !err && WaitResult(outFile) == "CANCEL", "dialog canceled: " + text);
    }

    private static async Task SaveOverwrite()
    {
        var path = Path.Combine(_work, "files", "existing.txt");
        var app = StartApp("save", out var outFile, "--dir", Path.Combine(_work, "files"));
        await WaitDialog(app, "file_save");
        var guard = Guard.Begin(_bystander);
        var (err, text) = await Call("file_dialog", new() { ["pid"] = app.Id, ["path"] = path, ["overwrite"] = true });
        guard.End("save-overwrite");
        Check("save-overwrite", !err && text.Contains("\"confirmed\"") && text.Contains("overwrite_confirmed"), "overwrite confirmed: " + text);
        Check("save-overwrite", WaitResult(outFile) == "OK|" + path, "app received the path");
    }

    private static async Task Folder()
    {
        var path = Path.Combine(_work, "files", "sub folder");
        var app = StartApp("folder", out var outFile, "--dir", _work);
        var dialog = await WaitDialog(app, "file_dialog");
        await SaveFixture(dialog, "folder");
        var (_, inspect) = await Call("file_dialog", new() { ["pid"] = app.Id, ["action"] = "inspect" });
        Log("inspect: " + inspect);
        var guard = Guard.Begin(_bystander);
        var (err, text) = await Call("file_dialog", new() { ["pid"] = app.Id, ["path"] = path, ["expect"] = "folder" });
        guard.End("folder");
        Check("folder", !err && text.Contains("\"confirmed\""), "folder confirm: " + text);
        Check("folder", WaitResult(outFile) == "OK|" + path, "app received the folder");
    }

    private static async Task Cancel()
    {
        var app = StartApp("open", out var outFile);
        await WaitDialog(app, "file_open");
        var guard = Guard.Begin(_bystander);
        var (err, text) = await Call("file_dialog", new() { ["process"] = "WinUiaMcp.TestApp", ["action"] = "cancel" });
        guard.End("cancel");
        Check("cancel", !err && text.Contains("\"canceled\""), "cancel: " + text);
        Check("cancel", WaitResult(outFile) == "CANCEL", "app saw Cancel");
    }

    private static async Task MsgBox()
    {
        var app = StartApp("msgbox", out var outFile);
        var dialog = await WaitDialog(app, "message_box");
        await SaveFixture(dialog, "msgbox");
        var (err, text) = await Call("message_box", new() { ["pid"] = app.Id });
        Check("msgbox", !err && text.Contains("Save changes to the layout"), "message text read: " + text);
        var guard = Guard.Begin(_bystander);
        (err, text) = await Call("message_box", new() { ["pid"] = app.Id, ["button"] = "7" }); // IDNO; the label is localized
        guard.End("msgbox");
        Check("msgbox", !err && text.Contains("\"answered\""), "pressed No: " + text);
        Check("msgbox", WaitResult(outFile) == "No", "app saw No");
    }

    private static async Task TaskDlg()
    {
        var app = StartApp("taskdialog", out var outFile);
        var dialog = await WaitDialog(app, "dialog");
        await SaveFixture(dialog, "taskdialog");
        var (err, text) = await Call("read_text", new() { ["hwnd"] = dialog });
        Check("taskdialog", !err && text.Contains("camera disconnected"), "task dialog text read: " + text);
        var guard = Guard.Begin(_bystander);
        (err, text) = await Call("message_box", new() { ["pid"] = app.Id, ["button"] = "Work offline" });
        guard.End("taskdialog");
        Check("taskdialog", !err, "pressed Work offline: " + text);
        Check("taskdialog", WaitResult(outFile) == "Work offline", "app saw Work offline");
    }

    private static async Task FormControls()
    {
        var app = StartApp("form", out var outFile);
        var hwnd = WaitMainWindow(app);
        var (err, tree) = await Call("describe_window", new() { ["pid"] = app.Id });
        Check("form", !err && tree.Contains("Apply"), "describe_window lists the form");
        Log(tree);
        await SaveFixture(Hex(hwnd), "form");
        var guard = Guard.Begin(_bystander);
        var (e1, t1) = await Call("set_value", new() { ["pid"] = app.Id, ["name"] = "Name", ["control_type"] = "Edit", ["value"] = "Model A" });
        var (e2, t2) = await Call("toggle", new() { ["pid"] = app.Id, ["name"] = "Enable alarms", ["state"] = "On" });
        var (e3, t3) = await Call("select", new() { ["pid"] = app.Id, ["name"] = "Palette", ["control_type"] = "ComboBox", ["item"] = "Rainbow" });
        var (e4, t4) = await Call("select", new() { ["pid"] = app.Id, ["name"] = "Unit", ["control_type"] = "List", ["item"] = "Kelvin" });
        var (e5, t5) = await Call("invoke", new() { ["pid"] = app.Id, ["name"] = "Apply" });
        var (e6, t6) = await Call("read_text", new() { ["pid"] = app.Id, ["name_contains"] = "Applied:" });
        guard.End("form");
        foreach (var (e, t) in new[] { (e1, t1), (e2, t2), (e3, t3), (e4, t4), (e5, t5), (e6, t6) }) Log((e ? "ERR " : "") + t);
        Check("form", !(e1 || e2 || e3 || e4 || e5 || e6), "all control actions succeeded");
        Check("form", WaitResult(outFile) == "name=Model A;check=True;combo=Rainbow;list=Kelvin", "app state matches");
        var (e7, t7) = await Call("wait_for", new() { ["pid"] = app.Id, ["name"] = "Apply", ["timeout_ms"] = 2000 });
        Check("form", !e7 && t7.Contains("\"found\""), "wait_for element: " + t7);
        await Call("close_window", new() { ["hwnd"] = Hex(hwnd) });
        var (e8, t8) = await Call("wait_for", new() { ["pid"] = app.Id, ["gone"] = true, ["timeout_ms"] = 5000 });
        Check("form", !e8, "wait_for gone after close_window: " + t8);
    }

    /// <summary>
    /// A Save dialog opened with a suggested name. Measured on Windows 11: a name set only through
    /// UIA (ValuePattern, i.e. WM_SETTEXT) is ignored and the dialog saves the suggestion; so are
    /// WM_SETTEXT, EM_SETMODIFY, a type change and a dropdown cycle. EM_REPLACESEL is honored.
    /// The first case is logged as an observation of Windows, not counted.
    /// </summary>
    private static async Task SaveSuggested()
    {
        var files = Path.Combine(_work, "files");
        var suggested = Path.Combine(files, "suggested.txt");

        var path = Path.Combine(files, "uia-only.txt");
        var app = StartApp("save", out var outFile, "--dir", files, "--file", "suggested.txt");
        await WaitDialog(app, "file_save");
        var (err, text) = await Call("file_dialog", new() { ["pid"] = app.Id, ["path"] = path, ["name_method"] = "uia" });
        var result = WaitResult(outFile);
        Log($"INFO save-suggested: name_method=uia -> app got '{result}' (Windows keeps the suggestion: {result == "OK|" + suggested})");

        path = Path.Combine(files, "default-method.txt");
        app = StartApp("save", out outFile, "--dir", files, "--file", "suggested.txt");
        await WaitDialog(app, "file_save");
        var guard = Guard.Begin(_bystander);
        (err, text) = await Call("file_dialog", new() { ["pid"] = app.Id, ["path"] = path });
        guard.End("save-suggested");
        Check("save-suggested", !err && text.Contains("EM_SETSEL+EM_REPLACESEL"), "default file_dialog commits with EM_REPLACESEL: " + text);
        Check("save-suggested", WaitResult(outFile) == "OK|" + path, "default file_dialog overrides the suggested name");

        path = Path.Combine(files, "set-value-edit-message.txt");
        app = StartApp("save", out outFile, "--dir", files, "--file", "suggested.txt");
        var dialog = await WaitDialog(app, "file_save");
        (err, text) = await Call("set_value", new() { ["hwnd"] = dialog, ["automation_id"] = "1001", ["control_type"] = "Edit", ["value"] = path, ["method"] = "edit_message" });
        Check("save-suggested", !err && text.Contains("\"set\""), "set_value method=edit_message: " + text);
        (err, text) = await Call("invoke", new() { ["hwnd"] = dialog, ["automation_id"] = "1", ["control_type"] = "Button" });
        Check("save-suggested", WaitResult(outFile) == "OK|" + path, "set_value edit_message + invoke Save overrides the suggestion");
    }

    // ------------------------------------------------------------------ helpers

    private static async Task<string> WaitDialog(Process app, string kind)
    {
        var (err, text) = await Call("wait_for", new() { ["pid"] = app.Id, ["kind"] = kind, ["timeout_ms"] = 15000 });
        if (err) throw new InvalidOperationException("dialog did not appear: " + text);
        return JsonDocument.Parse(text).RootElement.GetProperty("hwnd").GetString()!;
    }

    private static async Task SaveFixture(string hwnd, string name)
    {
        var (err, json) = await Call("describe_window", new() { ["hwnd"] = hwnd, ["format"] = "json", ["max_nodes"] = 800, ["max_list_items"] = 3 });
        if (!err) File.WriteAllText(Path.Combine(_fixtures, name + ".json"), json);
        else Log("fixture " + name + " failed: " + json);
    }

    private static async Task<(bool IsError, string Text)> Call(string tool, Dictionary<string, object?> args)
    {
        var r = await _client.CallToolAsync(tool, args);
        var text = string.Join("\n", r.Content.OfType<TextContentBlock>().Select(c => c.Text));
        return (r.IsError == true, text);
    }

    private static Process StartApp(string mode, out string outFile, params string[] extra)
    {
        outFile = Path.Combine(_work, $"result-{mode}-{Guid.NewGuid():N}.txt");
        var psi = new ProcessStartInfo(_app) { UseShellExecute = false };
        psi.ArgumentList.Add(mode);
        psi.ArgumentList.Add("--out");
        psi.ArgumentList.Add(outFile);
        foreach (var e in extra) psi.ArgumentList.Add(e);
        return Process.Start(psi)!;
    }

    private static nint WaitMainWindow(Process p)
    {
        for (var i = 0; i < 100; i++)
        {
            p.Refresh();
            if (p.MainWindowHandle != 0) return p.MainWindowHandle;
            Thread.Sleep(100);
        }
        throw new InvalidOperationException("no main window for " + p.Id);
    }

    private static string? WaitResult(string file)
    {
        for (var i = 0; i < 100; i++)
        {
            if (File.Exists(file))
            {
                try { return File.ReadAllText(file).Trim(); } catch (IOException) { }
            }
            Thread.Sleep(100);
        }
        return null;
    }

    private static string Hex(nint h) => "0x" + ((long)h).ToString("X");

    private static void Check(string scenario, bool ok, string what)
    {
        if (ok) { _passed++; Log($"PASS {scenario}: {what}"); }
        else Fail(scenario, what);
    }

    private static void Fail(string scenario, string what)
    {
        _failed++;
        Log($"FAIL {scenario}: {what}");
    }

    private static void Log(string s)
    {
        Console.WriteLine(s);
        Report.AppendLine(s);
    }

    /// <summary>Puts the bystander in front, then checks the server left foreground and cursor alone.</summary>
    private sealed class Guard
    {
        private nint _fg;
        private Native.POINT _cursor;
        private bool _armed;

        public static Guard Begin(nint bystander)
        {
            var g = new Guard();
            Native.ForceForeground(bystander);
            Thread.Sleep(400);
            g._fg = Native.GetForegroundWindow();
            Native.GetCursorPos(out g._cursor);
            g._armed = g._fg == bystander;
            if (!g._armed) Log($"note: could not put the bystander in front (foreground 0x{g._fg:X}); focus check skipped");
            return g;
        }

        public void End(string scenario)
        {
            Native.GetCursorPos(out var c);
            Check(scenario, c.X == _cursor.X && c.Y == _cursor.Y, $"cursor unchanged ({_cursor.X},{_cursor.Y})");
            if (!_armed) return;
            var fg = Native.GetForegroundWindow();
            Check(scenario, fg == _fg, $"foreground unchanged (bystander 0x{_fg:X}, now 0x{fg:X})");
        }
    }
}

/// <summary>Test-harness only. Forces the bystander to the front; the server never does this.</summary>
internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(nint h);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, nint extra);

    public static void ForceForeground(nint h)
    {
        if (GetForegroundWindow() == h) return;
        var fgThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        var me = GetCurrentThreadId();
        var attached = fgThread != 0 && fgThread != me && AttachThreadInput(me, fgThread, true);
        BringWindowToTop(h);
        SetForegroundWindow(h);
        if (attached) AttachThreadInput(me, fgThread, false);
        if (GetForegroundWindow() == h) return;
        // Last resort, test VM only: a synthetic Alt press lifts the foreground lock.
        keybd_event(0x12, 0, 0, 0);
        keybd_event(0x12, 0, 2, 0);
        SetForegroundWindow(h);
    }
}
