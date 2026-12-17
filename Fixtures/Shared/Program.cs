using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace UiaFixture
{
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

            Form main;
            switch (o.Scenario)
            {
                case "settings": main = new MainForm(); break;
                case "big": main = new SettingsDialog(standalone: true); break;
                case "huge": main = new HugeForm(); break;
                case "controls": main = new ControlsForm(); break;
                default:
                    Console.Error.WriteLine("unknown scenario " + o.Scenario);
                    return 2;
            }
            StartBusy(main);
            main.Shown += (s, e) => Fixture.Log("shown " + main.Text);
            using (var self = Process.GetCurrentProcess())
                Fixture.Log("started " + o.Scenario + " " + Fixture.Framework + " pid=" + self.Id);
            Application.Run(main);
            Fixture.Log("exited");
            return 0;
        }

        /// <summary>--busy W/P: the UI thread sleeps W ms on a timer every P ms, as an app that paints
        /// a live picture on its UI thread does. The timer keeps ticking inside modal dialogs.</summary>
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
}
