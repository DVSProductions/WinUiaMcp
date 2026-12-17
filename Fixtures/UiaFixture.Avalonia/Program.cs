using System;
using System.Diagnostics;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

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
            if (o.Scenario is not ("settings" or "big" or "huge" or "controls"))
            {
                Console.Error.WriteLine("unknown scenario " + o.Scenario);
                return 2;
            }
            Fixture.Options = o;
            using (var self = Process.GetCurrentProcess())
                Fixture.Log("started " + o.Scenario + " " + Fixture.Framework + " pid=" + self.Id);
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(Array.Empty<string>(), ShutdownMode.OnMainWindowClose);
            Fixture.Log("exited");
            return 0;
        }

        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
    }

    internal sealed class App : Application
    {
        public override void Initialize()
        {
            RequestedThemeVariant = ThemeVariant.Light;
            Styles.Add(new FluentTheme());
            Styles.Add(new StyleInclude(new Uri("avares://UiaFixture.Avalonia/"))
            {
                Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml"),
            });
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                Window main = Fixture.Options.Scenario switch
                {
                    "settings" => new MainWindow(),
                    "big" => new SettingsWindow(standalone: true),
                    "huge" => new HugeWindow(),
                    _ => new ControlsWindow(),
                };
                main.Opened += (s, e) =>
                {
                    Fixture.Log("shown " + main.Title);
                    Dispatcher.UIThread.Post(() => Fixture.Settled = true, DispatcherPriority.ApplicationIdle);
                };
                desktop.MainWindow = main;
                StartBusy();
            }
            base.OnFrameworkInitializationCompleted();
        }

        /// <summary>--busy W/P: the UI thread sleeps W ms on a timer every P ms, as an app that paints a live
        /// picture on its UI thread does. Avalonia's dialogs run no nested loop, so it keeps ticking while one is open.</summary>
        private static void StartBusy()
        {
            var o = Fixture.Options;
            if (o.BusyPeriodMs <= 0 || o.BusyWorkMs <= 0) return;
            var t = new DispatcherTimer(TimeSpan.FromMilliseconds(o.BusyPeriodMs), DispatcherPriority.Normal, (s, e) => Thread.Sleep(o.BusyWorkMs));
            t.Start();
        }
    }
}
