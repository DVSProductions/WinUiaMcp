using System.Runtime.InteropServices;
using WinUiaMcp.Scenarios.Harness;

namespace WinUiaMcp.Scenarios;

/// <summary>Keeps the input guard honest: if it counted nothing, every scenario's input check would pass.</summary>
public class InputGuardTests
{
    [Fact]
    public void The_guard_counts_an_injected_mouse_event()
    {
        if (!Environment.UserInteractive) Assert.Skip("needs an interactive desktop");
        // This test injects a mouse move on purpose. In a parallel lane, the other lanes' guards would see it during
        // their calls; scripts/run-scenarios.ps1 runs it in its phase that runs alone.
        if (Environment.GetEnvironmentVariable("WINUIA_LANE") is { Length: > 0 }) Assert.Skip("injects input: runs only where nothing else runs");
        using var guard = new InputGuard();
        Assert.True(guard.Armed, "the low-level hooks were refused");
        Assert.True(guard.ForegroundArmed, "the foreground hook was refused");
        // One pixel right and back: injected, and the cursor ends where it was. (Windows drops a move of zero.)
        INPUT Move(int dx) => new() { type = 0, mi = new MOUSEINPUT { dx = dx, dy = 0, dwFlags = 0x0001 } };
        // Windows refuses injected input while the workstation is locked or a secure desktop is up (measured: SendInput
        // returned 0). Nothing to count then; the guard itself is not at fault.
        var sent = SendInput(2, [Move(1), Move(-1)], Marshal.SizeOf<INPUT>());
        if (sent == 0) Assert.Skip("Windows refused the test's own injected input (locked workstation or secure desktop).");
        Assert.Equal(2u, sent);
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (guard.InjectedMouse == 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
        Assert.True(guard.InjectedMouse >= 1, "the injected mouse event was not counted");
        Assert.Equal(0, guard.InjectedKeyboard);
    }

    [Fact]
    public void Injected_input_is_tied_to_the_call_it_came_during()
    {
        (string, long, long)[] calls = [("select a tab", 1000, 1200), ("tick a node", 2000, 2600), ("read", 5000, 5100)];
        // Inside "tick a node", and 300 ms after it ended (a proxy's keys can arrive late): that call only.
        Assert.Equal(["tick a node"], ScenarioRun.CallsWithInjectedInput(calls, [2100, 2900]));
        // Between calls (a person's touchpad, remote control): no call.
        Assert.Empty(ScenarioRun.CallsWithInjectedInput(calls, [1800, 4000]));
        Assert.Empty(ScenarioRun.CallsWithInjectedInput(calls, []));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public nint dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public MOUSEINPUT mi; }

    [DllImport("user32.dll")] private static extern uint SendInput(uint count, INPUT[] inputs, int size);
}
