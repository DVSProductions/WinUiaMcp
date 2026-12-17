using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace UiaFixture
{
    /// <summary>The "settings" scenario's main window: a command bar and buttons that open the Configuration dialog.</summary>
    internal sealed class SettingsMainWindow
    {
        private readonly FrameworkElement _status;
        private bool _dialogOpen;

        public Window Window { get; }

        public SettingsMainWindow()
        {
            var root = new StackPanel { Spacing = 8 };
            var bar = new CommandBar
            {
                DefaultLabelPosition = CommandBarDefaultLabelPosition.Right,
                IsDynamicOverflowEnabled = false,
                OverflowButtonVisibility = CommandBarOverflowButtonVisibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Left,
            }.Id("mainToolbar");
            var config = new AppBarButton { Label = "Configuration" }.Id("configButton");
            config.Click += (s, e) => OpenSettings("toolbar");
            bar.PrimaryCommands.Add(config);
            root.Children.Add(bar);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, Margin = new Thickness(20, 8, 20, 0) };
            buttons.Children.Add(Build.Button("Open settings", "openSettings", () => OpenSettings("button")).Sized(160));
            buttons.Children.Add(Build.Button("Open settings later", "openSettingsLater", () => Build.After(300, () => OpenSettings("later"))).Sized(160));
            buttons.Children.Add(Build.Button("Freeze UI 15 s", "freezeButton", () =>
            {
                Fixture.Log("freeze-start");
                Thread.Sleep(15000);
                Fixture.Log("freeze-end");
            }).Sized(160));
            root.Children.Add(buttons);
            _status = Build.Label("Ready", "statusLabel");
            _status.Margin = new Thickness(20, 8, 20, 0);
            root.Children.Add(_status);
            root.Children.Add(Build.FaultControls());

            Window = Win.Create("UIA Fixture: settings (" + Fixture.Framework + ")", root, 60, 60, 640, 400);
            if (Fixture.Options.AutoOpenMs >= 0)
            {
                var once = false;
                root.Loaded += (s, e) =>
                {
                    if (once) return;
                    once = true;
                    Build.After(Fixture.Options.AutoOpenMs, () => OpenSettings("auto"));
                };
            }
        }

        private async void OpenSettings(string how)
        {
            if (_dialogOpen) return; // one ContentDialog at a time is all WinUI allows
            _dialogOpen = true;
            try
            {
                var host = new SettingsHost(standalone: false, owner: Window);
                Fixture.Log("settings-open " + how);
                var r = await host.ShowDialogAsync();
                Build.SetLabel(_status, "Settings closed: " + r);
                Fixture.Log("settings-closed " + r);
            }
            finally { _dialogOpen = false; }
        }
    }

    /// <summary>
    /// A settings dialog of the kind line-of-business apps have: --tabs pages, each with --per-tab rows of labelled
    /// controls, and a "Trig. Recording / Snapshots" page with a list of timer events, Add (a nested modal
    /// window) and Remove. Shown as a ContentDialog over the main window (the WinUI way to show a modal
    /// dialog), or in scenario "big" as the main window itself.
    /// </summary>
    internal sealed class SettingsHost
    {
        private static readonly string[] PageNames =
        {
            "General", "Measure Area", "Temperature Profile", "Alarms", "Process Interface", "Snapshots",
            "Text Export", "Recording", "Layout", "Extended",
        };

        public const string TimerPageName = "Trig. Recording / Snapshots";

        private readonly ListBox _events = new ListBox { Width = 500, Height = 200 }.Id("timerEvents", "Timer events");
        private readonly List<(string Id, Func<string?> Value)> _firstPage = new List<(string, Func<string?>)>();
        private readonly TabView _tabs;
        private readonly Window? _owner;
        private readonly bool _standalone;

        /// <summary>The window of scenario "big".</summary>
        public Window? Window { get; }

        public SettingsHost(bool standalone, Window? owner = null)
        {
            var o = Fixture.Options;
            _standalone = standalone;
            _owner = owner;
            _tabs = new TabView
            {
                IsAddTabButtonVisible = false,
                TabWidthMode = TabViewWidthMode.SizeToContent,
                CloseButtonOverlayMode = TabViewCloseButtonOverlayMode.Auto,
            }.Id("settingsTabs");
            var pageCount = Math.Max(1, o.Tabs);
            var timerIndex = Math.Min(10, pageCount - 1);
            for (var p = 0; p < pageCount; p++)
            {
                var title = p == timerIndex ? TimerPageName : p < PageNames.Length ? PageNames[p] : "Page " + (p + 1).ToString("D2", CultureInfo.InvariantCulture);
                var body = new StackPanel { Spacing = 0, Padding = new Thickness(12) };
                if (p == timerIndex) BuildTimerPage(body);
                else BuildGenericPage(body, p, title, o.PerTab);
                if (standalone && p == 0) body.Children.Add(Build.FaultControls());
                // The page's content is a pane named like the page, as a tab page is in Win32.
                var scroller = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }.Id(null, title);
                _tabs.TabItems.Add(new TabViewItem { Header = title, IsClosable = false, Content = scroller }.Id("page" + p.ToString("D2", CultureInfo.InvariantCulture)));
            }
            _tabs.SelectedIndex = 0;

            if (standalone)
            {
                var grid = new Grid();
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid.Children.Add(_tabs);
                var bottom = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(8) };
                bottom.Children.Add(Build.Button("OK", "okButton", LogOk).Sized(90));
                bottom.Children.Add(Build.Button("Cancel", "cancelButton", () => Fixture.Log("settings-cancel")).Sized(90));
                Grid.SetRow(bottom, 1);
                grid.Children.Add(bottom);
                Window = Win.Create("UIA Fixture: big (" + Fixture.Framework + ")", grid, 60, 60, 760, 560);
            }
        }

        private void LogOk()
        {
            Fixture.Log("settings-ok events=" + string.Join("|", _events.Items.Select(i => i?.ToString())));
            Fixture.Log("settings-values " + string.Join(";", _firstPage.Select(v => v.Id + "=" + v.Value())));
        }

        /// <summary>Shows the dialog as a ContentDialog over the owner window; "OK" or "Cancel".</summary>
        public async Task<string> ShowDialogAsync()
        {
            var owner = _owner!;
            _tabs.Width = 760;
            _tabs.Height = 480;
            var dlg = new ContentDialog
            {
                Title = "Configuration",
                Content = _tabs,
                PrimaryButtonText = "OK",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = owner.Content.XamlRoot,
            }.Id("settingsDialog", "Configuration");
            dlg.Resources["ContentDialogMaxWidth"] = 1000.0;
            dlg.Resources["ContentDialogMaxHeight"] = 800.0;
            var canceled = false;
            dlg.PrimaryButtonClick += (s, e) => LogOk();
            dlg.CloseButtonClick += (s, e) =>
            {
                canceled = true;
                Fixture.Log("settings-cancel");
            };
            dlg.Opened += (s, e) => NameDialogButtons(dlg, "okButton", "cancelButton");
            var r = await dlg.ShowAsync();
            if (r != ContentDialogResult.Primary && !canceled) Fixture.Log("settings-cancel"); // Escape
            return r == ContentDialogResult.Primary ? "OK" : "Cancel";
        }

        /// <summary>A ContentDialog's buttons are template parts (PrimaryButton, CloseButton); give them the contract's ids.</summary>
        internal static void NameDialogButtons(ContentDialog dlg, string ok, string cancel)
        {
            // Under CommandSpace: the dialog's content (a TabView) has template parts named CloseButton too.
            var commands = Build.FindByName(dlg, "CommandSpace") ?? (DependencyObject)dlg;
            if (Build.FindByName(commands, "PrimaryButton") is { } p) p.Id(ok);
            if (Build.FindByName(commands, "CloseButton") is { } c) c.Id(cancel);
        }

        private void BuildGenericPage(StackPanel page, int p, string title, int rows)
        {
            for (var r = 0; r < rows; r++)
            {
                var kind = r % 6;
                var labelText = new[] { "Option", "Mode", "Value", "Name", "Time", "Action" }[kind] + " " + (r + 1).ToString(CultureInfo.InvariantCulture);
                var id = "p" + p.ToString("D2", CultureInfo.InvariantCulture) + "r" + r.ToString("D2", CultureInfo.InvariantCulture);
                var accessible = labelText + " (" + title + ")";
                FrameworkElement c;
                Func<string?>? value = null;
                switch (kind)
                {
                    case 0:
                        var cb = Build.CheckBox("Enable " + labelText.ToLowerInvariant());
                        value = () => cb.IsChecked == true ? "on" : "off";
                        c = cb;
                        break;
                    case 1:
                        var combo = new ComboBox { Width = 200 };
                        foreach (var m in new[] { "Mode A", "Mode B", "Mode C", "Mode D", "Mode E" }) combo.Items.Add(m);
                        combo.SelectedIndex = 0;
                        value = () => combo.SelectedItem as string;
                        c = combo;
                        break;
                    case 2:
                        var num = new NumberBox { Minimum = 0, Maximum = 10000, Value = r, Width = 140, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
                        value = () => num.Value.ToString(CultureInfo.InvariantCulture);
                        c = num;
                        break;
                    case 3:
                        var text = new TextBox { Text = "Text " + (r + 1).ToString(CultureInfo.InvariantCulture), Width = 200 };
                        value = () => text.Text;
                        c = text;
                        break;
                    case 4:
                        var picker = new DateTimePair(DateTime.Now, id, accessible, labelText + " time of day (" + title + ")");
                        value = () => Fixture.Stamp(picker.Value);
                        c = picker.Panel;
                        break;
                    default:
                        var tag = id;
                        c = Build.Button("Apply " + (r + 1).ToString(CultureInfo.InvariantCulture), null, () => Fixture.Log("apply " + tag)).Sized(120);
                        break;
                }
                if (kind != 4) c.Id(id + "control", accessible);
                if (p == 0 && value != null) _firstPage.Add((id + "control", value));
                var row = new Grid { Height = 36 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var label = Build.Label(labelText, id + "label");
                row.Children.Add(label);
                c.HorizontalAlignment = HorizontalAlignment.Left;
                c.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(c, 1);
                row.Children.Add(c);
                page.Children.Add(row);
            }
        }

        private void BuildTimerPage(StackPanel page)
        {
            page.Children.Add(Build.Label("Time controlled recording / snapshotting events", "timerTitle"));
            var grid = new Grid { Margin = new Thickness(0, 12, 0, 0), ColumnSpacing = 16 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _events.HorizontalAlignment = HorizontalAlignment.Left;
            grid.Children.Add(_events);
            var side = new StackPanel { Spacing = 8 };
            side.Children.Add(Build.Button("Add", "addEvent", AddEvent).Sized(100));
            side.Children.Add(Build.Button("Remove", "removeEvent", () =>
            {
                if (_events.SelectedIndex >= 0) _events.Items.RemoveAt(_events.SelectedIndex);
            }).Sized(100));
            side.Children.Add(Build.Button("Remove all", "removeAllEvents", () => _events.Items.Clear()).Sized(100));
            Grid.SetColumn(side, 1);
            grid.Children.Add(side);
            page.Children.Add(grid);
        }

        private async void AddEvent()
        {
            var owner = _standalone ? Window! : _owner!;
            var d = new TimerEventWindow(owner);
            Fixture.Log("timer-dialog-open");
            var summary = await d.ShowAsync();
            if (summary != null)
            {
                _events.Items.Add(summary);
                Fixture.Log("timer-ok " + summary);
            }
            else Fixture.Log("timer-cancel");
        }
    }

    /// <summary>
    /// A date and a time of day: WinUI 3 has no date-and-time picker, so a CalendarDatePicker (the
    /// contract's id and name, shown dd.MM.yyyy) with a TimePicker beside it (24-hour clock).
    /// </summary>
    internal sealed class DateTimePair
    {
        public readonly CalendarDatePicker Date;
        public readonly TimePicker Time;
        public readonly StackPanel Panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };

        public DateTimePair(DateTime start, string id, string name, string timeName, string? idSuffixDate = "control", string? idSuffixTime = "time")
        {
            Date = new CalendarDatePicker
            {
                Date = new DateTimeOffset(start.Date),
                DateFormat = "{day.integer(2)}.{month.integer(2)}.{year.full}",
                Width = 150,
            }.Id(id + idSuffixDate, name);
            Time = new TimePicker
            {
                ClockIdentifier = "24HourClock",
                Time = new TimeSpan(start.Hour, start.Minute, start.Second),
                MinWidth = 120,
            }.Id(id + idSuffixTime, timeName);
            Panel.Children.Add(Date);
            Panel.Children.Add(Time);
        }

        public DateTime Value => (Date.Date?.Date ?? DateTime.Today) + Time.Time;
    }

    /// <summary>A "New timer event" dialog, built as a modal window owned by the window under it (a
    /// second ContentDialog cannot open while one is open).</summary>
    internal sealed class TimerEventWindow
    {
        private static readonly string[] Units = { "seconds", "minutes", "hours", "days", "weeks" };

        private readonly ComboBox _event = new ComboBox { Width = 200 }.Id("eventCombo", "Event");
        private readonly DateTimePair _start;
        private readonly DateTimePair _end;
        private readonly CheckBox _durationOn = Build.CheckBox("Recording duration", "durationCheck");
        private readonly NumberBox _duration = new NumberBox { Minimum = 1, Maximum = 100000, Value = 10, Width = 120, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline }.Id("durationValue", "Duration");
        private readonly ComboBox _durationUnit = new ComboBox { Width = 120 }.Id("durationUnit", "Duration unit");
        private readonly CheckBox _repeatOn = Build.CheckBox("Repeat any", "repeatCheck");
        private readonly NumberBox _repeat = new NumberBox { Minimum = 1, Maximum = 100000, Value = 1, Width = 120, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline }.Id("repeatValue", "Repeat");
        private readonly ComboBox _repeatUnit = new ComboBox { Width = 120 }.Id("repeatUnit", "Repeat unit");
        private readonly TaskCompletionSource<string?> _done = new TaskCompletionSource<string?>();
        private readonly Window _window;

        public TimerEventWindow(Window owner)
        {
            var now = DateTime.Now;
            _start = new DateTimePair(now, "start", "Start time", "Start time of day", "Picker", "Time");
            _end = new DateTimePair(now.AddMinutes(1), "end", "End time", "End time of day", "Picker", "Time");
            _event.Items.Add("Start recording");
            _event.Items.Add("Take a snapshot");
            _event.SelectedIndex = 0;
            foreach (var u in Units.Take(4)) _durationUnit.Items.Add(u);
            _durationUnit.SelectedIndex = 0;
            foreach (var u in Units) _repeatUnit.Items.Add(u);
            _repeatUnit.SelectedIndex = 3;

            var root = new StackPanel { Spacing = 8, Padding = new Thickness(12) };
            root.Children.Add(Row("Event", _event));
            root.Children.Add(Row("Start time", _start.Panel));
            root.Children.Add(Row("End time", _end.Panel));
            root.Children.Add(Row(_durationOn, _duration, _durationUnit));
            root.Children.Add(Row(_repeatOn, _repeat, _repeatUnit));
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
            var ok = Build.Button("OK", "timerOk", Accept).Sized(90);
            var cancel = Build.Button("Cancel", "timerCancel", () => Finish(null)).Sized(90);
            ok.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = Windows.System.VirtualKey.Enter });
            cancel.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = Windows.System.VirtualKey.Escape });
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            root.Children.Add(buttons);

            var (x, y) = Win.Position(owner);
            _window = Win.Create("New timer event", root, x + 80, y + 80, 520, 300, owner, modal: true);
            _window.Closed += (s, e) => _done.TrySetResult(null);
        }

        private static FrameworkElement Row(string label, FrameworkElement control)
        {
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(Build.Label(label));
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            return row;
        }

        private static FrameworkElement Row(CheckBox check, FrameworkElement value, FrameworkElement unit)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            check.MinWidth = 170;
            row.Children.Add(check);
            row.Children.Add(value);
            row.Children.Add(unit);
            return row;
        }

        public Task<string?> ShowAsync()
        {
            Win.Show(_window);
            return _done.Task;
        }

        private static TimeSpan Span(double n, string unit) => unit switch
        {
            "seconds" => TimeSpan.FromSeconds(n),
            "minutes" => TimeSpan.FromMinutes(n),
            "hours" => TimeSpan.FromHours(n),
            "days" => TimeSpan.FromDays(n),
            _ => TimeSpan.FromDays(7 * n),
        };

        private void Accept()
        {
            var start = _start.Value;
            var end = _end.Value;
            if (_repeatOn.IsChecked == true && Span(_repeat.Value, (string)_repeatUnit.SelectedItem) > end - start)
            {
                // The dialog's only check, with its message unchanged, in the system message box.
                Native.MessageBox(Win.Hwnd(_window), "Estimated EventTime > Timespan EndTime - StartTime ! Check Repeat Setting", "Timer event", Native.MB_OK | Native.MB_ICONWARNING);
                return;
            }
            var summary = string.Format(CultureInfo.InvariantCulture, "{0}; {1:yyyy-MM-dd HH:mm:ss} to {2:yyyy-MM-dd HH:mm:ss}; duration {3}; repeat {4}",
                _event.SelectedItem,
                start,
                end,
                _durationOn.IsChecked == true ? _duration.Value.ToString(CultureInfo.InvariantCulture) + " " + _durationUnit.SelectedItem : "none",
                _repeatOn.IsChecked == true ? _repeat.Value.ToString(CultureInfo.InvariantCulture) + " " + _repeatUnit.SelectedItem : "none");
            Finish(summary);
        }

        private void Finish(string? summary)
        {
            _done.TrySetResult(summary);
            _window.Close();
        }
    }
}
