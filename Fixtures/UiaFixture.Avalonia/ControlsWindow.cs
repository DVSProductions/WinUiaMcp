using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace UiaFixture
{
    /// <summary>
    /// The "controls" scenario: every kind of element, one tab page per family, each with a fixed automation
    /// id, a name, a fixed starting value and a log line "changed &lt;id&gt;=&lt;value&gt;" for every change, so a
    /// scenario can check what reached the app. Where Avalonia has no such control, the nearest Avalonia
    /// equivalent carries the contract's id and log line (see README.md).
    /// </summary>
    internal sealed class ControlsWindow : FixtureWindow
    {
        private static readonly DateTime Start = new DateTime(2026, 6, 15, 8, 30, 0);
        private readonly TextBlock _status = new TextBlock { Text = "Ready", VerticalAlignment = VerticalAlignment.Center }.Id("statusText");

        public ControlsWindow()
        {
            Title = "UIA Fixture: controls (" + Fixture.Framework + ")";
            PlaceAt(40, 40, 1100, 760);

            var tabs = new TabControl().Id("kinds");
            tabs.ItemsSource = new List<TabItem>
            {
                Page("Text", "textPage", TextPage()),
                Page("Choices", "choicesPage", ChoicesPage()),
                Page("Dates", "datesPage", DatesPage()),
                Page("Lists", "listsPage", ListsPage()),
                Page("Grid", "gridPage", GridPage(), scroll: false),
                Page("Properties", "propertiesPage", PropertiesPage()),
                Page("Scrolling", "scrollPage", ScrollPage()),
                Page("Odd", "oddPage", OddPage()),
                Page("Windows", "windowsPage", WindowsPage()),
            };
            tabs.SelectedIndex = 0;
            tabs.SelectionChanged += (s, e) =>
            {
                if (ReferenceEquals(e.Source, tabs)) Fixture.Changed("kinds", (tabs.SelectedItem as TabItem)?.Header);
            };

            var progress = new ProgressBar { Minimum = 0, Maximum = 100, Value = 40, Width = 120, VerticalAlignment = VerticalAlignment.Center }.Id("statusProgress");
            var statusBar = new DockPanel { Height = 26, Margin = new Thickness(6, 0) }.Id("statusBar").As(AutomationControlType.StatusBar);
            DockPanel.SetDock(progress, Dock.Right);
            statusBar.Children.Add(progress);
            statusBar.Children.Add(_status);

            var menu = MainMenu();
            var tools = Tools();
            var root = new DockPanel();
            DockPanel.SetDock(menu, Dock.Top);
            DockPanel.SetDock(tools, Dock.Top);
            DockPanel.SetDock(statusBar, Dock.Bottom);
            root.Children.Add(menu);
            root.Children.Add(tools);
            root.Children.Add(statusBar);
            root.Children.Add(tabs);
            Content = root;
        }

        private void Status(string text)
        {
            _status.Text = text;
            Fixture.Changed("statusText", text);
        }

        // ------------------------------------------------------------------ bars

        /// <summary>A menu item that logs "menu &lt;id&gt;" when it itself is clicked (Click bubbles to the parent items).</summary>
        private static MenuItem Item(string header, string id, Action? also = null)
        {
            var item = new MenuItem { Header = header }.Id(id);
            item.Click += (s, e) =>
            {
                if (!ReferenceEquals(e.Source, item)) return;
                Fixture.Log("menu " + id);
                also?.Invoke();
            };
            return item;
        }

        private Menu MainMenu()
        {
            var file = new MenuItem { Header = "_File" }.Id("fileMenu");
            file.Items.Add(Item("_New", "menuNew", () => Status("New project")));
            file.Items.Add(Item("_Open project...", "menuOpen", OpenProjectDialog));
            var recent = new MenuItem { Header = "_Recent" }.Id("menuRecent");
            recent.Items.Add(Item("project-a.cfg", "recentA"));
            recent.Items.Add(Item("project-b.cfg", "recentB"));
            file.Items.Add(recent);
            file.Items.Add(new Separator());
            file.Items.Add(Item("E_xit", "menuExit"));

            var view = new MenuItem { Header = "_View" }.Id("viewMenu");
            var grid = new MenuItem { Header = "Show _grid", ToggleType = MenuItemToggleType.CheckBox }.Id("menuGrid");
            grid.PropertyChanged += (s, e) =>
            {
                if (e.Property == MenuItem.IsCheckedProperty) Fixture.Changed("menuGrid", grid.IsChecked);
            };
            view.Items.Add(grid);
            var zoom = new MenuItem { Header = "_Zoom" }.Id("menuZoom");
            foreach (var z in new[] { "50 %", "100 %", "200 %" })
            {
                var text = z;
                var item = new MenuItem { Header = text }.Id("zoom" + text.Replace(" %", ""));
                item.Click += (s, e) => { if (ReferenceEquals(e.Source, item)) Fixture.Changed("zoom", text); };
                zoom.Items.Add(item);
            }
            view.Items.Add(zoom);

            var menu = new Menu().Id("mainMenu");
            menu.Items.Add(file);
            menu.Items.Add(view);
            return menu;
        }

        private async void OpenProjectDialog()
        {
            var d = new FixtureWindow { Title = "Open project" };
            d.AsDialog(340, 130);
            var box = new TextBox { Text = "default.cfg", Width = 300 }.Id("projectName", "Project name");
            var ok = new Button { Content = "OK", Width = 80, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center }.Id("projectOk");
            var cancel = new Button { Content = "Cancel", Width = 80, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center }.Id("projectCancel");
            ok.Click += (s, e) => d.Close(true);
            cancel.Click += (s, e) => d.Close(false);
            var buttons = Ui.Horizontal(8, ok, cancel);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            var body = Ui.Vertical(16, box, buttons);
            body.Margin = new Thickness(12);
            d.Content = body;
            var r = await d.ShowDialog<bool>(this);
            Fixture.Changed("openProject", r ? box.Text : "canceled");
        }

        private Control Tools()
        {
            var refresh = Ui.Button("Refresh", "toolRefresh", () => Status("Refreshed"));
            var pin = new ToggleButton { Content = "Pin" }.Id("toolPin");
            pin.IsCheckedChanged += (s, e) => Fixture.Changed("toolPin", pin.IsChecked == true);
            var export = new DropDownButton { Content = "Export" }.Id("toolExport");
            var exportMenu = new MenuFlyout();
            exportMenu.Items.Add(Item("CSV", "exportCsv"));
            exportMenu.Items.Add(Item("TIFF", "exportTiff"));
            export.Flyout = exportMenu;
            var record = new SplitButton { Content = "Record" }.Id("toolRecord");
            record.Click += (s, e) => Fixture.Log("tool record");
            var recordMenu = new MenuFlyout();
            recordMenu.Items.Add(Item("Record 10 s", "record10"));
            recordMenu.Items.Add(Item("Record 60 s", "record60"));
            record.Flyout = recordMenu;
            var palette = new ComboBox { ItemsSource = new[] { "Iron", "Rainbow", "Gray" }, SelectedIndex = 0, Width = 120 }.Id("toolPalette", "Palette");
            palette.SelectionChanged += (s, e) => { if (ReferenceEquals(e.Source, palette)) Fixture.Changed("toolPalette", palette.SelectedItem); };
            var search = new TextBox { Width = 160 }.Id("toolSearch", "Search");
            search.OnTextChange(t => Fixture.Changed("toolSearch", t));
            Control Gap() => new Border { Width = 1, Height = 24, Background = Brushes.LightGray, Margin = new Thickness(4, 0) };
            var tools = Ui.Horizontal(4, refresh, pin, Gap(), export, record, Gap(), palette, search).Id("mainTools").As(AutomationControlType.ToolBar);
            tools.Margin = new Thickness(4);
            return tools;
        }

        // ------------------------------------------------------------------ pages

        /// <summary>A tab whose page is a pane named by its title (a scrolling one unless the page fills itself).</summary>
        private static TabItem Page(string title, string id, Control content, bool scroll = true)
        {
            Control page = scroll
                ? new ScrollViewer { Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto }
                : new Border { Child = content }.As(AutomationControlType.Pane);
            page.Id(id, title);
            return new TabItem { Header = title, Content = page };
        }

        private static StackPanel Column()
        {
            var p = Ui.Vertical(8);
            p.Margin = new Thickness(12);
            return p;
        }

        /// <summary>A label and a control in one row; the control gets the label as its name unless
        /// <paramref name="named"/> is false (then UIA names it from its own content, or not at all).</summary>
        private static void Row(StackPanel page, string label, Control c, double width = 260, double height = double.NaN, bool named = true)
        {
            if (named && string.IsNullOrEmpty(AutomationProperties.GetName(c))) AutomationProperties.SetName(c, label);
            c.Width = width;
            if (!double.IsNaN(height)) c.Height = height;
            c.HorizontalAlignment = HorizontalAlignment.Left;
            page.Children.Add(Ui.Horizontal(8, new TextBlock { Text = label, Width = 150, VerticalAlignment = VerticalAlignment.Center }, c));
        }

        private static string Lines(string? text) => (text ?? "").Replace("\r\n", "|").Replace('\n', '|').Replace('\r', '|');

        private static Control TextPage()
        {
            var page = Column();
            var single = new TextBox { Text = "Model A" }.Id("singleLine");
            single.OnTextChange(t => Fixture.Changed("singleLine", t));
            Row(page, "Single line", single);
            var multi = new TextBox { Text = "line 1\nline 2\nline 3", AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap }.Id("multiLine");
            multi.OnTextChange(t => Fixture.Changed("multiLine", Lines(t)));
            Row(page, "Multi line", multi, height: 70);
            var masked = new MaskedTextBox { Mask = @"00\.00\.0000", Text = "15.06.2026" }.Id("maskedDate");
            masked.OnTextChange(t => Fixture.Changed("maskedDate", t));
            Row(page, "Masked date", masked, 120);
            // Avalonia has no editable rich text box (FlowDocument editing is in the commercial Accelerate packages):
            // the nearest is a selectable text block with a bold run, read-only. Its UIA name is its text.
            var rich = new SelectableTextBlock { VerticalAlignment = VerticalAlignment.Center }.Id("richText");
            rich.Inlines = new InlineCollection { new Run("Plain and "), new Run("bold") { FontWeight = FontWeight.Bold }, new Run(" text.") };
            Row(page, "Rich text", rich, named: false);
            var password = new TextBox { Text = "secret", PasswordChar = '*' }.Id("password");
            password.OnTextChange(t => Fixture.Changed("password", "length " + (t ?? "").Length));
            Row(page, "Password", password, 160);
            var readOnly = new TextBox { Text = "fixed value", IsReadOnly = true }.Id("readOnly");
            Row(page, "Read only", readOnly, 160);
            var link = new HyperlinkButton { Content = "Open the manual" }.Id("manualLink");
            link.Click += (s, e) => Fixture.Log("link manual");
            Row(page, "Link", link, 160, named: false);
            // No name of its own: UIA has to take it from the label (Avalonia: Label.Target and AutomationProperties.LabeledBy).
            var serial = new TextBox { Width = 160, HorizontalAlignment = HorizontalAlignment.Left }.Id("serialNumber");
            var serialLabel = new Label { Content = "_Serial number:", Target = serial, Width = 150, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(0) };
            AutomationProperties.SetLabeledBy(serial, serialLabel);
            serial.OnTextChange(t => Fixture.Changed("serialNumber", t));
            page.Children.Add(Ui.Horizontal(8, serialLabel, serial));
            return page;
        }

        private static Control ChoicesPage()
        {
            // Two columns, so that every list is in view: an Avalonia list realizes (and shows UIA) only the
            // items in its viewport, and none at all while the list itself is scrolled out of view.
            var page = Column();
            var lists = Column();
            var three = new CheckBox { Content = "Use reference", IsThreeState = true, IsChecked = false }.Id("threeState");
            three.IsCheckedChanged += (s, e) => Fixture.Changed("threeState", three.IsChecked switch { true => "Checked", false => "Unchecked", _ => "Indeterminate" });
            Row(page, "Three-state", three);

            var radios = Ui.Horizontal(10);
            foreach (var u in new[] { "Celsius", "Fahrenheit", "Kelvin" })
            {
                var text = u;
                var rb = new RadioButton { Content = u, GroupName = "unit", IsChecked = u == "Celsius", Width = 100 }.Id("unit" + u);
                rb.IsCheckedChanged += (s, e) => { if (rb.IsChecked == true) Fixture.Changed("unit", text); };
                radios.Children.Add(rb);
            }
            var unit = new GroupBox { Header = "Unit", Content = radios }.Id("unitGroup");
            Row(page, "Unit", unit, 340);

            var editable = new ComboBox { IsEditable = true, ItemsSource = new[] { "Model A", "Model B", "Model C" }, Text = "Model A" }.Id("editableCombo");
            var editableText = editable.Text;
            editable.PropertyChanged += (s, e) =>
            {
                if (e.Property != ComboBox.TextProperty || editable.Text == editableText) return;
                editableText = editable.Text;
                Fixture.Changed("editableCombo", editableText);
            };
            Row(page, "Editable combo", editable, 200);
            var list = new ComboBox { ItemsSource = new[] { "Low", "Medium", "High" }, SelectedIndex = 1 }.Id("listCombo");
            list.SelectionChanged += (s, e) => { if (ReferenceEquals(e.Source, list)) Fixture.Changed("listCombo", list.SelectedItem); };
            Row(page, "List combo", list, 200);
            // Avalonia has no always-open ("simple") combo box: the nearest is a list box.
            var simple = new ListBox { ItemsSource = new[] { "Alpha", "Beta", "Gamma" } }.Id("simpleCombo");
            simple.SelectionChanged += (s, e) => { if (ReferenceEquals(e.Source, simple)) Fixture.Changed("simpleCombo", simple.SelectedItem); };
            Row(page, "Simple combo", simple, 200, 130);
            var channels = Enumerable.Range(1, 8).Select(i => "Channel " + i).ToList();
            var multi = new ListBox { ItemsSource = channels, SelectionMode = SelectionMode.Multiple }.Id("multiList");
            multi.SelectionChanged += (s, e) =>
            {
                if (!ReferenceEquals(e.Source, multi)) return;
                var selected = multi.SelectedItems?.Cast<string>().OrderBy(channels.IndexOf) ?? Enumerable.Empty<string>();
                Fixture.Changed("multiList", string.Join("|", selected));
            };
            // Tall enough for all eight items.
            Row(lists, "Multi-select list", multi, 200, 330);
            // A checked list box in Avalonia: a list whose items are check boxes.
            var checks = new ListBox().Id("checkedList");
            var boxes = new List<CheckBox>();
            for (var i = 1; i <= 5; i++)
            {
                var cb = new CheckBox { Content = "Alarm " + i };
                cb.IsCheckedChanged += (s, e) => Fixture.Changed("checkedList", string.Join("|", boxes.Where(b => b.IsChecked == true).Select(b => (string)b.Content!)));
                boxes.Add(cb);
                checks.Items.Add(cb);
            }
            Row(lists, "Checked list", checks, 200, 220);

            // A spin box of words: Avalonia's ButtonSpinner around an edit (the nearest to a DomainUpDown).
            var words = new[] { "High", "Medium", "Low" };
            var domainText = new TextBox { Text = "Low", BorderThickness = new Thickness(0), MinWidth = 60 };
            var domain = new ButtonSpinner { Content = domainText, AllowSpin = true }.Id("domainUpDown").As(AutomationControlType.Spinner);
            var domainItem = "Low";
            domainText.TextChanged += (s, e) =>
            {
                var t = domainText.Text;
                if (t is null || !words.Contains(t) || t == domainItem) return;
                domainItem = t;
                Fixture.Changed("domainUpDown", t);
            };
            domain.Spin += (s, e) =>
            {
                var i = Array.IndexOf(words, domainItem);
                i = e.Direction == SpinDirection.Increase ? Math.Max(0, i - 1) : Math.Min(words.Length - 1, i + 1);
                domainText.Text = words[i];
            };
            Row(page, "Domain up-down", domain, 140);
            var dec = new NumericUpDown { Minimum = 0, Maximum = 1000, Value = 12.5m, Increment = 1, FormatString = "0.00" }.Id("decimalUpDown");
            dec.ValueChanged += (s, e) => Fixture.Changed("decimalUpDown", Fixture.Number(dec.Value));
            Row(page, "Decimal up-down", dec, 160);
            var track = new Slider { Minimum = 0, Maximum = 100, Value = 30, TickFrequency = 10, SmallChange = 1, LargeChange = 10, TickPlacement = TickPlacement.BottomRight }.Id("trackBar");
            track.ValueChanged += (s, e) => Fixture.Changed("trackBar", (int)Math.Round(track.Value));
            Row(page, "Track bar", track, 260);
            var progress = new ProgressBar { Minimum = 0, Maximum = 100, Value = 65 }.Id("progressBar");
            Row(page, "Progress", progress, 260);
            // What the app reads when it next looks.
            var log = new Button { Content = "Log values" }.Id("logValues");
            log.Click += (s, e) => Fixture.Log("values decimalUpDown=" + Fixture.Number(dec.Value) + " domainUpDown=" + domainText.Text);
            Row(page, "Check", log, 120, named: false);
            return Ui.Horizontal(16, page, lists);
        }

        private static Control DatesPage()
        {
            var page = Column();
            DateTimeField Picker(string id, CalendarDatePickerFormat format, string? custom = null)
            {
                var p = new DateTimeField(Start, custom, format).Id(id);
                p.ValueChanged += v => Fixture.Changed(id, Fixture.Stamp(v));
                return p;
            }
            Row(page, "Short date", Picker("shortDate", CalendarDatePickerFormat.Short), 180);
            Row(page, "Long date", Picker("longDate", CalendarDatePickerFormat.Long), 300);
            // Avalonia's time picker (a flyout with spinning lists) is the nearest to a time field with spin buttons.
            var time = new TimePicker { ClockIdentifier = "24HourClock", UseSeconds = true, SelectedTime = Start.TimeOfDay }.Id("timeOnly");
            time.SelectedTimeChanged += (s, e) => { if (time.SelectedTime is { } t) Fixture.Changed("timeOnly", Fixture.Stamp(Start.Date + t)); };
            Row(page, "Time only", time, 300);
            Row(page, "Custom", Picker("customDate", CalendarDatePickerFormat.Custom, "dd.MM.yyyy HH:mm"), 200);
            // Avalonia's pickers have no check box: the optional date is a check box (carrying the id) that
            // enables a date picker beside it.
            var optionalPicker = new DateTimeField(Start, null, CalendarDatePickerFormat.Short) { IsEnabled = false, Width = 180 }.Id("optionalDatePicker", "Optional date value");
            var optional = new CheckBox { IsChecked = false }.Id("optionalDate", "Optional date");
            optional.IsCheckedChanged += (s, e) =>
            {
                optionalPicker.IsEnabled = optional.IsChecked == true;
                Fixture.Changed("optionalDate", optional.IsChecked == true ? Fixture.Stamp(optionalPicker.Value) : "unchecked");
            };
            optionalPicker.ValueChanged += v => { if (optional.IsChecked == true) Fixture.Changed("optionalDate", Fixture.Stamp(v)); };
            page.Children.Add(Ui.Horizontal(8, new TextBlock { Text = "Optional date", Width = 150, VerticalAlignment = VerticalAlignment.Center }, optional, optionalPicker));
            var calendar = new Avalonia.Controls.Calendar { SelectionMode = CalendarSelectionMode.SingleDate, DisplayDate = Start, SelectedDate = Start, HorizontalAlignment = HorizontalAlignment.Left }.Id("calendar", "Calendar");
            calendar.SelectedDatesChanged += (s, e) =>
            {
                if (calendar.SelectedDate is { } d) Fixture.Changed("calendar", d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            };
            page.Children.Add(Ui.Horizontal(8, new TextBlock { Text = "Calendar", Width = 150 }, calendar));
            return page;
        }

        // ------------------------------------------------------------------ lists

        public sealed class Camera
        {
            public Camera(int i)
            {
                Serial = "Camera " + i.ToString("D3", CultureInfo.InvariantCulture);
                Model = i % 3 == 0 ? "Model B" : "Model A";
                Status = i % 2 == 0 ? "connected" : "offline";
                Group = i % 4 == 0 ? "Ethernet" : "USB";
            }

            public string Serial { get; }
            public string Model { get; }
            public string Status { get; }
            public string Group { get; }
            public bool Checked { get; set; }

            public override string ToString() => Serial;
        }

        /// <summary>A row of the virtual list, made when asked for.</summary>
        public sealed class VirtualRow
        {
            public VirtualRow(int index) { Index = index; }

            public int Index { get; }
            public string Row => "Row " + (Index + 1).ToString("D6", CultureInfo.InvariantCulture);
            public string Value => ((Index * 7) % 1000).ToString(CultureInfo.InvariantCulture);

            public override string ToString() => Row;
            public override bool Equals(object? obj) => obj is VirtualRow r && r.Index == Index;
            public override int GetHashCode() => Index;
        }

        /// <summary>100,000 rows made on demand: nothing is stored.</summary>
        private sealed class VirtualRows : IList, IReadOnlyList<VirtualRow>
        {
            public VirtualRows(int count) { Count = count; }

            public int Count { get; }
            public VirtualRow this[int index] => new VirtualRow(index);
            object? IList.this[int index] { get => this[index]; set => throw new NotSupportedException(); }
            public bool IsFixedSize => true;
            public bool IsReadOnly => true;
            public bool IsSynchronized => false;
            public object SyncRoot => this;
            public int Add(object? value) => throw new NotSupportedException();
            public void Clear() => throw new NotSupportedException();
            public bool Contains(object? value) => IndexOf(value) >= 0;
            public int IndexOf(object? value) => value is VirtualRow r && r.Index >= 0 && r.Index < Count ? r.Index : -1;
            public void Insert(int index, object? value) => throw new NotSupportedException();
            public void Remove(object? value) => throw new NotSupportedException();
            public void RemoveAt(int index) => throw new NotSupportedException();
            public void CopyTo(Array array, int index) { for (var i = 0; i < Count; i++) array.SetValue(this[i], index + i); }
            public IEnumerator<VirtualRow> GetEnumerator() { for (var i = 0; i < Count; i++) yield return this[i]; }
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private static Control ListsPage()
        {
            var cameras = Enumerable.Range(1, 200).Select(i => new Camera(i)).ToList();
            // A details list view: Avalonia 12's TableView (a list box with columns). It has no groups.
            var details = new TableView { ItemsSource = cameras, Width = 520, Height = 260 }.Id("detailsView", "Cameras");
            details.Columns.Add(new TableViewColumn
            {
                Header = "",
                Width = new GridLength(36),
                CellTemplate = new FuncDataTemplate<Camera>((c, _) =>
                {
                    var cb = new CheckBox { IsChecked = c?.Checked == true, MinWidth = 0 };
                    cb.IsCheckedChanged += (s, e) =>
                    {
                        if (c is null) return;
                        c.Checked = cb.IsChecked == true;
                        Fixture.Changed("detailsView.checked", c.Serial + "=" + c.Checked);
                    };
                    return cb;
                }),
            });
            details.Columns.Add(HugeWindow.Column<Camera>("Serial", c => c.Serial, 120));
            details.Columns.Add(HugeWindow.Column<Camera>("Model", c => c.Model, 120));
            details.Columns.Add(HugeWindow.Column<Camera>("Status", c => c.Status, 120));
            details.SelectionChanged += (s, e) => { if (ReferenceEquals(e.Source, details) && details.SelectedItem is Camera c) Fixture.Changed("detailsView", c.Serial); };

            var iconItems = Enumerable.Range(1, 30).Select(i => "Icon " + i.ToString("D2", CultureInfo.InvariantCulture)).ToList();
            var icons = new ListBox
            {
                ItemsSource = iconItems,
                Width = 520,
                Height = 260,
                ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel()),
                ItemTemplate = new FuncDataTemplate<string>((text, _) => Ui.Vertical(2,
                    new Ellipse { Width = 32, Height = 32, Fill = Brushes.SteelBlue, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = text, HorizontalAlignment = HorizontalAlignment.Center })),
            }.Id("iconView", "Icons");
            ScrollViewer.SetHorizontalScrollBarVisibility(icons, ScrollBarVisibility.Disabled);
            icons.SelectionChanged += (s, e) => { if (ReferenceEquals(e.Source, icons)) Fixture.Changed("iconView", icons.SelectedItem); };

            var virt = new TableView { ItemsSource = new VirtualRows(100000), Width = 520, Height = 300 }.Id("virtualView", "Virtual rows");
            virt.Columns.Add(HugeWindow.Column<VirtualRow>("Row", r => r.Row, 160));
            virt.Columns.Add(HugeWindow.Column<VirtualRow>("Value", r => r.Value, 120));
            virt.SelectionChanged += (s, e) => { if (ReferenceEquals(e.Source, virt) && virt.SelectedIndex >= 0) Fixture.Changed("virtualView", "Row " + (virt.SelectedIndex + 1).ToString("D6", CultureInfo.InvariantCulture)); };

            var tree = new TreeView { Width = 520, Height = 300 }.Id("checkTree", "Channels");
            TreeViewItem Node(string text)
            {
                var cb = new CheckBox { Content = text };
                cb.IsCheckedChanged += (s, e) => Fixture.Changed("checkTree.checked", text + "=" + (cb.IsChecked == true));
                return new TreeViewItem { Header = cb, Tag = text };
            }
            var sensors = Node("Sensors");
            sensors.Items.Add(Node("Sensor A"));
            sensors.Items.Add(Node("Sensor B"));
            var lazy = Node("Lazy group");
            lazy.Items.Add(Node("(loading)"));
            lazy.PropertyChanged += (s, e) =>
            {
                if (e.Property != TreeViewItem.IsExpandedProperty || !lazy.IsExpanded) return;
                if (lazy.Items.Count != 1 || (lazy.Items[0] as TreeViewItem)?.Tag as string != "(loading)") return;
                lazy.Items.Clear();
                for (var i = 1; i <= 3; i++) lazy.Items.Add(Node("Lazy item " + i));
                Fixture.Log("tree loaded lazy");
            };
            var chain = Node("Level 1");
            tree.Items.Add(sensors);
            tree.Items.Add(lazy);
            tree.Items.Add(chain);
            for (var d = 2; d <= 5; d++)
            {
                var next = Node("Level " + d);
                chain.Items.Add(next);
                chain = next;
            }
            tree.SelectionChanged += (s, e) =>
            {
                if (!ReferenceEquals(e.Source, tree) || tree.SelectedItem is not TreeViewItem item) return;
                var parts = new List<string>();
                for (StyledElement? n = item; n is TreeViewItem t; n = t.Parent) parts.Insert(0, (string)t.Tag!);
                Fixture.Changed("checkTree", string.Join("\\", parts));
            };

            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), Margin = new Thickness(12) };
            void Place(Control c, int row, int col)
            {
                c.Margin = new Thickness(0, 0, 12, 12);
                Grid.SetRow(c, row);
                Grid.SetColumn(c, col);
                grid.Children.Add(c);
            }
            Place(details, 0, 0);
            Place(icons, 0, 1);
            Place(virt, 1, 0);
            Place(tree, 1, 1);
            return grid;
        }

        // ------------------------------------------------------------------ grid and properties

        public sealed class GridItem : INotifyPropertyChanged
        {
            private bool _enabled;
            private string _mode = "Auto";
            private string _value;

            public GridItem(int i)
            {
                Name = "Item " + i.ToString("D3", CultureInfo.InvariantCulture);
                _enabled = i % 2 == 0;
                _value = (i * 10).ToString(CultureInfo.InvariantCulture);
            }

            public string Name { get; set; }
            public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
            public string Mode { get => _mode; set => Set(ref _mode, value); }
            public string Value { get => _value; set => Set(ref _value, value); }

            public event PropertyChangedEventHandler? PropertyChanged;

            /// <summary>A committed cell change logs "changed grid[&lt;row&gt;,&lt;column&gt;]=&lt;value&gt;".</summary>
            private void Set<T>(ref T field, T value, [CallerMemberName] string column = "")
            {
                if (EqualityComparer<T>.Default.Equals(field, value)) return;
                field = value;
                Fixture.Changed("grid[" + Name + "," + column + "]", value);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(column));
            }
        }

        private static Control GridPage()
        {
            var view = new DataGridCollectionView(Enumerable.Range(1, 500).Select(i => new GridItem(i)).ToList());
            var grid = new DataGrid { ItemsSource = view, AutoGenerateColumns = false, CanUserSortColumns = true, HeadersVisibility = DataGridHeadersVisibility.All }.Id("grid", "Items");
            grid.Columns.Add(new DataGridTextColumn { Header = "Name", Binding = new Binding("Name"), Width = new DataGridLength(140) });
            grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Enabled", Binding = new Binding("Enabled"), Width = new DataGridLength(90) });
            grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = "Mode",
                SortMemberPath = "Mode",
                Width = new DataGridLength(140),
                CellTemplate = new FuncDataTemplate<GridItem>((item, _) =>
                {
                    var combo = new ComboBox { ItemsSource = new[] { "Auto", "Manual", "Off" }, HorizontalAlignment = HorizontalAlignment.Stretch };
                    combo.Bind(SelectingItemsControl.SelectedItemProperty, new Binding("Mode") { Mode = BindingMode.TwoWay });
                    return combo;
                }),
            });
            grid.Columns.Add(new DataGridTextColumn { Header = "Value", Binding = new Binding("Value"), Width = new DataGridLength(120) });
            grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = "Action",
                Width = new DataGridLength(100),
                CellTemplate = new FuncDataTemplate<GridItem>((item, _) =>
                {
                    var run = new Button { Content = "Run" };
                    run.Click += (s, e) => { if (run.DataContext is GridItem g) Fixture.Log("grid run " + g.Name); };
                    return run;
                }),
            });
            grid.Sorting += (s, e) => Dispatcher.UIThread.Post(() =>
            {
                if (view.SortDescriptions.Count > 0)
                {
                    var sd = view.SortDescriptions[0];
                    Fixture.Changed("grid.sort", sd.PropertyPath + " " + (sd.Direction == ListSortDirection.Ascending ? "Ascending" : "Descending"));
                }
            }, DispatcherPriority.Background);
            return grid;
        }

        /// <summary>
        /// Avalonia has no property grid: the nearest is the form an Avalonia app builds for an object, one
        /// editor per property under its category, each editor named by its property. A change is committed
        /// as it is made (Avalonia's two-way bindings update the object on every change).
        /// </summary>
        private static Control PropertiesPage()
        {
            var page = Column();
            void Header(string text) => page.Children.Add(new TextBlock { Text = text, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 8, 0, 0) });
            void Prop(string name, Control editor)
            {
                editor.Id("prop" + name, name);
                editor.Width = 220;
                editor.HorizontalAlignment = HorizontalAlignment.Left;
                // The label is shown, not a separate UIA element: the editor carries the property's name.
                var label = new TextBlock { Text = name, Width = 150, VerticalAlignment = VerticalAlignment.Center };
                AutomationProperties.SetAccessibilityView(label, AccessibilityView.Raw);
                page.Children.Add(Ui.Horizontal(8, label, editor));
            }
            void Changed(string name, object? value) => Fixture.Changed("prop." + name, value);

            Header("Camera");
            var name = new TextBox { Text = "Model A" };
            name.OnTextChange(t => Changed("Name", t));
            Prop("Name", name);
            var emissivity = new TextBox { Text = 0.95.ToString(CultureInfo.CurrentCulture) };
            emissivity.OnTextChange(t =>
            {
                if (double.TryParse(t, NumberStyles.Float, CultureInfo.CurrentCulture, out var v)) Changed("Emissivity", v);
            });
            Prop("Emissivity", emissivity);
            var enabled = new CheckBox { IsChecked = true };
            enabled.IsCheckedChanged += (s, e) => Changed("Enabled", enabled.IsChecked == true);
            Prop("Enabled", enabled);
            var mode = new ComboBox { ItemsSource = new[] { "Auto", "Manual", "Off" }, SelectedIndex = 0 };
            mode.SelectionChanged += (s, e) => { if (ReferenceEquals(e.Source, mode)) Changed("Mode", mode.SelectedItem); };
            Prop("Mode", mode);
            Header("Look");
            var color = new TextBox { Text = "Red" };
            color.OnTextChange(t => Changed("Color", t));
            Prop("Color", color);
            var started = new TextBox { Text = Start.ToString("g", CultureInfo.CurrentCulture) };
            started.OnTextChange(text =>
            {
                if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var t)) Changed("Started", Fixture.Stamp(t));
            });
            Prop("Started", started);
            return page;
        }

        // ------------------------------------------------------------------ scrolling, odd ones

        private static Control ScrollPage()
        {
            var stack = Ui.Vertical(4);
            stack.Margin = new Thickness(8);
            for (var i = 1; i <= 59; i++)
            {
                var n = i;
                var b = new Button { Content = "Button " + i.ToString("D2", CultureInfo.InvariantCulture), Width = 160, Height = 28 }.Id("scrollButton" + i.ToString("D2", CultureInfo.InvariantCulture));
                b.Click += (s, e) => Fixture.Log("scroll button " + n);
                stack.Children.Add(b);
            }
            var far = new Button { Content = "Far button", Width = 160, Height = 28 }.Id("farButton");
            far.Click += (s, e) => Fixture.Log("far button");
            stack.Children.Add(far);
            var panel = new ScrollViewer { Content = stack, Width = 420, Height = 220, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }.Id("scrollPanel", "Scrolling panel");
            var last = 0;
            panel.ScrollChanged += (s, e) =>
            {
                var y = (int)Math.Round(panel.Offset.Y);
                if (y == last) return;
                last = y;
                Fixture.Changed("scrollPanel", y);
            };
            var border = new Border { Child = panel, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Margin = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            return border;
        }

        private static Control OddPage()
        {
            var page = Column();
            // Every Avalonia list item is drawn by its template: here a control that paints the text itself.
            var owner = new ListBox
            {
                ItemsSource = new[] { "Red", "Green", "Blue" },
                ItemTemplate = new FuncDataTemplate<string>((text, _) => new SwatchText { Label = text ?? "", Height = 20 }),
            }.Id("ownerDrawnList");
            owner.SelectionChanged += (s, e) => { if (ReferenceEquals(e.Source, owner)) Fixture.Changed("ownerDrawnList", owner.SelectedItem); };
            Row(page, "Owner-drawn list", owner, 160, 110);
            Row(page, "Painted buttons", new PaintedButtons().Id("paintedButtons").As(AutomationControlType.Pane), 300, 32);
            Row(page, "Virtual buttons", new VirtualButtons().Id("virtualButtons"), 300, 32);
            var icon = new Button { Content = new Ellipse { Width = 16, Height = 16, Fill = Brushes.SteelBlue }, Width = 40, Height = 32 }.Id("iconButton");
            icon.Click += (s, e) => Fixture.Log("icon button");
            page.Children.Add(Ui.Horizontal(8, new TextBlock { Text = "Icon-only button", Width = 150, VerticalAlignment = VerticalAlignment.Center }, icon));
            var left = new Button { Content = "Apply" }.Id("applyLeft");
            left.Click += (s, e) => Fixture.Log("apply left");
            var right = new Button { Content = "Apply" }.Id("applyRight");
            right.Click += (s, e) => Fixture.Log("apply right");
            Row(page, "Duplicate (left)", left, 100, named: false);
            Row(page, "Duplicate (right)", right, 100, named: false);
            var disabled = new Button { Content = "Disabled action", IsEnabled = false }.Id("disabledButton");
            disabled.Click += (s, e) => Fixture.Log("disabled clicked");
            Row(page, "Disabled", disabled, 160, named: false);
            var hidden = new Button { Content = "Hidden action", IsVisible = false }.Id("hiddenButton");
            Row(page, "Hidden", hidden, 160, named: false);
            var mnemonic = new Button { Content = "_Save settings" }.Id("mnemonicButton");
            mnemonic.Click += (s, e) => Fixture.Log("save settings");
            Row(page, "Mnemonic", mnemonic, 160, named: false);
            return page;
        }

        // ------------------------------------------------------------------ windows

        private Control WindowsPage()
        {
            var page = Column();
            Button Opener(string text, string id, Action open)
            {
                var b = new Button { Content = text }.Id(id);
                b.Click += (s, e) => open();
                return b;
            }
            Row(page, "Modeless", Opener("Open tool window", "openModeless", OpenModeless), 200);
            Row(page, "MDI", Opener("Open documents", "openMdi", OpenDocuments), 200);
            Row(page, "Message box", Opener("Ask a question", "openMessageBox", async () =>
            {
                var r = await MessageDialog.Show(this, "Discard the changes?", "UIA Fixture", "Yes", "No");
                Fixture.Changed("messageBox", r ?? "Cancel");
            }), 200);
            Row(page, "Color dialog", Opener("Choose color", "openColor", async () =>
            {
                var r = await new ColorDialog(Colors.Red).ShowDialog<Color?>(this);
                Fixture.Changed("color", r is { } c ? "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2") : "canceled");
            }), 200);
            Row(page, "Font dialog", Opener("Choose font", "openFont", async () =>
            {
                var r = await new FontDialog("Segoe UI", 10).ShowDialog<string?>(this);
                Fixture.Changed("font", r ?? "canceled");
            }), 200);
            var target = new Border { Background = Brushes.WhiteSmoke, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) }
                .Id("contextTarget", "Context menu target").As(AutomationControlType.Pane);
            var menu = new ContextMenu().Id("contextMenu");
            menu.Items.Add(Item("Copy value", "contextCopy"));
            menu.Items.Add(Item("Reset", "contextReset"));
            target.ContextMenu = menu;
            Row(page, "Context menu", target, 200, 60);
            return page;
        }

        private void OpenModeless()
        {
            var w = new FixtureWindow { Title = "Tool window", Width = 300, Height = 120, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Position = Position + new PixelPoint(120, 120) };
            var box = new TextBox { Width = 270, HorizontalAlignment = HorizontalAlignment.Left }.Id("toolNote", "Note");
            box.OnTextChange(t => Fixture.Changed("toolNote", t));
            var close = new Button { Content = "Close", Width = 80, HorizontalAlignment = HorizontalAlignment.Right }.Id("toolClose");
            close.Click += (s, e) => w.Close();
            var body = Ui.Vertical(16, box, close);
            body.Margin = new Thickness(12);
            w.Content = body;
            w.Closed += (s, e) => Fixture.Log("tool window closed");
            w.Show(this);
            Fixture.Log("tool window open");
        }

        /// <summary>Avalonia has no MDI: the documents are two document panes side by side in one window, both open at once.</summary>
        private void OpenDocuments()
        {
            var host = new FixtureWindow { Title = "Documents", Width = 600, Height = 400, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Position = Position + new PixelPoint(80, 80) };
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Margin = new Thickness(8) };
            for (var i = 1; i <= 2; i++)
            {
                var n = i;
                var box = new TextBox { Text = "Document " + i, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap }.Id("documentText" + i, "Document text");
                box.OnTextChange(t => Fixture.Changed("document" + n, t));
                box.GotFocus += (s, e) => Fixture.Changed("mdiActive", "Document " + n);
                var title = new TextBlock { Text = "Document " + i, FontWeight = FontWeight.Bold, Margin = new Thickness(4) };
                var doc = new DockPanel();
                DockPanel.SetDock(title, Dock.Top);
                doc.Children.Add(title);
                doc.Children.Add(box);
                var pane = new Border { Child = doc, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Margin = new Thickness(4) }
                    .Id("document" + i, "Document " + i).As(AutomationControlType.Pane);
                Grid.SetColumn(pane, i - 1);
                grid.Children.Add(pane);
            }
            host.Content = grid;
            host.Show(this);
            Fixture.Log("mdi open");
        }
    }

    /// <summary>A list item's content that paints its own text (with a color swatch).</summary>
    internal sealed class SwatchText : Control
    {
        public string Label { get; set; } = "";

        public override void Render(DrawingContext context)
        {
            var color = Label switch { "Red" => Brushes.Red, "Green" => Brushes.Green, "Blue" => Brushes.Blue, _ => Brushes.Gray };
            context.FillRectangle(color, new Rect(0, 4, 12, 12));
            var text = new FormattedText(Label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 13, Brushes.Black);
            context.DrawText(text, new Point(18, 1));
        }

        protected override Size MeasureOverride(Size availableSize) => new Size(120, 20);
    }

    /// <summary>Three buttons painted on one control, with no accessibility of their own: UIA sees one pane.</summary>
    internal sealed class PaintedButtons : Control
    {
        private static readonly string[] Labels = { "One", "Two", "Three" };

        public PaintedButtons()
        {
            PointerReleased += (s, e) =>
            {
                var p = e.GetPosition(this);
                for (var i = 0; i < Labels.Length; i++)
                    if (Box(i).Contains(p)) Fixture.Log("painted " + Labels[i]);
            };
        }

        private Rect Box(int i) => new Rect(i * (Bounds.Width / 3) + 2, 2, Bounds.Width / 3 - 4, Bounds.Height - 4);

        public override void Render(DrawingContext context)
        {
            context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            for (var i = 0; i < Labels.Length; i++)
            {
                var r = Box(i);
                context.DrawRectangle(Brushes.Gainsboro, new Pen(Brushes.Gray), r);
                var text = new FormattedText(Labels[i], CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 13, Brushes.Black);
                context.DrawText(text, new Point(r.X + (r.Width - text.Width) / 2, r.Y + (r.Height - text.Height) / 2));
            }
        }
    }

    /// <summary>A control whose automation peer reports three pressable children without controls of their own.</summary>
    internal sealed class VirtualButtons : Control
    {
        public override void Render(DrawingContext context)
        {
            for (var i = 0; i < 3; i++)
            {
                var r = new Rect(i * (Bounds.Width / 3) + 2, 2, Bounds.Width / 3 - 4, Bounds.Height - 4);
                context.DrawRectangle(Brushes.Lavender, new Pen(Brushes.Gray), r);
                var text = new FormattedText("Virtual " + (i + 1), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 13, Brushes.Black);
                context.DrawText(text, new Point(r.X + (r.Width - text.Width) / 2, r.Y + (r.Height - text.Height) / 2));
            }
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new OwnerPeer(this);

        private sealed class OwnerPeer : ControlAutomationPeer
        {
            private readonly ChildPeer[] _children;

            public OwnerPeer(VirtualButtons owner) : base(owner)
            {
                _children = Enumerable.Range(1, 3).Select(i => new ChildPeer(this, i)).ToArray();
            }

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
            protected override bool IsControlElementCore() => true;
            protected override bool IsContentElementCore() => true;
            protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => _children;
        }

        private sealed class ChildPeer : AutomationPeer, Avalonia.Automation.Provider.IInvokeProvider
        {
            private readonly OwnerPeer _parent;
            private readonly int _n;

            public ChildPeer(OwnerPeer parent, int n)
            {
                _parent = parent;
                _n = n;
            }

            public void Invoke() => Fixture.Log("virtual " + _n);

            protected override void BringIntoViewCore() { }
            protected override string? GetAcceleratorKeyCore() => null;
            protected override string? GetAccessKeyCore() => null;
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
            protected override string? GetAutomationIdCore() => null;
            protected override Rect GetBoundingRectangleCore()
            {
                var b = _parent.GetBoundingRectangle();
                var w = b.Width / 3;
                return new Rect(b.X + (_n - 1) * w, b.Y, w, b.Height);
            }
            protected override IReadOnlyList<AutomationPeer> GetOrCreateChildrenCore() => Array.Empty<AutomationPeer>();
            protected override string GetClassNameCore() => "VirtualButton";
            protected override AutomationPeer? GetLabeledByCore() => null;
            protected override string? GetNameCore() => "Virtual " + _n;
            protected override AutomationPeer? GetParentCore() => _parent;
            protected override bool HasKeyboardFocusCore() => false;
            protected override bool IsContentElementCore() => true;
            protected override bool IsControlElementCore() => true;
            protected override bool IsEnabledCore() => true;
            protected override bool IsKeyboardFocusableCore() => false;
            protected override void SetFocusCore() { }
            protected override bool ShowContextMenuCore() => false;
            protected override bool TrySetParent(AutomationPeer? parent) => ReferenceEquals(parent, _parent);
        }
    }

    /// <summary>
    /// Avalonia has no system color dialog: an owned modal window with the color's red, green and blue as spin
    /// boxes (the system dialog's fields), a swatch, OK and Cancel. Starts at the given color.
    /// </summary>
    internal sealed class ColorDialog : FixtureWindow
    {
        public ColorDialog(Color start)
        {
            Title = "Color";
            AsDialog(320, 220);
            var swatch = new Border { Width = 60, Height = 60, Background = new SolidColorBrush(start), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
            NumericUpDown Part(string id, string name, byte value) => new NumericUpDown { Minimum = 0, Maximum = 255, Value = value, Increment = 1, FormatString = "0", Width = 130 }.Id(id, name);
            var red = Part("colorRed", "Red", start.R);
            var green = Part("colorGreen", "Green", start.G);
            var blue = Part("colorBlue", "Blue", start.B);
            Color Current() => Color.FromRgb((byte)(red.Value ?? 0), (byte)(green.Value ?? 0), (byte)(blue.Value ?? 0));
            foreach (var n in new[] { red, green, blue }) n.ValueChanged += (s, e) => swatch.Background = new SolidColorBrush(Current());
            Control Line(string label, Control c) => Ui.Horizontal(8, new TextBlock { Text = label, Width = 60, VerticalAlignment = VerticalAlignment.Center }, c);
            var ok = new Button { Content = "OK", Width = 80, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center }.Id("colorOk");
            var cancel = new Button { Content = "Cancel", Width = 80, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center }.Id("colorCancel");
            ok.Click += (s, e) => Close((Color?)Current());
            cancel.Click += (s, e) => Close(null);
            var buttons = Ui.Horizontal(8, ok, cancel);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            var body = Ui.Vertical(10, Ui.Horizontal(16, Ui.Vertical(6, Line("Red", red), Line("Green", green), Line("Blue", blue)), swatch), buttons);
            body.Margin = new Thickness(12);
            Content = body;
        }
    }

    /// <summary>Avalonia has no system font dialog: an owned modal window with the installed font families and a size.</summary>
    internal sealed class FontDialog : FixtureWindow
    {
        public FontDialog(string family, decimal size)
        {
            Title = "Font";
            AsDialog(360, 360);
            var families = FontManager.Current.SystemFonts.Select(f => f.Name).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
            var list = new ListBox { ItemsSource = families, Height = 220, SelectedItem = families.FirstOrDefault(f => f == family) }.Id("fontFamily", "Font");
            var sizeBox = new NumericUpDown { Minimum = 6, Maximum = 72, Value = size, Increment = 1, FormatString = "0", Width = 120 }.Id("fontSize", "Size");
            var ok = new Button { Content = "OK", Width = 80, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center }.Id("fontOk");
            var cancel = new Button { Content = "Cancel", Width = 80, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center }.Id("fontCancel");
            ok.Click += (s, e) => Close((list.SelectedItem as string ?? family) + " " + Fixture.Number(sizeBox.Value));
            cancel.Click += (s, e) => Close(null);
            var buttons = Ui.Horizontal(8, ok, cancel);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            var body = Ui.Vertical(10, list, Ui.Horizontal(8, new TextBlock { Text = "Size", VerticalAlignment = VerticalAlignment.Center }, sizeBox), buttons);
            body.Margin = new Thickness(12);
            Content = body;
        }
    }
}
