using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace UiaFixture.Wpf
{
    /// <summary>Small helpers every window uses.</summary>
    internal static class Ui
    {
        /// <summary>--no-activate: the window opens without taking the foreground (dialogs too).</summary>
        public static void NoActivate(Window w) => w.ShowActivated = !Fixture.Options.NoActivate;

        /// <summary>Sets the element's UIA AutomationId.</summary>
        public static T Id<T>(this T e, string id) where T : DependencyObject
        {
            AutomationProperties.SetAutomationId(e, id);
            return e;
        }

        /// <summary>Sets the element's UIA Name (its accessible name).</summary>
        public static T Named<T>(this T e, string name) where T : DependencyObject
        {
            AutomationProperties.SetName(e, name);
            return e;
        }

        public static T At<T>(this T e, double left, double top, double width = double.NaN, double height = double.NaN) where T : UIElement
        {
            Canvas.SetLeft(e, left);
            Canvas.SetTop(e, top);
            if (e is FrameworkElement f)
            {
                if (!double.IsNaN(width)) f.Width = width;
                if (!double.IsNaN(height)) f.Height = height;
            }
            return e;
        }

        /// <summary>Runs <paramref name="action"/> once after <paramref name="ms"/>, from the dispatcher
        /// (so outside any call that is running when the timer is started).</summary>
        public static void After(int ms, Action action)
        {
            var t = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(Math.Max(1, ms)) };
            t.Tick += (s, e) =>
            {
                t.Stop();
                action();
            };
            t.Start();
        }

        /// <summary>The window's handle, for the WinForms common dialogs' owner.</summary>
        public static System.Windows.Forms.IWin32Window Owner(Window w) => new Win32Owner(new WindowInteropHelper(w).Handle);

        private sealed class Win32Owner : System.Windows.Forms.IWin32Window
        {
            public Win32Owner(IntPtr handle) { Handle = handle; }
            public IntPtr Handle { get; }
        }
    }

    /// <summary>
    /// A bordered area that UIA shows as a pane (a WPF Border or Panel has no automation peer of its own,
    /// so its children would be hoisted into its parent): WinForms' Panel, with its name and id.
    /// </summary>
    internal class PaneBorder : Border
    {
        public PaneBorder()
        {
            BorderBrush = SystemColors.ControlDarkBrush;
            BorderThickness = new Thickness(1);
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new PanePeer(this);

        private sealed class PanePeer : FrameworkElementAutomationPeer
        {
            public PanePeer(FrameworkElement owner) : base(owner) { }

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
            protected override string GetClassNameCore() => "PaneBorder";
        }
    }

    /// <summary>A Canvas with a background, to place rows by coordinates as the WinForms fixture does.</summary>
    internal sealed class Board : Canvas
    {
        public Board() { Background = Brushes.Transparent; }
    }
}
