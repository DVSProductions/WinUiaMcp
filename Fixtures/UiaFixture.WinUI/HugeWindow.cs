using System.Collections.Generic;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace UiaFixture
{
    /// <summary>The "huge" scenario: a long list, a long table, a deep tree and a panel of many buttons.</summary>
    internal static class HugeWindow
    {
        public static Window Create()
        {
            var o = Fixture.Options;
            var root = new Grid { Padding = new Thickness(10), RowSpacing = 10, ColumnSpacing = 10 };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(300) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var items = new List<string>(o.Items);
            for (var i = 1; i <= o.Items; i++) items.Add("Item " + i.ToString("D5", CultureInfo.InvariantCulture));
            var list = new ListView { ItemsSource = items, BorderThickness = new Thickness(1), BorderBrush = Lists.Border }.Id("hugeList", "Huge list");
            // Not in the contract: which item a selection reached (a recycled container can carry another item).
            list.SelectionChanged += (s, e) => { if (list.SelectedItem is string t) Fixture.Changed("hugeList", t); };
            root.Children.Add(list);

            var rows = new List<TableRow>(o.Items / 2);
            for (var i = 1; i <= o.Items / 2; i++)
                rows.Add(new TableRow("Row " + i.ToString("D5", CultureInfo.InvariantCulture), (i * 3).ToString(CultureInfo.InvariantCulture), i % 2 == 0 ? "on" : "off"));
            var table = Lists.Table("hugeView", "Huge view", new[] { ("Row", 100.0), ("Value", 100.0), ("State", 100.0) }, rows);
            Grid.SetColumn(table.Host, 1);
            root.Children.Add(table.Host);

            var tree = new TreeView { BorderThickness = new Thickness(1), BorderBrush = Lists.Border }.Id("deepTree", "Deep tree");
            var node = new TreeViewNode { Content = "Level 01", IsExpanded = true };
            tree.RootNodes.Add(node);
            for (var d = 2; d <= 40; d++)
            {
                var child = new TreeViewNode { Content = "Level " + d.ToString("D2", CultureInfo.InvariantCulture), IsExpanded = true };
                node.Children.Add(child);
                node = child;
            }
            for (var s = 1; s <= 200; s++) tree.RootNodes.Add(new TreeViewNode { Content = "Sibling " + s.ToString("D3", CultureInfo.InvariantCulture) });
            tree.SelectionChanged += (s, e) => { if (tree.SelectedNode?.Content is string t) Fixture.Changed("deepTree", t); };
            Grid.SetColumn(tree, 2);
            root.Children.Add(tree);

            // A wrapping panel that is not virtualized: every button exists, as in a WinForms flow panel.
            var wrap = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 94, ItemHeight = 30 };
            for (var b = 1; b <= 1500; b++)
            {
                var n = b.ToString("D4", CultureInfo.InvariantCulture);
                wrap.Children.Add(Build.Button("Button " + n, "button" + n).Sized(90, 26).Compact());
            }
            wrap.Children.Add(Build.Button("Last button", "lastButton", () => Fixture.Log("last-button")).Sized(90, 26).Compact());
            var panel = new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }.Id("buttonPanel", "Button panel");
            Grid.SetRow(panel, 1);
            Grid.SetColumnSpan(panel, 3);
            root.Children.Add(panel);

            var faults = Build.FaultControls();
            Grid.SetRow(faults, 2);
            Grid.SetColumnSpan(faults, 3);
            root.Children.Add(faults);

            return Win.Create("UIA Fixture: huge (" + Fixture.Framework + ")", root, 60, 60, 1000, 700);
        }
    }
}
