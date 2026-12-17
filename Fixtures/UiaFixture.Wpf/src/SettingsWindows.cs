using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace UiaFixture.Wpf
{
    /// <summary>The "settings" scenario's main window: a tool bar and buttons that open the Configuration dialog.</summary>
    internal sealed class SettingsMainWindow : Window
    {
        private readonly FixtureLabel _status;

        public SettingsMainWindow()
        {
            Title = "UIA Fixture: settings (" + Fixture.Framework + ")";
            this.Id("mainForm");
            SizeToContent = SizeToContent.Manual;
            Width = 656;
            Height = 439;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = 60;
            Top = 60;

            var dock = new DockPanel { LastChildFill = true };
            var tools = new ToolBar().Id("mainToolbar");
            var config = new Button { Content = "Configuration" }.Id("configButton");
            config.Click += (s, e) => OpenSettings("toolbar");
            tools.Items.Add(config);
            DockPanel.SetDock(tools, Dock.Top);
            dock.Children.Add(tools);

            var body = new StackPanel { Margin = new Thickness(20, 12, 20, 12) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var open = new FixtureButton { Content = "Open settings", Width = 160, Margin = new Thickness(0, 0, 20, 0) }.Id("openSettings");
            open.Click += (s, e) => OpenSettings("button");
            var later = new FixtureButton { Content = "Open settings later", Width = 160, Margin = new Thickness(0, 0, 20, 0) }.Id("openSettingsLater");
            later.Click += (s, e) => Ui.After(300, () => OpenSettings("later"));
            var freeze = new FixtureButton { Content = "Freeze UI 15 s", Width = 160 }.Id("freezeButton");
            freeze.Click += (s, e) =>
            {
                Fixture.Log("freeze-start");
                Thread.Sleep(15000);
                Fixture.Log("freeze-end");
            };
            buttons.Children.Add(open);
            buttons.Children.Add(later);
            buttons.Children.Add(freeze);
            body.Children.Add(buttons);
            _status = new FixtureLabel { Content = "Ready", Margin = new Thickness(0, 12, 0, 12) }.Id("statusLabel");
            body.Children.Add(_status);
            var faults = new StackPanel { Orientation = Orientation.Horizontal };
            FaultControls.Add(faults);
            body.Children.Add(faults);
            dock.Children.Add(body);
            Content = dock;

            if (Fixture.Options.AutoOpenMs >= 0)
            {
                var once = false;
                ContentRendered += (s, e) =>
                {
                    if (once) return;
                    once = true;
                    Ui.After(Math.Max(1, Fixture.Options.AutoOpenMs), () => OpenSettings("auto"));
                };
            }
        }

        private void OpenSettings(string how)
        {
            var d = new SettingsDialog(standalone: false) { Owner = this };
            Fixture.Log("settings-open " + how);
            var r = d.ShowDialog() == true ? "OK" : "Cancel";
            _status.Content = "Settings closed: " + r;
            Fixture.Log("settings-closed " + r);
        }
    }

    /// <summary>
    /// A settings dialog of the kind line-of-business apps have: --tabs pages, each with --per-tab rows of labelled
    /// controls. The "Trig. Recording / Snapshots" page holds a list of timer events with Add (a nested
    /// modal dialog) and Remove. WPF builds only the selected page's content into the visual tree, so
    /// UIA shows only that page's controls (as WinForms, whose hidden pages UIA leaves out too).
    /// </summary>
    internal sealed class SettingsDialog : Window
    {
        private static readonly string[] PageNames =
        {
            "General", "Measure Area", "Temperature Profile", "Alarms", "Process Interface", "Snapshots",
            "Text Export", "Recording", "Layout", "Extended",
        };

        public const string TimerPageName = "Trig. Recording / Snapshots";

        private readonly ListBox _events = new ListBox { Width = 500, Height = 200 }.Id("timerEvents").Named("Timer events");
        private readonly List<KeyValuePair<string, Func<string>>> _firstPageValues = new List<KeyValuePair<string, Func<string>>>();
        private readonly bool _standalone;

        public SettingsDialog(bool standalone)
        {
            var o = Fixture.Options;
            _standalone = standalone;
            Ui.NoActivate(this);
            Title = standalone ? "UIA Fixture: big (" + Fixture.Framework + ")" : "Configuration";
            this.Id("settingsDialog");
            Width = 776;
            Height = 599;
            if (standalone)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = 60;
                Top = 60;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
                ResizeMode = ResizeMode.NoResize;
                ShowInTaskbar = false;
            }

            var tabs = new TabControl().Id("settingsTabs");
            var pageCount = Math.Max(1, o.Tabs);
            var timerIndex = Math.Min(10, pageCount - 1);
            for (var p = 0; p < pageCount; p++)
            {
                var title = p == timerIndex ? TimerPageName : p < PageNames.Length ? PageNames[p] : "Page " + (p + 1).ToString("D2", CultureInfo.InvariantCulture);
                var rows = new StackPanel { Margin = new Thickness(12) };
                if (p == timerIndex) BuildTimerPage(rows);
                else BuildGenericPage(rows, p, title, o.PerTab, p == 0 ? _firstPageValues : null);
                if (standalone && p == 0)
                {
                    var faults = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                    FaultControls.Add(faults);
                    rows.Children.Add(faults);
                }
                // The page itself, as WinForms' TabPage: a scrolling pane named by its title.
                var page = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto }
                    .Id("page" + p.ToString("D2", CultureInfo.InvariantCulture)).Named(title);
                tabs.Items.Add(new TabItem { Header = title, Content = page });
            }
            tabs.SelectedIndex = 0;

            var bottom = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8) };
            var ok = new FixtureButton { Content = "OK", Width = 90, Margin = new Thickness(0, 0, 8, 0) }.Id("okButton");
            var cancel = new FixtureButton { Content = "Cancel", Width = 90 }.Id("cancelButton");
            ok.Click += (s, e) =>
            {
                Fixture.Log("settings-ok events=" + string.Join("|", _events.Items.Cast<object>().Select(i => i.ToString())));
                Fixture.Log("settings-values " + string.Join(";", _firstPageValues.Select(v => v.Key + "=" + v.Value())));
                if (!_standalone) DialogResult = true;
            };
            cancel.Click += (s, e) => Fixture.Log("settings-cancel");
            if (!standalone)
            {
                // Enter is OK, Escape is Cancel (an IsCancel button closes a modal window with false).
                ok.IsDefault = true;
                cancel.IsCancel = true;
            }
            bottom.Children.Add(ok);
            bottom.Children.Add(cancel);

            var dock = new DockPanel();
            DockPanel.SetDock(bottom, Dock.Bottom);
            dock.Children.Add(bottom);
            dock.Children.Add(tabs);
            Content = dock;
        }

        private static void BuildGenericPage(Panel page, int p, string title, int rows, List<KeyValuePair<string, Func<string>>>? values)
        {
            for (var r = 0; r < rows; r++)
            {
                var kind = r % 6;
                var labelText = new[] { "Option", "Mode", "Value", "Name", "Time", "Action" }[kind] + " " + (r + 1).ToString(CultureInfo.InvariantCulture);
                var id = "p" + p.ToString("D2", CultureInfo.InvariantCulture) + "r" + r.ToString("D2", CultureInfo.InvariantCulture);
                var accessible = labelText + " (" + title + ")";
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
                row.Children.Add(new FixtureLabel { Content = labelText, Width = 128 }.Id(id + "label"));
                FrameworkElement c;
                Func<string>? value = null;
                switch (kind)
                {
                    case 0:
                        var cb = new FixtureCheckBox { Content = "Enable " + labelText.ToLowerInvariant(), Width = 220, VerticalAlignment = VerticalAlignment.Center };
                        value = () => cb.IsChecked == true ? "on" : "off";
                        c = cb;
                        break;
                    case 1:
                        var combo = new ComboBox { Width = 200, ItemsSource = new[] { "Mode A", "Mode B", "Mode C", "Mode D", "Mode E" }, SelectedIndex = 0 };
                        value = () => combo.SelectedItem as string ?? "";
                        c = combo;
                        break;
                    case 2:
                        var spin = SpinBox.Number(0, 10000, r);
                        spin.Width = 100;
                        value = () => SpinBox.Invariant(spin.Value);
                        c = spin;
                        break;
                    case 3:
                        var text = new TextBox { Text = "Text " + (r + 1).ToString(CultureInfo.InvariantCulture), Width = 200, VerticalContentAlignment = VerticalAlignment.Center };
                        value = () => text.Text;
                        c = text;
                        break;
                    case 4:
                        var picker = SpinBox.DateAndTime("dd.MM.yyyy HH:mm:ss", DateTime.Now);
                        picker.Width = 200;
                        value = () => picker.Date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                        c = picker;
                        break;
                    default:
                        var b = new FixtureButton { Content = "Apply " + (r + 1).ToString(CultureInfo.InvariantCulture), Width = 120 };
                        var tag = id;
                        b.Click += (s, e) => Fixture.Log("apply " + tag);
                        c = b;
                        break;
                }
                c.Id(id + "control").Named(accessible);
                row.Children.Add(c);
                page.Children.Add(row);
                if (values != null && value != null) values.Add(new KeyValuePair<string, Func<string>>(id + "control", value));
            }
        }

        private void BuildTimerPage(Panel page)
        {
            page.Children.Add(new FixtureLabel { Content = "Time controlled recording / snapshotting events" }.Id("timerTitle"));
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(_events);
            var buttons = new StackPanel { Margin = new Thickness(18, 0, 0, 0) };
            var add = new FixtureButton { Content = "Add", Width = 100, Margin = new Thickness(0, 0, 0, 8) }.Id("addEvent");
            var remove = new FixtureButton { Content = "Remove", Width = 100, Margin = new Thickness(0, 0, 0, 8) }.Id("removeEvent");
            var removeAll = new FixtureButton { Content = "Remove all", Width = 100 }.Id("removeAllEvents");
            add.Click += (s, e) =>
            {
                var d = new TimerEventDialog { Owner = this };
                Fixture.Log("timer-dialog-open");
                if (d.ShowDialog() == true)
                {
                    _events.Items.Add(d.Summary);
                    Fixture.Log("timer-ok " + d.Summary);
                }
                else Fixture.Log("timer-cancel");
            };
            remove.Click += (s, e) =>
            {
                if (_events.SelectedIndex >= 0) _events.Items.RemoveAt(_events.SelectedIndex);
            };
            removeAll.Click += (s, e) => _events.Items.Clear();
            buttons.Children.Add(add);
            buttons.Children.Add(remove);
            buttons.Children.Add(removeAll);
            row.Children.Add(buttons);
            page.Children.Add(row);
        }
    }

    /// <summary>A "New timer event" dialog: event kind, start and end, duration, repeat.</summary>
    internal sealed class TimerEventDialog : Window
    {
        private static readonly string[] Units = { "seconds", "minutes", "hours", "days", "weeks" };

        private readonly ComboBox _event = new ComboBox { Width = 200, ItemsSource = new[] { "Start recording", "Take a snapshot" }, SelectedIndex = 0 }.Id("eventCombo").Named("Event");
        private readonly SpinBox _start;
        private readonly SpinBox _end;
        private readonly FixtureCheckBox _durationOn = new FixtureCheckBox { Content = "Recording duration", Width = 138, VerticalAlignment = VerticalAlignment.Center }.Id("durationCheck");
        private readonly SpinBox _duration = SpinBox.Number(1, 100000, 10).Id("durationValue").Named("Duration");
        private readonly ComboBox _durationUnit = new ComboBox { Width = 100, ItemsSource = Units.Take(4).ToArray(), SelectedIndex = 0 }.Id("durationUnit").Named("Duration unit");
        private readonly FixtureCheckBox _repeatOn = new FixtureCheckBox { Content = "Repeat any", Width = 138, VerticalAlignment = VerticalAlignment.Center }.Id("repeatCheck");
        private readonly SpinBox _repeat = SpinBox.Number(1, 100000, 1).Id("repeatValue").Named("Repeat");
        private readonly ComboBox _repeatUnit = new ComboBox { Width = 100, ItemsSource = Units, SelectedIndex = 3 }.Id("repeatUnit").Named("Repeat unit");

        public string Summary { get; private set; } = "";

        public TimerEventDialog()
        {
            Ui.NoActivate(this);
            Title = "New timer event";
            this.Id("timerEventDialog");
            Width = 456;
            Height = 279;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var now = DateTime.Now;
            _start = SpinBox.DateAndTime("dd.MM.yyyy HH:mm:ss", now).Id("startPicker").Named("Start time");
            _end = SpinBox.DateAndTime("dd.MM.yyyy HH:mm:ss", now.AddMinutes(1)).Id("endPicker").Named("End time");
            _start.Width = 200;
            _end.Width = 200;
            _duration.Width = 80;
            _repeat.Width = 80;

            var body = new StackPanel { Margin = new Thickness(12) };
            StackPanel Row(params UIElement[] items)
            {
                var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
                foreach (var i in items)
                {
                    if (i is FrameworkElement f) f.Margin = new Thickness(0, 0, 8, 0);
                    r.Children.Add(i);
                }
                body.Children.Add(r);
                return r;
            }
            FixtureLabel Label(string text) => new FixtureLabel { Content = text, Width = 110 };
            Row(Label("Event"), _event);
            Row(Label("Start time"), _start);
            Row(Label("End time"), _end);
            Row(_durationOn, _duration, _durationUnit);
            Row(_repeatOn, _repeat, _repeatUnit);

            var ok = new FixtureButton { Content = "OK", Width = 90, IsDefault = true }.Id("timerOk");
            var cancel = new FixtureButton { Content = "Cancel", Width = 90, IsCancel = true }.Id("timerCancel");
            ok.Click += (s, e) => Accept();
            var buttons = Row(ok, cancel);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            Content = body;
        }

        private static TimeSpan Span(decimal n, string unit)
        {
            switch (unit)
            {
                case "seconds": return TimeSpan.FromSeconds((double)n);
                case "minutes": return TimeSpan.FromMinutes((double)n);
                case "hours": return TimeSpan.FromHours((double)n);
                case "days": return TimeSpan.FromDays((double)n);
                default: return TimeSpan.FromDays(7 * (double)n);
            }
        }

        private void Accept()
        {
            var window = _end.Date - _start.Date;
            if (_repeatOn.IsChecked == true && Span(_repeat.Value, (string)_repeatUnit.SelectedItem) > window)
            {
                // The dialog's only check, with its message unchanged.
                MessageBox.Show(this, "Estimated EventTime > Timespan EndTime - StartTime ! Check Repeat Setting", "Timer event", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Summary = string.Format(CultureInfo.InvariantCulture, "{0}; {1:yyyy-MM-dd HH:mm:ss} to {2:yyyy-MM-dd HH:mm:ss}; duration {3}; repeat {4}",
                _event.SelectedItem,
                _start.Date,
                _end.Date,
                _durationOn.IsChecked == true ? SpinBox.Invariant(_duration.Value) + " " + _durationUnit.SelectedItem : "none",
                _repeatOn.IsChecked == true ? SpinBox.Invariant(_repeat.Value) + " " + _repeatUnit.SelectedItem : "none");
            DialogResult = true;
        }
    }
}
