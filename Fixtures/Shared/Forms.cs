using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace UiaFixture
{
    /// <summary>The "settings" scenario's main window: a toolbar and buttons that open the Configuration dialog.</summary>
    internal sealed class MainForm : Form
    {
        private readonly Label _status;

        public MainForm()
        {
            Text = "UIA Fixture: settings (" + Fixture.Framework + ")";
            Name = "mainForm";
            ClientSize = new Size(640, 400);
            StartPosition = FormStartPosition.Manual;
            Location = new Point(60, 60);

            var tools = new ToolStrip { Name = "mainToolbar" };
            var config = new ToolStripButton("Configuration") { Name = "configButton", DisplayStyle = ToolStripItemDisplayStyle.Text };
            config.Click += (s, e) => OpenSettings("toolbar");
            tools.Items.Add(config);
            Controls.Add(tools);

#if NETFX
            // The native Win32 toolbar (ToolbarWindow32, gone from .NET Core): Windows' own UIA proxy
            // serves its buttons, so a scenario can see what that proxy does on a press.
            var native = new ToolBar { Name = "nativeToolbar", Appearance = ToolBarAppearance.Flat, Dock = DockStyle.Bottom };
            native.Buttons.Add(new ToolBarButton("Native toolbar button") { Name = "nativeButton" });
            native.ButtonClick += (s, e) => Fixture.Log("native-toolbar " + e.Button.Text);
            Controls.Add(native);
#endif
            var open = new FixtureButton { Name = "openSettings", Text = "Open settings", Left = 20, Top = 50, Width = 160 };
            open.Click += (s, e) => OpenSettings("button");
            var later = new FixtureButton { Name = "openSettingsLater", Text = "Open settings later", Left = 200, Top = 50, Width = 160 };
            later.Click += (s, e) => After(300, () => OpenSettings("later"));
            var freeze = new FixtureButton { Name = "freezeButton", Text = "Freeze UI 15 s", Left = 380, Top = 50, Width = 160 };
            freeze.Click += (s, e) =>
            {
                Fixture.Log("freeze-start");
                Thread.Sleep(15000);
                Fixture.Log("freeze-end");
            };
            _status = new FixtureLabel { Name = "statusLabel", Text = "Ready", Left = 20, Top = 90, Width = 560 };
            Controls.AddRange(new Control[] { open, later, freeze, _status });
            FaultControls.Add(this, top: 130);

            if (Fixture.Options.AutoOpenMs >= 0)
                Shown += (s, e) => After(Math.Max(1, Fixture.Options.AutoOpenMs), () => OpenSettings("auto"));
        }

        protected override bool ShowWithoutActivation => Fixture.Options.NoActivate;

        private void OpenSettings(string how)
        {
            using (var d = new SettingsDialog(standalone: false))
            {
                Fixture.Log("settings-open " + how);
                var r = d.ShowDialog(this);
                _status.Text = "Settings closed: " + r;
                Fixture.Log("settings-closed " + r);
            }
        }

        /// <summary>Runs <paramref name="action"/> once after <paramref name="ms"/>, from the message loop
        /// (so outside any call that is running when the timer is started).</summary>
        internal static void After(int ms, Action action)
        {
            var t = new System.Windows.Forms.Timer { Interval = ms };
            t.Tick += (s, e) =>
            {
                t.Stop();
                t.Dispose();
                action();
            };
            t.Start();
        }
    }

    /// <summary>
    /// A settings dialog of the kind line-of-business apps have: --tabs pages, each with --per-tab rows of labelled
    /// controls, every page's controls created up front. The "Trig. Recording / Snapshots" page holds
    /// a list of timer events with Add (a nested modal dialog) and Remove.
    /// </summary>
    internal sealed class SettingsDialog : Form
    {
        private static readonly string[] PageNames =
        {
            "General", "Measure Area", "Temperature Profile", "Alarms", "Process Interface", "Snapshots",
            "Text Export", "Recording", "Layout", "Extended",
        };

        public const string TimerPageName = "Trig. Recording / Snapshots";

        private readonly ListBox _events;
        private readonly bool _standalone;

        // Modal as well: a dialog that takes the foreground on a desktop in use gets the person's keys
        // (an Escape meant for another window canceled a fixture dialog once).
        protected override bool ShowWithoutActivation => Fixture.Options.NoActivate;

        public SettingsDialog(bool standalone)
        {
            var o = Fixture.Options;
            _standalone = standalone;
            Text = standalone ? "UIA Fixture: big (" + Fixture.Framework + ")" : "Configuration";
            Name = "settingsDialog";
            ClientSize = new Size(760, 560);
            StartPosition = standalone ? FormStartPosition.Manual : FormStartPosition.CenterParent;
            if (standalone) Location = new Point(60, 60);
            if (!standalone)
            {
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MinimizeBox = false;
                MaximizeBox = false;
                ShowInTaskbar = false;
            }

            var tabs = new TabControl { Name = "settingsTabs", Dock = DockStyle.Fill, Multiline = true };
            var pageCount = Math.Max(1, o.Tabs);
            var timerIndex = Math.Min(10, pageCount - 1);
            _events = new ListBox { Name = "timerEvents", AccessibleName = "Timer events" };
            for (var p = 0; p < pageCount; p++)
            {
                var title = p == timerIndex ? TimerPageName : p < PageNames.Length ? PageNames[p] : "Page " + (p + 1).ToString("D2", CultureInfo.InvariantCulture);
                var page = new TabPage(title) { Name = "page" + p.ToString("D2", CultureInfo.InvariantCulture), AutoScroll = true };
                if (p == timerIndex) BuildTimerPage(page);
                else BuildGenericPage(page, p, title, o.PerTab);
                if (standalone && p == 0) FaultControls.Add(page, top: 20 + o.PerTab * 32);
                tabs.TabPages.Add(page);
            }

            var bottom = new FlowLayoutPanel { Name = "dialogButtons", Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            var cancel = new FixtureButton { Name = "cancelButton", Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90 };
            var ok = new FixtureButton { Name = "okButton", Text = "OK", Width = 90 };
            ok.Click += (s, e) =>
            {
                Fixture.Log("settings-ok events=" + string.Join("|", _events.Items.Cast<object>().Select(i => i.ToString())));
                Fixture.Log("settings-values " + FirstPageValues(tabs.TabPages[0]));
                DialogResult = DialogResult.OK;
            };
            cancel.Click += (s, e) => Fixture.Log("settings-cancel");
            bottom.Controls.Add(cancel);
            bottom.Controls.Add(ok);
            Controls.Add(tabs);
            Controls.Add(bottom);
            if (!standalone)
            {
                AcceptButton = ok;
                CancelButton = cancel;
            }
        }

        /// <summary>"id=value" of the first page's controls, so a test can check what an action changed in the app.</summary>
        private static string FirstPageValues(TabPage page)
        {
            var parts = new List<string>();
            foreach (Control c in page.Controls)
            {
                string? v;
                switch (c)
                {
                    case CheckBox cb: v = cb.Checked ? "on" : "off"; break;
                    case ComboBox co: v = co.SelectedItem?.ToString(); break;
                    case NumericUpDown n: v = n.Value.ToString(CultureInfo.InvariantCulture); break;
                    case DateTimePicker d: v = d.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); break;
                    case TextBox t: v = t.Text; break;
                    default: continue;
                }
                parts.Add(c.Name + "=" + v);
            }
            return string.Join(";", parts);
        }

        private static void BuildGenericPage(TabPage page, int p, string title, int rows)
        {
            for (var r = 0; r < rows; r++)
            {
                var top = 12 + r * 32;
                var kind = r % 6;
                var labelText = new[] { "Option", "Mode", "Value", "Name", "Time", "Action" }[kind] + " " + (r + 1).ToString(CultureInfo.InvariantCulture);
                var id = "p" + p.ToString("D2", CultureInfo.InvariantCulture) + "r" + r.ToString("D2", CultureInfo.InvariantCulture);
                var accessible = labelText + " (" + title + ")";
                page.Controls.Add(new FixtureLabel { Name = id + "label", Text = labelText, Left = 12, Top = top + 4, Width = 120 });
                Control c;
                switch (kind)
                {
                    case 0:
                        c = new FixtureCheckBox { Text = "Enable " + labelText.ToLowerInvariant(), Width = 220 };
                        break;
                    case 1:
                        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
                        combo.Items.AddRange(new object[] { "Mode A", "Mode B", "Mode C", "Mode D", "Mode E" });
                        combo.SelectedIndex = 0;
                        c = combo;
                        break;
                    case 2:
                        c = new NumericUpDown { Minimum = 0, Maximum = 10000, Value = r, Width = 100 };
                        break;
                    case 3:
                        c = new TextBox { Text = "Text " + (r + 1).ToString(CultureInfo.InvariantCulture), Width = 200 };
                        break;
                    case 4:
                        c = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy HH:mm:ss", Width = 200 };
                        break;
                    default:
                        var b = new FixtureButton { Text = "Apply " + (r + 1).ToString(CultureInfo.InvariantCulture), Width = 120 };
                        var tag = id;
                        b.Click += (s, e) => Fixture.Log("apply " + tag);
                        c = b;
                        break;
                }
                c.Name = id + "control";
                c.AccessibleName = accessible;
                c.Left = 140;
                c.Top = top;
                page.Controls.Add(c);
            }
        }

        private void BuildTimerPage(TabPage page)
        {
            page.Controls.Add(new FixtureLabel { Name = "timerTitle", Text = "Time controlled recording / snapshotting events", Left = 12, Top = 12, Width = 400 });
            _events.SetBounds(12, 40, 500, 200);
            page.Controls.Add(_events);
            var add = new FixtureButton { Name = "addEvent", Text = "Add", Left = 530, Top = 40, Width = 100 };
            var remove = new FixtureButton { Name = "removeEvent", Text = "Remove", Left = 530, Top = 76, Width = 100 };
            var removeAll = new FixtureButton { Name = "removeAllEvents", Text = "Remove all", Left = 530, Top = 112, Width = 100 };
            add.Click += (s, e) =>
            {
                using (var d = new TimerEventDialog())
                {
                    Fixture.Log("timer-dialog-open");
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        _events.Items.Add(d.Summary);
                        Fixture.Log("timer-ok " + d.Summary);
                    }
                    else Fixture.Log("timer-cancel");
                }
            };
            remove.Click += (s, e) =>
            {
                if (_events.SelectedIndex >= 0) _events.Items.RemoveAt(_events.SelectedIndex);
            };
            removeAll.Click += (s, e) => _events.Items.Clear();
            page.Controls.AddRange(new Control[] { add, remove, removeAll });
        }
    }

    /// <summary>A "New timer event" dialog: event kind, start and end, duration, repeat.</summary>
    internal sealed class TimerEventDialog : Form
    {
        private readonly ComboBox _event = new ComboBox { Name = "eventCombo", AccessibleName = "Event", DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly DateTimePicker _start = new DateTimePicker { Name = "startPicker", AccessibleName = "Start time", Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy HH:mm:ss" };
        private readonly DateTimePicker _end = new DateTimePicker { Name = "endPicker", AccessibleName = "End time", Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy HH:mm:ss" };
        private readonly CheckBox _durationOn = new FixtureCheckBox { Name = "durationCheck", Text = "Recording duration" };
        private readonly NumericUpDown _duration = new NumericUpDown { Name = "durationValue", AccessibleName = "Duration", Minimum = 1, Maximum = 100000, Value = 10 };
        private readonly ComboBox _durationUnit = new ComboBox { Name = "durationUnit", AccessibleName = "Duration unit", DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly CheckBox _repeatOn = new FixtureCheckBox { Name = "repeatCheck", Text = "Repeat any" };
        private readonly NumericUpDown _repeat = new NumericUpDown { Name = "repeatValue", AccessibleName = "Repeat", Minimum = 1, Maximum = 100000, Value = 1 };
        private readonly ComboBox _repeatUnit = new ComboBox { Name = "repeatUnit", AccessibleName = "Repeat unit", DropDownStyle = ComboBoxStyle.DropDownList };

        private static readonly string[] Units = { "seconds", "minutes", "hours", "days", "weeks" };

        public string Summary { get; private set; } = "";

        protected override bool ShowWithoutActivation => Fixture.Options.NoActivate;

        public TimerEventDialog()
        {
            Text = "New timer event";
            Name = "timerEventDialog";
            ClientSize = new Size(440, 240);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;

            _event.Items.AddRange(new object[] { "Start recording", "Take a snapshot" });
            _event.SelectedIndex = 0;
            var now = DateTime.Now;
            _start.Value = now;
            _end.Value = now.AddMinutes(1);
            _durationUnit.Items.AddRange(Units.Take(4).Cast<object>().ToArray());
            _durationUnit.SelectedIndex = 0;
            _repeatUnit.Items.AddRange(Units.Cast<object>().ToArray());
            _repeatUnit.SelectedIndex = 3;

            void Row(string label, int top, params Control[] controls)
            {
                Controls.Add(new FixtureLabel { Text = label, Left = 12, Top = top + 4, Width = 110 });
                var left = 130;
                foreach (var c in controls)
                {
                    c.Left = left;
                    c.Top = top;
                    if (c.Width > 200) c.Width = 200;
                    left += c.Width + 8;
                    Controls.Add(c);
                }
            }
            _event.Width = 200;
            _start.Width = 200;
            _end.Width = 200;
            _duration.Width = 80;
            _durationUnit.Width = 100;
            _repeat.Width = 80;
            _repeatUnit.Width = 100;
            Row("Event", 12, _event);
            Row("Start time", 44, _start);
            Row("End time", 76, _end);
            _durationOn.SetBounds(12, 108, 130, 24);
            _repeatOn.SetBounds(12, 140, 130, 24);
            Controls.Add(_durationOn);
            Controls.Add(_repeatOn);
            _duration.SetBounds(150, 108, 80, 24);
            _durationUnit.SetBounds(240, 108, 100, 24);
            _repeat.SetBounds(150, 140, 80, 24);
            _repeatUnit.SetBounds(240, 140, 100, 24);
            Controls.AddRange(new Control[] { _duration, _durationUnit, _repeat, _repeatUnit });

            var ok = new FixtureButton { Name = "timerOk", Text = "OK", Left = 240, Top = 196, Width = 90 };
            var cancel = new FixtureButton { Name = "timerCancel", Text = "Cancel", Left = 340, Top = 196, Width = 90, DialogResult = DialogResult.Cancel };
            ok.Click += (s, e) => Accept();
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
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
            var window = _end.Value - _start.Value;
            if (_repeatOn.Checked && Span(_repeat.Value, (string)_repeatUnit.SelectedItem!) > window)
            {
                // The dialog's only check, with its message unchanged.
                MessageBox.Show(this, "Estimated EventTime > Timespan EndTime - StartTime ! Check Repeat Setting", "Timer event", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Summary = string.Format(CultureInfo.InvariantCulture, "{0}; {1:yyyy-MM-dd HH:mm:ss} to {2:yyyy-MM-dd HH:mm:ss}; duration {3}; repeat {4}",
                _event.SelectedItem,
                _start.Value,
                _end.Value,
                _durationOn.Checked ? _duration.Value + " " + _durationUnit.SelectedItem : "none",
                _repeatOn.Checked ? _repeat.Value + " " + _repeatUnit.SelectedItem : "none");
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>The "huge" scenario: long lists, a deep tree and a panel of many buttons.</summary>
    internal sealed class HugeForm : Form
    {
        protected override bool ShowWithoutActivation => Fixture.Options.NoActivate;

        public HugeForm()
        {
            var o = Fixture.Options;
            Text = "UIA Fixture: huge (" + Fixture.Framework + ")";
            Name = "hugeForm";
            ClientSize = new Size(1000, 700);
            StartPosition = FormStartPosition.Manual;
            Location = new Point(60, 60);

            var list = new ListBox { Name = "hugeList", AccessibleName = "Huge list", Left = 10, Top = 10, Width = 220, Height = 300 };
            list.BeginUpdate();
            for (var i = 1; i <= o.Items; i++) list.Items.Add("Item " + i.ToString("D5", CultureInfo.InvariantCulture));
            list.EndUpdate();

            var view = new ListView { Name = "hugeView", AccessibleName = "Huge view", View = View.Details, Left = 240, Top = 10, Width = 360, Height = 300, FullRowSelect = true };
            view.Columns.Add("Row", 100);
            view.Columns.Add("Value", 100);
            view.Columns.Add("State", 100);
            view.BeginUpdate();
            for (var i = 1; i <= o.Items / 2; i++)
                view.Items.Add(new ListViewItem(new[] { "Row " + i.ToString("D5", CultureInfo.InvariantCulture), (i * 3).ToString(CultureInfo.InvariantCulture), i % 2 == 0 ? "on" : "off" }));
            view.EndUpdate();

            var tree = new TreeView { Name = "deepTree", AccessibleName = "Deep tree", Left = 610, Top = 10, Width = 370, Height = 300 };
            var node = tree.Nodes.Add("Level 01");
            for (var d = 2; d <= 40; d++) node = node.Nodes.Add("Level " + d.ToString("D2", CultureInfo.InvariantCulture));
            for (var s = 1; s <= 200; s++) tree.Nodes.Add("Sibling " + s.ToString("D3", CultureInfo.InvariantCulture));
            tree.ExpandAll();

            var panel = new FlowLayoutPanel { Name = "buttonPanel", AccessibleName = "Button panel", Left = 10, Top = 320, Width = 970, Height = 330, AutoScroll = true };
            panel.SuspendLayout();
            for (var b = 1; b <= 1500; b++)
                panel.Controls.Add(new FixtureButton { Name = "button" + b.ToString("D4", CultureInfo.InvariantCulture), Text = "Button " + b.ToString("D4", CultureInfo.InvariantCulture), Width = 90, Height = 24 });
            var last = new FixtureButton { Name = "lastButton", Text = "Last button", Width = 90, Height = 24 };
            last.Click += (s, e) => Fixture.Log("last-button");
            panel.Controls.Add(last);
            panel.ResumeLayout();

            Controls.AddRange(new Control[] { list, view, tree, panel });
            FaultControls.Add(this, top: 660);
        }
    }

    /// <summary>Adds the controls the fault options ask for (--hang-ms, --throw, --cycle, --churn-ms).</summary>
    internal static class FaultControls
    {
        public static void Add(Control parent, int top)
        {
            var o = Fixture.Options;
            var left = 12;
            void Place(Control c, int width)
            {
                c.SetBounds(left, top, width, 24);
                left += width + 8;
                parent.Controls.Add(c);
            }
            if (o.HangMs > 0) Place(new FrozenLabel { Name = "frozenLabel", Text = "Frozen label" }, 100);
            if (o.Throw) Place(new BrokenLabel { Name = "brokenLabel", Text = "Broken label" }, 100);
            if (o.Cycle) Place(new CyclicPane { Name = "cyclicPane", BorderStyle = BorderStyle.FixedSingle }, 100);
            if (o.ChurnMs > 0)
            {
                var panel = new FlowLayoutPanel { Name = "churnPanel", AccessibleName = "Churn panel" };
                Place(panel, 300);
                var n = 0;
                var t = new System.Windows.Forms.Timer { Interval = o.ChurnMs };
                t.Tick += (s, e) =>
                {
                    n++;
                    panel.Controls.Add(new Label { Name = "churn" + n, Text = "Churn " + n, Width = 70 });
                    while (panel.Controls.Count > 30)
                    {
                        var oldest = panel.Controls[0];
                        panel.Controls.RemoveAt(0);
                        oldest.Dispose();
                    }
                };
                parent.HandleCreated += (s, e) => t.Start();
                parent.Disposed += (s, e) => t.Dispose();
            }
        }
    }
}
