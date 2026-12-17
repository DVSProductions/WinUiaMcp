using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;

namespace UiaFixture.Wpf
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

            // WPF shows every element in en-US unless told otherwise; a real app follows the system
            // culture (on a German PC: German), so dates and numbers show the way the user reads them.
            FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
                new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));
            // The common dialogs (color, font) come from WinForms: give them the themed look.
            System.Windows.Forms.Application.EnableVisualStyles();

            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.DispatcherUnhandledException += (s, e) =>
            {
                // A broken accessible name (--throw) is read by WPF itself too, when it updates its
                // automation tree after a layout pass: that read is not a client's and must not end the app.
                if (e.Exception is BrokenAccessibilityException)
                {
                    Fixture.Log("broken-read-by-wpf");
                    e.Handled = true;
                }
            };

            Window main;
            switch (o.Scenario)
            {
                case "settings": main = new SettingsMainWindow(); break;
                case "big": main = new SettingsDialog(standalone: true); break;
                case "huge": main = new HugeWindow(); break;
                case "controls": main = new ControlsWindow(); break;
                default:
                    Console.Error.WriteLine("unknown scenario " + o.Scenario);
                    return 2;
            }
            Ui.NoActivate(main);
            var shown = false;
            main.ContentRendered += (s, e) =>
            {
                if (shown) return;
                shown = true;
                Fixture.Log("shown " + main.Title);
            };
            StartBusy(main);
            using (var self = Process.GetCurrentProcess())
                Fixture.Log("started " + o.Scenario + " " + Fixture.Framework + " pid=" + self.Id);
            app.Run(main);
            Fixture.Log("exited");
            return 0;
        }

        /// <summary>--busy W/P: the UI thread sleeps W ms every P ms on a dispatcher timer, as an app that
        /// paints a live picture on its UI thread does. The timer keeps ticking inside modal dialogs.</summary>
        private static void StartBusy(Window main)
        {
            var o = Fixture.Options;
            if (o.BusyPeriodMs <= 0 || o.BusyWorkMs <= 0) return;
            // A DispatcherTimer counts its interval from the end of a tick: wait P - W so a tick starts every P ms.
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, o.BusyPeriodMs - o.BusyWorkMs)) };
            t.Tick += (s, e) => Thread.Sleep(o.BusyWorkMs);
            main.SourceInitialized += (s, e) => t.Start();
            main.Closed += (s, e) => t.Stop();
        }
    }
}
