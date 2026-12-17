using System.Diagnostics;
using System.Text;
using System.Text.Json;
using WinUiaMcp.Scenarios.Harness;

namespace WinUiaMcp.Scenarios;

/// <summary>
/// Exploration with the guards on: runs the tool calls listed in the JSON file WINUIA_PROBE against a fresh server,
/// and writes each answer with the injected input and foreground changes it brought to &lt;file&gt;.out.md. For a new
/// kind of target (Office) before scenarios are written. Skips unless WINUIA_PROBE is set.
/// <para>A call is { "tool": ..., "args": { ... }, "step": "...", "max": 4000, "settleMs": 300 }. Pseudo-tools:
/// "$launch" { "exe", "args", "minimized" } starts a program by shell execute (no inherited handles) and makes "$pid"
/// in later arguments its process id; "$sleep" { "ms" } waits.</para>
/// </summary>
public class ProbeTests
{
    [Fact]
    public async Task Probe()
    {
        var file = Environment.GetEnvironmentVariable("WINUIA_PROBE");
        if (string.IsNullOrEmpty(file)) Assert.Skip("set WINUIA_PROBE to a JSON file of tool calls");
        var calls = JsonDocument.Parse(File.ReadAllText(file)).RootElement.EnumerateArray().ToList();
        using var guard = new InputGuard();
        await using var server = await ServerSession.StartAsync((_, _) => { });
        var output = new StringBuilder($"# Probe {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n\nguard armed: input {guard.Armed}, foreground {guard.ForegroundArmed}\n\n");
        int? pid = null;
        string? hwnd = null;
        foreach (var call in calls)
        {
            var tool = call.GetProperty("tool").GetString()!;
            var step = call.TryGetProperty("step", out var s) ? s.GetString()! : tool;
            var max = call.TryGetProperty("max", out var m) ? m.GetInt32() : 4000;
            var settle = call.TryGetProperty("settleMs", out var st) ? st.GetInt32() : 300;
            var args = call.TryGetProperty("args", out var a) ? Args(a, pid, hwnd) : [];
            var injectedBefore = guard.InjectedMouse + guard.InjectedKeyboard;
            var foregroundBefore = guard.Foregrounds.Length;
            string text;
            if (tool == "$launch")
            {
                var line = args.TryGetValue("args", out var launchArgs) ? (string)launchArgs! : "";
                var minimized = args.TryGetValue("minimized", out var min) && min is true;
                var p = AppStarter.StartLine((string)args["exe"]!, line, minimized: minimized);
                pid = p.Id;
                text = $"started pid {p.Id}";
            }
            else if (tool == "$sleep")
            {
                await Task.Delay(Convert.ToInt32(args["ms"]));
                text = "slept";
            }
            else
            {
                var r = await server.Call(step, tool, args);
                // "captureHwnd": true keeps the answer's hwnd for "$hwnd" in later calls (a dialog or window to act in only).
                if (call.TryGetProperty("captureHwnd", out var cap) && cap.GetBoolean() && ScenarioRun.HwndOf(r) is { } h) hwnd = h;
                text = $"{r.Outcome} {r.Ms} ms\n{(r.Text.Length > max ? r.Text[..max] + " ..." : r.Text)}";
            }
            await Task.Delay(settle);
            var injected = guard.InjectedMouse + guard.InjectedKeyboard - injectedBefore;
            var foreground = guard.Foregrounds.Skip(foregroundBefore).Select(f => f.What).ToList();
            output.Append($"## {step} ({tool} {JsonSerializer.Serialize(args)})\n\ninjected events: {injected}; foreground changes: {(foreground.Count == 0 ? "none" : string.Join("; ", foreground))}\n\n```\n{text}\n```\n\n");
        }
        File.WriteAllText(file + ".out.md", output.ToString());
    }

    private static Dictionary<string, object?> Args(JsonElement e, int? pid, string? hwnd)
    {
        var d = new Dictionary<string, object?>();
        foreach (var p in e.EnumerateObject())
            d[p.Name] = p.Value.ValueKind switch
            {
                JsonValueKind.String when p.Value.GetString() == "$pid" => pid,
                JsonValueKind.String when p.Value.GetString() == "$hwnd" => hwnd,
                JsonValueKind.String => p.Value.GetString(),
                JsonValueKind.Number => p.Value.TryGetInt64(out var l) ? l : p.Value.GetDouble(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null,
            };
        return d;
    }
}
