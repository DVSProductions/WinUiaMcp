using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace UiaFixture
{
    /// <summary>
    /// Command line of the Avalonia fixture app (the same as the WinForms reference in Fixtures/Shared):
    ///   UiaFixture.Avalonia.exe &lt;scenario&gt; [--out FILE] [--no-activate] [options]
    /// Scenarios: settings, big, huge, controls (see Fixtures/CONTRACT.md).
    /// Options: --tabs N, --per-tab N, --auto-open MS, --busy W/P, --slow-ms N, --hang-ms N, --throw,
    /// --cycle, --churn-ms N, --items N.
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

        /// <summary>The matrix column (fixture.json "key").</summary>
        public const string Framework = "avalonia12";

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

        /// <summary>"changed &lt;id&gt;=&lt;value&gt;", culture-invariant.</summary>
        public static void Changed(string id, object? value)
        {
            if (!Settled) return;
            Log("changed " + id + "=" + Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        /// <summary>False until the main window is shown and laid out: Avalonia raises TextChanged and the like
        /// once when a control is first attached, which is no change.</summary>
        public static bool Settled;

        /// <summary>A number as the WinForms fixture logs a decimal: invariant, without trailing zeros.</summary>
        public static string Number(decimal? value)
            => value is { } v ? v.ToString("0.############################", CultureInfo.InvariantCulture) : "";

        public static string Stamp(DateTime t) => t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }
}
