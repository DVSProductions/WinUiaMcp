using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

[assembly: AssemblyFixture(typeof(WinUiaMcp.Scenarios.Harness.MatrixWriter))]

namespace WinUiaMcp.Scenarios.Harness;

/// <summary>One recorded step: what the server answered, how long it took, and what the scenario expected.</summary>
public sealed record StepRecord(
    string Scenario, string Framework, string Step, string Tool, string Outcome, long Ms,
    string Verdict, string? Gap, string Detail);

/// <summary>
/// Collects every step of every scenario and writes the matrix at the end of the run:
/// artifacts/scenarios/matrix.md (one row per step, one column per framework) and matrix.jsonl
/// (every answer in full).
/// </summary>
public static class Matrix
{
    private static readonly ConcurrentQueue<StepRecord> Records = new();

    public static void Add(StepRecord r) => Records.Enqueue(r);

    public static void Write()
    {
        if (Records.IsEmpty) return;
        Directory.CreateDirectory(Paths.Results);
        var all = Records.ToList();
        var frameworks = all.Select(r => r.Framework).Distinct().OrderBy(f => f).ToList();

        var md = new StringBuilder();
        md.AppendLine($"# win-uia scenario matrix, {DateTime.Now:yyyy-MM-dd HH:mm}");
        md.AppendLine();
        md.AppendLine($"Server: `{Paths.Server}`");
        md.AppendLine();
        md.AppendLine("Cell: verdict, outcome, duration. Verdicts: pass, FAIL, gap (a known gap, see KnownGaps.cs), probe (recorded, not judged), unclear (injected input outside every server call: another program's).");
        md.AppendLine();
        md.AppendLine("| Scenario | Step | " + string.Join(" | ", frameworks) + " |");
        md.AppendLine("|---|---|" + string.Concat(frameworks.Select(_ => "---|")));
        foreach (var scenario in all.Select(r => r.Scenario).Distinct())
        {
            var steps = all.Where(r => r.Scenario == scenario).Select(r => r.Step).Distinct().ToList();
            foreach (var step in steps)
            {
                var cells = frameworks.Select(f =>
                {
                    var r = all.LastOrDefault(x => x.Scenario == scenario && x.Step == step && x.Framework == f);
                    return r is null ? "" : $"{r.Verdict} {r.Outcome} {r.Ms} ms";
                });
                md.AppendLine($"| {scenario} | {step} | {string.Join(" | ", cells)} |");
            }
        }
        File.WriteAllText(Path.Combine(Paths.Results, "matrix.md"), md.ToString());

        var options = new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        File.WriteAllLines(Path.Combine(Paths.Results, "matrix.jsonl"), all.Select(r => JsonSerializer.Serialize(r, options)));
    }
}

public sealed class MatrixWriter : IDisposable
{
    /// <summary>Clears the fixture logs of the previous run; this run's stay for reading a failure.</summary>
    public MatrixWriter()
    {
        if (!Directory.Exists(Paths.Results)) return;
        foreach (var f in Directory.EnumerateFiles(Paths.Results, "fixture-*.log"))
            try { File.Delete(f); } catch (IOException) { }
    }

    public void Dispose() => Matrix.Write();
}
