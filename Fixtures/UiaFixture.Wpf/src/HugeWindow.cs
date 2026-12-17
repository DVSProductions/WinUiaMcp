using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace UiaFixture.Wpf
{
    /// <summary>The "huge" scenario: long lists (virtualized, as WPF's lists are by default), a deep tree
    /// and a panel of many buttons.</summary>
    internal sealed class HugeWindow : Window
    {
        public HugeWindow()
        {
            var o = Fixture.Options;
            Title = "UIA Fixture: huge (" + Fixture.Framework + ")";
            this.Id("hugeForm");
            Width = 1016;
            Height = 739;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = 60;
            Top = 60;

            var board = new Board();

            var items = new List<string>(o.Items);
            for (var i = 1; i <= o.Items; i++) items.Add("Item " + i.ToString("D5", CultureInfo.InvariantCulture));
            board.Children.Add(new ListBox { ItemsSource = items }.Id("hugeList").Named("Huge list").At(10, 10, 220, 300));

            var rows = new List<HugeRow>(o.Items / 2);
            for (var i = 1; i <= o.Items / 2; i++) rows.Add(new HugeRow("Row " + i.ToString("D5", CultureInfo.InvariantCulture), (i * 3).ToString(CultureInfo.InvariantCulture), i % 2 == 0 ? "on" : "off"));
            var grid = new GridView();
            grid.Columns.Add(new GridViewColumn { Header = "Row", Width = 100, DisplayMemberBinding = new Binding(nameof(HugeRow.Row)) });
            grid.Columns.Add(new GridViewColumn { Header = "Value", Width = 100, DisplayMemberBinding = new Binding(nameof(HugeRow.Value)) });
            grid.Columns.Add(new GridViewColumn { Header = "State", Width = 100, DisplayMemberBinding = new Binding(nameof(HugeRow.State)) });
            board.Children.Add(new ListView { View = grid, ItemsSource = rows }.Id("hugeView").Named("Huge view").At(240, 10, 360, 300));

            var tree = new TreeView().Id("deepTree").Named("Deep tree").At(610, 10, 370, 300);
            var top = new TreeViewItem { Header = "Level 01", IsExpanded = true };
            tree.Items.Add(top);
            var node = top;
            for (var d = 2; d <= 40; d++)
            {
                var child = new TreeViewItem { Header = "Level " + d.ToString("D2", CultureInfo.InvariantCulture), IsExpanded = true };
                node.Items.Add(child);
                node = child;
            }
            for (var s = 1; s <= 200; s++) tree.Items.Add(new TreeViewItem { Header = "Sibling " + s.ToString("D3", CultureInfo.InvariantCulture) });
            board.Children.Add(tree);

            var wrap = new WrapPanel();
            for (var b = 1; b <= 1500; b++)
                wrap.Children.Add(new FixtureButton { Content = "Button " + b.ToString("D4", CultureInfo.InvariantCulture), Width = 90, Height = 24, Margin = new Thickness(3) }.Id("button" + b.ToString("D4", CultureInfo.InvariantCulture)));
            var last = new FixtureButton { Content = "Last button", Width = 90, Height = 24, Margin = new Thickness(3) }.Id("lastButton");
            last.Click += (s, e) => Fixture.Log("last-button");
            wrap.Children.Add(last);
            board.Children.Add(new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
                .Id("buttonPanel").Named("Button panel").At(10, 320, 970, 330));

            var faults = new StackPanel { Orientation = Orientation.Horizontal }.At(12, 660);
            FaultControls.Add(faults);
            board.Children.Add(faults);
            Content = board;
        }

        private sealed class HugeRow
        {
            public HugeRow(string row, string value, string state)
            {
                Row = row;
                Value = value;
                State = state;
            }

            public string Row { get; }
            public string Value { get; }
            public string State { get; }

            public override string ToString() => Row;
        }
    }
}
