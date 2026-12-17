using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;

namespace UiaFixture
{
    /// <summary>The "settings" scenario's main window: a tool bar and buttons that open the Configuration dialog.</summary>
    internal sealed class MainWindow : FixtureWindow
    {
        private readonly TextBlock _status;

        public MainWindow()
        {
            Title = "UIA Fixture: settings (" + Fixture.Framework + ")";
            PlaceAt(60, 60, 640, 400);

            var config = Ui.Button("Configuration", "configButton", () => OpenSettings("toolbar"));
            config.Classes.Add("toolbar");
            var tools = Ui.Horizontal(4, config).Id("mainToolbar").As(AutomationControlType.ToolBar);
            tools.Margin = new Thickness(4);

            var open = new FixtureButton { Content = "Open settings", Width = 160 }.Id("openSettings");
            open.Click += (s, e) => OpenSettings("button");
            var later = new FixtureButton { Content = "Open settings later", Width = 160 }.Id("openSettingsLater");
            later.Click += (s, e) => Ui.After(300, () => OpenSettings("later"));
            var freeze = new FixtureButton { Content = "Freeze UI 15 s", Width = 160 }.Id("freezeButton");
            freeze.Click += (s, e) =>
            {
                Fixture.Log("freeze-start");
                Thread.Sleep(15000);
                Fixture.Log("freeze-end");
            };
            _status = new FixtureLabel { Text = "Ready", Width = 560 }.Id("statusLabel");

            var body = Ui.Vertical(16, Ui.Horizontal(20, open, later, freeze), _status, FaultControls.Row());
            body.Margin = new Thickness(20, 12, 20, 12);
            var root = new DockPanel();
            DockPanel.SetDock(tools, Dock.Top);
            root.Children.Add(tools);
            root.Children.Add(body);
            Content = root;

            if (Fixture.Options.AutoOpenMs >= 0)
                Opened += (s, e) => Ui.After(Math.Max(1, Fixture.Options.AutoOpenMs), () => OpenSettings("auto"));
        }

        /// <summary>Opens the dialog the way an Avalonia app does: ShowDialog is awaited, so the handler returns at once.</summary>
        private async void OpenSettings(string how)
        {
            var d = new SettingsWindow(standalone: false);
            Fixture.Log("settings-open " + how);
            var ok = await d.ShowDialog<bool>(this);
            var r = ok ? "OK" : "Cancel";
            _status.Text = "Settings closed: " + r;
            Fixture.Log("settings-closed " + r);
        }
    }

    /// <summary>
    /// A settings dialog of the kind line-of-business apps have: --tabs pages, each with --per-tab rows of labelled
    /// controls, every page's controls created up front. The "Trig. Recording / Snapshots" page holds
    /// a list of timer events with Add (a nested modal dialog) and Remove.
    /// </summary>
    internal sealed class SettingsWindow : FixtureWindow
    {
        private static readonly string[] PageNames =
        {
            "General", "Measure Area", "Temperature Profile", "Alarms", "Process Interface", "Snapshots",
            "Text Export", "Recording", "Layout", "Extended",
        };

        public const string TimerPageName = "Trig. Recording / Snapshots";

        private readonly ObservableCollection<string> _events = new ObservableCollection<string>();
        private readonly ListBox _eventList;
        private readonly List<Control> _firstPageControls = new List<Control>();

        public SettingsWindow(bool standalone)
        {
            var o = Fixture.Options;
            Title = standalone ? "UIA Fixture: big (" + Fixture.Framework + ")" : "Configuration";
            if (standalone) PlaceAt(60, 60, 760, 560);
            else AsDialog(760, 560);

            var tabs = new TabControl().Id("settingsTabs");
            var pageCount = Math.Max(1, o.Tabs);
            var timerIndex = Math.Min(10, pageCount - 1);
            _eventList = new ListBox { ItemsSource = _events, Width = 500, Height = 200 }.Id("timerEvents", "Timer events");
            var items = new List<TabItem>();
            for (var p = 0; p < pageCount; p++)
            {
                var title = p == timerIndex ? TimerPageName : p < PageNames.Length ? PageNames[p] : "Page " + (p + 1).ToString("D2", CultureInfo.InvariantCulture);
                var content = p == timerIndex ? TimerPage() : GenericPage(p, title, o.PerTab, p == 0 ? _firstPageControls : null);
                if (standalone && p == 0) content.Children.Add(FaultControls.Row());
                // The page is a scrolling pane named by its title, as a WinForms tab page is.
                var page = new ScrollViewer { Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto }
                    .Id("page" + p.ToString("D2", CultureInfo.InvariantCulture), title);
                items.Add(new TabItem { Header = title, Content = page });
            }
            tabs.ItemsSource = items;
            tabs.SelectedIndex = 0;

            var ok = new FixtureButton { Content = "OK", Width = 90, HorizontalContentAlignment = HorizontalAlignment.Center }.Id("okButton");
            var cancel = new FixtureButton { Content = "Cancel", Width = 90, HorizontalContentAlignment = HorizontalAlignment.Center }.Id("cancelButton");
            ok.Click += (s, e) =>
            {
                Fixture.Log("settings-ok events=" + string.Join("|", _events));
                Fixture.Log("settings-values " + FirstPageValues());
                // A main window ("big") stays open, as a WinForms form that is not modal does.
                if (!standalone) Close(true);
            };
            cancel.Click += (s, e) =>
            {
                Fixture.Log("settings-cancel");
                if (!standalone) Close(false);
            };
            if (!standalone)
            {
                ok.IsDefault = true;
                cancel.IsCancel = true;
            }
            var bottom = Ui.Horizontal(8, ok, cancel).Id("dialogButtons");
            bottom.HorizontalAlignment = HorizontalAlignment.Right;
            bottom.Margin = new Thickness(8);

            var root = new DockPanel();
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);
            root.Children.Add(tabs);
            Content = root;
        }

        /// <summary>"id=value" of the first page's controls, so a test can check what an action changed in the app.</summary>
        private string FirstPageValues()
        {
            var parts = new List<string>();
            foreach (var c in _firstPageControls)
            {
                string? v;
                switch (c)
                {
                    case CheckBox cb: v = cb.IsChecked == true ? "on" : "off"; break;
                    case ComboBox co: v = co.SelectedItem?.ToString(); break;
                    case NumericUpDown n: v = Fixture.Number(n.Value); break;
                    case DateTimeField d: v = Fixture.Stamp(d.Value); break;
                    case TextBox t: v = t.Text; break;
                    default: continue;
                }
                parts.Add(Avalonia.Automation.AutomationProperties.GetAutomationId(c) + "=" + v);
            }
            return string.Join(";", parts);
        }

        private static StackPanel GenericPage(int p, string title, int rows, List<Control>? collect)
        {
            var page = Ui.Vertical(8);
            page.Margin = new Thickness(12);
            for (var r = 0; r < rows; r++)
            {
                var kind = r % 6;
                var labelText = new[] { "Option", "Mode", "Value", "Name", "Time", "Action" }[kind] + " " + (r + 1).ToString(CultureInfo.InvariantCulture);
                var id = "p" + p.ToString("D2", CultureInfo.InvariantCulture) + "r" + r.ToString("D2", CultureInfo.InvariantCulture);
                var accessible = labelText + " (" + title + ")";
                var label = new FixtureLabel { Text = labelText, Width = 120, VerticalAlignment = VerticalAlignment.Center }.Id(id + "label");
                Control c;
                switch (kind)
                {
                    case 0:
                        c = new FixtureCheckBox { Content = "Enable " + labelText.ToLowerInvariant(), Width = 220 };
                        break;
                    case 1:
                        c = new ComboBox { ItemsSource = new[] { "Mode A", "Mode B", "Mode C", "Mode D", "Mode E" }, SelectedIndex = 0, Width = 200 };
                        break;
                    case 2:
                        c = new NumericUpDown { Minimum = 0, Maximum = 10000, Value = r, Increment = 1, FormatString = "0", Width = 140 };
                        break;
                    case 3:
                        c = new TextBox { Text = "Text " + (r + 1).ToString(CultureInfo.InvariantCulture), Width = 200 };
                        break;
                    case 4:
                        c = new DateTimeField(DateTime.Now, "dd.MM.yyyy HH:mm:ss") { Width = 220 };
                        break;
                    default:
                        var b = new FixtureButton { Content = "Apply " + (r + 1).ToString(CultureInfo.InvariantCulture), Width = 120 };
                        var tag = id;
                        b.Click += (s, e) => Fixture.Log("apply " + tag);
                        c = b;
                        break;
                }
                c.Id(id + "control", accessible);
                collect?.Add(c);
                page.Children.Add(Ui.Horizontal(8, label, c));
            }
            return page;
        }

        private StackPanel TimerPage()
        {
            var page = Ui.Vertical(12);
            page.Margin = new Thickness(12);
            page.Children.Add(new FixtureLabel { Text = "Time controlled recording / snapshotting events" }.Id("timerTitle"));
            var add = new FixtureButton { Content = "Add", Width = 100 }.Id("addEvent");
            var remove = new FixtureButton { Content = "Remove", Width = 100 }.Id("removeEvent");
            var removeAll = new FixtureButton { Content = "Remove all", Width = 100 }.Id("removeAllEvents");
            add.Click += async (s, e) =>
            {
                var d = new TimerEventDialog();
                Fixture.Log("timer-dialog-open");
                if (await d.ShowDialog<bool>(this))
                {
                    _events.Add(d.Summary);
                    Fixture.Log("timer-ok " + d.Summary);
                }
                else Fixture.Log("timer-cancel");
            };
            remove.Click += (s, e) =>
            {
                if (_eventList.SelectedIndex >= 0) _events.RemoveAt(_eventList.SelectedIndex);
            };
            removeAll.Click += (s, e) => _events.Clear();
            page.Children.Add(Ui.Horizontal(18, _eventList, Ui.Vertical(12, add, remove, removeAll)));
            return page;
        }
    }

    /// <summary>A "New timer event" dialog: event kind, start and end, duration, repeat.</summary>
    internal sealed class TimerEventDialog : FixtureWindow
    {
        private static readonly string[] Units = { "seconds", "minutes", "hours", "days", "weeks" };

        private readonly ComboBox _event = new ComboBox { ItemsSource = new[] { "Start recording", "Take a snapshot" }, SelectedIndex = 0, Width = 200 }.Id("eventCombo", "Event");
        private readonly DateTimeField _start;
        private readonly DateTimeField _end;
        private readonly CheckBox _durationOn = new FixtureCheckBox { Content = "Recording duration", Width = 160 }.Id("durationCheck");
        private readonly NumericUpDown _duration = new NumericUpDown { Minimum = 1, Maximum = 100000, Value = 10, Increment = 1, FormatString = "0", Width = 120 }.Id("durationValue", "Duration");
        private readonly ComboBox _durationUnit = new ComboBox { Width = 110 }.Id("durationUnit", "Duration unit");
        private readonly CheckBox _repeatOn = new FixtureCheckBox { Content = "Repeat any", Width = 160 }.Id("repeatCheck");
        private readonly NumericUpDown _repeat = new NumericUpDown { Minimum = 1, Maximum = 100000, Value = 1, Increment = 1, FormatString = "0", Width = 120 }.Id("repeatValue", "Repeat");
        private readonly ComboBox _repeatUnit = new ComboBox { Width = 110 }.Id("repeatUnit", "Repeat unit");

        public string Summary { get; private set; } = "";

        public TimerEventDialog()
        {
            Title = "New timer event";
            AsDialog(480, 300);
            var now = DateTime.Now;
            _start = new DateTimeField(now, "dd.MM.yyyy HH:mm:ss") { Width = 220 }.Id("startPicker", "Start time");
            _end = new DateTimeField(now.AddMinutes(1), "dd.MM.yyyy HH:mm:ss") { Width = 220 }.Id("endPicker", "End time");
            _durationUnit.ItemsSource = new[] { Units[0], Units[1], Units[2], Units[3] };
            _durationUnit.SelectedIndex = 0;
            _repeatUnit.ItemsSource = Units;
            _repeatUnit.SelectedIndex = 3;

            Control Row(string label, params Control[] controls)
            {
                var row = Ui.Horizontal(8, new FixtureLabel { Text = label, Width = 110, VerticalAlignment = VerticalAlignment.Center });
                row.Children.AddRange(controls);
                return row;
            }

            var ok = new FixtureButton { Content = "OK", Width = 90, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = true }.Id("timerOk");
            var cancel = new FixtureButton { Content = "Cancel", Width = 90, HorizontalContentAlignment = HorizontalAlignment.Center, IsCancel = true }.Id("timerCancel");
            ok.Click += (s, e) => Accept();
            cancel.Click += (s, e) => Close(false);
            var buttons = Ui.Horizontal(8, ok, cancel);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;

            var body = Ui.Vertical(8,
                Row("Event", _event),
                Row("Start time", _start),
                Row("End time", _end),
                Ui.Horizontal(8, _durationOn, _duration, _durationUnit),
                Ui.Horizontal(8, _repeatOn, _repeat, _repeatUnit),
                buttons);
            body.Margin = new Thickness(12);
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

        private async void Accept()
        {
            var window = _end.Value - _start.Value;
            if (_repeatOn.IsChecked == true && Span(_repeat.Value ?? 0, (string)_repeatUnit.SelectedItem!) > window)
            {
                // The dialog's only check, with its message unchanged.
                await MessageDialog.Show(this, "Estimated EventTime > Timespan EndTime - StartTime ! Check Repeat Setting", "Timer event", "OK");
                return;
            }
            Summary = string.Format(CultureInfo.InvariantCulture, "{0}; {1:yyyy-MM-dd HH:mm:ss} to {2:yyyy-MM-dd HH:mm:ss}; duration {3}; repeat {4}",
                _event.SelectedItem,
                _start.Value,
                _end.Value,
                _durationOn.IsChecked == true ? Fixture.Number(_duration.Value) + " " + _durationUnit.SelectedItem : "none",
                _repeatOn.IsChecked == true ? Fixture.Number(_repeat.Value) + " " + _repeatUnit.SelectedItem : "none");
            Close(true);
        }
    }
}
