using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using WinUiaMcp.Scenarios.Harness;
using static WinUiaMcp.Scenarios.Harness.ScenarioRun;

namespace WinUiaMcp.Scenarios;

/// <summary>
/// Microsoft's own apps. Word, Excel and PowerPoint work on throwaway files the
/// scenario writes itself; Outlook and Teams are the user's real ones: they are read, and Outlook gets a draft that is
/// closed without saving (nothing named Send is ever pressed). The checks read the saved files back.
/// Runs only with WINUIA_OFFICE=1 (scripts/run-scenarios.ps1 -Office), one scenario at a time.
/// </summary>
public class OfficeScenarios
{
    private const string OfficeDir = @"C:\Program Files\Microsoft Office\root\Office16";

    private static readonly string Work = Path.Combine(Paths.Results, "office");

    /// <summary>Office shows its buttons in its own language (for example a German Office installation).</summary>
    private static readonly bool German = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";

    private static string DontSave => German ? "Nicht speichern" : "Don't Save";
    private static string No => German ? "Nein" : "No";
    private static string Cancel => German ? "Abbrechen" : "Cancel";
    private static string MessageWord => German ? "Nachricht" : "Message";

    private static void RequireOffice(string exe)
    {
        if (Environment.GetEnvironmentVariable("WINUIA_OFFICE") != "1")
            Assert.Skip("Office scenarios run only with WINUIA_OFFICE=1 (scripts/run-scenarios.ps1 -Office): Outlook and Teams are the user's own");
        if (exe.Length > 0 && !File.Exists(Path.Combine(OfficeDir, exe))) Assert.Skip($"{exe} is not installed");
    }

    /// <summary>Starts an Office app; through the run's launcher when there is one, outside VS Code's process tree.</summary>
    private static Process Launch(string exe, string args) => AppStarter.StartLine(Path.Combine(OfficeDir, exe), args);

    /// <summary>Closes an app the scenario started, the normal way; never kills it (work may be unsaved).</summary>
    private static void CloseIfRunning(Process p, ScenarioRun run)
    {
        p.Refresh();
        if (p.HasExited) return;
        p.CloseMainWindow();
        if (!p.WaitForExit(15000)) run.Log($"{p.ProcessName} (pid {p.Id}) is still running after a close request; left open");
    }

    private static string NewFile(string extension)
    {
        Directory.CreateDirectory(Work);
        return Path.Combine(Work, $"office-{DateTime.Now:HHmmss}-{Guid.NewGuid():N}"[..24] + "." + extension);
    }

    // ------------------------------------------------------------------ Word

    [Fact]
    public async Task Word_document()
    {
        RequireOffice("WINWORD.EXE");
        if (Process.GetProcessesByName("WINWORD").Length > 0) Assert.Skip("Word is already running: the scenario needs a Word of its own");
        var file = NewFile("docx");
        OfficeFiles.WriteDocx(file, "UIA probe document");
        await using var run = await StartAsync("office-word", "word");
        using var word = Launch("WINWORD.EXE", $"/q \"{file}\"");
        run.Watch(word.Id);
        var p = ("process", (object?)"WINWORD");
        try
        {
            var main = HwndOf(await run.Require("wait for the document", "wait_for", A(p, ("title_contains", Path.GetFileNameWithoutExtension(file)), ("timeout_ms", 45000))));
            var at = ("hwnd", (object?)main);
            await run.Require("wait for the page", "wait_for", A(p, at, ("control_type", "Document"), ("timeout_ms", 30000)));
            await run.Expect("read the page", "read_text", A(p, at, ("control_type", "Document")), r => r.Text.Contains("UIA probe document"));
            await run.Expect("tick Bold", "toggle", A(p, at, ("automation_id", "Bold"), ("state", "On")), r => r.Text.Contains("\"On\""));
            await run.Expect("untick Bold", "toggle", A(p, at, ("automation_id", "Bold"), ("state", "Off")), r => r.Text.Contains("\"Off\""));
            await run.Expect("type into the page", "set_value", A(p, at, ("control_type", "Document"), ("value", "Written by win-uia\nSecond line")), r => r.Status == "set");
            await run.Expect("open the Font dialog", "invoke", A(p, at, ("automation_id", "FontDialog")), maxMs: 3000);
            var dialog = HwndOf(await run.Expect("wait for it", "wait_for", A(p, ("kind", "modal"), ("timeout_ms", 10000))));
            await run.Expect("the dialog answers", "find_elements", A(p, ("hwnd", dialog), ("control_type", "CheckBox")), r => CountOf(r) > 3);
            await run.Expect("cancel it", "invoke", A(p, ("hwnd", dialog), ("name", Cancel), ("control_type", "Button")));
            await run.Expect("save", "invoke", A(p, at, ("automation_id", "FileSave")));
            await Task.Delay(2500);
            await run.Expect("close Word", "close_window", A(p, at));
            word.WaitForExit(15000);
            var text = OfficeFiles.DocxText(file);
            run.ExpectApp("the file has the typed text", text.Contains("Written by win-uia") && text.Contains("Second line"), text);
        }
        finally { CloseIfRunning(word, run); }
        run.Verdict();
    }

    // ------------------------------------------------------------------ Excel

    [Fact]
    public async Task Excel_workbook()
    {
        RequireOffice("EXCEL.EXE");
        if (Process.GetProcessesByName("EXCEL").Length > 0) Assert.Skip("Excel is already running: the scenario needs an Excel of its own");
        var file = NewFile("xlsx");
        OfficeFiles.WriteXlsx(file, "UIA probe sheet");
        await using var run = await StartAsync("office-excel", "excel");
        using var excel = Launch("EXCEL.EXE", $"/e \"{file}\"");
        run.Watch(excel.Id);
        var p = ("process", (object?)"EXCEL");
        try
        {
            var main = HwndOf(await run.Require("wait for the workbook", "wait_for", A(p, ("title_contains", Path.GetFileNameWithoutExtension(file)), ("timeout_ms", 45000))));
            var at = ("hwnd", (object?)main);
            // The window shows before its sheet does: once its title is there, the cells took a moment more (measured).
            await run.Require("wait for the sheet", "wait_for", A(p, at, ("automation_id", "A1"), ("timeout_ms", 30000)));
            await run.Expect("read A1", "find_elements", A(p, at, ("automation_id", "A1")), r => Value(r) == "UIA probe sheet" || r.Text.Contains("UIA probe sheet"));
            await run.Expect("set A1 to a text", "set_value", A(p, at, ("automation_id", "A1"), ("value", "Changed by win-uia")), r => r.Status == "set");
            await run.Expect("set B2 to a number", "set_value", A(p, at, ("automation_id", "B2"), ("value", "456")), r => r.Status == "set");
            await run.Expect("set B3 to a formula", "set_value", A(p, at, ("automation_id", "B3"), ("value", "=B2*2")), r => r.Status == "set" && r.Text.Contains("912"));
            await run.Expect("save", "invoke", A(p, at, ("automation_id", "FileSave")));
            await Task.Delay(3000);
            await run.Expect("close Excel", "close_window", A(p, at));
            excel.WaitForExit(15000);
            var cells = OfficeFiles.XlsxCells(file);
            run.ExpectApp("the file has the text", cells.GetValueOrDefault("A1") == "Changed by win-uia", string.Join(", ", cells.Select(c => $"{c.Key}={c.Value}")));
            run.ExpectApp("the file has the number", cells.GetValueOrDefault("B2") == "456", string.Join(", ", cells.Select(c => $"{c.Key}={c.Value}")));
            run.ExpectApp("the file has the formula", cells.GetValueOrDefault("B3") == "912 (=B2*2)", string.Join(", ", cells.Select(c => $"{c.Key}={c.Value}")));
        }
        finally { CloseIfRunning(excel, run); }
        run.Verdict();
    }

    // ------------------------------------------------------------------ PowerPoint

    [Fact]
    public async Task PowerPoint_presentation()
    {
        RequireOffice("POWERPNT.EXE");
        if (Process.GetProcessesByName("POWERPNT").Length > 0) Assert.Skip("PowerPoint is already running: the scenario needs a PowerPoint of its own");
        await using var run = await StartAsync("office-powerpoint", "powerpoint");
        using var ppt = Launch("POWERPNT.EXE", "/N");
        run.Watch(ppt.Id);
        var p = ("process", (object?)"POWERPNT");
        try
        {
            var main = HwndOf(await run.Require("wait for the presentation", "wait_for", A(p, ("window_class", "PPTFrameClass"), ("timeout_ms", 45000))));
            var at = ("hwnd", (object?)main);
            await Task.Delay(2000);
            await run.Expect("add a slide", "invoke", A(p, at, ("automation_id", "SlideNewGallery")));
            await run.Expect("the status bar counts two slides", "find_elements", A(p, at, ("name_contains", German ? "2 von 2" : "2 of 2")), r => CountOf(r) >= 1);
            await run.Expect("find the slide's placeholders", "find_elements", A(p, at, ("name_contains", German ? "Titel" : "title")), r => CountOf(r) >= 1);
            await run.Expect("close PowerPoint", "close_window", A(p, at));
            await run.Expect("its save prompt", "message_box", A(p, ("timeout_ms", 10000)), r => r.Status == "found");
            await run.Expect("don't save", "message_box", A(p, ("button", DontSave), ("timeout_ms", 5000)), r => r.Status is "answered" or "pressed");
            // PowerPoint takes its time to end after the prompt (more than 15 s once): its window going is what counts.
            await run.Expect("its window closed", "wait_for", A(p, ("window_class", "PPTFrameClass"), ("gone", true), ("timeout_ms", 30000)));
        }
        finally { CloseIfRunning(ppt, run); }
        run.Verdict();
    }

    // ------------------------------------------------------------------ Outlook (the user's own)

    [Fact]
    public async Task Outlook_draft_never_sent()
    {
        RequireOffice("OUTLOOK.EXE");
        await using var run = await StartAsync("office-outlook", "outlook");
        var running = Process.GetProcessesByName("OUTLOOK").FirstOrDefault();
        using var started = running is null ? Launch("OUTLOOK.EXE", "") : null;
        run.Watch((running ?? started)!.Id);
        var p = ("process", (object?)"OUTLOOK");
        try
        {
            // The main window by its class: the splash ("Öffnen - Outlook", class MsoSplash) has " - Outlook" in its title
            // too, and an Outlook started outside VS Code's process tree was still showing it (measured 2026-12-16).
            var main = HwndOf(await run.Require("wait for the main window", "wait_for", A(p, ("window_class", "rctrl_renwnd32"), ("title_contains", " - Outlook"), ("timeout_ms", 90000))));
            var at = ("hwnd", (object?)main);
            await run.Expect("read the main window", "describe_window", A(p, at, ("max_nodes", 300)), r => r.Text.Split('\n').Length > 20);
            await run.Expect("new email", "invoke", A(p, at, ("automation_id", "NewItem")));
            var draft = HwndOf(await run.Require("wait for the draft", "wait_for", A(p, ("title_contains", MessageWord), ("timeout_ms", 20000))));
            // Only the draft's own window from here on, and never anything named Send.
            var inDraft = ("hwnd", (object?)draft);
            await run.Expect("set its subject", "set_value", A(p, inDraft, ("automation_id", "4101"), ("value", "win-uia draft test (never sent)")), r => r.Status == "set");
            await run.Expect("type its body", "set_value", A(p, inDraft, ("control_type", "Document"), ("value", "This draft is discarded by the test.")), r => r.Status == "set");
            await run.Expect("close the draft", "close_window", A(p, inDraft));
            await run.Expect("the save prompt", "message_box", A(p, ("timeout_ms", 10000)), r => r.Status == "found");
            await run.Expect("don't save", "message_box", A(p, ("button", No), ("timeout_ms", 5000)), r => r.Status is "answered" or "pressed");
            await run.Expect("the draft is gone", "wait_for", A(p, ("title_contains", MessageWord), ("gone", true), ("timeout_ms", 10000)));
        }
        finally { if (started is not null) CloseIfRunning(started, run); }
        run.Verdict();
    }

    // ------------------------------------------------------------------ Teams (the user's own)

    [Fact]
    public async Task Teams_read_and_search()
    {
        RequireOffice("");
        var teams = Process.GetProcessesByName("ms-teams").FirstOrDefault(t => t.MainWindowHandle != 0);
        if (teams is null) Assert.Skip("Teams is not running (the scenario never starts the user's Teams)");
        await using var run = await StartAsync("office-teams", "teams");
        run.Watch(teams.Id);
        var at = ("hwnd", (object?)$"0x{teams.MainWindowHandle:X}");
        var p = ("process", (object?)"ms-teams");
        await run.Expect("read the main window", "describe_window", A(p, at, ("max_nodes", 200)), r => r.Text.Split('\n').Length > 20);
        await run.Expect("type a search", "set_value", A(p, at, ("automation_id", "ms-searchux-input"), ("value", "win-uia test")), r => r.Status == "set");
        await run.Expect("read it back", "find_elements", A(p, at, ("automation_id", "ms-searchux-input")), r => r.Text.Contains("win-uia test"));
        await run.Expect("clear it", "set_value", A(p, at, ("automation_id", "ms-searchux-input"), ("value", "")), r => r.Status == "set");
        run.Verdict();
    }
}

/// <summary>Writes the minimal Office files the scenarios start from, and reads back what the apps saved.</summary>
internal static class OfficeFiles
{
    private static void Write(string path, params (string Name, string Xml)[] parts)
    {
        if (File.Exists(path)) File.Delete(path);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, xml) in parts)
        {
            using var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
            w.Write(xml);
        }
    }

    private const string Head = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";

    public static void WriteDocx(string path, string text) => Write(path,
        ("[Content_Types].xml", Head + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>"),
        ("_rels/.rels", Head + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>"),
        ("word/document.xml", Head + $"<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>{text}</w:t></w:r></w:p></w:body></w:document>"));

    public static void WriteXlsx(string path, string a1) => Write(path,
        ("[Content_Types].xml", Head + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>"),
        ("_rels/.rels", Head + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>"),
        ("xl/workbook.xml", Head + "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Probe\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>"),
        ("xl/_rels/workbook.xml.rels", Head + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>"),
        ("xl/worksheets/sheet1.xml", Head + $"<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData><row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>{a1}</t></is></c></row></sheetData></worksheet>"));

    private static string Part(string path, string name)
    {
        using var zip = ZipFile.OpenRead(path);
        return zip.GetEntry(name) is { } e ? new StreamReader(e.Open()).ReadToEnd() : "";
    }

    /// <summary>The document's text: the runs of a paragraph joined, paragraphs on lines of their own.</summary>
    public static string DocxText(string path)
        => string.Join("\n", Regex.Matches(Part(path, "word/document.xml"), "<w:p[ >].*?</w:p>")
            .Select(p => string.Concat(Regex.Matches(p.Value, "<w:t[^>]*>([^<]*)</w:t>").Select(t => t.Groups[1].Value))));

    /// <summary>Each cell's value as saved: text from the shared strings, a formula's result with "(=formula)".</summary>
    public static Dictionary<string, string> XlsxCells(string path)
    {
        var strings = Regex.Matches(Part(path, "xl/sharedStrings.xml"), "<si>.*?</si>")
            .Select(si => string.Concat(Regex.Matches(si.Value, "<t[^>]*>([^<]*)</t>").Select(t => t.Groups[1].Value))).ToList();
        var cells = new Dictionary<string, string>();
        foreach (Match c in Regex.Matches(Part(path, "xl/worksheets/sheet1.xml"), "<c r=\"([A-Z]+\\d+)\"([^>]*)>(.*?)</c>"))
        {
            var v = Regex.Match(c.Groups[3].Value, "<v>([^<]*)</v>").Groups[1].Value;
            var f = Regex.Match(c.Groups[3].Value, "<f>([^<]*)</f>").Groups[1].Value;
            var shown = c.Groups[2].Value.Contains("t=\"s\"") && int.TryParse(v, out var i) && i < strings.Count ? strings[i]
                      : Regex.Match(c.Groups[3].Value, "<t[^>]*>([^<]*)</t>") is { Success: true } inline ? inline.Groups[1].Value
                      : v;
            cells[c.Groups[1].Value] = f.Length > 0 ? $"{shown} (={f})" : shown;
        }
        return cells;
    }
}
