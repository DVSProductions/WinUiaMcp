using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Globalization.NumberFormatting;

namespace UiaFixture
{
    /// <summary>
    /// The "controls" scenario: the WinUI 3 control of every kind the contract names, one TabView page per
    /// family, each with the contract's automation id and name, starting value and "changed id=value" log line.
    /// </summary>
    internal sealed partial class ControlsWindow
    {
        internal static readonly DateTime Start = new DateTime(2026, 6, 15, 8, 30, 0);

        private readonly TextBlock _status = new TextBlock { Text = "Ready", VerticalAlignment = VerticalAlignment.Center }.Id("statusText");
        private readonly Dictionary<string, string?> _last = new Dictionary<string, string?>();

        public Window Window { get; }

        public ControlsWindow()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            root.Children.Add(Menu());
            var tools = Tools();
            Grid.SetRow(tools, 1);
            root.Children.Add(tools);

            var tabs = new TabView { IsAddTabButtonVisible = false, TabWidthMode = TabViewWidthMode.SizeToContent }.Id("kinds");
            tabs.TabItems.Add(Page("Text", "textPage", TextPage()));
            tabs.TabItems.Add(Page("Choices", "choicesPage", ChoicesPage()));
            tabs.TabItems.Add(Page("Dates", "datesPage", DatesPage()));
            tabs.TabItems.Add(Page("Lists", "listsPage", ListsPage(), scroll: false));
            tabs.TabItems.Add(Page("Grid", "gridPage", GridPage(), scroll: false));
            tabs.TabItems.Add(Page("Properties", "propertiesPage", PropertiesPage()));
            tabs.TabItems.Add(Page("Scrolling", "scrollPage", ScrollPage()));
            tabs.TabItems.Add(Page("Odd", "oddPage", OddPage()));
            tabs.TabItems.Add(Page("Windows", "windowsPage", WindowsPage()));
            tabs.SelectedIndex = 0;
            _last["kinds"] = "Text";
            tabs.SelectionChanged += (s, e) => Changed("kinds", (tabs.SelectedItem as TabViewItem)?.Header as string);
            Grid.SetRow(tabs, 2);
            root.Children.Add(tabs);

            var status = new NamedPane(AutomationControlType.StatusBar) { Padding = new Thickness(8, 2, 8, 2), ColumnSpacing = 12 }.Id("statusBar");
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            status.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            status.Children.Add(_status);
            var progress = new ProgressBar { Value = 40, Width = 120, VerticalAlignment = VerticalAlignment.Center }.Id("statusProgress");
            Grid.SetColumn(progress, 1);
            status.Children.Add(progress);
            Grid.SetRow(status, 3);
            root.Children.Add(status);

            Window = Win.Create("UIA Fixture: controls (" + Fixture.Framework + ")", root, 40, 40, 1100, 760);
        }

        /// <summary>Logs "changed id=value" when the value differs from the last one logged (or the start value).</summary>
        private void Changed(string id, object? value)
        {
            var text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (_last.TryGetValue(id, out var last) && last == text) return;
            _last[id] = text;
            Fixture.Changed(id, text);
        }

        /// <summary>The value an element starts with, so that WinUI's own late "changed" events for it are not logged.</summary>
        private void Initial(string id, string? value) => _last[id] = value;

        private void Status(string text)
        {
            _status.Text = text;
            Changed("statusText", text);
        }

        // ------------------------------------------------------------------ bars

        private static MenuFlyoutItem Item(string text, string id, Action? also = null)
        {
            var item = new MenuFlyoutItem { Text = text }.Id(id);
            item.Click += (s, e) =>
            {
                Fixture.Log("menu " + id);
                also?.Invoke();
            };
            return item;
        }

        private FrameworkElement Menu()
        {
            var menu = new MenuBar().Id("mainMenu");
            var file = new MenuBarItem { Title = "File", AccessKey = "F" }.Id("fileMenu");
            file.Items.Add(Item("New", "menuNew", () => Status("New project")));
            file.Items.Add(Item("Open project...", "menuOpen", OpenProjectDialog));
            var recent = new MenuFlyoutSubItem { Text = "Recent" }.Id("menuRecent");
            recent.Items.Add(Item("project-a.cfg", "recentA"));
            recent.Items.Add(Item("project-b.cfg", "recentB"));
            file.Items.Add(recent);
            file.Items.Add(new MenuFlyoutSeparator());
            file.Items.Add(Item("Exit", "menuExit"));

            var view = new MenuBarItem { Title = "View", AccessKey = "V" }.Id("viewMenu");
            var grid = new ToggleMenuFlyoutItem { Text = "Show grid" }.Id("menuGrid");
            Initial("menuGrid", "False");
            grid.RegisterPropertyChangedCallback(ToggleMenuFlyoutItem.IsCheckedProperty, (s, p) => Changed("menuGrid", grid.IsChecked));
            view.Items.Add(grid);
            var zoom = new MenuFlyoutSubItem { Text = "Zoom" }.Id("menuZoom");
            foreach (var z in new[] { "50 %", "100 %", "200 %" })
            {
                var text = z;
                var item = new MenuFlyoutItem { Text = text }.Id("zoom" + text.Replace(" %", ""));
                item.Click += (s, e) => Fixture.Changed("zoom", text);
                zoom.Items.Add(item);
            }
            view.Items.Add(zoom);
            menu.Items.Add(file);
            menu.Items.Add(view);
            return menu;
        }

        private async void OpenProjectDialog()
        {
            var box = new TextBox { Text = "default.cfg", Width = 290 }.Id("projectName", "Project name");
            var dlg = new ContentDialog
            {
                Title = "Open project",
                Content = box,
                PrimaryButtonText = "OK",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = Window.Content.XamlRoot,
            }.Id("openProjectDialog", "Open project");
            dlg.Opened += (s, e) => SettingsHost.NameDialogButtons(dlg, "projectOk", "projectCancel");
            try
            {
                var r = await dlg.ShowAsync();
                Fixture.Changed("openProject", r == ContentDialogResult.Primary ? box.Text : "canceled");
            }
            catch (Exception e) { Fixture.Log("open project failed: " + e.Message); }
        }

        private FrameworkElement Tools()
        {
            var tools = new CommandBar
            {
                DefaultLabelPosition = CommandBarDefaultLabelPosition.Right,
                IsDynamicOverflowEnabled = false,
                OverflowButtonVisibility = CommandBarOverflowButtonVisibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Left,
            }.Id("mainTools");
            var refresh = new AppBarButton { Label = "Refresh" }.Id("toolRefresh");
            refresh.Click += (s, e) => Status("Refreshed");
            var pin = new AppBarToggleButton { Label = "Pin" }.Id("toolPin");
            Initial("toolPin", "False");
            pin.RegisterPropertyChangedCallback(ToggleButton.IsCheckedProperty, (s, p) => Changed("toolPin", pin.IsChecked == true));
            var exportMenu = new MenuFlyout();
            exportMenu.Items.Add(Item("CSV", "exportCsv"));
            exportMenu.Items.Add(Item("TIFF", "exportTiff"));
            var export = new DropDownButton { Content = "Export", Flyout = exportMenu, Margin = new Thickness(4, 0, 4, 0) }.Id("toolExport");
            var recordMenu = new MenuFlyout();
            recordMenu.Items.Add(Item("Record 10 s", "record10"));
            recordMenu.Items.Add(Item("Record 60 s", "record60"));
            var record = new SplitButton { Content = "Record", Flyout = recordMenu, Margin = new Thickness(4, 0, 4, 0) }.Id("toolRecord");
            record.Click += (s, e) => Fixture.Log("tool record");
            var palette = new ComboBox { Width = 120, Margin = new Thickness(4, 0, 4, 0) }.Id("toolPalette", "Palette");
            foreach (var p in new[] { "Iron", "Rainbow", "Gray" }) palette.Items.Add(p);
            palette.SelectedIndex = 0;
            Initial("toolPalette", "Iron");
            palette.SelectionChanged += (s, e) => Changed("toolPalette", palette.SelectedItem);
            var search = new TextBox { Width = 160, Margin = new Thickness(4, 0, 4, 0) }.Id("toolSearch", "Search");
            Initial("toolSearch", "");
            search.TextChanged += (s, e) => Changed("toolSearch", search.Text);
            tools.PrimaryCommands.Add(refresh);
            tools.PrimaryCommands.Add(pin);
            tools.PrimaryCommands.Add(new AppBarSeparator());
            tools.PrimaryCommands.Add(new AppBarElementContainer { Content = export, VerticalContentAlignment = VerticalAlignment.Center });
            tools.PrimaryCommands.Add(new AppBarElementContainer { Content = record, VerticalContentAlignment = VerticalAlignment.Center });
            tools.PrimaryCommands.Add(new AppBarSeparator());
            tools.PrimaryCommands.Add(new AppBarElementContainer { Content = palette, VerticalContentAlignment = VerticalAlignment.Center });
            tools.PrimaryCommands.Add(new AppBarElementContainer { Content = search, VerticalContentAlignment = VerticalAlignment.Center });
            return tools;
        }

        // ------------------------------------------------------------------ pages

        private static TabViewItem Page(string title, string id, FrameworkElement body, bool scroll = true)
        {
            FrameworkElement content = scroll
                ? new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12) }
                : new Grid { Padding = new Thickness(12), Children = { body } };
            return new TabViewItem { Header = title, IsClosable = false, Content = content }.Id(id);
        }

        /// <summary>A label and a control in one row; the control gets the label as its UIA name unless
        /// <paramref name="named"/> is false (then UIA names it from its own text, or not at all).</summary>
        private static void Row(Panel page, string label, FrameworkElement c, double width = 260, double height = double.NaN, bool named = true)
        {
            var row = new Grid { ColumnSpacing = 8, Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            if (named && string.IsNullOrEmpty(AutomationProperties.GetName(c))) AutomationProperties.SetName(c, label);
            if (!double.IsNaN(width)) c.Width = width;
            if (!double.IsNaN(height)) c.Height = height;
            c.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(c, 1);
            row.Children.Add(c);
            page.Children.Add(row);
        }

        private static string Lines(string text) => string.Join("|", text.Replace("\r\n", "\r").Replace('\n', '\r').Split('\r'));

        private FrameworkElement TextPage()
        {
            var page = new StackPanel();
            var single = new TextBox { Text = "Model A" }.Id("singleLine");
            Initial("singleLine", single.Text);
            single.TextChanged += (s, e) => Changed("singleLine", single.Text);
            Row(page, "Single line", single);

            var multi = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Text = "line 1\rline 2\rline 3" }.Id("multiLine");
            ScrollViewer.SetVerticalScrollBarVisibility(multi, ScrollBarVisibility.Auto);
            Initial("multiLine", "line 1|line 2|line 3");
            multi.TextChanged += (s, e) => Changed("multiLine", Lines(multi.Text));
            Row(page, "Multi line", multi, height: 72);

            // WinUI has no masked text box: a TextBox that takes only text fitting the mask 00.00.0000 (dots fixed).
            var mask = new Regex(@"^(\d{0,2}|\d\d\.\d{0,2}|\d\d\.\d\d\.\d{0,4})$");
            var masked = new TextBox { Text = "15.06.2026", MaxLength = 10, PlaceholderText = "__.__.____" }.Id("maskedDate");
            masked.BeforeTextChanging += (s, e) => { if (!mask.IsMatch(e.NewText)) e.Cancel = true; };
            Initial("maskedDate", masked.Text);
            masked.TextChanged += (s, e) => Changed("maskedDate", masked.Text);
            Row(page, "Masked date", masked, 120);

            var rich = new RichEditBox().Id("richText");
            rich.Document.SetText(TextSetOptions.None, "Plain and bold text.");
            rich.Document.GetRange(10, 14).CharacterFormat.Bold = FormatEffect.On;
            Initial("richText", "Plain and bold text.");
            rich.TextChanged += (s, e) =>
            {
                rich.Document.GetText(TextGetOptions.None, out var t);
                Changed("richText", t.TrimEnd('\r', '\n'));
            };
            Row(page, "Rich text", rich, height: 72);

            var password = new PasswordBox { Password = "secret" }.Id("password");
            Initial("password", "length 6");
            password.PasswordChanged += (s, e) => Changed("password", "length " + password.Password.Length);
            Row(page, "Password", password, 160);

            Row(page, "Read only", new TextBox { IsReadOnly = true, Text = "fixed value" }.Id("readOnly"), 160);

            var link = new HyperlinkButton { Content = "Open the manual" }.Id("manualLink");
            link.Click += (s, e) => Fixture.Log("link manual");
            Row(page, "Link", link, double.NaN, named: false);

            // No name of its own: UIA takes it from the label (AutomationProperties.LabeledBy).
            var serialRow = new Grid { ColumnSpacing = 8 };
            serialRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            serialRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var serialLabel = new TextBlock { Text = "Serial number:", VerticalAlignment = VerticalAlignment.Center };
            var serial = new TextBox { Width = 160, HorizontalAlignment = HorizontalAlignment.Left }.Id("serialNumber");
            AutomationProperties.SetLabeledBy(serial, serialLabel);
            Initial("serialNumber", "");
            serial.TextChanged += (s, e) => Changed("serialNumber", serial.Text);
            serialRow.Children.Add(serialLabel);
            Grid.SetColumn(serial, 1);
            serialRow.Children.Add(serial);
            page.Children.Add(serialRow);
            return page;
        }

        private FrameworkElement ChoicesPage()
        {
            var page = new StackPanel();
            var three = new CheckBox { Content = "Use reference", IsThreeState = true, IsChecked = false }.Id("threeState");
            Initial("threeState", "Unchecked");
            void ThreeChanged() => Changed("threeState", three.IsChecked switch { true => "Checked", false => "Unchecked", _ => "Indeterminate" });
            three.Checked += (s, e) => ThreeChanged();
            three.Unchecked += (s, e) => ThreeChanged();
            three.Indeterminate += (s, e) => ThreeChanged();
            Row(page, "Three-state", three);

            var unit = new RadioButtons { MaxColumns = 3 }.Id("unitGroup", "Unit");
            foreach (var u in new[] { "Celsius", "Fahrenheit", "Kelvin" }) unit.Items.Add(new RadioButton { Content = u }.Id("unit" + u));
            unit.SelectedIndex = 0;
            Initial("unit", "Celsius");
            unit.SelectionChanged += (s, e) => { if (unit.SelectedItem is RadioButton rb) Changed("unit", rb.Content); };
            Row(page, "Unit", unit, 320);

            var editable = new ComboBox { IsEditable = true }.Id("editableCombo");
            foreach (var i in new[] { "Model A", "Model B", "Model C" }) editable.Items.Add(i);
            editable.SelectedIndex = 0;
            Initial("editableCombo", "Model A");
            editable.RegisterPropertyChangedCallback(ComboBox.TextProperty, (s, p) => Changed("editableCombo", editable.Text));
            editable.TextSubmitted += (s, e) => Changed("editableCombo", e.Text);
            editable.SelectionChanged += (s, e) => { if (editable.SelectedItem is string t) Changed("editableCombo", t); };
            Row(page, "Editable combo", editable, 200);

            var list = new ComboBox().Id("listCombo");
            foreach (var i in new[] { "Low", "Medium", "High" }) list.Items.Add(i);
            list.SelectedIndex = 1;
            Initial("listCombo", "Medium");
            list.SelectionChanged += (s, e) => Changed("listCombo", list.SelectedItem);
            Row(page, "List combo", list, 200);

            // No simple (always open) combo box in WinUI: a ListBox with the same items, nothing selected.
            var simple = new ListBox().Id("simpleCombo");
            foreach (var i in new[] { "Alpha", "Beta", "Gamma" }) simple.Items.Add(i);
            simple.SelectionChanged += (s, e) => Changed("simpleCombo", simple.SelectedItem);
            Row(page, "Simple combo", simple, 200, 110);

            var multi = new ListView { SelectionMode = ListViewSelectionMode.Extended, BorderThickness = new Thickness(1), BorderBrush = Lists.Border }.Id("multiList");
            for (var i = 1; i <= 8; i++) multi.Items.Add("Channel " + i);
            multi.SelectionChanged += (s, e) => Changed("multiList", string.Join("|", multi.Items.Where(multi.SelectedItems.Contains)));
            Row(page, "Multi-select list", multi, 200, 120);

            // No checked list box in WinUI: a ListView in multiple selection mode shows a check box per item, and
            // the checked items are its selection.
            var checks = new ListView { SelectionMode = ListViewSelectionMode.Multiple, BorderThickness = new Thickness(1), BorderBrush = Lists.Border }.Id("checkedList");
            for (var i = 1; i <= 5; i++) checks.Items.Add("Alarm " + i);
            checks.SelectionChanged += (s, e) => Changed("checkedList", string.Join("|", checks.Items.Where(checks.SelectedItems.Contains)));
            Row(page, "Checked list", checks, 200, 120);

            // No spin box of words in WinUI: a text box with up and down buttons stepping through the words.
            var words = new[] { "High", "Medium", "Low" };
            var domainBox = new TextBox { Text = "Low", Width = 100 }.Id("domainUpDown", "Domain up-down");
            Initial("domainUpDown", "Low");
            domainBox.TextChanged += (s, e) => { if (words.Contains(domainBox.Text)) Changed("domainUpDown", domainBox.Text); };
            void Step(int by)
            {
                var i = Array.IndexOf(words, domainBox.Text);
                domainBox.Text = words[Math.Clamp((i < 0 ? 2 : i) + by, 0, words.Length - 1)];
            }
            var domain = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
            domain.Children.Add(domainBox);
            domain.Children.Add(new RepeatButton { Content = new FontIcon { Glyph = "", FontSize = 10 } }.Id("domainUp", "Up").Also(b => b.Click += (s, e) => Step(-1)));
            domain.Children.Add(new RepeatButton { Content = new FontIcon { Glyph = "", FontSize = 10 } }.Id("domainDown", "Down").Also(b => b.Click += (s, e) => Step(1)));
            Row(page, "Domain up-down", domain, double.NaN, named: false);

            var dec = new NumberBox
            {
                Minimum = 0,
                Maximum = 1000,
                Value = 12.5,
                SmallChange = 0.01,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
                NumberFormatter = new DecimalFormatter { FractionDigits = 2, IntegerDigits = 1, NumberRounder = new IncrementNumberRounder { Increment = 0.01 } },
            }.Id("decimalUpDown");
            Initial("decimalUpDown", "12.5");
            dec.ValueChanged += (s, e) => Changed("decimalUpDown", dec.Value);
            Row(page, "Decimal up-down", dec, 160);

            var track = new Slider { Minimum = 0, Maximum = 100, Value = 30, TickFrequency = 10, TickPlacement = TickPlacement.BottomRight }.Id("trackBar");
            Initial("trackBar", "30");
            track.ValueChanged += (s, e) => Changed("trackBar", (int)Math.Round(track.Value));
            Row(page, "Track bar", track, 260);

            Row(page, "Progress", new ProgressBar { Value = 65 }.Id("progressBar"), 260);

            // What the app reads when it looks: NumberBox.Value takes typed text only when the box commits it.
            var log = new Button { Content = "Log values" }.Id("logValues");
            log.Click += (s, e) => Fixture.Log("values decimalUpDown=" + dec.Value.ToString(CultureInfo.InvariantCulture) + " domainUpDown=" + domainBox.Text);
            Row(page, "Check", log, 120, named: false);
            return page;
        }

        private FrameworkElement DatesPage()
        {
            var page = new StackPanel();
            var time = Start.TimeOfDay;

            var shortDate = new CalendarDatePicker { Date = Start.Date }.Id("shortDate");
            shortDate.DateChanged += (s, e) => Changed("shortDate", e.NewDate is { } d ? Fixture.Stamp(d.Date + time) : "unchecked");
            Row(page, "Short date", shortDate, 180);

            var longDate = new DatePicker { Date = Start.Date }.Id("longDate");
            longDate.DateChanged += (s, e) => Changed("longDate", Fixture.Stamp(e.NewDate.Date + time));
            Row(page, "Long date", longDate, double.NaN);

            var timeOnly = new TimePicker { ClockIdentifier = "24HourClock", Time = time }.Id("timeOnly");
            timeOnly.TimeChanged += (s, e) => Changed("timeOnly", Fixture.Stamp(Start.Date + e.NewTime));
            Row(page, "Time only", timeOnly, double.NaN);

            // dd.MM.yyyy HH:mm: WinUI has no date-and-time picker, so a date picker with that date format and a time
            // picker beside it; either logs the pair.
            var custom = new DateTimePair(Start, "custom", "Custom", "Custom time", "Date", "Time");
            void CustomChanged() => Changed("customDate", Fixture.Stamp(custom.Value));
            custom.Date.DateChanged += (s, e) => CustomChanged();
            custom.Time.TimeChanged += (s, e) => CustomChanged();
            Row(page, "Custom", custom.Panel, double.NaN, named: false);

            // A short date with a check box: the check box ("Optional date") switches the picker on.
            var optionalPicker = new CalendarDatePicker { Date = Start.Date, IsEnabled = false }.Id("optionalDatePicker", "Optional date value");
            var optionalCheck = new CheckBox { Content = "", MinWidth = 0 }.Id("optionalDate", "Optional date");
            void OptionalChanged() => Changed("optionalDate", optionalCheck.IsChecked == true ? Fixture.Stamp((optionalPicker.Date?.Date ?? Start.Date) + time) : "unchecked");
            Initial("optionalDate", "unchecked");
            optionalCheck.Checked += (s, e) => { optionalPicker.IsEnabled = true; OptionalChanged(); };
            optionalCheck.Unchecked += (s, e) => { optionalPicker.IsEnabled = false; OptionalChanged(); };
            optionalPicker.DateChanged += (s, e) => OptionalChanged();
            var optional = new StackPanel { Orientation = Orientation.Horizontal };
            optional.Children.Add(optionalCheck);
            optional.Children.Add(optionalPicker);
            Row(page, "Optional date", optional, double.NaN, named: false);

            var calendar = new CalendarView { SelectionMode = CalendarViewSelectionMode.Single }.Id("calendar", "Calendar");
            calendar.SelectedDates.Add(Start.Date);
            calendar.SetDisplayDate(Start.Date);
            Initial("calendar", "2026-06-15");
            calendar.SelectedDatesChanged += (s, e) =>
            {
                if (calendar.SelectedDates.Count > 0) Changed("calendar", calendar.SelectedDates[0].Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            };
            Row(page, "Calendar", calendar, 320, 340);
            return page;
        }

        private FrameworkElement ListsPage()
        {
            var grid = new Grid { RowSpacing = 12, ColumnSpacing = 12 };
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Details: a ListView with columns, a check box per row (not the selection), grouped USB / Ethernet.
            var usb = new RowGroup("USB");
            var eth = new RowGroup("Ethernet");
            for (var i = 1; i <= 200; i++)
            {
                var row = new CheckedRow(r => Fixture.Changed("detailsView.checked", r.Cells[0] + "=" + r.Checked),
                    "Camera " + i.ToString("D3", CultureInfo.InvariantCulture), i % 3 == 0 ? "Model B" : "Model A", i % 2 == 0 ? "connected" : "offline");
                (i % 4 == 0 ? eth : usb).Add(row);
            }
            var source = new Microsoft.UI.Xaml.Data.CollectionViewSource { IsSourceGrouped = true, Source = new List<RowGroup> { usb, eth } };
            var details = Lists.Table("detailsView", "Cameras", new[] { ("Serial", 120.0), ("Model", 120.0), ("Status", 120.0) },
                source.View, checks: true, configure: l => l.GroupStyle.Add(new GroupStyle { HeaderTemplate = Lists.Template("<TextBlock Text=\"{Binding}\" FontWeight=\"SemiBold\"/>") }));
            details.List.SelectionChanged += (s, e) => { if (details.List.SelectedItem is TableRow r) Fixture.Changed("detailsView", r.Cells[0]); };
            grid.Children.Add(details.Host);

            var icons = new GridView { BorderThickness = new Thickness(1), BorderBrush = Lists.Border }.Id("iconView", "Icons");
            for (var i = 1; i <= 30; i++) icons.Items.Add("Icon " + i.ToString("D2", CultureInfo.InvariantCulture));
            icons.ItemTemplate = Lists.Template("<StackPanel Width=\"72\" Height=\"60\" Spacing=\"2\"><FontIcon Glyph=\"&#xE7C5;\" FontSize=\"24\"/><TextBlock Text=\"{Binding}\" HorizontalAlignment=\"Center\" FontSize=\"12\"/></StackPanel>");
            icons.SelectionChanged += (s, e) => { if (icons.SelectedItem is string t) Fixture.Changed("iconView", t); };
            Grid.SetColumn(icons, 1);
            grid.Children.Add(icons);

            var virt = Lists.Table("virtualView", "Virtual rows", new[] { ("Row", 160.0), ("Value", 120.0) }, new VirtualRows(100000));
            virt.List.SelectionChanged += (s, e) => { if (virt.List.SelectedItem is TableRow r) Fixture.Changed("virtualView", r.Cells[0]); };
            Grid.SetRow(virt.Host, 1);
            grid.Children.Add(virt.Host);

            var tree = CheckTree();
            Grid.SetRow(tree, 1);
            Grid.SetColumn(tree, 1);
            grid.Children.Add(tree);
            return grid;
        }

        /// <summary>The tree with check boxes: TreeView in multiple selection mode shows a check box per node, and the
        /// checked nodes are its selection (SelectedNodes). The contract's "selection" (one current node) is the node
        /// last invoked (ItemInvoked: a click, Enter or space on it).</summary>
        private FrameworkElement CheckTree()
        {
            var tree = new TreeView { SelectionMode = TreeViewSelectionMode.Multiple, BorderThickness = new Thickness(1), BorderBrush = Lists.Border }.Id("checkTree", "Channels");
            var sensors = new TreeViewNode { Content = "Sensors" };
            sensors.Children.Add(new TreeViewNode { Content = "Sensor A" });
            sensors.Children.Add(new TreeViewNode { Content = "Sensor B" });
            var lazy = new TreeViewNode { Content = "Lazy group" };
            lazy.Children.Add(new TreeViewNode { Content = "(loading)" });
            var chain = new TreeViewNode { Content = "Level 1" };
            var top = chain;
            for (var d = 2; d <= 5; d++)
            {
                var c = new TreeViewNode { Content = "Level " + d };
                chain.Children.Add(c);
                chain = c;
            }
            tree.RootNodes.Add(sensors);
            tree.RootNodes.Add(lazy);
            tree.RootNodes.Add(top);
            tree.Expanding += (s, e) =>
            {
                var n = e.Node;
                if (n != lazy || n.Children.Count != 1 || n.Children[0].Content as string != "(loading)") return;
                // The new children first, then the placeholder out: a node left without children while it
                // expands collapses again.
                for (var i = 1; i <= 3; i++) n.Children.Add(new TreeViewNode { Content = "Lazy item " + i });
                n.Children.RemoveAt(0);
                Fixture.Log("tree loaded lazy");
            };
            static string Path(TreeViewNode n)
            {
                var parts = new List<string>();
                for (var p = n; p != null && p.Content is string; p = p.Parent) parts.Insert(0, (string)p.Content);
                return string.Join("\\", parts);
            }
            tree.ItemInvoked += (s, e) => { if (e.InvokedItem is TreeViewNode n) Fixture.Changed("checkTree", Path(n)); };
            tree.SelectionChanged += (s, e) =>
            {
                foreach (var a in e.AddedItems.OfType<TreeViewNode>()) Fixture.Changed("checkTree.checked", a.Content + "=True");
                foreach (var r in e.RemovedItems.OfType<TreeViewNode>()) Fixture.Changed("checkTree.checked", r.Content + "=False");
            };
            return tree;
        }

        private FrameworkElement ScrollPage()
        {
            var stack = new StackPanel { Spacing = 4, Padding = new Thickness(8) };
            for (var i = 1; i <= 59; i++)
            {
                var n = i;
                stack.Children.Add(new Button { Content = "Button " + i.ToString("D2", CultureInfo.InvariantCulture), Width = 160, Height = 28 }
                    .Id("scrollButton" + i.ToString("D2", CultureInfo.InvariantCulture)).Also(b => b.Click += (s, e) => Fixture.Log("scroll button " + n)));
            }
            stack.Children.Add(new Button { Content = "Far button", Width = 160, Height = 28 }.Id("farButton").Also(b => b.Click += (s, e) => Fixture.Log("far button")));
            var panel = new ScrollViewer { Content = stack, Width = 420, Height = 220, BorderThickness = new Thickness(1), BorderBrush = Lists.Border, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }.Id("scrollPanel", "Scrolling panel");
            panel.ViewChanged += (s, e) => { if (!e.IsIntermediate) Changed("scrollPanel", (int)panel.VerticalOffset); };
            Initial("scrollPanel", "0");
            return panel;
        }

        private FrameworkElement OddPage()
        {
            var page = new StackPanel();
            // "Owner-drawn": an item template that draws a swatch beside the text.
            var owner = new ListView { BorderThickness = new Thickness(1), BorderBrush = Lists.Border }.Id("ownerDrawnList");
            foreach (var c in new[] { "Red", "Green", "Blue" }) owner.Items.Add(c);
            owner.ItemTemplate = Lists.Template("<StackPanel Orientation=\"Horizontal\" Spacing=\"6\"><Rectangle Width=\"14\" Height=\"14\" Stroke=\"Gray\"/><TextBlock Text=\"{Binding}\"/></StackPanel>");
            owner.ContainerContentChanging += (s, a) =>
            {
                if (!a.InRecycleQueue && a.ItemContainer.ContentTemplateRoot is StackPanel sp && sp.Children[0] is Rectangle r)
                    r.Fill = new SolidColorBrush((string)a.Item switch { "Red" => Colors.Red, "Green" => Colors.Green, _ => Colors.Blue });
            };
            owner.SelectionChanged += (s, e) => Changed("ownerDrawnList", owner.SelectedItem);
            Row(page, "Owner-drawn list", owner, 160, 130);
            Row(page, "Painted buttons", new PaintedButtons().Id("paintedButtons"), 300, 32);
            Row(page, "Virtual buttons", new VirtualButtons().Id("virtualButtons"), 300, 32);
            var icon = new Button { Content = new FontIcon { Glyph = "", FontSize = 16 }, Width = 40, Height = 32 }.Id("iconButton");
            icon.Click += (s, e) => Fixture.Log("icon button");
            Row(page, "Icon-only button", icon, 40, 32, named: false);
            Row(page, "Duplicate (left)", new Button { Content = "Apply" }.Id("applyLeft").Also(b => b.Click += (s, e) => Fixture.Log("apply left")), 100, named: false);
            Row(page, "Duplicate (right)", new Button { Content = "Apply" }.Id("applyRight").Also(b => b.Click += (s, e) => Fixture.Log("apply right")), 100, named: false);
            Row(page, "Disabled", new Button { Content = "Disabled action", IsEnabled = false }.Id("disabledButton").Also(b => b.Click += (s, e) => Fixture.Log("disabled clicked")), 160, named: false);
            Row(page, "Hidden", new Button { Content = "Hidden action", Visibility = Visibility.Collapsed }.Id("hiddenButton"), 160, named: false);
            // WinUI has access keys instead of mnemonics: shown on Alt, not part of the text.
            Row(page, "Mnemonic", new Button { Content = "Save settings", AccessKey = "S" }.Id("mnemonicButton").Also(b => b.Click += (s, e) => Fixture.Log("save settings")), 160, named: false);
            return page;
        }

        private FrameworkElement WindowsPage()
        {
            var page = new StackPanel();
            Button Opener(string text, string id, Action open) => new Button { Content = text }.Id(id).Also(b => b.Click += (s, e) => open());
            Row(page, "Modeless", Opener("Open tool window", "openModeless", OpenModeless), 200);
            Row(page, "MDI", Opener("Open documents", "openMdi", OpenDocuments), 200);
            Row(page, "Message box", Opener("Ask a question", "openMessageBox", () =>
            {
                var r = Native.MessageBox(Win.Hwnd(Window), "Discard the changes?", "UIA Fixture", Native.MB_YESNO | Native.MB_ICONQUESTION);
                Fixture.Changed("messageBox", r == Native.IDYES ? "Yes" : "No");
            }), 200);
            Row(page, "Color dialog", Opener("Choose color", "openColor", () =>
            {
                var c = Native.PickColor(Win.Hwnd(Window), 0x0000FF);
                Fixture.Changed("color", c is { } rgb ? "#" + (rgb & 0xFF).ToString("X2") + ((rgb >> 8) & 0xFF).ToString("X2") + ((rgb >> 16) & 0xFF).ToString("X2") : "canceled");
            }), 200);
            Row(page, "Font dialog", Opener("Choose font", "openFont", () =>
            {
                var f = Native.PickFont(Win.Hwnd(Window), Native.GetDpiForWindow(Win.Hwnd(Window)));
                Fixture.Changed("font", f is { } font ? font.Face + " " + font.Points.ToString(CultureInfo.InvariantCulture) : "canceled");
            }), 200);
            var target = new NamedPane { Background = new SolidColorBrush(Colors.WhiteSmoke), BorderBrush = Lists.Border, BorderThickness = new Thickness(1) }.Id("contextTarget", "Context menu target");
            var menu = new MenuFlyout();
            menu.Items.Add(Item("Copy value", "contextCopy"));
            menu.Items.Add(Item("Reset", "contextReset"));
            target.ContextFlyout = menu;
            Row(page, "Context menu", target, 200, 60);
            return page;
        }

        private void OpenModeless()
        {
            var (x, y) = Win.Position(Window);
            var note = new TextBox { Width = 270 }.Id("toolNote", "Note");
            note.TextChanged += (s, e) => Fixture.Changed("toolNote", note.Text);
            var root = new StackPanel { Spacing = 12, Padding = new Thickness(12) };
            root.Children.Add(note);
            Window? w = null;
            var close = new Button { Content = "Close", Width = 80, HorizontalAlignment = HorizontalAlignment.Right }.Id("toolClose");
            close.Click += (s, e) => w?.Close();
            root.Children.Add(close);
            w = Win.Create("Tool window", root, x + 120, y + 120, 300, 120, owner: Window);
            w.Closed += (s, e) => Fixture.Log("tool window closed");
            Win.Show(w);
            Fixture.Log("tool window open");
        }

        /// <summary>WinUI has no MDI: a "Documents" window with the two documents side by side, each a pane named by its title.</summary>
        private void OpenDocuments()
        {
            var (x, y) = Win.Position(Window);
            var root = new Grid { ColumnSpacing = 8, Padding = new Thickness(8) };
            for (var i = 1; i <= 2; i++)
            {
                var n = i;
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var doc = new NamedPane { BorderBrush = Lists.Border, BorderThickness = new Thickness(1), Padding = new Thickness(4), RowSpacing = 4 }.Id("document" + i, "Document " + i);
                doc.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                doc.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                doc.Children.Add(new TextBlock { Text = "Document " + i, FontWeight = FontWeights.SemiBold });
                var box = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Text = "Document " + i }.Id("documentText" + i, "Document text");
                box.TextChanged += (s, e) => Fixture.Changed("document" + n, box.Text);
                Grid.SetRow(box, 1);
                doc.Children.Add(box);
                Grid.SetColumn(doc, i - 1);
                root.Children.Add(doc);
            }
            var w = Win.Create("Documents", root, x + 80, y + 80, 600, 400, owner: Window);
            Win.Show(w);
            Fixture.Log("mdi open");
        }
    }

    /// <summary>A group of table rows, named by its key (the group header shows ToString).</summary>
    internal sealed class RowGroup : List<object>
    {
        public RowGroup(string key) { Key = key; }

        public string Key { get; }

        public override string ToString() => Key;
    }

    internal static class Fluent
    {
        public static T Also<T>(this T e, Action<T> act)
        {
            act(e);
            return e;
        }
    }
}
