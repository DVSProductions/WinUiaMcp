using System.Reflection;

namespace WinUiaMcp.Scenarios.Harness;

/// <summary>Where the server and the fixture apps are, for the configuration this test assembly was built in.</summary>
internal static class Paths
{
    public static readonly string RepoRoot = FindRepoRoot();

    public static readonly string Configuration =
        typeof(Paths).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "Configuration").Value!;

    /// <summary>The server under test; WINUIA_SERVER overrides it (e.g. to measure another build).</summary>
    public static string Server =>
        Environment.GetEnvironmentVariable("WINUIA_SERVER") is { Length: > 0 } s
            ? s
            : Path.Combine(RepoRoot, "WinUiaMcp", "bin", Configuration, "net10.0-windows", "WinUiaMcp.exe");

    /// <summary>Where the matrix and the fixture logs go; WINUIA_RESULTS gives each parallel lane a folder of its own.</summary>
    public static readonly string Results =
        Environment.GetEnvironmentVariable("WINUIA_RESULTS") is { Length: > 0 } r ? r : Path.Combine(RepoRoot, "artifacts", "scenarios");

    private static string FindRepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "WinUiaMcp.slnx"))) return d.FullName;
        throw new DirectoryNotFoundException("repo root (WinUiaMcp.slnx) not found");
    }
}
