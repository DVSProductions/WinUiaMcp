using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace UiaFixture
{
    internal static class Program
    {
        /// <summary>Our own Main (DISABLE_XAML_GENERATED_MAIN): the command line comes from the process's
        /// arguments, parsed before WinUI starts, so a bad option ends the process with code 2.</summary>
        [STAThread]
        private static int Main()
        {
            var args = UiaFixtureShared.TargetState.Install(Environment.GetCommandLineArgs().Skip(1).ToArray()); // --minimized, --cloaked, --desktop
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

            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(p =>
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
                _ = new App();
            });
            Fixture.Log("exited");
            return 0;
        }
    }
}
