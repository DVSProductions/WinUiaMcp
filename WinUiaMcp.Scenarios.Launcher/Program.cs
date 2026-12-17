// The suite's app launcher. Windows lets a process take the foreground when the
// foreground app started it, and that right passes down the process tree: the suite runs inside VS Code's tree
// (Code.exe > claude.exe > shells > suite), so every app it started itself could take the foreground, which a user's
// own apps cannot (measured 2026-12-16). run-scenarios.ps1 starts this launcher once per run through a one-off scheduled
// task, outside that tree, and the harness asks it over a named pipe to start each app.
//
//   WinUiaMcp.Scenarios.Launcher.exe <pipe> <allowed folder or program> [...]   serve until told to stop or idle 30 min
//   WinUiaMcp.Scenarios.Launcher.exe --stop <pipe>                              tell a running launcher to stop
//
// A request is one JSON line: {"exe": absolute path, "args": [..] or "argLine": "..", "cwd": "..", "env": {..},
// "minimized": false}; the answer is {"pid": n} or {"error": ".."}. {"stop": true} ends it. It starts only programs
// under an allowed folder or named as allowed programs, and answers only requests from its own user.
using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinUiaMcp.Scenarios.Launcher;

internal static class Program
{
    private static readonly TimeSpan Idle = TimeSpan.FromMinutes(30);

    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--stop") return Stop(args[1]) ? 0 : 1;
        if (args.Length < 2)
        {
            Console.Error.WriteLine("usage: WinUiaMcp.Scenarios.Launcher <pipe> <allowed folder or program> [...] | --stop <pipe>");
            return 2;
        }
        var pipe = args[0];
        var allowed = args.Skip(1).Select(Path.GetFullPath).ToList();
        using var stop = new CancellationTokenSource();
        var lastRequest = DateTime.UtcNow;
        while (!stop.IsCancellationRequested)
        {
            var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            var left = Idle - (DateTime.UtcNow - lastRequest);
            if (left <= TimeSpan.Zero) { await server.DisposeAsync(); break; }
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            idle.CancelAfter(left);
            try { await server.WaitForConnectionAsync(idle.Token); }
            catch (OperationCanceledException) { await server.DisposeAsync(); break; }
            lastRequest = DateTime.UtcNow;
            _ = Task.Run(() => Serve(server, allowed, stop));
        }
        return 0;
    }

    private static async Task Serve(NamedPipeServerStream server, List<string> allowed, CancellationTokenSource stop)
    {
        await using var _ = server;
        using var reader = new StreamReader(server);
        await using var writer = new StreamWriter(server) { AutoFlush = true };
        Answer answer;
        try
        {
            var line = await reader.ReadLineAsync() ?? "";
            // The client connects with identification rights, so its user can be read (and nothing more done as it).
            var user = server.GetImpersonationUserName();
            if (!string.Equals(user, Environment.UserName, StringComparison.OrdinalIgnoreCase))
                answer = new Answer(null, "refused: another user");
            else
            {
                var request = JsonSerializer.Deserialize(line, LauncherJson.Default.Request) ?? throw new InvalidDataException("empty request");
                if (request.Stop)
                {
                    stop.Cancel();
                    answer = new Answer(null, null);
                }
                else answer = Start(request, allowed);
            }
        }
        catch (Exception e) // any failure is answered, never a silently closed pipe
        {
            answer = new Answer(null, $"{e.GetType().Name}: {e.Message}");
        }
        try { await writer.WriteLineAsync(JsonSerializer.Serialize(answer, LauncherJson.Default.Answer)); }
        catch (IOException) { /* the client went away */ }
    }

    private static Answer Start(Request request, List<string> allowed)
    {
        if (string.IsNullOrWhiteSpace(request.Exe) || !Path.IsPathFullyQualified(request.Exe))
            return new Answer(null, "refused: the program must be an absolute path");
        var exe = Path.GetFullPath(request.Exe);
        var permitted = allowed.Any(a => string.Equals(a, exe, StringComparison.OrdinalIgnoreCase)
                                         || exe.StartsWith(a.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
        if (!permitted) return new Answer(null, $"refused: {exe} is not under an allowed folder");
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = string.IsNullOrWhiteSpace(request.Cwd) ? Path.GetDirectoryName(exe)! : request.Cwd,
            WindowStyle = request.Minimized ? ProcessWindowStyle.Minimized : ProcessWindowStyle.Normal,
        };
        if (request.ArgLine is { } argLine) psi.Arguments = argLine;
        foreach (var a in request.Args ?? []) psi.ArgumentList.Add(a);
        // The harness's own environment, so an app sees what it saw before; only its parent differs.
        if (request.Env is { Count: > 0 } env)
        {
            psi.Environment.Clear();
            foreach (var (k, v) in env) psi.Environment[k] = v;
        }
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("the program did not start");
        return new Answer(p.Id, null);
    }

    private static bool Stop(string pipe)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.None, System.Security.Principal.TokenImpersonationLevel.Identification);
            client.Connect(3000);
            using var writer = new StreamWriter(client) { AutoFlush = true };
            writer.WriteLine(JsonSerializer.Serialize(new Request { Stop = true }, LauncherJson.Default.Request));
            return true;
        }
        catch (Exception e) when (e is TimeoutException or IOException) { return false; }
    }
}

internal sealed class Request
{
    [JsonPropertyName("exe")] public string? Exe { get; set; }
    [JsonPropertyName("args")] public List<string>? Args { get; set; }
    [JsonPropertyName("argLine")] public string? ArgLine { get; set; }
    [JsonPropertyName("cwd")] public string? Cwd { get; set; }
    [JsonPropertyName("env")] public Dictionary<string, string>? Env { get; set; }
    [JsonPropertyName("minimized")] public bool Minimized { get; set; }
    [JsonPropertyName("stop")] public bool Stop { get; set; }
}

internal sealed record Answer([property: JsonPropertyName("pid")] int? Pid, [property: JsonPropertyName("error")] string? Error);

[JsonSerializable(typeof(Request))]
[JsonSerializable(typeof(Answer))]
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class LauncherJson : JsonSerializerContext;
