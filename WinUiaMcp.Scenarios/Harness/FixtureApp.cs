using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WinUiaMcp.Scenarios.Harness;

/// <summary>
/// A fixture app the harness started (Fixtures/UiaFixture.*). Its --out log tells the test what
/// really happened inside the app. Test harness only: it may close and kill the fixtures it
/// started; the server under test never does either.
/// </summary>
public sealed class FixtureApp : IDisposable
{
    private readonly string _log;

    private FixtureApp(Process process, string log, string framework)
    {
        Process = process;
        _log = log;
        Framework = framework;
    }

    public Process Process { get; }
    public string Framework { get; }
    public string LogFile => _log;
    public int Pid => Process.Id;
    public nint MainWindow { get; private set; }
    public string MainWindowHex => "0x" + ((long)MainWindow).ToString("X");

    public static FixtureApp Start(string framework, string scenario, params string[] options)
    {
        Directory.CreateDirectory(Paths.Results);
        var log = Path.Combine(Paths.Results, $"fixture-{scenario}-{framework}-{Guid.NewGuid():N}.log");
        var def = FixtureCatalog.Get(framework);
        var args = new List<string>(def.ResolvedArgs()) { scenario, "--out", log, "--no-activate" };
        args.AddRange(options);
        args.AddRange(TargetState.Arguments());
        var app = new FixtureApp(AppStarter.Start(def.ResolvedCommand(), args, def.Folder), log, framework);
        if (!app.WaitEvent("shown", TimeSpan.FromSeconds(30)))
            throw new InvalidOperationException($"fixture {framework} {scenario} did not show its window");
        for (var i = 0; i < 100 && app.MainWindow == 0; i++)
        {
            app.Process.Refresh();
            app.MainWindow = app.Process.MainWindowHandle;
            if (app.MainWindow == 0) Thread.Sleep(50);
        }
        return app;
    }

    /// <summary>The app's events so far, without their timestamps.</summary>
    public List<string> Events()
    {
        try
        {
            using var s = new FileStream(_log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var r = new StreamReader(s);
            return r.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(l => l.IndexOf(' ') is var i and > 0 ? l[(i + 1)..] : l).ToList();
        }
        catch (IOException) { return []; }
    }

    public string? Event(string prefix) => Events().LastOrDefault(e => e.StartsWith(prefix, StringComparison.Ordinal));

    /// <summary>Waits for an event line exactly as given.</summary>
    public bool WaitExact(string line, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (Events().Contains(line)) return true;
            if (Process.HasExited) return false;
            Thread.Sleep(50);
        }
        return false;
    }

    public bool WaitEvent(string prefix, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (Event(prefix) is not null) return true;
            if (Process.HasExited) return false;
            Thread.Sleep(50);
        }
        return false;
    }

    /// <summary>Closes the app's windows (topmost modal first), then kills it if it still runs.</summary>
    public void Dispose()
    {
        try
        {
            for (var round = 0; round < 6 && !Process.HasExited; round++)
            {
                foreach (var w in Native.WindowsOf(Process.Id)) Native.PostMessage(w, Native.WM_CLOSE, 0, 0);
                if (Process.WaitForExit(700)) break;
            }
            if (!Process.HasExited) Process.Kill();
            Process.WaitForExit(5000);
        }
        catch (InvalidOperationException) { }
        Process.Dispose();
        // The log stays until the next run starts (MatrixWriter clears them): a flaky failure can be read afterwards.
    }

    private static class Native
    {
        public const uint WM_CLOSE = 0x0010;

        private delegate bool EnumProc(nint hwnd, nint lParam);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, nint lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
        [DllImport("user32.dll")] public static extern bool PostMessage(nint hwnd, uint msg, nint w, nint l);

        /// <summary>The process's visible top-level windows in z-order (topmost first, so dialogs before owners).</summary>
        public static List<nint> WindowsOf(int pid)
        {
            var list = new List<nint>();
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out var p);
                if (p == pid && IsWindowVisible(h)) list.Add(h);
                return true;
            }, 0);
            return list;
        }
    }
}
