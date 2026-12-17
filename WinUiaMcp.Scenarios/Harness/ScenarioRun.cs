using System.Text.Json;

namespace WinUiaMcp.Scenarios.Harness;

/// <summary>
/// One scenario on one framework: a fresh server, the fixture apps it starts, and the judged steps.
/// A step that fails does not stop the scenario (later steps show what the failure leaves behind);
/// <see cref="Verdict"/> decides at the end:
/// - an unexpected failure fails the test;
/// - a failure listed in <see cref="KnownGaps"/> skips it, naming the gap;
/// - a listed gap that passed fails it, so the list is kept honest when a fix lands.
/// </summary>
public sealed class ScenarioRun : IAsyncDisposable
{
    private readonly List<FixtureApp> _apps = [];
    private readonly List<string> _failures = [];
    private readonly List<string> _gapsHit = [];
    private readonly List<string> _gapsFixed = [];
    private ServerSession _server = null!;
    private InputGuard _guard = null!;

    private ScenarioRun(string scenario, string framework)
    {
        Scenario = scenario;
        Framework = framework;
    }

    public string Scenario { get; }
    public string Framework { get; }

    public static async Task<ScenarioRun> StartAsync(string scenario, string framework)
    {
        if (!Environment.UserInteractive) Assert.Skip("needs an interactive desktop");
        SkipUnlessSelected(scenario, framework);
        var run = new ScenarioRun(scenario, framework);
        run._guard = new InputGuard();
        run._server = await ServerSession.StartAsync((r, step) => run.Log($"{step}: {r.Outcome} {r.Ms} ms {Short(r.Text)}"));
        return run;
    }

    /// <summary>
    /// The scenarios a run takes (WINUIA_SCENARIOS) or leaves out (WINUIA_SKIP_SCENARIOS), as comma-separated ids:
    /// scripts/run-scenarios.ps1 gives its parallel lanes everything but the timing scenarios, runs those alone
    /// afterwards, and reruns one scenario at a time where a lane saw injected input.
    /// </summary>
    private static void SkipUnlessSelected(string scenario, string framework)
    {
        static HashSet<string>? Ids(string variable)
            => Environment.GetEnvironmentVariable(variable) is { Length: > 0 } v
                ? v.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet()
                : null;
        if (Ids("WINUIA_SCENARIOS") is { } only && !only.Contains(scenario)) Assert.Skip("not selected for this run (WINUIA_SCENARIOS)");
        // A scenario of one fixed framework (native-toolbar-button: netfx-x86) runs only where that framework is selected.
        if (Ids("WINUIA_FRAMEWORKS") is { } frameworks && !frameworks.Contains(framework)) Assert.Skip($"{framework} is not selected for this run (WINUIA_FRAMEWORKS)");
        if (Ids("WINUIA_SKIP_SCENARIOS") is { } skip && skip.Contains(scenario)) Assert.Skip("left out of this run (WINUIA_SKIP_SCENARIOS)");
    }

    private bool _lastCallPassed = true;

    /// <summary>How long to wait for the app to log a change: the full time after a call that passed, a short look
    /// after one that failed (the change rarely comes then; waiting the full time cost 17 of a run's 64 minutes).</summary>
    public TimeSpan AppWait(TimeSpan full) => _lastCallPassed ? full : TimeSpan.FromSeconds(1);

    private readonly HashSet<int> _watched = [];

    /// <summary>A process that is not a fixture (an Office app) whose windows the foreground check watches too.</summary>
    public void Watch(int pid) => _watched.Add(pid);

    public FixtureApp App(string fixtureScenario, params string[] options) => AppOn(Framework, fixtureScenario, options);

    /// <summary>A fixture of another framework than the scenario's (a separate name: as an overload of App,
    /// App("settings", "--auto-open", "200") bound here and took "settings" for the framework).</summary>
    public FixtureApp AppOn(string framework, string fixtureScenario, params string[] options)
    {
        var def = FixtureCatalog.Get(framework);
        if (!def.Scenarios.Contains(fixtureScenario)) Assert.Skip($"the {framework} fixture has no '{fixtureScenario}' window");
        foreach (var o in options.Where(o => o.StartsWith("--", StringComparison.Ordinal)))
            if (!def.Options.Contains(o)) Assert.Skip($"the {framework} fixture has no {o} option");
        if (TargetState.Option is { } state && !def.Options.Contains(state)) Assert.Skip($"the {framework} fixture cannot be kept {TargetState.Kind} (no {state} option)");
        var app = FixtureApp.Start(framework, fixtureScenario, options);
        _apps.Add(app);
        Log($"fixture {framework} {fixtureScenario} {string.Join(' ', options)} pid={app.Pid} hwnd={app.MainWindowHex} log={app.LogFile}");
        return app;
    }

    /// <summary>The contract's automation ids, translated where this framework's fixture names them otherwise:
    /// an element's automation_id, and a message box's button (the contract names Win32's ids, "7" for No).</summary>
    private Dictionary<string, object?> Ids(Dictionary<string, object?> args)
    {
        if (FixtureCatalog.Find(Framework) is not { } fixture) return args;
        var ids = fixture.Ids;
        Dictionary<string, object?>? mappedArgs = null;
        foreach (var key in new[] { "automation_id", "button" })
            if (args.TryGetValue(key, out var id) && id is string s && ids.TryGetValue(s, out var mapped))
                (mappedArgs ??= new Dictionary<string, object?>(args))[key] = mapped;
        return mappedArgs ?? args;
    }

    /// <summary>A call whose outcome is only recorded.</summary>
    public async Task<CallResult> Probe(string step, string tool, Dictionary<string, object?> args, TimeSpan? limit = null)
    {
        var r = await _server.Call(step, tool, Ids(args), limit);
        Record(step, r, "probe", null);
        return r;
    }

    /// <summary>
    /// A judged call: it must succeed (or satisfy <paramref name="ok"/>) within <paramref name="maxMs"/>.
    /// </summary>
    public async Task<CallResult> Expect(string step, string tool, Dictionary<string, object?> args,
        Func<CallResult, bool>? ok = null, long maxMs = 15000, TimeSpan? limit = null)
    {
        var r = await _server.Call(step, tool, Ids(args), limit);
        var passed = (ok ?? (x => !x.IsError))(r) && r.Ms <= maxMs;
        Judge(step, passed, r.Outcome, r.Ms, r.Tool, r.Text);
        return r;
    }

    /// <summary>Judges a call made earlier (e.g. a probe whose answer matters only once later steps ran).</summary>
    public void Check(string step, CallResult r, bool passed) => Judge(step, passed, r.Outcome, r.Ms, r.Tool, r.Text);

    /// <summary>A judged fact about the app (its event log), not about a call.</summary>
    public void ExpectApp(string step, bool passed, string detail) => Judge(step, passed, passed ? "ok" : "wrong", 0, "app", detail);

    /// <summary>A step without which the rest of the scenario makes no sense: stops the test when it fails.</summary>
    public async Task<CallResult> Require(string step, string tool, Dictionary<string, object?> args, Func<CallResult, bool>? ok = null)
    {
        var r = await _server.Call(step, tool, Ids(args), null);
        var passed = (ok ?? (x => !x.IsError))(r);
        // A setup step can be a known gap too (a minimized WinForms tool bar opens no dialog). Failing, it ends
        // the scenario as skipped with the gap's reason; passing, it is fixed like any other step.
        var gap = KnownGaps.Find(Scenario, step, Framework);
        if (passed)
        {
            Record(step, r, gap is null ? "setup" : "FIXED", gap?.Id);
            if (gap is not null) _gapsFixed.Add($"{step}: listed as known gap '{gap.Id}' but passed; remove it from KnownGaps");
            return r;
        }
        if (gap is not null)
        {
            Record(step, r, "gap", gap.Id);
            Assert.Skip($"known gap '{gap.Id}' at the setup step '{step}', the scenario cannot go on: {gap.Why}");
        }
        Record(step, r, "SETUP-FAIL", null);
        Assert.Fail($"setup step '{step}' failed ({r.Outcome}, {r.Ms} ms): {r.Text}");
        return r;
    }

    private void Judge(string step, bool passed, string outcome, long ms, string tool, string detail)
    {
        if (tool is not ("app" or "guard")) _lastCallPassed = passed;
        var gap = KnownGaps.Find(Scenario, step, Framework);
        string verdict;
        if (passed && gap is null) verdict = "pass";
        else if (passed)
        {
            verdict = "FIXED";
            _gapsFixed.Add($"{step}: listed as known gap '{gap!.Id}' but passed; remove it from KnownGaps");
        }
        else if (gap is not null)
        {
            verdict = "gap";
            _gapsHit.Add($"{gap.Id} ({step})");
        }
        else
        {
            verdict = "FAIL";
            _failures.Add($"{step}: {outcome} {ms} ms: {Short(detail, 400)}");
        }
        Matrix.Add(new StepRecord(Scenario, Framework, step, tool, outcome, ms, verdict, gap?.Id, detail));
        Log($"  -> {verdict}" + (gap is null ? "" : $" [{gap.Id}]"));
    }

    private void Record(string step, CallResult r, string verdict, string? gap)
        => Matrix.Add(new StepRecord(Scenario, Framework, step, r.Tool, r.Outcome, r.Ms, verdict, gap, r.Text));

    /// <summary>Ends the scenario: fails on unexpected failures and on fixed gaps, skips on known gaps.</summary>
    public void Verdict()
    {
        if (_guard.Armed)
        {
            const string step = "no synthetic mouse or keyboard input";
            var injected = _guard.InjectedMouse + _guard.InjectedKeyboard;
            // Injected input during a server call is the server's (or a UIA proxy it called): a failure, also with
            // a person at work. Outside every call it came from someone else's program (a touchpad driver, remote
            // control): unclear, recorded, not failed.
            var during = CallsWithInjectedInput(_server.Calls, _guard.InjectedTicks);
            var detail = $"injected mouse events: {_guard.InjectedMouse}, keyboard events: {_guard.InjectedKeyboard}; real presses by a person: {_guard.RealPresses}"
                         + (during.Count > 0 ? $"; during the calls: {string.Join(", ", during)}" : "")
                         + (injected > 0 ? $"; seen: {_guard.Seen}" : "");
            if (injected > 0 && during.Count == 0)
            {
                Matrix.Add(new StepRecord(Scenario, Framework, step, "guard", "injected", 0, "unclear", null, detail));
                Log($"  -> unclear (not during any call): {detail}");
            }
            else Judge(step, injected == 0, injected == 0 ? "ok" : "injected", 0, "guard", detail);
        }
        else Log("input guard not armed: low-level hooks refused");
        if (_guard.ForegroundArmed)
        {
            // The goal: a target window does not even get focus. A window of one of this scenario's
            // apps that became the foreground window during a server call (or up to 2 s after it: a posted click's dialog
            // comes a moment later) is recorded as "focus", for now without failing the scenario: the first runs showed
            // apps that activate themselves (WinForms focuses a page's first control on every tab change, by any route;
            // system dialogs activate themselves), which the server cannot prevent by a different route. One outside
            // every call is the app's own doing or a person's click: unclear.
            const string step = "no target window took the foreground";
            var pids = _apps.Select(a => a.Pid).Concat(_watched).ToHashSet();
            var taken = _guard.Foregrounds.Where(f => pids.Contains(f.Pid)).ToList();
            // Each change is put down to one call, the one it happened in, else the last one that ended up to 2 s
            // before it (a posted click's dialog comes a moment later); listing every call near it named the wrong ones.
            var causes = taken.Select(f => (Change: f, Call: CallBehind(_server.Calls, f.Tick))).ToList();
            var during = causes.Where(x => x.Call is not null).Select(x => x.Call!).Distinct().ToList();
            var locked = _lockedAtStart || DesktopLocked();
            var activations = _guard.Activations.Count(f => pids.Contains(f.Pid));
            var activationNote = activations > 0 ? $"; {activations} activation(s) of a target window within its own app, the foreground staying elsewhere (not counted)" : "";
            var detail = taken.Count == 0
                ? "no window of the target became the foreground window" + activationNote
                : $"{taken.Count} time(s): {string.Join("; ", causes.Take(5).Select(x => x.Change.What + (x.Call is null ? " (outside every call)" : $" (in or after: {x.Call})")))}"
                  + (during.Count > 0 ? $"; during the calls: {string.Join(", ", during)}" : "")
                  + activationNote
                  + (locked ? "; the desktop was locked (no foreground window: any process may take it)" : "");
            var verdict = taken.Count == 0 ? "pass" : during.Count == 0 ? "unclear" : "focus";
            Matrix.Add(new StepRecord(Scenario, Framework, step, "guard", taken.Count == 0 ? "ok" : "foreground", 0, verdict, null, detail));
            Log($"  -> {verdict}: {detail}");
        }
        var problems = _failures.Concat(_gapsFixed).ToList();
        if (problems.Count > 0 && _guard.RealPresses > 0)
            problems.Add($"note: a person pressed keys or mouse buttons {_guard.RealPresses} time(s) during this scenario; a fixture window with the foreground would have received them");
        if (problems.Count > 0) Assert.Fail(string.Join("\n", problems) + (_gapsHit.Count > 0 ? "\nknown gaps also hit: " + string.Join(", ", _gapsHit) : ""));
        if (_gapsHit.Count > 0) Assert.Skip("known gaps: " + string.Join(", ", _gapsHit));
    }

    /// <summary>The call a foreground change belongs to: the one it happened in (from 50 ms before its start), else the last
    /// one that ended up to 2 s before it; null when none did.</summary>
    public static string? CallBehind(IEnumerable<(string Step, long Start, long End)> calls, long tick)
    {
        var list = calls.ToList();
        var inside = list.LastOrDefault(c => tick >= c.Start - 50 && tick <= c.End);
        if (inside.Step is not null) return inside.Step;
        var before = list.Where(c => c.End <= tick && tick <= c.End + 2000).OrderBy(c => c.End).LastOrDefault();
        return before.Step;
    }

    /// <summary>Whether the workstation is locked (the lock screen runs): there is no foreground window then, and any
    /// process may take it, so a foreground record means less (measured 2026-12-16).</summary>
    public static bool DesktopLocked() => System.Diagnostics.Process.GetProcessesByName("LogonUI").Length > 0;

    private readonly bool _lockedAtStart = DesktopLocked();

    /// <summary>The steps whose call window (from 50 ms before to 500 ms after) holds an injected event.</summary>
    public static List<string> CallsWithInjectedInput(IEnumerable<(string Step, long Start, long End)> calls, long[] injectedTicks)
        => calls.Where(c => injectedTicks.Any(t => t >= c.Start - 50 && t <= c.End + 500)).Select(c => c.Step).Distinct().ToList();

    public void Log(string line) => TestContext.Current.TestOutputHelper?.WriteLine(line);

    public async ValueTask DisposeAsync()
    {
        // The apps are closed whatever happened to the server: a fixture left open stays on the person's desktop
        // and holds the run's output open (measured: four fixtures left by scenarios whose server had died).
        try { await _server.DisposeAsync(); }
        finally
        {
            foreach (var app in _apps)
                try { app.Dispose(); } catch (Exception e) { Log($"closing {app.Framework} pid {app.Pid} failed: {e.Message}"); }
            _guard.Dispose();
        }
    }

    public static string Short(string s, int max = 160)
    {
        s = s.Replace('\n', ' ').Replace('\r', ' ');
        return s.Length <= max ? s : s[..max] + "...";
    }

    // ---- argument and answer helpers

    public static Dictionary<string, object?> A(params (string Key, object? Value)[] pairs)
        => pairs.ToDictionary(p => p.Key, p => p.Value);

    public static string? HwndOf(CallResult r)
        => !r.IsError && r.Json.TryGetProperty("hwnd", out var h) ? h.GetString() : null;

    public static int CountOf(CallResult r)
        => !r.IsError && r.Json.TryGetProperty("count", out var c) ? c.GetInt32() : -1;

    public static string? Value(CallResult r)
        => !r.IsError && r.Json.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
