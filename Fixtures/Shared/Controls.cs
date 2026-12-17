using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace UiaFixture
{
    /// <summary>
    /// The "controls" scenario: every kind of WinForms element, one tab page per family, each with a
    /// fixed name (its automation id), an accessible name, a fixed starting value and a log line
    /// "changed &lt;id&gt;=&lt;value&gt;" for every change, so a scenario can check what reached the app.
    /// </summary>
    internal sealed class ControlsForm : Form
    {
        private static readonly DateTime Start = new DateTime(2026, 6, 15, 8, 30, 0);
        private readonly ToolStripStatusLabel _status = new ToolStripStatusLabel("Ready") { Name = "statusText", Spring = true, TextAlign = ContentAlignment.MiddleLeft };

        protected override bool ShowWithoutActivation => Fixture.Options.NoActivate;

        public ControlsForm()
        {
            Text = "UIA Fixture: controls (" + Fixture.Framework + ")";
            Name = "controlsForm";
            ClientSize = new Size(1100, 760);
            StartPosition = FormStartPosition.Manual;
            Location = new Point(40, 40);

            var tabs = new TabControl { Name = "kinds", Dock = DockStyle.Fill };
            tabs.TabPages.Add(TextPage());
            tabs.TabPages.Add(ChoicesPage());
            tabs.TabPages.Add(DatesPage());
            tabs.TabPages.Add(ListsPage());
            tabs.TabPages.Add(GridPage());
            tabs.TabPages.Add(PropertiesPage());
            tabs.TabPages.Add(ScrollPage());
            tabs.TabPages.Add(OddPage());
            tabs.TabPages.Add(WindowsPage());
            tabs.SelectedIndexChanged += (s, e) => Changed("kinds", tabs.SelectedTab?.Text);

            var status = new StatusStrip { Name = "statusBar" };
            status.Items.Add(_status);
            status.Items.Add(new ToolStripProgressBar { Name = "statusProgress", Value = 40 });

            var menu = Menu();
            Controls.Add(tabs);
            Controls.Add(Tools());
            Controls.Add(menu);
            Controls.Add(status);
            MainMenuStrip = menu;
        }

        internal static void Changed(string id, object? value)
            => Fixture.Log("changed " + id + "=" + Convert.ToString(value, CultureInfo.InvariantCulture));

        private void Status(string text)
        {
            _status.Text = text;
            Changed("statusText", text);
        }

        // ------------------------------------------------------------------ bars

        private static ToolStripMenuItem Item(string text, string name, Action? also = null)
        {
            var item = new ToolStripMenuItem(text) { Name = name };
            item.Click += (s, e) =>
            {
                Fixture.Log("menu " + name);
                also?.Invoke();
            };
            return item;
        }

        private MenuStrip Menu()
        {
            var menu = new MenuStrip { Name = "mainMenu" };
            var file = new ToolStripMenuItem("&File") { Name = "fileMenu" };
            file.DropDownItems.Add(Item("&New", "menuNew", () => Status("New project")));
            file.DropDownItems.Add(Item("&Open project...", "menuOpen", OpenProjectDialog));
            var recent = new ToolStripMenuItem("&Recent") { Name = "menuRecent" };
            recent.DropDownItems.Add(Item("project-a.cfg", "recentA"));
            recent.DropDownItems.Add(Item("project-b.cfg", "recentB"));
            file.DropDownItems.Add(recent);
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(Item("E&xit", "menuExit"));

            var view = new ToolStripMenuItem("&View") { Name = "viewMenu" };
            var grid = new ToolStripMenuItem("Show &grid") { Name = "menuGrid", CheckOnClick = true };
            grid.CheckedChanged += (s, e) => Changed("menuGrid", grid.Checked);
            view.DropDownItems.Add(grid);
            var zoom = new ToolStripMenuItem("&Zoom") { Name = "menuZoom" };
            foreach (var z in new[] { "50 %", "100 %", "200 %" })
            {
                var text = z;
                var item = new ToolStripMenuItem(text) { Name = "zoom" + text.Replace(" %", "") };
                item.Click += (s, e) => Changed("zoom", text);
                zoom.DropDownItems.Add(item);
            }
            view.DropDownItems.Add(zoom);
            menu.Items.Add(file);
            menu.Items.Add(view);
            return menu;
        }

        private void OpenProjectDialog()
        {
            using (var d = new Form { Text = "Open project", Name = "openProjectDialog", ClientSize = new Size(320, 120), FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false })
            {
                var box = new TextBox { Name = "projectName", AccessibleName = "Project name", Left = 12, Top = 12, Width = 290, Text = "default.cfg" };
                var ok = new Button { Name = "projectOk", Text = "OK", Left = 130, Top = 70, Width = 80, DialogResult = DialogResult.OK };
                var cancel = new Button { Name = "projectCancel", Text = "Cancel", Left = 220, Top = 70, Width = 80, DialogResult = DialogResult.Cancel };
                d.Controls.AddRange(new Control[] { box, ok, cancel });
                d.AcceptButton = ok;
                d.CancelButton = cancel;
                var r = d.ShowDialog(this);
                Changed("openProject", r == DialogResult.OK ? box.Text : "canceled");
            }
        }

        private ToolStrip Tools()
        {
            var tools = new ToolStrip { Name = "mainTools" };
            var refresh = new ToolStripButton("Refresh") { Name = "toolRefresh", DisplayStyle = ToolStripItemDisplayStyle.Text };
            refresh.Click += (s, e) => Status("Refreshed");
            var pin = new ToolStripButton("Pin") { Name = "toolPin", CheckOnClick = true, DisplayStyle = ToolStripItemDisplayStyle.Text };
            pin.CheckedChanged += (s, e) => Changed("toolPin", pin.Checked);
            var export = new ToolStripDropDownButton("Export") { Name = "toolExport", DisplayStyle = ToolStripItemDisplayStyle.Text };
            export.DropDownItems.Add(Item("CSV", "exportCsv"));
            export.DropDownItems.Add(Item("TIFF", "exportTiff"));
            var record = new ToolStripSplitButton("Record") { Name = "toolRecord", DisplayStyle = ToolStripItemDisplayStyle.Text };
            record.ButtonClick += (s, e) => Fixture.Log("tool record");
            record.DropDownItems.Add(Item("Record 10 s", "record10"));
            record.DropDownItems.Add(Item("Record 60 s", "record60"));
            var palette = new ToolStripComboBox("toolPalette") { DropDownStyle = ComboBoxStyle.DropDownList };
            palette.ComboBox.AccessibleName = "Palette";
            palette.Items.AddRange(new object[] { "Iron", "Rainbow", "Gray" });
            palette.SelectedIndex = 0;
            palette.SelectedIndexChanged += (s, e) => Changed("toolPalette", palette.SelectedItem);
            var search = new ToolStripTextBox("toolSearch");
            search.TextBox.AccessibleName = "Search";
            search.TextChanged += (s, e) => Changed("toolSearch", search.Text);
            tools.Items.AddRange(new ToolStripItem[] { refresh, pin, new ToolStripSeparator(), export, record, new ToolStripSeparator(), palette, search });
            return tools;
        }

        // ------------------------------------------------------------------ pages

        private static TabPage Page(string title, string name) => new TabPage(title) { Name = name, AutoScroll = true };

        /// <summary>A label and a control in one row; the control gets the label as its accessible name
        /// unless <paramref name="named"/> is false (then UIA names it from its own text, or not at all).</summary>
        private static void Row(Control page, ref int top, string label, Control c, int width = 260, int height = 0, bool named = true)
        {
            page.Controls.Add(new Label { Text = label, Left = 12, Top = top + 4, Width = 150 });
            if (named) c.AccessibleName ??= label;
            c.SetBounds(170, top, width, height > 0 ? height : c.Height);
            page.Controls.Add(c);
            top += Math.Max(c.Height, 24) + 8;
        }

        private static TabPage TextPage()
        {
            var page = Page("Text", "textPage");
            var top = 12;
            var single = new TextBox { Name = "singleLine", Text = "Model A" };
            single.TextChanged += (s, e) => Changed("singleLine", single.Text);
            Row(page, ref top, "Single line", single);
            var multi = new TextBox { Name = "multiLine", Multiline = true, ScrollBars = ScrollBars.Vertical, Text = "line 1\r\nline 2\r\nline 3" };
            multi.TextChanged += (s, e) => Changed("multiLine", multi.Text.Replace("\r\n", "|"));
            Row(page, ref top, "Multi line", multi, height: 60);
            var masked = new MaskedTextBox { Name = "maskedDate", Mask = @"00\.00\.0000", Text = "15062026" };
            masked.TextChanged += (s, e) => Changed("maskedDate", masked.Text);
            Row(page, ref top, "Masked date", masked, 120);
            var rich = new RichTextBox { Name = "richText", Text = "Plain and bold text." };
            rich.Select(10, 4);
            rich.SelectionFont = new Font(rich.Font, FontStyle.Bold);
            rich.Select(0, 0);
            rich.TextChanged += (s, e) => Changed("richText", rich.Text);
            Row(page, ref top, "Rich text", rich, height: 60);
            var password = new TextBox { Name = "password", UseSystemPasswordChar = true, Text = "secret" };
            password.TextChanged += (s, e) => Changed("password", "length " + password.Text.Length);
            Row(page, ref top, "Password", password, 160);
            var readOnly = new TextBox { Name = "readOnly", ReadOnly = true, Text = "fixed value" };
            Row(page, ref top, "Read only", readOnly, 160);
            var link = new LinkLabel { Name = "manualLink", Text = "Open the manual" };
            link.LinkClicked += (s, e) => Fixture.Log("link manual");
            Row(page, ref top, "Link", link, 160);
            // No accessible name: UIA has to take it from the label before it.
            page.Controls.Add(new Label { Text = "&Serial number:", Left = 12, Top = top + 4, Width = 150, TabIndex = 50 });
            var serial = new TextBox { Name = "serialNumber", Left = 170, Top = top, Width = 160, TabIndex = 51 };
            serial.TextChanged += (s, e) => Changed("serialNumber", serial.Text);
            page.Controls.Add(serial);
            return page;
        }

        private static TabPage ChoicesPage()
        {
            var page = Page("Choices", "choicesPage");
            var top = 12;
            var three = new CheckBox { Name = "threeState", Text = "Use reference", ThreeState = true };
            three.CheckStateChanged += (s, e) => Changed("threeState", three.CheckState);
            Row(page, ref top, "Three-state", three);
            var unit = new GroupBox { Name = "unitGroup", Text = "Unit", Height = 52 };
            var x = 10;
            foreach (var u in new[] { "Celsius", "Fahrenheit", "Kelvin" })
            {
                var text = u;
                var rb = new RadioButton { Name = "unit" + u, Text = u, Left = x, Top = 20, Width = 90, Checked = u == "Celsius" };
                rb.CheckedChanged += (s, e) => { if (rb.Checked) Changed("unit", text); };
                unit.Controls.Add(rb);
                x += 95;
            }
            Row(page, ref top, "Unit", unit, 300);
            var editable = new ComboBox { Name = "editableCombo", DropDownStyle = ComboBoxStyle.DropDown };
            editable.Items.AddRange(new object[] { "Model A", "Model B", "Model C" });
            editable.Text = "Model A";
            editable.TextChanged += (s, e) => Changed("editableCombo", editable.Text);
            Row(page, ref top, "Editable combo", editable, 200);
            var list = new ComboBox { Name = "listCombo", DropDownStyle = ComboBoxStyle.DropDownList };
            list.Items.AddRange(new object[] { "Low", "Medium", "High" });
            list.SelectedIndex = 1;
            list.SelectedIndexChanged += (s, e) => Changed("listCombo", list.SelectedItem);
            Row(page, ref top, "List combo", list, 200);
            var simple = new ComboBox { Name = "simpleCombo", DropDownStyle = ComboBoxStyle.Simple };
            simple.Items.AddRange(new object[] { "Alpha", "Beta", "Gamma" });
            simple.SelectedIndexChanged += (s, e) => Changed("simpleCombo", simple.SelectedItem);
            Row(page, ref top, "Simple combo", simple, 200, 80);
            var multi = new ListBox { Name = "multiList", SelectionMode = SelectionMode.MultiExtended };
            for (var i = 1; i <= 8; i++) multi.Items.Add("Channel " + i);
            multi.SelectedIndexChanged += (s, e) => Changed("multiList", string.Join("|", multi.SelectedItems.Cast<object>()));
            Row(page, ref top, "Multi-select list", multi, 200, 90);
            var checks = new CheckedListBox { Name = "checkedList", CheckOnClick = true };
            for (var i = 1; i <= 5; i++) checks.Items.Add("Alarm " + i);
            checks.ItemCheck += (s, e) => checks.BeginInvoke(new Action(() => Changed("checkedList", string.Join("|", checks.CheckedItems.Cast<object>()))));
            Row(page, ref top, "Checked list", checks, 200, 90);
            var domain = new DomainUpDown { Name = "domainUpDown" };
            domain.Items.AddRange(new object[] { "High", "Medium", "Low" });
            domain.SelectedIndex = 2;
            domain.SelectedItemChanged += (s, e) => Changed("domainUpDown", domain.SelectedItem);
            Row(page, ref top, "Domain up-down", domain, 120);
            var dec = new NumericUpDown { Name = "decimalUpDown", DecimalPlaces = 2, Minimum = 0, Maximum = 1000, Value = 12.5m };
            dec.ValueChanged += (s, e) => Changed("decimalUpDown", dec.Value);
            Row(page, ref top, "Decimal up-down", dec, 120);
            var track = new TrackBar { Name = "trackBar", Minimum = 0, Maximum = 100, Value = 30, TickFrequency = 10 };
            track.ValueChanged += (s, e) => Changed("trackBar", track.Value);
            Row(page, ref top, "Track bar", track, 260, 45);
            var progress = new ProgressBar { Name = "progressBar", Value = 65 };
            Row(page, ref top, "Progress", progress, 260);
            // What the app reads when it next looks: a spin box takes typed text on that read (or when focus
            // leaves it), as with a person's typing.
            var log = new Button { Name = "logValues", Text = "Log values" };
            log.Click += (s, e) => Fixture.Log("values decimalUpDown=" + dec.Value.ToString(CultureInfo.InvariantCulture) + " domainUpDown=" + domain.Text);
            Row(page, ref top, "Check", log, 120, named: false);
            return page;
        }

        private static TabPage DatesPage()
        {
            var page = Page("Dates", "datesPage");
            var top = 12;
            DateTimePicker Picker(string name, DateTimePickerFormat format, string? custom = null)
            {
                var p = new DateTimePicker { Name = name, Format = format, Value = Start };
                if (custom != null) p.CustomFormat = custom;
                p.ValueChanged += (s, e) => Changed(name, p.Checked ? p.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : "unchecked");
                return p;
            }
            Row(page, ref top, "Short date", Picker("shortDate", DateTimePickerFormat.Short), 160);
            Row(page, ref top, "Long date", Picker("longDate", DateTimePickerFormat.Long), 260);
            var time = Picker("timeOnly", DateTimePickerFormat.Time);
            time.ShowUpDown = true;
            Row(page, ref top, "Time only", time, 120);
            Row(page, ref top, "Custom", Picker("customDate", DateTimePickerFormat.Custom, "dd.MM.yyyy HH:mm"), 160);
            var optional = Picker("optionalDate", DateTimePickerFormat.Short);
            optional.ShowCheckBox = true;
            optional.Checked = false;
            Row(page, ref top, "Optional date", optional, 160);
            var calendar = new MonthCalendar { Name = "calendar", MaxSelectionCount = 1 };
            calendar.SetDate(Start);
            calendar.DateChanged += (s, e) => Changed("calendar", calendar.SelectionStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            calendar.AccessibleName = "Calendar";
            calendar.Location = new Point(170, top);
            page.Controls.Add(new Label { Text = "Calendar", Left = 12, Top = top + 4, Width = 150 });
            page.Controls.Add(calendar);
            return page;
        }

        private static TabPage ListsPage()
        {
            var page = Page("Lists", "listsPage");
            var details = new ListView { Name = "detailsView", AccessibleName = "Cameras", View = View.Details, FullRowSelect = true, CheckBoxes = true, Left = 12, Top = 12, Width = 520, Height = 260 };
            details.Columns.Add("Serial", 120);
            details.Columns.Add("Model", 120);
            details.Columns.Add("Status", 120);
            var usb = new ListViewGroup("usb", "USB");
            var eth = new ListViewGroup("eth", "Ethernet");
            details.Groups.Add(usb);
            details.Groups.Add(eth);
            details.BeginUpdate();
            for (var i = 1; i <= 200; i++)
            {
                var item = new ListViewItem(new[] { "Camera " + i.ToString("D3", CultureInfo.InvariantCulture), i % 3 == 0 ? "Model B" : "Model A", i % 2 == 0 ? "connected" : "offline" }, i % 4 == 0 ? eth : usb);
                details.Items.Add(item);
            }
            details.EndUpdate();
            details.ItemSelectionChanged += (s, e) => { if (e.IsSelected) Changed("detailsView", e.Item.Text); };
            details.ItemChecked += (s, e) => Changed("detailsView.checked", e.Item.Text + "=" + e.Item.Checked);

            var icons = new ListView { Name = "iconView", AccessibleName = "Icons", View = View.LargeIcon, Left = 545, Top = 12, Width = 520, Height = 260 };
            for (var i = 1; i <= 30; i++) icons.Items.Add("Icon " + i.ToString("D2", CultureInfo.InvariantCulture));
            icons.ItemSelectionChanged += (s, e) => { if (e.IsSelected) Changed("iconView", e.Item.Text); };

            var virt = new ListView { Name = "virtualView", AccessibleName = "Virtual rows", View = View.Details, VirtualMode = true, VirtualListSize = 100000, FullRowSelect = true, Left = 12, Top = 285, Width = 520, Height = 300 };
            virt.Columns.Add("Row", 160);
            virt.Columns.Add("Value", 120);
            virt.RetrieveVirtualItem += (s, e) => e.Item = new ListViewItem(new[] { "Row " + (e.ItemIndex + 1).ToString("D6", CultureInfo.InvariantCulture), ((e.ItemIndex * 7) % 1000).ToString(CultureInfo.InvariantCulture) });
            virt.SelectedIndexChanged += (s, e) => { if (virt.SelectedIndices.Count > 0) Changed("virtualView", "Row " + (virt.SelectedIndices[0] + 1).ToString("D6", CultureInfo.InvariantCulture)); };

            var tree = new TreeView { Name = "checkTree", AccessibleName = "Channels", CheckBoxes = true, Left = 545, Top = 285, Width = 520, Height = 300 };
            var sensors = tree.Nodes.Add("sensors", "Sensors");
            sensors.Nodes.Add("Sensor A");
            sensors.Nodes.Add("Sensor B");
            var lazy = tree.Nodes.Add("lazy", "Lazy group");
            lazy.Nodes.Add("(loading)");
            var chain = tree.Nodes.Add("Level 1");
            for (var d = 2; d <= 5; d++) chain = chain.Nodes.Add("Level " + d);
            tree.BeforeExpand += (s, e) =>
            {
                if (e.Node.Name != "lazy" || e.Node.Nodes.Count != 1 || e.Node.Nodes[0].Text != "(loading)") return;
                e.Node.Nodes.Clear();
                for (var i = 1; i <= 3; i++) e.Node.Nodes.Add("Lazy item " + i);
                Fixture.Log("tree loaded lazy");
            };
            tree.AfterSelect += (s, e) => Changed("checkTree", e.Node.FullPath);
            tree.AfterCheck += (s, e) => Changed("checkTree.checked", e.Node.Text + "=" + e.Node.Checked);
            page.Controls.AddRange(new Control[] { details, icons, virt, tree });
            return page;
        }

        private static TabPage GridPage()
        {
            var page = Page("Grid", "gridPage");
            var grid = new DataGridView { Name = "grid", AccessibleName = "Items", Dock = DockStyle.Fill, AllowUserToAddRows = false, RowHeadersWidth = 30 };
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Name" });
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Enabled", HeaderText = "Enabled" });
            var mode = new DataGridViewComboBoxColumn { Name = "Mode", HeaderText = "Mode" };
            mode.Items.AddRange("Auto", "Manual", "Off");
            grid.Columns.Add(mode);
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value", HeaderText = "Value" });
            grid.Columns.Add(new DataGridViewButtonColumn { Name = "Action", HeaderText = "Action", Text = "Run", UseColumnTextForButtonValue = true });
            for (var i = 1; i <= 500; i++)
                grid.Rows.Add("Item " + i.ToString("D3", CultureInfo.InvariantCulture), i % 2 == 0, "Auto", (i * 10).ToString(CultureInfo.InvariantCulture));
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty && !(grid.CurrentCell is DataGridViewTextBoxCell)) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += (s, e) => { if (e.RowIndex >= 0) Changed("grid[" + grid.Rows[e.RowIndex].Cells[0].Value + "," + grid.Columns[e.ColumnIndex].Name + "]", grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value); };
            grid.CellContentClick += (s, e) => { if (e.RowIndex >= 0 && grid.Columns[e.ColumnIndex].Name == "Action") Fixture.Log("grid run " + grid.Rows[e.RowIndex].Cells[0].Value); };
            grid.Sorted += (s, e) => Changed("grid.sort", grid.SortedColumn?.Name + " " + grid.SortOrder);
            page.Controls.Add(grid);
            return page;
        }

        /// <summary>What the property grid edits.</summary>
        public sealed class CameraSettings
        {
            public enum Modes { Auto, Manual, Off }

            [Category("Camera")] public string Name { get; set; } = "Model A";
            [Category("Camera")] public double Emissivity { get; set; } = 0.95;
            [Category("Camera")] public bool Enabled { get; set; } = true;
            [Category("Camera")] public Modes Mode { get; set; } = Modes.Auto;
            [Category("Look")] public Color Color { get; set; } = Color.Red;
            [Category("Look")] public DateTime Started { get; set; } = Start;
        }

        private static TabPage PropertiesPage()
        {
            var page = Page("Properties", "propertiesPage");
            var grid = new PropertyGrid { Name = "properties", AccessibleName = "Properties", Dock = DockStyle.Fill, SelectedObject = new CameraSettings() };
            grid.PropertyValueChanged += (s, e) => Changed("prop." + e.ChangedItem.Label, e.ChangedItem.Value);
            page.Controls.Add(grid);
            return page;
        }

        private static TabPage ScrollPage()
        {
            var page = Page("Scrolling", "scrollPage");
            var panel = new Panel { Name = "scrollPanel", AccessibleName = "Scrolling panel", AutoScroll = true, Left = 12, Top = 12, Width = 420, Height = 220, BorderStyle = BorderStyle.FixedSingle };
            for (var i = 1; i <= 59; i++)
            {
                var n = i;
                var b = new Button { Name = "scrollButton" + i.ToString("D2", CultureInfo.InvariantCulture), Text = "Button " + i.ToString("D2", CultureInfo.InvariantCulture), Left = 8, Top = 8 + (i - 1) * 32, Width = 160 };
                b.Click += (s, e) => Fixture.Log("scroll button " + n);
                panel.Controls.Add(b);
            }
            var far = new Button { Name = "farButton", Text = "Far button", Left = 8, Top = 8 + 59 * 32, Width = 160 };
            far.Click += (s, e) => Fixture.Log("far button");
            panel.Controls.Add(far);
            panel.Scroll += (s, e) => Changed("scrollPanel", panel.VerticalScroll.Value);
            page.Controls.Add(panel);
            return page;
        }

        private static TabPage OddPage()
        {
            var page = Page("Odd", "oddPage");
            var top = 12;
            var owner = new ListBox { Name = "ownerDrawnList", DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 20 };
            owner.Items.AddRange(new object[] { "Red", "Green", "Blue" });
            owner.DrawItem += (s, e) =>
            {
                e.DrawBackground();
                if (e.Index >= 0) TextRenderer.DrawText(e.Graphics, owner.Items[e.Index].ToString(), e.Font, e.Bounds, e.ForeColor, TextFormatFlags.Left);
                e.DrawFocusRectangle();
            };
            owner.SelectedIndexChanged += (s, e) => Changed("ownerDrawnList", owner.SelectedItem);
            Row(page, ref top, "Owner-drawn list", owner, 160, 70);
            Row(page, ref top, "Painted buttons", new PaintedButtons { Name = "paintedButtons" }, 300, 32);
            Row(page, ref top, "Virtual buttons", new VirtualButtons { Name = "virtualButtons" }, 300, 32);
            var icon = new Button { Name = "iconButton", Width = 40, Height = 32, Image = IconBitmap() };
            icon.AccessibleName = null;
            icon.Click += (s, e) => Fixture.Log("icon button");
            page.Controls.Add(new Label { Text = "Icon-only button", Left = 12, Top = top + 4, Width = 150 });
            icon.Location = new Point(170, top);
            page.Controls.Add(icon);
            top += 40;
            var left = new Button { Name = "applyLeft", Text = "Apply" };
            left.Click += (s, e) => Fixture.Log("apply left");
            var right = new Button { Name = "applyRight", Text = "Apply" };
            right.Click += (s, e) => Fixture.Log("apply right");
            Row(page, ref top, "Duplicate (left)", left, 100, named: false);
            Row(page, ref top, "Duplicate (right)", right, 100, named: false);
            var disabled = new Button { Name = "disabledButton", Text = "Disabled action", Enabled = false };
            disabled.Click += (s, e) => Fixture.Log("disabled clicked");
            Row(page, ref top, "Disabled", disabled, 160, named: false);
            var hidden = new Button { Name = "hiddenButton", Text = "Hidden action", Visible = false };
            Row(page, ref top, "Hidden", hidden, 160, named: false);
            var mnemonic = new Button { Name = "mnemonicButton", Text = "&Save settings" };
            mnemonic.Click += (s, e) => Fixture.Log("save settings");
            Row(page, ref top, "Mnemonic", mnemonic, 160, named: false);
            return page;
        }

        private static Bitmap IconBitmap()
        {
            var bmp = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.FillEllipse(Brushes.SteelBlue, 1, 1, 14, 14);
            }
            return bmp;
        }

        private TabPage WindowsPage()
        {
            var page = Page("Windows", "windowsPage");
            var top = 12;
            Button Opener(string text, string name, Action open)
            {
                var b = new Button { Name = name, Text = text };
                b.Click += (s, e) => open();
                return b;
            }
            Row(page, ref top, "Modeless", Opener("Open tool window", "openModeless", OpenModeless), 200);
            Row(page, ref top, "MDI", Opener("Open documents", "openMdi", OpenMdi), 200);
            Row(page, ref top, "Message box", Opener("Ask a question", "openMessageBox", () =>
            {
                var r = MessageBox.Show(this, "Discard the changes?", "UIA Fixture", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                Changed("messageBox", r);
            }), 200);
            Row(page, ref top, "Color dialog", Opener("Choose color", "openColor", () =>
            {
                using (var d = new ColorDialog { Color = Color.Red, FullOpen = true })
                    Changed("color", d.ShowDialog(this) == DialogResult.OK ? ColorTranslator.ToHtml(d.Color) : "canceled");
            }), 200);
            Row(page, ref top, "Font dialog", Opener("Choose font", "openFont", () =>
            {
                using (var d = new FontDialog { Font = new Font("Segoe UI", 10f) })
                    Changed("font", d.ShowDialog(this) == DialogResult.OK ? d.Font.Name + " " + d.Font.SizeInPoints.ToString(CultureInfo.InvariantCulture) : "canceled");
            }), 200);
            var target = new Panel { Name = "contextTarget", AccessibleName = "Context menu target", BorderStyle = BorderStyle.FixedSingle, BackColor = Color.WhiteSmoke };
            var menu = new ContextMenuStrip { Name = "contextMenu" };
            menu.Items.Add(Item("Copy value", "contextCopy"));
            menu.Items.Add(Item("Reset", "contextReset"));
            target.ContextMenuStrip = menu;
            Row(page, ref top, "Context menu", target, 200, 60);
            return page;
        }

        private void OpenModeless()
        {
            var w = new Form { Text = "Tool window", Name = "toolWindow", ClientSize = new Size(300, 120), StartPosition = FormStartPosition.Manual, Location = new Point(Left + 120, Top + 120), ShowInTaskbar = false };
            var box = new TextBox { Name = "toolNote", AccessibleName = "Note", Left = 12, Top = 12, Width = 270 };
            box.TextChanged += (s, e) => Changed("toolNote", box.Text);
            var close = new Button { Name = "toolClose", Text = "Close", Left = 200, Top = 70, Width = 80 };
            close.Click += (s, e) => w.Close();
            w.Controls.AddRange(new Control[] { box, close });
            w.FormClosed += (s, e) => Fixture.Log("tool window closed");
            w.Show(this);
            Fixture.Log("tool window open");
        }

        private void OpenMdi()
        {
            var host = new Form { Text = "Documents", Name = "mdiHost", IsMdiContainer = true, ClientSize = new Size(600, 400), StartPosition = FormStartPosition.Manual, Location = new Point(Left + 80, Top + 80), ShowInTaskbar = false };
            for (var i = 1; i <= 2; i++)
            {
                var n = i;
                var child = new Form { Text = "Document " + i, Name = "document" + i, MdiParent = host, ClientSize = new Size(260, 120) };
                var box = new TextBox { Name = "documentText" + i, AccessibleName = "Document text", Dock = DockStyle.Fill, Multiline = true, Text = "Document " + i };
                box.TextChanged += (s, e) => Changed("document" + n, box.Text);
                child.Controls.Add(box);
                child.Activated += (s, e) => Changed("mdiActive", child.Text);
                child.Show();
            }
            host.Show(this);
            Fixture.Log("mdi open");
        }
    }

    /// <summary>Three buttons painted on one control, with no accessibility of their own: UIA sees one pane.</summary>
    internal sealed class PaintedButtons : Control
    {
        private static readonly string[] Labels = { "One", "Two", "Three" };

        public PaintedButtons()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        private Rectangle Box(int i) => new Rectangle(i * (Width / 3) + 2, 2, Width / 3 - 4, Height - 4);

        protected override void OnPaint(PaintEventArgs e)
        {
            for (var i = 0; i < Labels.Length; i++)
            {
                var r = Box(i);
                e.Graphics.FillRectangle(SystemBrushes.Control, r);
                e.Graphics.DrawRectangle(SystemPens.ControlDark, r);
                TextRenderer.DrawText(e.Graphics, Labels[i], Font, r, ForeColor);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            for (var i = 0; i < Labels.Length; i++)
                if (Box(i).Contains(e.Location)) Fixture.Log("painted " + Labels[i]);
        }
    }

    /// <summary>A control whose accessible object reports three pressable children without windows of their own.</summary>
    internal sealed class VirtualButtons : Control
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Owner(this);

        private sealed class Owner : ControlAccessibleObject
        {
            private readonly Child[] _children;

            public Owner(VirtualButtons owner) : base(owner)
            {
                _children = Enumerable.Range(1, 3).Select(i => new Child(this, i)).ToArray();
            }

            public override AccessibleRole Role => AccessibleRole.Grouping;
            public override int GetChildCount() => _children.Length;
            public override AccessibleObject GetChild(int index) => _children[index];

            private sealed class Child : AccessibleObject
            {
                private readonly Owner _parent;
                private readonly int _n;

                public Child(Owner parent, int n)
                {
                    _parent = parent;
                    _n = n;
                }

                public override string Name { get => "Virtual " + _n; set { } }
                public override AccessibleRole Role => AccessibleRole.PushButton;
                public override AccessibleObject Parent => _parent;
                public override string DefaultAction => "Press";
                public override AccessibleStates State => AccessibleStates.Focusable;

                public override Rectangle Bounds
                {
                    get
                    {
                        var b = _parent.Bounds;
                        var w = b.Width / 3;
                        return new Rectangle(b.X + (_n - 1) * w, b.Y, w, b.Height);
                    }
                }

                public override void DoDefaultAction() => Fixture.Log("virtual " + _n);
            }
        }
    }
}
