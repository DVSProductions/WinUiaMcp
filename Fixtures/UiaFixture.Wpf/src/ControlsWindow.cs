using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace UiaFixture.Wpf
{
    /// <summary>
    /// The "controls" scenario: every kind of element, one tab page per family, each with a fixed
    /// automation id, an accessible name, a fixed starting value and a log line "changed &lt;id&gt;=&lt;value&gt;"
    /// for every change. Where WPF has no such control the nearest WPF build stands in (see README.md).
    /// </summary>
    internal sealed class ControlsWindow : Window
    {
        private static readonly DateTime Start = new DateTime(2026, 6, 15, 8, 30, 0);
        private readonly TextBlock _status = new TextBlock { Text = "Ready" }.Id("statusText");

        public ControlsWindow()
        {
            Title = "UIA Fixture: controls (" + Fixture.Framework + ")";
            this.Id("controlsForm");
            Width = 1116;
            Height = 799;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = 40;
            Top = 40;

            var tabs = new TabControl().Id("kinds");
            tabs.Items.Add(Page("Text", "textPage", TextPage()));
            tabs.Items.Add(Page("Choices", "choicesPage", ChoicesPage()));
            tabs.Items.Add(Page("Dates", "datesPage", DatesPage()));
            tabs.Items.Add(Page("Lists", "listsPage", ListsPage(), scroll: false));
            tabs.Items.Add(Page("Grid", "gridPage", GridPage(), scroll: false));
            tabs.Items.Add(Page("Properties", "propertiesPage", PropertiesPage()));
            tabs.Items.Add(Page("Scrolling", "scrollPage", ScrollPage(), scroll: false));
            tabs.Items.Add(Page("Odd", "oddPage", OddPage()));
            tabs.Items.Add(Page("Windows", "windowsPage", WindowsPage()));
            tabs.SelectedIndex = 0;
            // SelectionChanged bubbles up from every list and combo box on the pages: only the tab control's own counts.
            tabs.SelectionChanged += (s, e) =>
            {
                if (ReferenceEquals(e.OriginalSource, tabs) && tabs.SelectedItem is TabItem t) Changed("kinds", t.Header);
            };

            var status = new StatusBar().Id("statusBar");
            status.Items.Add(new StatusBarItem { Content = _status });
            status.Items.Add(new StatusBarItem { Content = new ProgressBar { Value = 40, Width = 120, Height = 14 }.Id("statusProgress") });

            var dock = new DockPanel();
            var menu = Menu();
            DockPanel.SetDock(menu, Dock.Top);
            var tools = Tools();
            DockPanel.SetDock(tools, Dock.Top);
            DockPanel.SetDock(status, Dock.Bottom);
            dock.Children.Add(menu);
            dock.Children.Add(tools);
            dock.Children.Add(status);
            dock.Children.Add(tabs);
            Content = dock;
        }

        private static void Changed(string id, object? value) => Fixture.Changed(id, value);

        private void Status(string text)
        {
            _status.Text = text;
            Changed("statusText", text);
        }

        // ------------------------------------------------------------------ bars

        private static MenuItem Item(string header, string id, Action? also = null)
        {
            var item = new MenuItem { Header = header }.Id(id);
            item.Click += (s, e) =>
            {
                Fixture.Log("menu " + id);
                also?.Invoke();
            };
            return item;
        }

        private Menu Menu()
        {
            var menu = new Menu().Id("mainMenu");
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
            var grid = new MenuItem { Header = "Show _grid", IsCheckable = true }.Id("menuGrid");
            grid.Checked += (s, e) => Changed("menuGrid", true);
            grid.Unchecked += (s, e) => Changed("menuGrid", false);
            view.Items.Add(grid);
            var zoom = new MenuItem { Header = "_Zoom" }.Id("menuZoom");
            foreach (var z in new[] { "50 %", "100 %", "200 %" })
            {
                var text = z;
                var item = new MenuItem { Header = text }.Id("zoom" + text.Replace(" %", ""));
                item.Click += (s, e) => Changed("zoom", text);
                zoom.Items.Add(item);
            }
            view.Items.Add(zoom);
            menu.Items.Add(file);
            menu.Items.Add(view);
            return menu;
        }

        private void OpenProjectDialog()
        {
            var d = new Window { Title = "Open project", Width = 336, Height = 159, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this }.Id("openProjectDialog");
            Ui.NoActivate(d);
            var box = new TextBox { Text = "default.cfg", Width = 290, HorizontalAlignment = HorizontalAlignment.Left }.Id("projectName").Named("Project name");
            var ok = new Button { Content = "OK", Width = 80, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) }.Id("projectOk");
            var cancel = new Button { Content = "Cancel", Width = 80, IsCancel = true }.Id("projectCancel");
            ok.Click += (s, e) => d.DialogResult = true;
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            var body = new StackPanel { Margin = new Thickness(12) };
            body.Children.Add(box);
            body.Children.Add(buttons);
            d.Content = body;
            var r = d.ShowDialog() == true;
            Changed("openProject", r ? box.Text : "canceled");
        }

        private ToolBar Tools()
        {
            var tools = new ToolBar().Id("mainTools");
            var refresh = new Button { Content = "Refresh" }.Id("toolRefresh");
            refresh.Click += (s, e) => Status("Refreshed");
            var pin = new ToggleButton { Content = "Pin" }.Id("toolPin");
            pin.Checked += (s, e) => Changed("toolPin", true);
            pin.Unchecked += (s, e) => Changed("toolPin", false);
            // WPF has no drop-down button: a button that opens its menu below it.
            var export = new Button { Content = "Export" }.Id("toolExport");
            var exportMenu = new ContextMenu { PlacementTarget = export, Placement = PlacementMode.Bottom };
            exportMenu.Items.Add(Item("CSV", "exportCsv"));
            exportMenu.Items.Add(Item("TIFF", "exportTiff"));
            export.Click += (s, e) => exportMenu.IsOpen = true;
            var record = new SplitButton("Record").Id("toolRecord");
            record.ButtonClick += (s, e) => Fixture.Log("tool record");
            record.Items.Add(Item("Record 10 s", "record10"));
            record.Items.Add(Item("Record 60 s", "record60"));
            var palette = new ComboBox { Width = 90, ItemsSource = new[] { "Iron", "Rainbow", "Gray" }, SelectedIndex = 0 }.Id("toolPalette").Named("Palette");
            palette.SelectionChanged += (s, e) => Changed("toolPalette", palette.SelectedItem);
            var search = new TextBox { Width = 120 }.Id("toolSearch").Named("Search");
            search.TextChanged += (s, e) => Changed("toolSearch", search.Text);
            foreach (var item in new object[] { refresh, pin, new Separator(), export, record, new Separator(), palette, search }) tools.Items.Add(item);
            return tools;
        }

        // ------------------------------------------------------------------ pages

        /// <summary>A tab page: the tab item, and its content as a pane named by its title (WinForms' TabPage).</summary>
        private static TabItem Page(string title, string id, FrameworkElement content, bool scroll = true)
        {
            FrameworkElement page = scroll
                ? new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto }
                : new PaneBorder { Child = content, BorderThickness = new Thickness(0) };
            page.Id(id).Named(title);
            return new TabItem { Header = title, Content = page };
        }

        /// <summary>A label and a control in one row; the control gets the label as its accessible name
        /// unless <paramref name="named"/> is false (then UIA names it from its own content, or not at all).</summary>
        private static void Row(Panel page, string label, FrameworkElement c, double width = 260, double height = double.NaN, bool named = true)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            row.Children.Add(new Label { Content = label, Width = 158, Padding = new Thickness(0, 4, 0, 0) });
            if (named && string.IsNullOrEmpty(AutomationProperties.GetName(c))) c.Named(label);
            c.Width = width;
            if (!double.IsNaN(height)) c.Height = height;
            c.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(c);
            page.Children.Add(row);
        }

        private static StackPanel Rows() => new StackPanel { Margin = new Thickness(12) };

        private static FrameworkElement TextPage()
        {
            var page = Rows();
            var single = new TextBox { Text = "Model A" }.Id("singleLine");
            single.TextChanged += (s, e) => Changed("singleLine", single.Text);
            Row(page, "Single line", single);
            var multi = new TextBox { AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Text = "line 1\r\nline 2\r\nline 3" }.Id("multiLine");
            multi.TextChanged += (s, e) => Changed("multiLine", multi.Text.Replace("\r\n", "|").Replace("\n", "|"));
            Row(page, "Multi line", multi, height: 60);
            var masked = new MaskedTextBox("15.06.2026").Id("maskedDate");
            masked.MaskedTextChanged += (s, e) => Changed("maskedDate", masked.Text);
            Row(page, "Masked date", masked, 120);
            var doc = new FlowDocument { PagePadding = new Thickness(2) };
            var para = new Paragraph { Margin = new Thickness(0) };
            para.Inlines.Add(new Run("Plain and "));
            para.Inlines.Add(new Bold(new Run("bold")));
            para.Inlines.Add(new Run(" text."));
            doc.Blocks.Add(para);
            var rich = new RichTextBox { Document = doc }.Id("richText");
            rich.TextChanged += (s, e) => Changed("richText", new TextRange(rich.Document.ContentStart, rich.Document.ContentEnd).Text.TrimEnd('\r', '\n'));
            Row(page, "Rich text", rich, height: 60);
            var password = new PasswordBox { Password = "secret" }.Id("password");
            password.PasswordChanged += (s, e) => Changed("password", "length " + password.Password.Length.ToString(CultureInfo.InvariantCulture));
            Row(page, "Password", password, 160);
            var readOnly = new TextBox { IsReadOnly = true, Text = "fixed value" }.Id("readOnly");
            Row(page, "Read only", readOnly, 160);
            var link = new Hyperlink(new Run("Open the manual")).Id("manualLink");
            link.Click += (s, e) => Fixture.Log("link manual");
            Row(page, "Link", new TextBlock(link), 160);
            // No accessible name of its own: the label names it, the WPF way (Label.Target and LabeledBy).
            var serial = new TextBox { Width = 160 }.Id("serialNumber");
            var serialLabel = new Label { Content = "_Serial number:", Target = serial, Width = 158, Padding = new Thickness(0, 4, 0, 0) };
            AutomationProperties.SetLabeledBy(serial, serialLabel);
            serial.TextChanged += (s, e) => Changed("serialNumber", serial.Text);
            var serialRow = new StackPanel { Orientation = Orientation.Horizontal };
            serialRow.Children.Add(serialLabel);
            serialRow.Children.Add(serial);
            page.Children.Add(serialRow);
            return page;
        }

        private static FrameworkElement ChoicesPage()
        {
            var page = Rows();
            var three = new CheckBox { Content = "Use reference", IsThreeState = true, IsChecked = false }.Id("threeState");
            void ThreeChanged() => Changed("threeState", three.IsChecked == true ? "Checked" : three.IsChecked == false ? "Unchecked" : "Indeterminate");
            three.Checked += (s, e) => ThreeChanged();
            three.Unchecked += (s, e) => ThreeChanged();
            three.Indeterminate += (s, e) => ThreeChanged();
            Row(page, "Three-state", three);

            var units = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6) };
            foreach (var u in new[] { "Celsius", "Fahrenheit", "Kelvin" })
            {
                var text = u;
                var rb = new RadioButton { Content = u, GroupName = "unit", Width = 90, IsChecked = u == "Celsius" }.Id("unit" + u);
                rb.Checked += (s, e) => Changed("unit", text);
                units.Children.Add(rb);
            }
            Row(page, "Unit", new GroupBox { Header = "Unit", Content = units }.Id("unitGroup"), 300);

            var editable = new ComboBox { IsEditable = true, ItemsSource = new[] { "Model A", "Model B", "Model C" }, Text = "Model A" }.Id("editableCombo");
            var lastEditable = "Model A";
            editable.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) =>
            {
                var t = (e.OriginalSource as TextBox)?.Text ?? editable.Text;
                if (t == lastEditable) return;
                lastEditable = t;
                Changed("editableCombo", t);
            }));
            Row(page, "Editable combo", editable, 200);

            var list = new ComboBox { ItemsSource = new[] { "Low", "Medium", "High" }, SelectedIndex = 1 }.Id("listCombo");
            list.SelectionChanged += (s, e) => Changed("listCombo", list.SelectedItem);
            Row(page, "List combo", list, 200);

            // WPF has no simple (always open) combo box: a list box is the nearest, always open.
            var simple = new ListBox { ItemsSource = new[] { "Alpha", "Beta", "Gamma" } }.Id("simpleCombo");
            simple.SelectionChanged += (s, e) => Changed("simpleCombo", simple.SelectedItem);
            Row(page, "Simple combo", simple, 200, 80);

            var channels = Enumerable.Range(1, 8).Select(i => "Channel " + i.ToString(CultureInfo.InvariantCulture)).ToList();
            var multi = new ListBox { ItemsSource = channels, SelectionMode = SelectionMode.Extended }.Id("multiList");
            multi.SelectionChanged += (s, e) => Changed("multiList", string.Join("|", multi.SelectedItems.Cast<string>().OrderBy(channels.IndexOf)));
            Row(page, "Multi-select list", multi, 200, 90);

            // WPF has no checked list box: a list box whose item template is a check box (the usual WPF build).
            var alarms = Enumerable.Range(1, 5).Select(i => new CheckItem("Alarm " + i.ToString(CultureInfo.InvariantCulture))).ToList();
            var checks = new ListBox { ItemsSource = alarms, ItemTemplate = CheckTemplate(nameof(CheckItem.Name)) }.Id("checkedList");
            foreach (var a in alarms) a.CheckedChanged += (s, e) => Changed("checkedList", string.Join("|", alarms.Where(x => x.IsChecked).Select(x => x.Name)));
            Row(page, "Checked list", checks, 200, 110);

            var domain = SpinBox.Domain(new[] { "High", "Medium", "Low" }, 2).Id("domainUpDown");
            domain.ValueChanged += (s, e) => Changed("domainUpDown", domain.SelectedItem);
            Row(page, "Domain up-down", domain, 120);
            var dec = SpinBox.Number(0, 1000, 12.5m, decimals: 2).Id("decimalUpDown");
            dec.ValueChanged += (s, e) => Changed("decimalUpDown", SpinBox.Invariant(dec.CommittedValue));
            Row(page, "Decimal up-down", dec, 120);
            var track = new Slider { Minimum = 0, Maximum = 100, Value = 30, TickFrequency = 10, TickPlacement = TickPlacement.BottomRight, SmallChange = 1, LargeChange = 10 }.Id("trackBar");
            track.ValueChanged += (s, e) => Changed("trackBar", Math.Round(track.Value));
            Row(page, "Track bar", track, 260, 30);
            Row(page, "Progress", new ProgressBar { Value = 65 }.Id("progressBar"), 260, 20);
            // What the app reads when it next looks: a spin box takes typed text on that read (or when focus
            // leaves it), as with a person's typing.
            var log = new Button { Content = "Log values" }.Id("logValues");
            log.Click += (s, e) => Fixture.Log("values decimalUpDown=" + SpinBox.Invariant(dec.Value) + " domainUpDown=" + domain.Text);
            Row(page, "Check", log, 120, named: false);
            return page;
        }

        /// <summary>A check box bound to IsChecked, its text bound to <paramref name="textPath"/>.</summary>
        private static DataTemplate CheckTemplate(string textPath)
        {
            var check = new FrameworkElementFactory(typeof(CheckBox));
            check.SetBinding(ContentControl.ContentProperty, new Binding(textPath));
            check.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsChecked") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            return new DataTemplate { VisualTree = check };
        }

        private static FrameworkElement DatesPage()
        {
            var page = Rows();
            string Fmt(DateTime d) => d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

            // WPF's date picker holds a date only; the app keeps the time of day, as a WinForms picker does.
            DatePicker Picker(string id, DatePickerFormat format)
            {
                var p = new DatePicker { SelectedDateFormat = format, SelectedDate = Start.Date }.Id(id);
                var value = Start;
                p.SelectedDateChanged += (s, e) =>
                {
                    if (!(p.SelectedDate is DateTime d) || d.Date == value.Date) return;
                    value = d.Date + value.TimeOfDay;
                    Changed(id, Fmt(value));
                };
                return p;
            }
            Row(page, "Short date", Picker("shortDate", DatePickerFormat.Short), 160);
            Row(page, "Long date", Picker("longDate", DatePickerFormat.Long), 260);
            // No time picker in WPF: a time field with spin buttons stands in, as for the custom format.
            var time = SpinBox.DateAndTime("HH:mm:ss", Start).Id("timeOnly");
            time.ValueChanged += (s, e) => Changed("timeOnly", Fmt(time.Date));
            Row(page, "Time only", time, 120);
            var custom = SpinBox.DateAndTime("dd.MM.yyyy HH:mm", Start).Id("customDate");
            custom.ValueChanged += (s, e) => Changed("customDate", Fmt(custom.Date));
            Row(page, "Custom", custom, 160);
            var optional = new OptionalDatePicker(Start).Id("optionalDate");
            optional.ValueChanged += (s, e) => Changed("optionalDate", optional.IsChecked ? Fmt(optional.Value) : "unchecked");
            Row(page, "Optional date", optional, 170);
            var calendar = new System.Windows.Controls.Calendar { SelectedDate = Start.Date, DisplayDate = Start.Date, SelectionMode = CalendarSelectionMode.SingleDate }.Id("calendar");
            calendar.SelectedDatesChanged += (s, e) =>
            {
                if (calendar.SelectedDate is DateTime d) Changed("calendar", d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            };
            Row(page, "Calendar", calendar, 200, 170);
            return page;
        }

        private static FrameworkElement ListsPage()
        {
            var board = new Board();

            // A details list view with check boxes and groups: a ListView with a GridView, a check box
            // column and grouping (WPF lists have no check boxes of their own).
            var cameras = Enumerable.Range(1, 200).Select(i => new CameraRow(i)).ToList();
            var view = new ListCollectionView(cameras);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(CameraRow.Group)));
            var columns = new GridView();
            var check = new FrameworkElementFactory(typeof(CheckBox));
            check.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(CameraRow.IsChecked)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            columns.Columns.Add(new GridViewColumn { Width = 30, CellTemplate = new DataTemplate { VisualTree = check } });
            columns.Columns.Add(new GridViewColumn { Header = "Serial", Width = 120, DisplayMemberBinding = new Binding(nameof(CameraRow.Serial)) });
            columns.Columns.Add(new GridViewColumn { Header = "Model", Width = 120, DisplayMemberBinding = new Binding(nameof(CameraRow.Model)) });
            columns.Columns.Add(new GridViewColumn { Header = "Status", Width = 120, DisplayMemberBinding = new Binding(nameof(CameraRow.Status)) });
            var details = new ListView { View = columns, ItemsSource = view }.Id("detailsView").Named("Cameras").At(12, 12, 520, 260);
            var header = new FrameworkElementFactory(typeof(TextBlock));
            header.SetBinding(TextBlock.TextProperty, new Binding("Name"));
            header.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            details.GroupStyle.Add(new GroupStyle { HeaderTemplate = new DataTemplate { VisualTree = header } });
            details.SelectionChanged += (s, e) =>
            {
                foreach (var added in e.AddedItems.OfType<CameraRow>()) Changed("detailsView", added.Serial);
            };
            board.Children.Add(details);

            // An icon view: a list box that wraps its items, each a picture over its text.
            var iconItem = new FrameworkElementFactory(typeof(StackPanel));
            iconItem.SetValue(FrameworkElement.WidthProperty, 70.0);
            var dot = new FrameworkElementFactory(typeof(Ellipse));
            dot.SetValue(FrameworkElement.WidthProperty, 28.0);
            dot.SetValue(FrameworkElement.HeightProperty, 28.0);
            dot.SetValue(Shape.FillProperty, Brushes.SteelBlue);
            var caption = new FrameworkElementFactory(typeof(TextBlock));
            caption.SetBinding(TextBlock.TextProperty, new Binding());
            caption.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
            iconItem.AppendChild(dot);
            iconItem.AppendChild(caption);
            var icons = new ListBox
            {
                ItemsSource = Enumerable.Range(1, 30).Select(i => "Icon " + i.ToString("D2", CultureInfo.InvariantCulture)).ToList(),
                ItemTemplate = new DataTemplate { VisualTree = iconItem },
                ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel))),
            }.Id("iconView").Named("Icons").At(545, 12, 520, 260);
            ScrollViewer.SetHorizontalScrollBarVisibility(icons, ScrollBarVisibility.Disabled);
            icons.SelectionChanged += (s, e) =>
            {
                foreach (var added in e.AddedItems.OfType<string>()) Changed("iconView", added);
            };
            board.Children.Add(icons);

            // A virtual list: 100,000 rows made when the (virtualizing) list view asks for one.
            var virtColumns = new GridView();
            virtColumns.Columns.Add(new GridViewColumn { Header = "Row", Width = 160, DisplayMemberBinding = new Binding(nameof(VirtualRow.Row)) });
            virtColumns.Columns.Add(new GridViewColumn { Header = "Value", Width = 120, DisplayMemberBinding = new Binding(nameof(VirtualRow.Value)) });
            var virt = new ListView { View = virtColumns, ItemsSource = new VirtualRows() }.Id("virtualView").Named("Virtual rows").At(12, 285, 520, 300);
            VirtualizingPanel.SetIsVirtualizing(virt, true);
            VirtualizingPanel.SetVirtualizationMode(virt, VirtualizationMode.Recycling);
            virt.SelectionChanged += (s, e) =>
            {
                foreach (var added in e.AddedItems.OfType<VirtualRow>()) Changed("virtualView", added.Row);
            };
            board.Children.Add(virt);

            // A tree with check boxes: the item template is a check box, as WPF trees with check boxes are built.
            var roots = new List<TreeNode>();
            var sensors = new TreeNode("Sensors");
            sensors.Add("Sensor A");
            sensors.Add("Sensor B");
            roots.Add(sensors);
            var lazy = new TreeNode("Lazy group") { Lazy = true };
            lazy.Add("(loading)");
            roots.Add(lazy);
            var chain = new TreeNode("Level 1");
            roots.Add(chain);
            for (var d = 2; d <= 5; d++) chain = chain.Add("Level " + d.ToString(CultureInfo.InvariantCulture));
            var nodeCheck = new FrameworkElementFactory(typeof(CheckBox));
            nodeCheck.SetBinding(ContentControl.ContentProperty, new Binding(nameof(TreeNode.Text)));
            nodeCheck.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(TreeNode.IsChecked)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            var itemStyle = new Style(typeof(TreeViewItem));
            itemStyle.Setters.Add(new Setter(TreeViewItem.IsExpandedProperty, new Binding(nameof(TreeNode.IsExpanded)) { Mode = BindingMode.TwoWay }));
            var tree = new TreeView
            {
                ItemsSource = roots,
                ItemTemplate = new HierarchicalDataTemplate { ItemsSource = new Binding(nameof(TreeNode.Children)), VisualTree = nodeCheck },
                ItemContainerStyle = itemStyle,
            }.Id("checkTree").Named("Channels").At(545, 285, 520, 300);
            tree.SelectedItemChanged += (s, e) =>
            {
                if (e.NewValue is TreeNode n) Changed("checkTree", n.Path);
            };
            board.Children.Add(tree);
            return board;
        }

        private static FrameworkElement GridPage()
        {
            var rows = Enumerable.Range(1, 500).Select(i => new GridRow(i)).ToList();
            var grid = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                RowHeaderWidth = 30,
                ItemsSource = rows,
            }.Id("grid").Named("Items");
            grid.Columns.Add(new DataGridTextColumn { Header = "Name", Binding = new Binding(nameof(GridRow.Name)) });
            // Check box and drop-down cells commit at once (WinForms' grid is told to commit them when dirty).
            grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Enabled", Binding = new Binding(nameof(GridRow.Enabled)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged } });
            grid.Columns.Add(new DataGridComboBoxColumn { Header = "Mode", ItemsSource = new[] { "Auto", "Manual", "Off" }, SelectedItemBinding = new Binding(nameof(GridRow.Mode)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged } });
            grid.Columns.Add(new DataGridTextColumn { Header = "Value", Binding = new Binding(nameof(GridRow.Value)) });
            var run = new FrameworkElementFactory(typeof(Button));
            run.SetValue(ContentControl.ContentProperty, "Run");
            run.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
            {
                if ((s as FrameworkElement)?.DataContext is GridRow r) Fixture.Log("grid run " + r.Name);
            }));
            grid.Columns.Add(new DataGridTemplateColumn { Header = "Action", CellTemplate = new DataTemplate { VisualTree = run } });
            grid.Sorting += (s, e) =>
            {
                var column = e.Column;
                // Logged once the sort is done, with the direction it took.
                grid.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Changed("grid.sort", column.Header + " " + column.SortDirection)));
            };
            return grid;
        }

        /// <summary>
        /// WPF has no property grid: the nearest is a property form in the grid's look, categories that
        /// fold, painted property names and one editor per property, named after it. As in a property grid,
        /// a text value is taken when Enter is pressed or focus leaves the field.
        /// </summary>
        private static FrameworkElement PropertiesPage()
        {
            var settings = new CameraSettings();
            var page = new StackPanel { Margin = new Thickness(12), Width = 460, HorizontalAlignment = HorizontalAlignment.Left };
            StackPanel Category(string name)
            {
                var rows = new StackPanel();
                page.Children.Add(new Expander { Header = name, IsExpanded = true, Content = rows, Margin = new Thickness(0, 0, 0, 8) });
                return rows;
            }
            void Property(Panel category, string name, FrameworkElement editor)
            {
                var row = new DockPanel { Margin = new Thickness(16, 0, 0, 2) };
                var label = new PaintedText(name) { Width = 140 };
                DockPanel.SetDock(label, Dock.Left);
                row.Children.Add(label);
                editor.Named(name);
                row.Children.Add(editor);
                category.Children.Add(row);
            }
            TextBox Text(string path)
            {
                var box = new TextBox { DataContext = settings };
                box.SetBinding(TextBox.TextProperty, new Binding(path) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus });
                box.KeyDown += (s, e) =>
                {
                    if (e.Key == System.Windows.Input.Key.Enter) box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
                };
                return box;
            }
            var camera = Category("Camera");
            Property(camera, "Name", Text(nameof(CameraSettings.Name)));
            Property(camera, "Emissivity", Text(nameof(CameraSettings.Emissivity)));
            var enabled = new CheckBox { DataContext = settings, VerticalAlignment = VerticalAlignment.Center };
            enabled.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(CameraSettings.Enabled)) { Mode = BindingMode.TwoWay });
            Property(camera, "Enabled", enabled);
            var mode = new ComboBox { DataContext = settings, ItemsSource = CameraSettings.Modes };
            mode.SetBinding(Selector.SelectedItemProperty, new Binding(nameof(CameraSettings.Mode)) { Mode = BindingMode.TwoWay });
            Property(camera, "Mode", mode);
            var look = Category("Look");
            Property(look, "Color", Text(nameof(CameraSettings.Color)));
            Property(look, "Started", Text(nameof(CameraSettings.Started)));
            return new PaneBorder { Child = page, BorderThickness = new Thickness(0) }.Id("properties").Named("Properties");
        }

        private static FrameworkElement ScrollPage()
        {
            var board = new Board();
            var canvas = new Canvas { Height = 8 + 60 * 32 + 8, Width = 380 };
            for (var i = 1; i <= 59; i++)
            {
                var n = i;
                var b = new Button { Content = "Button " + i.ToString("D2", CultureInfo.InvariantCulture) }.Id("scrollButton" + i.ToString("D2", CultureInfo.InvariantCulture)).At(8, 8 + (i - 1) * 32, 160, 24);
                b.Click += (s, e) => Fixture.Log("scroll button " + n.ToString(CultureInfo.InvariantCulture));
                canvas.Children.Add(b);
            }
            var far = new Button { Content = "Far button" }.Id("farButton").At(8, 8 + 59 * 32, 160, 24);
            far.Click += (s, e) => Fixture.Log("far button");
            canvas.Children.Add(far);
            var panel = new ScrollViewer { Content = canvas, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, BorderBrush = SystemColors.ControlDarkBrush, BorderThickness = new Thickness(1) }
                .Id("scrollPanel").Named("Scrolling panel").At(12, 12, 420, 220);
            panel.ScrollChanged += (s, e) =>
            {
                if (e.VerticalChange != 0) Changed("scrollPanel", (int)Math.Round(panel.VerticalOffset));
            };
            board.Children.Add(panel);
            return board;
        }

        private static FrameworkElement OddPage()
        {
            var page = Rows();
            // No owner drawing in WPF: an item template draws each item (a color swatch and its name).
            var swatch = new FrameworkElementFactory(typeof(StackPanel));
            swatch.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            var box = new FrameworkElementFactory(typeof(Rectangle));
            box.SetValue(FrameworkElement.WidthProperty, 12.0);
            box.SetValue(FrameworkElement.HeightProperty, 12.0);
            box.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
            box.SetBinding(Shape.FillProperty, new Binding());
            var name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetBinding(TextBlock.TextProperty, new Binding());
            swatch.AppendChild(box);
            swatch.AppendChild(name);
            var owner = new ListBox { ItemsSource = new[] { "Red", "Green", "Blue" }, ItemTemplate = new DataTemplate { VisualTree = swatch } }.Id("ownerDrawnList");
            owner.SelectionChanged += (s, e) => Changed("ownerDrawnList", owner.SelectedItem);
            Row(page, "Owner-drawn list", owner, 160, 70);
            Row(page, "Painted buttons", new PaintedButtons().Id("paintedButtons"), 300, 32);
            Row(page, "Virtual buttons", new VirtualButtons().Id("virtualButtons"), 300, 32);
            var icon = new Button { Content = new Ellipse { Width = 14, Height = 14, Fill = Brushes.SteelBlue } }.Id("iconButton");
            icon.Click += (s, e) => Fixture.Log("icon button");
            Row(page, "Icon-only button", icon, 40, 32, named: false);
            var left = new Button { Content = "Apply" }.Id("applyLeft");
            left.Click += (s, e) => Fixture.Log("apply left");
            var right = new Button { Content = "Apply" }.Id("applyRight");
            right.Click += (s, e) => Fixture.Log("apply right");
            Row(page, "Duplicate (left)", left, 100, named: false);
            Row(page, "Duplicate (right)", right, 100, named: false);
            var disabled = new Button { Content = "Disabled action", IsEnabled = false }.Id("disabledButton");
            disabled.Click += (s, e) => Fixture.Log("disabled clicked");
            Row(page, "Disabled", disabled, 160, named: false);
            var hidden = new Button { Content = "Hidden action", Visibility = Visibility.Collapsed }.Id("hiddenButton");
            Row(page, "Hidden", hidden, 160, named: false);
            var mnemonic = new Button { Content = "_Save settings" }.Id("mnemonicButton");
            mnemonic.Click += (s, e) => Fixture.Log("save settings");
            Row(page, "Mnemonic", mnemonic, 160, named: false);
            return page;
        }

        private FrameworkElement WindowsPage()
        {
            var page = Rows();
            Button Opener(string text, string id, Action open)
            {
                var b = new Button { Content = text }.Id(id);
                b.Click += (s, e) => open();
                return b;
            }
            Row(page, "Modeless", Opener("Open tool window", "openModeless", OpenModeless), 200);
            Row(page, "MDI", Opener("Open documents", "openMdi", OpenDocuments), 200);
            Row(page, "Message box", Opener("Ask a question", "openMessageBox", () =>
            {
                var r = MessageBox.Show(this, "Discard the changes?", "UIA Fixture", MessageBoxButton.YesNo, MessageBoxImage.Question);
                Changed("messageBox", r);
            }), 200);
            Row(page, "Color dialog", Opener("Choose color", "openColor", () =>
            {
                using (var d = new WinForms.ColorDialog { Color = Drawing.Color.Red, FullOpen = true })
                    Changed("color", d.ShowDialog(Ui.Owner(this)) == WinForms.DialogResult.OK ? Drawing.ColorTranslator.ToHtml(d.Color) : "canceled");
            }), 200);
            Row(page, "Font dialog", Opener("Choose font", "openFont", () =>
            {
                using (var font = new Drawing.Font("Segoe UI", 10f))
                using (var d = new WinForms.FontDialog { Font = font })
                    Changed("font", d.ShowDialog(Ui.Owner(this)) == WinForms.DialogResult.OK ? d.Font.Name + " " + d.Font.SizeInPoints.ToString(CultureInfo.InvariantCulture) : "canceled");
            }), 200);
            var target = new PaneBorder { Background = Brushes.WhiteSmoke }.Id("contextTarget").Named("Context menu target");
            var menu = new ContextMenu();
            menu.Items.Add(Item("Copy value", "contextCopy"));
            menu.Items.Add(Item("Reset", "contextReset"));
            target.ContextMenu = menu;
            Row(page, "Context menu", target, 200, 60);
            return page;
        }

        private void OpenModeless()
        {
            var w = new Window { Title = "Tool window", Width = 316, Height = 159, ShowInTaskbar = false, Owner = this, WindowStartupLocation = WindowStartupLocation.Manual, Left = Left + 120, Top = Top + 120 }.Id("toolWindow");
            Ui.NoActivate(w);
            var box = new TextBox { Width = 270, HorizontalAlignment = HorizontalAlignment.Left }.Id("toolNote").Named("Note");
            box.TextChanged += (s, e) => Changed("toolNote", box.Text);
            var close = new Button { Content = "Close", Width = 80, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) }.Id("toolClose");
            close.Click += (s, e) => w.Close();
            var body = new StackPanel { Margin = new Thickness(12) };
            body.Children.Add(box);
            body.Children.Add(close);
            w.Content = body;
            w.Closed += (s, e) => Fixture.Log("tool window closed");
            w.Show();
            Fixture.Log("tool window open");
        }

        /// <summary>WPF has no MDI: the window "Documents" shows its two documents side by side, as MDI
        /// children tiled, each a multi-line text box.</summary>
        private void OpenDocuments()
        {
            var w = new Window { Title = "Documents", Width = 616, Height = 439, ShowInTaskbar = false, Owner = this, WindowStartupLocation = WindowStartupLocation.Manual, Left = Left + 80, Top = Top + 80 }.Id("mdiHost");
            Ui.NoActivate(w);
            var tiles = new UniformGrid { Columns = 2, Margin = new Thickness(6) };
            for (var i = 1; i <= 2; i++)
            {
                var n = i.ToString(CultureInfo.InvariantCulture);
                var text = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Text = "Document " + n }.Id("documentText" + n).Named("Document text");
                text.TextChanged += (s, e) => Changed("document" + n, text.Text);
                tiles.Children.Add(new GroupBox { Header = "Document " + n, Content = text, Margin = new Thickness(4) }.Id("document" + n));
            }
            w.Content = tiles;
            w.Show();
            Fixture.Log("mdi open");
        }
    }
}
