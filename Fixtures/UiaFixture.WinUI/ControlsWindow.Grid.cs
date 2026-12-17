using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using CommunityToolkit.WinUI.UI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;

namespace UiaFixture
{
    internal sealed partial class ControlsWindow
    {
        private static readonly string[] Modes = { "Auto", "Manual", "Off" };

        /// <summary>The data grid: the Windows Community Toolkit DataGrid (WinUI 3 has none of its own), bound
        /// two-way to rows that log each committed change.</summary>
        private static FrameworkElement GridPage()
        {
            var rows = new ObservableCollection<GridRow>();
            for (var i = 1; i <= 500; i++) rows.Add(new GridRow("Item " + i.ToString("D3", CultureInfo.InvariantCulture), i % 2 == 0, "Auto", (i * 10).ToString(CultureInfo.InvariantCulture)));
            var grid = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserSortColumns = true,
                ItemsSource = rows,
                GridLinesVisibility = DataGridGridLinesVisibility.All,
                SelectionMode = DataGridSelectionMode.Single,
            }.Id("grid", "Items");
            Binding Two(string path) => new Binding { Path = new PropertyPath(path), Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged };
            grid.Columns.Add(new DataGridTextColumn { Header = "Name", Tag = "Name", Binding = Two("Name"), Width = new DataGridLength(160) });
            grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Enabled", Tag = "Enabled", Binding = Two("Enabled"), Width = new DataGridLength(90) });
            grid.Columns.Add(new DataGridComboBoxColumn { Header = "Mode", Tag = "Mode", ItemsSource = Modes, Binding = Two("Mode"), Width = new DataGridLength(120) });
            grid.Columns.Add(new DataGridTextColumn { Header = "Value", Tag = "Value", Binding = Two("Value"), Width = new DataGridLength(120) });
            grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = "Action",
                Tag = "Action",
                IsReadOnly = true,
                CellTemplate = Lists.Template("<Button Content=\"Run\" Padding=\"8,0\" Command=\"{Binding Run}\"/>"),
                Width = new DataGridLength(90),
            });
            grid.Sorting += (s, e) =>
            {
                var tag = (string)e.Column.Tag;
                if (tag == "Action") return;
                var dir = e.Column.SortDirection == DataGridSortDirection.Ascending ? DataGridSortDirection.Descending : DataGridSortDirection.Ascending;
                Func<GridRow, IComparable> key = tag switch
                {
                    "Name" => r => r.Name,
                    "Enabled" => r => r.Enabled,
                    "Mode" => r => r.Mode,
                    _ => r => double.TryParse(r.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.MaxValue,
                };
                var sorted = dir == DataGridSortDirection.Ascending ? rows.OrderBy(key).ToList() : rows.OrderByDescending(key).ToList();
                rows.Clear();
                foreach (var r in sorted) rows.Add(r);
                foreach (var c in grid.Columns) c.SortDirection = null;
                e.Column.SortDirection = dir;
                Fixture.Changed("grid.sort", tag + " " + dir);
            };
            return grid;
        }

        /// <summary>
        /// WinUI has no property grid: the nearest equivalent is a settings form over the object, grouped by
        /// category (Camera, Look), each editor named like its property. A text field commits when it loses focus
        /// or on Enter, as a two-way binding of TextBox.Text does; the other editors commit at once.
        /// </summary>
        private static FrameworkElement PropertiesPage()
        {
            var form = new NamedPane().Id("properties", "Properties");
            var stack = new StackPanel { Spacing = 6, Width = 460, HorizontalAlignment = HorizontalAlignment.Left };
            form.Children.Add(stack);
            void Header(string text) => stack.Children.Add(new TextBlock { Text = text, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
            // Each editor labelled the WinUI way, by its Header (which is also its UIA name).
            void Property(string name, FrameworkElement editor)
            {
                switch (editor)
                {
                    case TextBox t: t.Header = name; break;
                    case NumberBox n: n.Header = name; break;
                    case ToggleSwitch s: s.Header = name; break;
                    case ComboBox c: c.Header = name; break;
                }
                editor.Id("prop" + name, name); // a ToggleSwitch's own name would add its state ("Enabled True")
                editor.HorizontalAlignment = HorizontalAlignment.Left;
                editor.MinWidth = 200;
                stack.Children.Add(editor);
            }
            void Committed(string property, ref string last, string value)
            {
                if (value == last) return;
                last = value;
                Fixture.Changed("prop." + property, value);
            }

            Header("Camera");
            var name = new TextBox { Text = "Model A" };
            var lastName = name.Text;
            void CommitName() => Committed("Name", ref lastName, name.Text);
            name.LostFocus += (s, e) => CommitName();
            name.KeyDown += (s, e) => { if (e.Key == Windows.System.VirtualKey.Enter) CommitName(); };
            Property("Name", name);

            var emissivity = new NumberBox { Value = 0.95, Minimum = 0, Maximum = 1, SmallChange = 0.01, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
            var lastEmissivity = "0.95";
            emissivity.ValueChanged += (s, e) => Committed("Emissivity", ref lastEmissivity, emissivity.Value.ToString(CultureInfo.InvariantCulture));
            Property("Emissivity", emissivity);

            var enabled = new ToggleSwitch { IsOn = true, OnContent = "True", OffContent = "False" };
            var lastEnabled = "True";
            enabled.Toggled += (s, e) => Committed("Enabled", ref lastEnabled, enabled.IsOn ? "True" : "False");
            Property("Enabled", enabled);

            var mode = new ComboBox { Width = 160 };
            foreach (var m in Modes) mode.Items.Add(m);
            mode.SelectedIndex = 0;
            var lastMode = "Auto";
            mode.SelectionChanged += (s, e) => Committed("Mode", ref lastMode, (string)mode.SelectedItem);
            Property("Mode", mode);

            Header("Look");
            var color = new ComboBox { Width = 160 };
            foreach (var c in new[] { "Red", "Green", "Blue", "Black", "White" }) color.Items.Add(c);
            color.SelectedIndex = 0;
            var lastColor = "Red";
            color.SelectionChanged += (s, e) => Committed("Color", ref lastColor, (string)color.SelectedItem);
            Property("Color", color);

            var started = new TextBox { Text = Start.ToString("g", CultureInfo.CurrentCulture) };
            var lastStarted = Fixture.Stamp(Start);
            void CommitStarted()
            {
                if (DateTime.TryParse(started.Text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var d)) Committed("Started", ref lastStarted, Fixture.Stamp(d));
            }
            started.LostFocus += (s, e) => CommitStarted();
            started.KeyDown += (s, e) => { if (e.Key == Windows.System.VirtualKey.Enter) CommitStarted(); };
            Property("Started", started);
            return form;
        }
    }

    /// <summary>A data grid row; each property logs its committed change.</summary>
    [WinRT.GeneratedBindableCustomProperty]
    internal sealed partial class GridRow : INotifyPropertyChanged
    {
        private string _name;
        private bool _enabled;
        private string _mode;
        private string _value;

        public GridRow(string name, bool enabled, string mode, string value)
        {
            _name = name;
            _enabled = enabled;
            _mode = mode;
            _value = value;
            Run = new RunCommand(this);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Name { get => _name; set => Set(ref _name, value); }
        public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
        public string Mode { get => _mode; set => Set(ref _mode, value); }
        public string Value { get => _value; set => Set(ref _value, value); }
        public ICommand Run { get; }

        private void Set<T>(ref T field, T value, [CallerMemberName] string property = "")
        {
            if (Equals(field, value)) return;
            var row = _name;
            field = value;
            Fixture.Changed("grid[" + row + "," + property + "]", value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }

        public override string ToString() => _name;

        private sealed class RunCommand : ICommand
        {
            private readonly GridRow _row;

            public RunCommand(GridRow row) { _row = row; }

            public event EventHandler? CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object? parameter) => true;
            public void Execute(object? parameter) => Fixture.Log("grid run " + _row.Name);
        }
    }
}
