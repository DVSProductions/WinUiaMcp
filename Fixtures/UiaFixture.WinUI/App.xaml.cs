using System;
using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace UiaFixture
{
    public partial class App : Application
    {
        private Window? _main;

        public App()
        {
            InitializeComponent();
            UnhandledException += (s, e) =>
            {
                Fixture.Log("unhandled " + e.Exception.GetType().Name + ": " + e.Message.Replace('\n', ' ').Replace('\r', ' '));
                e.Handled = true;
            };
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            var o = Fixture.Options;
            if (o.NoActivate) Native.BlockActivation();
            _main = o.Scenario switch
            {
                "settings" => new SettingsMainWindow().Window,
                "big" => new SettingsHost(standalone: true).Window!,
                "huge" => HugeWindow.Create(),
                _ => new ControlsWindow().Window,
            };
            var root = (FrameworkElement)_main.Content;
            var shown = false;
            root.Loaded += (s, e) =>
            {
                if (shown) return;
                shown = true;
                Fixture.Log("shown " + _main.Title);
            };
            StartBusy();
            Win.Show(_main);
        }

        /// <summary>--busy W/P: the UI thread sleeps W ms on a dispatcher timer every P ms, as an app that paints a
        /// live picture on its UI thread does. The timer keeps ticking while a dialog is open (a ContentDialog
        /// is not a nested loop; native dialogs run one that dispatches the queue too).</summary>
        private static void StartBusy()
        {
            var o = Fixture.Options;
            if (o.BusyPeriodMs <= 0 || o.BusyWorkMs <= 0) return;
            var t = DispatcherQueue.GetForCurrentThread().CreateTimer();
            t.Interval = TimeSpan.FromMilliseconds(o.BusyPeriodMs);
            t.Tick += (s, e) => Thread.Sleep(o.BusyWorkMs);
            t.Start();
        }
    }
}
