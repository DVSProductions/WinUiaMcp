using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinUiaMcp.Scenarios.Harness;

/// <summary>
/// One fixture app, as its folder's fixture.json describes it (see Fixtures/CONTRACT.md). A framework
/// is added to the suite by adding a folder under Fixtures/ with a fixture.json; nothing else is edited.
/// </summary>
public sealed class FixtureDef
{
    /// <summary>The framework key, the matrix column: e.g. "wpf-net10".</summary>
    [JsonPropertyName("key")] public string Key { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    /// <summary>The program: a path relative to the fixture folder ({Configuration} is replaced), or a command on PATH, or {java} (JAVA_HOME's java.exe, else java on PATH).</summary>
    [JsonPropertyName("command")] public string Command { get; set; } = "";
    /// <summary>Arguments before the scenario ({Folder} is the fixture folder), e.g. ["-I", "{Folder}/fixture.py"].</summary>
    [JsonPropertyName("args")] public List<string> Args { get; set; } = [];
    /// <summary>The windows it has: settings, big, huge, controls.</summary>
    [JsonPropertyName("scenarios")] public List<string> Scenarios { get; set; } = [];
    /// <summary>The options it understands besides --out and --no-activate (--busy, --slow-ms, ...).</summary>
    [JsonPropertyName("options")] public List<string> Options { get; set; } = [];
    /// <summary>Where it sorts in the matrix.</summary>
    [JsonPropertyName("order")] public int Order { get; set; } = 100;
    /// <summary>The contract's automation ids where this framework's differ: native Win32, MFC and
    /// wxWidgets controls carry their numeric control id as automation id, e.g. { "singleLine": "1001" }.</summary>
    [JsonPropertyName("ids")] public Dictionary<string, string> Ids { get; set; } = [];

    /// <summary>How to build it, for a person (the suite does not build fixtures outside the solution).</summary>
    [JsonPropertyName("build")] public string Build { get; set; } = "";

    [JsonIgnore] public string Folder { get; set; } = "";

    public string ResolvedCommand()
    {
        // {java}: the JVM of JAVA_HOME if it has one, else "java" on PATH.
        if (Command == "{java}")
        {
            var home = Environment.GetEnvironmentVariable("JAVA_HOME");
            var exe = string.IsNullOrWhiteSpace(home) ? null : Path.Combine(home, "bin", "java.exe");
            return exe is not null && File.Exists(exe) ? exe : "java";
        }
        var c = Command.Replace("{Configuration}", Paths.Configuration);
        return c.Contains('/') || c.Contains('\\') ? Path.GetFullPath(Path.Combine(Folder, c)) : c;
    }

    public IEnumerable<string> ResolvedArgs() => Args.Select(a => a.Replace("{Folder}", Folder).Replace("{Configuration}", Paths.Configuration));
}

/// <summary>A known gap of one framework, from its fixture folder's gaps.json.</summary>
public sealed class GapDef
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("scenario")] public string Scenario { get; set; } = "";
    [JsonPropertyName("step")] public string Step { get; set; } = "";
    [JsonPropertyName("why")] public string Why { get; set; } = "";
}

public static class FixtureCatalog
{
    private static readonly Lazy<List<FixtureDef>> Loaded = new(Load);

    /// <summary>Every fixture found under Fixtures/, in matrix order; WINUIA_FRAMEWORKS (a comma list of keys) narrows a run.</summary>
    public static IReadOnlyList<FixtureDef> All
    {
        get
        {
            var only = Environment.GetEnvironmentVariable("WINUIA_FRAMEWORKS")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return only is { Length: > 0 } ? Loaded.Value.Where(f => only.Contains(f.Key, StringComparer.OrdinalIgnoreCase)).ToList() : Loaded.Value;
        }
    }

    /// <summary>The fixture with this key, or null (the Office scenarios drive real apps, not fixtures).</summary>
    public static FixtureDef? Find(string key)
        => Loaded.Value.FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase));

    public static FixtureDef Get(string key)
        => Loaded.Value.FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase))
           ?? throw new ArgumentException($"No fixture with key '{key}' (Fixtures/*/fixture.json).");

    public static IEnumerable<Gap> Gaps()
    {
        foreach (var f in Loaded.Value)
        {
            var file = Path.Combine(f.Folder, "gaps.json");
            if (!File.Exists(file)) continue;
            foreach (var g in JsonSerializer.Deserialize<List<GapDef>>(File.ReadAllText(file)) ?? [])
                yield return new Gap(g.Id, g.Scenario, g.Step, f.Key, g.Why);
        }
    }

    private static List<FixtureDef> Load()
    {
        var list = new List<FixtureDef>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Paths.RepoRoot, "Fixtures"), "fixture.json", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            var def = JsonSerializer.Deserialize<FixtureDef>(File.ReadAllText(file)) ?? throw new InvalidDataException(file);
            def.Folder = Path.GetDirectoryName(file)!;
            list.Add(def);
        }
        return list.OrderBy(f => f.Order).ThenBy(f => f.Key).ToList();
    }
}
