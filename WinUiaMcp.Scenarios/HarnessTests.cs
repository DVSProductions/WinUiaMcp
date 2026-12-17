using WinUiaMcp.Scenarios.Harness;

namespace WinUiaMcp.Scenarios;

/// <summary>The harness itself: the fixture catalog, how it resolves a fixture's command, and how it puts a foreground
/// change down to a call. No fixture is started and no window opens, so these run anywhere (the CI workflow runs them).</summary>
public class HarnessTests
{
    [Fact]
    public void Every_fixture_json_loads_with_a_unique_key_a_command_and_scenarios()
    {
        var all = FixtureCatalog.All;
        Assert.NotEmpty(all);
        Assert.Equal(all.Count, all.Select(f => f.Key.ToLowerInvariant()).Distinct().Count());
        Assert.All(all, f =>
        {
            Assert.False(string.IsNullOrWhiteSpace(f.Key));
            Assert.False(string.IsNullOrWhiteSpace(f.Command), f.Key);
            Assert.NotEmpty(f.Scenarios);
            Assert.False(string.IsNullOrWhiteSpace(f.Build), f.Key + " has no build command");
        });
    }

    [Fact]
    public void Every_gaps_file_parses_and_names_a_reason()
        => Assert.All(FixtureCatalog.Gaps(), g => Assert.False(string.IsNullOrWhiteSpace(g.Why), g.Id));

    [Fact]
    public void A_path_command_is_resolved_against_the_fixture_folder()
    {
        var f = new FixtureDef { Command = "bin/{Configuration}/app.exe", Folder = Path.Combine(Path.GetTempPath(), "fx") };
        Assert.Equal(Path.GetFullPath(Path.Combine(f.Folder, "bin", Paths.Configuration, "app.exe")), f.ResolvedCommand());
        Assert.Equal("python", new FixtureDef { Command = "python" }.ResolvedCommand());
    }

    [Fact]
    public void The_java_placeholder_uses_JAVA_HOME_when_it_has_a_java_and_else_the_path()
    {
        var saved = Environment.GetEnvironmentVariable("JAVA_HOME");
        var home = Path.Combine(Path.GetTempPath(), "fake-jdk-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(home, "bin"));
            File.WriteAllText(Path.Combine(home, "bin", "java.exe"), "");
            Environment.SetEnvironmentVariable("JAVA_HOME", home);
            Assert.Equal(Path.Combine(home, "bin", "java.exe"), new FixtureDef { Command = "{java}" }.ResolvedCommand());

            Environment.SetEnvironmentVariable("JAVA_HOME", Path.Combine(home, "missing"));
            Assert.Equal("java", new FixtureDef { Command = "{java}" }.ResolvedCommand());
            Environment.SetEnvironmentVariable("JAVA_HOME", null);
            Assert.Equal("java", new FixtureDef { Command = "{java}" }.ResolvedCommand());
        }
        finally
        {
            Environment.SetEnvironmentVariable("JAVA_HOME", saved);
            Directory.Delete(home, true);
        }
    }

    [Fact]
    public void The_swing_fixture_uses_the_java_placeholder_and_no_machine_path()
    {
        var swing = FixtureCatalog.Get("java-swing");
        Assert.Equal("{java}", swing.Command);
    }

    private static readonly (string Step, long Start, long End)[] Calls =
    [
        ("describe", 1000, 1400),
        ("select a tab", 2000, 2300),
        ("press OK", 2500, 2600),
    ];

    [Theory]
    [InlineData(2100, "select a tab")]   // inside the call
    [InlineData(1960, "select a tab")]   // just before it starts (the hook's tick can come first)
    [InlineData(2400, "select a tab")]   // after it, before the next starts
    [InlineData(2550, "press OK")]       // inside a later call, though an earlier one ended just before
    [InlineData(4500, "press OK")]       // a posted click's dialog, 1.9 s later
    [InlineData(5000, null)]             // more than 2 s after every call
    [InlineData(500, null)]              // before every call
    public void A_foreground_change_is_put_down_to_one_call(long tick, string? expected)
        => Assert.Equal(expected, ScenarioRun.CallBehind(Calls, tick));
}