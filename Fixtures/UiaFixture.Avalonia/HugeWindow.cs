using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace UiaFixture
{
    /// <summary>The "huge" scenario: long lists, a deep tree and a panel of many buttons.</summary>
    internal sealed class HugeWindow : FixtureWindow
    {
        public sealed record HugeRow(string Row, string Value, string State)
        {
            public override string ToString() => Row;
        }

        public HugeWindow()
        {
            var o = Fixture.Options;
            Title = "UIA Fixture: huge (" + Fixture.Framework + ")";
            PlaceAt(60, 60, 1000, 700);

            var items = new List<string>(o.Items);
            for (var i = 1; i <= o.Items; i++) items.Add("Item " + i.ToString("D5", CultureInfo.InvariantCulture));
            var list = new ListBox { ItemsSource = items, Width = 220, Height = 300 }.Id("hugeList", "Huge list");

            var rows = new List<HugeRow>(o.Items / 2);
            for (var i = 1; i <= o.Items / 2; i++)
                rows.Add(new HugeRow("Row " + i.ToString("D5", CultureInfo.InvariantCulture), (i * 3).ToString(CultureInfo.InvariantCulture), i % 2 == 0 ? "on" : "off"));
            var view = new TableView { ItemsSource = rows, Width = 360, Height = 300 }.Id("hugeView", "Huge view");
            view.Columns.Add(Column<HugeRow>("Row", r => r.Row));
            view.Columns.Add(Column<HugeRow>("Value", r => r.Value));
            view.Columns.Add(Column<HugeRow>("State", r => r.State));

            var tree = new TreeView { Width = 370, Height = 300 }.Id("deepTree", "Deep tree");
            var top = new TreeViewItem { Header = "Level 01", IsExpanded = true };
            var node = top;
            for (var d = 2; d <= 40; d++)
            {
                var child = new TreeViewItem { Header = "Level " + d.ToString("D2", CultureInfo.InvariantCulture), IsExpanded = true };
                node.Items.Add(child);
                node = child;
            }
            tree.Items.Add(top);
            for (var s = 1; s <= 200; s++) tree.Items.Add(new TreeViewItem { Header = "Sibling " + s.ToString("D3", CultureInfo.InvariantCulture) });

            var buttons = new WrapPanel();
            for (var b = 1; b <= 1500; b++)
            {
                var text = "Button " + b.ToString("D4", CultureInfo.InvariantCulture);
                buttons.Children.Add(new FixtureButton { Content = text, Width = 90, Height = 24, Padding = new Thickness(2), FontSize = 11 }.Id("button" + b.ToString("D4", CultureInfo.InvariantCulture)));
            }
            var last = new FixtureButton { Content = "Last button", Width = 90, Height = 24, Padding = new Thickness(2), FontSize = 11 }.Id("lastButton");
            last.Click += (s, e) => Fixture.Log("last-button");
            buttons.Children.Add(last);
            var panel = new ScrollViewer { Content = buttons, Width = 970, Height = 330 }.Id("buttonPanel", "Button panel");

            var body = Ui.Vertical(10, Ui.Horizontal(10, list, view, tree), panel, FaultControls.Row());
            body.Margin = new Thickness(10);
            Content = body;
        }

        public static TableViewColumn Column<T>(string header, System.Func<T, string> text, double width = 110)
            => new TableViewColumn
            {
                Header = header,
                Width = new GridLength(width),
                CellTemplate = new FuncDataTemplate<T>((item, _) => new TextBlock { Text = item is null ? "" : text(item) }),
            };
    }
}
