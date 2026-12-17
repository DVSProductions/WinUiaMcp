using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace UiaFixture
{
    /// <summary>
    /// The fixture app as a web UI (see Fixtures/CONTRACT.md and README.md):
    ///   UiaFixture.WebView2.exe &lt;settings|big|huge|controls&gt; --out FILE [--no-activate] [options]
    /// Options: --tabs N, --per-tab N, --auto-open MS, --busy W/P, --churn-ms N, --items N.
    /// The windows are WinForms forms filled by WebView2; the pages under web/ are the app. A page
    /// tells the host what happened through chrome.webview.postMessage and the host writes the log.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            args = UiaFixtureShared.TargetState.Install(args); // --minimized, --cloaked, --desktop
            Options o;
            try { o = Options.Parse(args); }
            catch (Exception e)
            {
                Console.Error.WriteLine(e.Message);
                return 2;
            }
            Fixture.Options = o;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var title = "UIA Fixture: " + o.Scenario + " (" + Fixture.Framework + ")";
            HostForm main;
            switch (o.Scenario)
            {
                case "settings": main = new HostForm(title, "settings.html", 640, 400); break;
                case "big": main = new HostForm(title, "config.html", 760, 560, "standalone=1"); break;
                case "huge": main = new HostForm(title, "huge.html", 1000, 700); break;
                case "controls": main = new HostForm(title, "controls.html", 1100, 760, location: 40); break;
                default:
                    Console.Error.WriteLine("unknown scenario " + o.Scenario);
                    return 2;
            }
            main.IsMain = true;
            StartBusy(main);
            using (var self = Process.GetCurrentProcess())
                Fixture.Log("started " + o.Scenario + " " + Fixture.Framework + " pid=" + self.Id);
            Application.Run(main);
            Fixture.Log("exited");
            return 0;
        }

        /// <summary>--busy W/P on the host's side: the host's UI thread sleeps W ms every P ms, on its own
        /// message loop (also inside a modal dialog's). The pages run the same on their main thread.</summary>
        private static void StartBusy(Form main)
        {
            var o = Fixture.Options;
            if (o.BusyPeriodMs <= 0 || o.BusyWorkMs <= 0) return;
            var t = new System.Windows.Forms.Timer { Interval = o.BusyPeriodMs };
            t.Tick += (s, e) => Thread.Sleep(o.BusyWorkMs);
            main.HandleCreated += (s, e) => t.Start();
            main.FormClosed += (s, e) => t.Dispose();
        }
    }

    internal sealed class Options
    {
        public string Scenario = "settings";
        public string? Out;
        public int Tabs = 20;
        public int PerTab = 12;
        public int AutoOpenMs = -1;
        public int BusyWorkMs;
        public int BusyPeriodMs;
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

        /// <summary>The options a page needs, as a query string.</summary>
        public string Query()
        {
            var q = new StringBuilder();
            void Add(string k, object v) => q.Append(q.Length == 0 ? "" : "&").Append(k).Append('=').Append(Uri.EscapeDataString(Convert.ToString(v, CultureInfo.InvariantCulture)!));
            Add("key", Fixture.Framework);
            Add("tabs", Tabs);
            Add("perTab", PerTab);
            Add("items", Items);
            if (BusyPeriodMs > 0 && BusyWorkMs > 0) Add("busy", BusyWorkMs + "/" + BusyPeriodMs);
            if (ChurnMs > 0) Add("churn", ChurnMs);
            return q.ToString();
        }
    }

    /// <summary>Shared state of the running fixture and its event log.</summary>
    internal static class Fixture
    {
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly object Gate = new object();

        public static Options Options = new Options();

        public const string Framework = "webview2";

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
