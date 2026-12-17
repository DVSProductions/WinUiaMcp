using System.Diagnostics;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace WinUiaMcp.Scenarios.Harness;

/// <summary>One tool call's outcome as the agent sees it, with its duration.</summary>
public sealed record CallResult(string Tool, bool IsError, string Text, long Ms)
{
    /// <summary>The server reported that the target did not answer (UIA_E_TIMEOUT or its own action bound).</summary>
    public bool TimedOut => IsError && (Text.Contains("UIA_E_TIMEOUT", StringComparison.Ordinal) || Text.Contains("did not return within", StringComparison.Ordinal));

    /// <summary>The harness gave up waiting for the server itself.</summary>
    public bool NoAnswer => Text.StartsWith("HARNESS:", StringComparison.Ordinal);

    public string Outcome => NoAnswer ? "no-answer" : TimedOut ? "timeout" : IsError ? "error" : "ok";

    public JsonElement Json => JsonDocument.Parse(Text).RootElement;

    public string? Status => !IsError && Text.TrimStart().StartsWith('{') && Json.TryGetProperty("status", out var s) ? s.GetString() : null;
}

/// <summary>
/// A fresh server process for one scenario, driven over the real stdio MCP protocol. Fresh per
/// scenario on purpose: a call left hanging inside one target must not decide the next scenario.
/// </summary>
public sealed class ServerSession : IAsyncDisposable
{
    private readonly McpClient _client;
    private readonly Action<CallResult, string> _record;
    private readonly HashSet<int> _serversBefore;

    private ServerSession(McpClient client, Action<CallResult, string> record, HashSet<int> serversBefore)
    {
        _client = client;
        _record = record;
        _serversBefore = serversBefore;
    }

    public static async Task<ServerSession> StartAsync(Action<CallResult, string> record)
    {
        var before = ServersUnderTest().Select(p => p.Id).ToHashSet();
        var client = await McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "win-uia-under-test",
            Command = Paths.Server,
            ShutdownTimeout = TimeSpan.FromSeconds(2),
        }));
        return new ServerSession(client, record, before);
    }

    /// <summary>Running processes of the server build under test (not the Debug servers other sessions use).</summary>
    private static List<Process> ServersUnderTest()
    {
        var list = new List<Process>();
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Paths.Server)))
        {
            try
            {
                if (string.Equals(p.MainModule?.FileName, Paths.Server, StringComparison.OrdinalIgnoreCase)) { list.Add(p); continue; }
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            p.Dispose();
        }
        return list;
    }

    /// <summary>Each call's step and time window (Environment.TickCount64), to tie injected input to a call.</summary>
    public List<(string Step, long Start, long End)> Calls { get; } = [];

    /// <summary>Calls a tool and records the outcome under <paramref name="step"/>. Never throws for a tool error.</summary>
    public async Task<CallResult> Call(string step, string tool, Dictionary<string, object?> args, TimeSpan? limit = null)
    {
        var start = Environment.TickCount64;
        try { return await CallCore(step, tool, args, limit); }
        finally { Calls.Add((step, start, Environment.TickCount64)); }
    }

    private async Task<CallResult> CallCore(string step, string tool, Dictionary<string, object?> args, TimeSpan? limit)
    {
        var sw = Stopwatch.StartNew();
        CallResult result;
        using var cts = new CancellationTokenSource(limit ?? TimeSpan.FromSeconds(60));
        try
        {
            // WaitAsync as well: the token alone did not bring back a call stuck in the server (a run hung for days).
            var r = await _client.CallToolAsync(tool, args, cancellationToken: cts.Token).AsTask().WaitAsync(limit ?? TimeSpan.FromSeconds(60));
            var text = string.Join("\n", r.Content.OfType<TextContentBlock>().Select(c => c.Text));
            result = new CallResult(tool, r.IsError == true, text, sw.ElapsedMilliseconds);
        }
        catch (ModelContextProtocol.McpException e)
        {
            // E.g. a tool this server build does not have: an error answer, not a crashed scenario.
            result = new CallResult(tool, true, e.Message, sw.ElapsedMilliseconds);
        }
        catch (Exception e) when (e is OperationCanceledException or TimeoutException)
        {
            result = new CallResult(tool, true, $"HARNESS: the server did not answer within {(limit ?? TimeSpan.FromSeconds(60)).TotalSeconds:0} s", sw.ElapsedMilliseconds);
        }
        _record(result, step);
        return result;
    }

    public async ValueTask DisposeAsync()
    {
        try { await _client.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10)); }
        catch (Exception) { /* a server stuck in a UIA call: ended below */ }
        // Test harness only: a server this session started that is still running (stuck in a UIA call
        // that cannot be cancelled) is ended, so it cannot hold up the next scenario. Only servers this test
        // process started (their parent): parallel lanes run servers of the same build, and ending every new
        // one ended the other lanes' servers mid-scenario (measured on the first parallel run).
        var self = Environment.ProcessId;
        foreach (var p in ServersUnderTest())
        {
            using (p)
                if (!_serversBefore.Contains(p.Id) && ParentProcessId(p) == self)
                    try { p.Kill(); p.WaitForExit(5000); } catch (InvalidOperationException) { }
        }
    }

    /// <summary>The process that started <paramref name="p"/>, or 0 when it cannot be read.</summary>
    private static int ParentProcessId(Process p)
    {
        try
        {
            var info = new ProcessBasicInformation();
            return NtQueryInformationProcess(p.Handle, 0, ref info, System.Runtime.InteropServices.Marshal.SizeOf<ProcessBasicInformation>(), out _) == 0
                ? (int)info.InheritedFromUniqueProcessId
                : 0;
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return 0; }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public nint ExitStatus, PebBaseAddress, AffinityMask, BasePriority, UniqueProcessId, InheritedFromUniqueProcessId;
    }

    [System.Runtime.InteropServices.DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(nint process, int infoClass, ref ProcessBasicInformation info, int size, out int returned);
}
