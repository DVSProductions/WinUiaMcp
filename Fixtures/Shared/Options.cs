using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace UiaFixture
{
    /// <summary>
    /// Command line of a fixture app:
    ///   UiaFixture.NetFx.exe &lt;scenario&gt; [--out FILE] [options]
    /// Scenarios:
    ///   settings  a main window whose toolbar button and buttons open a settings dialog of the kind
    ///             line-of-business apps have ("Configuration", modal, owned): many tab pages, all controls created at once,
    ///             and a "Trig. Recording / Snapshots" page whose Add button opens a nested modal
    ///             "New timer event" dialog.
    ///   big       the same Configuration dialog shown as the main window (not modal), to tell size
    ///             from modality.
    ///   huge      a window with a 10,000-item list, a 5,000-row list view, a deep tree and a panel
    ///             of 1,500 buttons.
    ///   controls  every kind of WinForms element, one tab page per family (text, choices, dates,
    ///             lists, grid, properties, scrolling, odd ones, windows), with menus, a tool bar and
    ///             a status bar; every change logs "changed &lt;id&gt;=&lt;value&gt;".
    /// Options (any scenario):
    ///   --tabs N           tab pages in the Configuration dialog (default 20)
    ///   --per-tab N        rows of controls per tab page (default 12)
    ///   --auto-open MS     the app opens the Configuration dialog itself after MS milliseconds
    ///   --busy W/P         the UI thread works W ms every P ms (like a live picture painted on it)
    ///   --slow-ms N        every fixture label, button and check box answers each accessibility
    ///                      call N ms late
    ///   --hang-ms N        one label ("Frozen label") blocks the UI thread for N ms whenever its
    ///                      accessible name is read
    ///   --throw            one label ("Broken label") throws from its accessible name and children
    ///   --cycle            one pane ("Cyclic pane") reports an accessible child whose child is the
    ///                      pane again (an endless tree)
    ///   --churn-ms N       a panel adds one label and removes its oldest every N ms
    ///   --items N          items in the huge scenario's list (default 10000)
    ///   --no-activate      the main window opens without taking the foreground (the suite runs
    ///                      next to a person using the desktop)
    /// The --out file gets one line per event: "&lt;ms since start&gt; &lt;event&gt;".
    /// </summary>
    internal sealed class Options
    {
        public string Scenario = "settings";
        public string? Out;
        public int Tabs = 20;
        public int PerTab = 12;
        public int AutoOpenMs = -1;
        public int BusyWorkMs;
        public int BusyPeriodMs;
        public int SlowMs;
        public int HangMs;
        public bool Throw;
        public bool Cycle;
        public int ChurnMs;
        public int Items = 10000;
        public bool NoActivate;

        public static Options Parse(string[] args)
        {
            var o = new Options();
            var i = 0;
            if (args.Length > 0 && !args[0].StartsWith("--", StringComparison.Ordinal)) o.Scenario = args[i++];
            for (; i < args.Length; i++)
            {
                string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException("missing value after " + args[i]);
                int NextInt() => int.Parse(Next(), CultureInfo.InvariantCulture);
                switch (args[i])
                {
                    case "--out": o.Out = Next(); break;
                    case "--tabs": o.Tabs = NextInt(); break;
                    case "--per-tab": o.PerTab = NextInt(); break;
                    case "--auto-open": o.AutoOpenMs = NextInt(); break;
                    case "--slow-ms": o.SlowMs = NextInt(); break;
                    case "--hang-ms": o.HangMs = NextInt(); break;
                    case "--throw": o.Throw = true; break;
                    case "--cycle": o.Cycle = true; break;
                    case "--churn-ms": o.ChurnMs = NextInt(); break;
                    case "--items": o.Items = NextInt(); break;
                    case "--no-activate": o.NoActivate = true; break;
                    case "--busy":
                        var parts = Next().Split('/');
                        o.BusyWorkMs = int.Parse(parts[0], CultureInfo.InvariantCulture);
                        o.BusyPeriodMs = int.Parse(parts[1], CultureInfo.InvariantCulture);
                        break;
                    default: throw new ArgumentException("unknown option " + args[i]);
                }
            }
            return o;
        }
    }

    /// <summary>Shared state of the running fixture and its event log.</summary>
    internal static class Fixture
    {
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly object Gate = new object();

        public static Options Options = new Options();

        public static string Framework =>
#if NETFX45
            "netfx45" + (Environment.Is64BitProcess ? "-x64" : "-x86");
#elif NETFX
            "netfx" + (Environment.Is64BitProcess ? "-x64" : "-x86");
#else
            "net" + Environment.Version.Major + (Environment.Is64BitProcess ? "-x64" : "-x86");
#endif

        /// <summary>Appends "&lt;ms&gt; &lt;event&gt;" to the --out file (the harness reads it).</summary>
        public static void Log(string evt)
        {
            if (Options.Out is null) return;
            var line = Clock.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " " + evt + Environment.NewLine;
            lock (Gate)
            {
                for (var attempt = 0; attempt < 20; attempt++)
                {
                    try { File.AppendAllText(Options.Out, line, Encoding.UTF8); return; }
                    catch (IOException) { Thread.Sleep(10); }
                }
            }
        }
    }
}
