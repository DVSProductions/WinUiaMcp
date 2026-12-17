using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace UiaFixture
{
    /// <summary>Small builders for elements with an automation id and name.</summary>
    internal static class Build
    {
        public static T Id<T>(this T e, string? id, string? name = null) where T : DependencyObject
        {
            if (id != null) AutomationProperties.SetAutomationId(e, id);
            if (name != null) AutomationProperties.SetName(e, name);
            return e;
        }

        public static T Sized<T>(this T e, double width, double height = double.NaN) where T : FrameworkElement
        {
            e.Width = width;
            if (!double.IsNaN(height)) e.Height = height;
            return e;
        }

        /// <summary>A label: a TextBlock, or with --slow-ms a label whose peer answers late.</summary>
        public static FrameworkElement Label(string text, string? id = null)
        {
            FrameworkElement e = Fixture.Options.SlowMs > 0
                ? new PeerLabel(text)
                : new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
            return e.Id(id);
        }

        public static void SetLabel(FrameworkElement label, string text)
        {
            if (label is TextBlock t) t.Text = text;
            else if (label is ContentControl c) c.Content = text;
        }

        /// <summary>A button: plain, or with --slow-ms one whose peer answers late.</summary>
        public static Button Button(string text, string? id = null, Action? click = null)
        {
            var b = Fixture.Options.SlowMs > 0 ? new SlowButton() : new Button();
            b.Content = text;
            b.Id(id);
            if (click != null) b.Click += (s, e) => click();
            return b;
        }

        public static CheckBox CheckBox(string text, string? id = null)
        {
            var c = Fixture.Options.SlowMs > 0 ? new SlowCheckBox() : new CheckBox();
            c.Content = text;
            return c.Id(id);
        }

        /// <summary>The descendant named <paramref name="name"/> (x:Name of a template part).</summary>
        public static FrameworkElement? FindByName(DependencyObject root, string name)
        {
            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                var c = VisualTreeHelper.GetChild(root, i);
                if (c is FrameworkElement fe && fe.Name == name) return fe;
                var deeper = FindByName(c, name);
                if (deeper != null) return deeper;
            }
            return null;
        }

        /// <summary>Runs <paramref name="action"/> once after <paramref name="ms"/>, from the dispatcher (outside any
        /// call that runs when the timer starts).</summary>
        public static void After(int ms, Action action)
        {
            var t = DispatcherQueue.GetForCurrentThread().CreateTimer();
            t.Interval = TimeSpan.FromMilliseconds(Math.Max(1, ms));
            t.IsRepeating = false;
            t.Tick += (s, e) =>
            {
                t.Stop();
                action();
            };
            t.Start();
        }

        /// <summary>The fault controls the options ask for (--hang-ms, --throw, --cycle, --churn-ms), in a row.</summary>
        public static FrameworkElement FaultControls()
        {
            var o = Fixture.Options;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(12, 8, 12, 8) };
            if (o.HangMs > 0) row.Children.Add(new FrozenLabel { Width = 100 }.Id("frozenLabel"));
            if (o.Throw) row.Children.Add(new BrokenLabel { Width = 100 }.Id("brokenLabel"));
            if (o.Cycle) row.Children.Add(new CyclicPane { Width = 100, Height = 24 }.Id("cyclicPane"));
            if (o.ChurnMs > 0)
            {
                var panel = new NamedPane { Width = 600, Height = 24 }.Id("churnPanel", "Churn panel");
                var inner = new StackPanel { Orientation = Orientation.Horizontal };
                panel.Children.Add(inner);
                row.Children.Add(panel);
                var n = 0;
                var t = DispatcherQueue.GetForCurrentThread().CreateTimer();
                t.Interval = TimeSpan.FromMilliseconds(o.ChurnMs);
                t.Tick += (s, e) =>
                {
                    n++;
                    inner.Children.Add(new TextBlock { Text = "Churn " + n, Width = 70 }.Id("churn" + n));
                    while (inner.Children.Count > 30) inner.Children.RemoveAt(0);
                };
                panel.Loaded += (s, e) => t.Start();
                panel.Unloaded += (s, e) => t.Stop();
            }
            return row;
        }
    }

    /// <summary>Top-level windows: shown without activation under --no-activate, sized in device-independent
    /// pixels, optionally owned (and modal) through the Win32 owner and the Windows App SDK presenter.</summary>
    internal static class Win
    {
        public static nint Hwnd(Window w) => WinRT.Interop.WindowNative.GetWindowHandle(w);

        public static double Scale(Window w) => Native.GetDpiForWindow(Hwnd(w)) / 96.0;

        /// <summary>A window with <paramref name="content"/>, client area <paramref name="width"/> x <paramref name="height"/>
        /// (DIPs) at <paramref name="x"/>,<paramref name="y"/> (DIPs), not shown yet.</summary>
        public static Window Create(string title, UIElement content, int x, int y, int width, int height, Window? owner = null, bool modal = false, bool dialog = false)
        {
            var w = new Window { Content = content, Title = title };
            var hwnd = Hwnd(w);
            if (owner != null) Native.SetWindowLongPtr(hwnd, Native.GWLP_HWNDPARENT, Hwnd(owner));
            if (Fixture.Options.NoActivate) NoActivate(hwnd, unowned: owner == null);
            if (dialog || modal)
            {
                var p = OverlappedPresenter.CreateForDialog();
                if (modal) p.IsModal = true;
                w.AppWindow.SetPresenter(p);
            }
            if (owner != null) w.AppWindow.IsShownInSwitchers = false;
            var s = Scale(w);
            w.AppWindow.Move(new PointInt32((int)(x * s), (int)(y * s)));
            w.AppWindow.ResizeClient(new SizeInt32((int)(width * s), (int)(height * s)));
            return w;
        }

        /// <summary>WS_EX_NOACTIVATE: WinUI moves keyboard focus into a ContentDialog or flyout when it opens, and
        /// setting focus in a window that is not active activates it, taking the foreground when the process
        /// may (measured: a ContentDialog opened by a timer took it). The style keeps the window from activating.
        /// It also takes the window's taskbar button away, and Windows' virtual desktops know only windows that have
        /// one (the move to another desktop did nothing, measured 2026-12-15): under --desktop an unowned window gets
        /// WS_EX_APPWINDOW back, which shows the button and activates nothing.</summary>
        private static void NoActivate(nint hwnd, bool unowned)
        {
            var ex = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE) | Native.WS_EX_NOACTIVATE;
            if (unowned && UiaFixtureShared.TargetState.Kind == "desktop") ex |= WS_EX_APPWINDOW;
            Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, (nint)ex);
        }

        private const long WS_EX_APPWINDOW = 0x00040000;

        /// <summary>Shows the window; with --no-activate without taking the foreground (AppWindow.Show(false)).</summary>
        public static void Show(Window w)
        {
            if (Fixture.Options.NoActivate) w.AppWindow.Show(false);
            else w.Activate();
        }

        /// <summary>The position of <paramref name="owner"/> in DIPs, for placing a window beside it.</summary>
        public static (int X, int Y) Position(Window owner)
        {
            var s = Scale(owner);
            var p = owner.AppWindow.Position;
            return ((int)(p.X / s), (int)(p.Y / s));
        }
    }
}
