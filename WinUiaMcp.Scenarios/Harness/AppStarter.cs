using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WinUiaMcp.Scenarios.Harness;

/// <summary>
/// Starts the apps a scenario drives. With WINUIA_LAUNCHER set (run-scenarios.ps1 does), through the launcher it names, which runs outside VS Code's process tree: an app started from inside
/// that tree may take the foreground, a user's own app may not (measured 2026-12-16), so only apps started outside it
/// show what a user would see. Without it, directly, as before (recorded in the matrix as such).
/// </summary>
public static class AppStarter
{
    public static string? Pipe => Environment.GetEnvironmentVariable("WINUIA_LAUNCHER") is { Length: > 0 } p ? p : null;

    /// <summary>How the apps of this run are started, for the matrix.</summary>
    public static string How => Pipe is null ? "inside the suite's process tree" : "outside VS Code's process tree (launcher)";

    public static Process Start(string exe, IReadOnlyList<string> args, string? cwd = null, bool minimized = false)
        => Start(Resolve(exe), args, null, cwd, minimized);

    /// <summary>The same with the arguments as one command line (the way a shortcut gives them).</summary>
    public static Process StartLine(string exe, string argLine, string? cwd = null, bool minimized = false)
        => Start(Resolve(exe), [], argLine, cwd, minimized);

    private static Process Start(string exe, IReadOnlyList<string> args, string? argLine, string? cwd, bool minimized)
    {
        if (Pipe is not { } pipe)
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = cwd ?? Path.GetDirectoryName(exe)!,
                WindowStyle = minimized ? ProcessWindowStyle.Minimized : ProcessWindowStyle.Normal,
            };
            if (argLine is not null) psi.Arguments = argLine;
            foreach (var a in args) psi.ArgumentList.Add(a);
            return Process.Start(psi) ?? throw new InvalidOperationException($"{exe} did not start");
        }

        var env = new JsonObject();
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables()) env[(string)e.Key] = (string?)e.Value;
        var request = new JsonObject
        {
            ["exe"] = exe,
            ["args"] = new JsonArray(args.Select(a => (JsonNode?)a).ToArray()),
            ["cwd"] = cwd,
            ["env"] = env,
            ["minimized"] = minimized,
        };
        if (argLine is not null) request["argLine"] = argLine;
        using var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.None, TokenImpersonationLevel.Identification);
        client.Connect(10000);
        // Reader and writer leave the pipe open; only the pipe is disposed (disposed the other way, the writer flushed into
        // a pipe the reader had closed, and that error hid the answer).
        var writer = new StreamWriter(client, encoding: null, bufferSize: -1, leaveOpen: true) { AutoFlush = true };
        var reader = new StreamReader(client, encoding: null, detectEncodingFromByteOrderMarks: true, bufferSize: -1, leaveOpen: true);
        writer.WriteLine(request.ToJsonString());
        var answer = JsonNode.Parse(reader.ReadLine() ?? throw new IOException("the launcher did not answer"))!;
        if (answer["pid"]?.GetValue<int>() is { } pid) return Process.GetProcessById(pid);
        throw new InvalidOperationException($"the launcher did not start {exe}: {answer["error"]}");
    }

    /// <summary>A command as an absolute path: one with a folder as it is, a bare one ("python") from PATH.</summary>
    public static string Resolve(string exe)
    {
        if (Path.IsPathFullyQualified(exe) || exe.Contains('/') || exe.Contains('\\'))
        {
            // A path without its extension ("D:/Tools/jdk-21/bin/java"): the .exe that a command line would find.
            var full = Path.GetFullPath(exe);
            return !File.Exists(full) && File.Exists(full + ".exe") ? full + ".exe" : full;
        }
        var names = Path.HasExtension(exe) ? [exe] : new[] { exe + ".exe", exe };
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            foreach (var n in names)
            {
                string candidate;
                try { candidate = Path.Combine(dir, n); }
                catch (ArgumentException) { continue; }
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }
        return exe;
    }
}
