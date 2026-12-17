using System.Diagnostics;

namespace WinUiaMcp.Tests;

/// <summary>The built exe still starts as the MCP server when stdin is redirected, which is how every MCP client starts it.</summary>
public class ServerStartupTests
{
    [Fact]
    public void With_redirected_stdin_the_exe_is_the_server_and_answers_initialize()
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "WinUiaMcp.exe");
        Assert.True(File.Exists(exe), exe);
        var psi = new ProcessStartInfo(exe) { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
        using var p = Process.Start(psi)!;
        try
        {
            p.StandardInput.WriteLine("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26","capabilities":{},"clientInfo":{"name":"t","version":"1"}}}""");
            var line = p.StandardOutput.ReadLineAsync();
            Assert.True(line.Wait(TimeSpan.FromSeconds(30)), "no answer within 30 s: the exe did not start as a server");
            Assert.Contains("\"serverInfo\":{\"name\":\"win-uia\"", line.Result);
            Assert.DoesNotContain("Press Enter", line.Result);
        }
        finally
        {
            p.StandardInput.Close();
            if (!p.WaitForExit(5000)) p.Kill();
        }
    }
}
