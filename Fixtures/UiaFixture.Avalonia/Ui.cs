using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace UiaFixture
{
    /// <summary>Every window of the fixture: opens without taking the foreground when --no-activate is given.</summary>
    internal class FixtureWindow : Window
    {
        public FixtureWindow()
        {
            ShowActivated = !Fixture.Options.NoActivate;
        }

        /// <summary>A main window at a fixed place in the screen's top left area.</summary>
        protected void PlaceAt(int x, int y, double width, double height)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(x, y);
            Width = width;
            Height = height;
        }

        /// <summary>A fixed-size dialog centered on its owner, not in the task bar.</summary>
        public void AsDialog(double width, double height)
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = width;
            Height = height;
            CanResize = false;
            CanMinimize = false;
            CanMaximize = false;
            ShowInTaskbar = false;
        }
    }

    internal static class Ui
    {
        /// <summary>Sets the UIA automation id and, if given, the UIA name.</summary>
        public static T Id<T>(this T c, string id, string? name = null) where T : Control
        {
            AutomationProperties.SetAutomationId(c, id);
            if (name != null) AutomationProperties.SetName(c, name);
            return c;
        }

        public static T Named<T>(this T c, string name) where T : Control
        {
            AutomationProperties.SetName(c, name);
            return c;
        }

        /// <summary>A layout panel shown to UIA as an element of the given type (panels are not control elements otherwise).</summary>
        public static T As<T>(this T c, AutomationControlType type) where T : Control
        {
            AutomationProperties.SetControlTypeOverride(c, type);
            AutomationProperties.SetIsControlElementOverride(c, true);
            return c;
        }

        public static T At<T>(this T c, double width, double height = double.NaN) where T : Control
        {
            c.Width = width;
            if (!double.IsNaN(height)) c.Height = height;
            return c;
        }

        public static StackPanel Horizontal(double spacing, params Control[] children)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
            p.Children.AddRange(children);
            return p;
        }

        public static StackPanel Vertical(double spacing, params Control[] children)
        {
            var p = new StackPanel { Orientation = Orientation.Vertical, Spacing = spacing };
            p.Children.AddRange(children);
            return p;
        }

        public static Button Button(string text, string id, Action click)
        {
            var b = new Button { Content = text }.Id(id);
            b.Click += (s, e) => click();
            return b;
        }

        /// <summary>Calls <paramref name="changed"/> when the text really changes. Avalonia raises TextChanged once
        /// more when a text box is first attached, with the text it already had: that is no change.</summary>
        public static T OnTextChange<T>(this T box, Action<string?> changed) where T : TextBox
        {
            var last = box.Text;
            box.TextChanged += (s, e) =>
            {
                var t = box.Text;
                if (t == last) return;
                last = t;
                changed(t);
            };
            return box;
        }

        /// <summary>Runs <paramref name="action"/> once after <paramref name="ms"/>, from the dispatcher (so outside any
        /// call that is running when the timer is started).</summary>
        public static void After(int ms, Action action) => DispatcherTimer.RunOnce(action, TimeSpan.FromMilliseconds(ms));
    }

    /// <summary>
    /// Avalonia has no system message box: this is an owned modal window with the text and one button per
    /// answer, the way Avalonia apps ask. The result is the pressed button's text (null when closed otherwise).
    /// </summary>
    internal sealed class MessageDialog : FixtureWindow
    {
        private MessageDialog(string text, string title, string[] buttons)
        {
            Title = title;
            AsDialog(380, 140);
            var row = Ui.Horizontal(8);
            row.HorizontalAlignment = HorizontalAlignment.Right;
            foreach (var label in buttons)
            {
                var answer = label;
                var b = new Button { Content = answer, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center }
                    .Id("messageButton" + answer);
                if (answer == buttons[0]) b.IsDefault = true;
                if (answer == buttons[buttons.Length - 1]) b.IsCancel = buttons.Length > 1 || answer == "OK";
                b.Click += (s, e) => Close(answer);
                row.Children.Add(b);
            }
            var message = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }.Id("messageText");
            var panel = new DockPanel { Margin = new Thickness(16) };
            DockPanel.SetDock(row, Dock.Bottom);
            panel.Children.Add(row);
            panel.Children.Add(message);
            Content = panel;
        }

        public static Task<string?> Show(Window owner, string text, string title, params string[] buttons)
            => new MessageDialog(text, title, buttons).ShowDialog<string?>(owner);
    }
}
