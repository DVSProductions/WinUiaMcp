using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace UiaFixture
{
    /// <summary>A row of a table built from a ListView (WinUI 3 has no list view with columns): its cells, named
    /// by its first cell.</summary>
    internal class TableRow
    {
        public TableRow(params string[] cells) { Cells = cells; }

        public string[] Cells { get; }

        /// <summary>The item's UIA name (a ListView item that is not an element is named by its text).</summary>
        public override string ToString() => Cells[0];
    }

    /// <summary>A table: a header row of column titles over a ListView whose item template has one cell per column.</summary>
    internal sealed class Table
    {
        public Table(Grid host, ListView list)
        {
            Host = host;
            List = list;
        }

        public Grid Host { get; }
        public ListView List { get; }
    }

    internal static class Lists
    {
        public static readonly Brush Border = new SolidColorBrush(Colors.Gray);

        public static Button Compact(this Button b)
        {
            b.Padding = new Thickness(2);
            b.FontSize = 12;
            return b;
        }

        public static DataTemplate Template(string xaml)
            => (DataTemplate)XamlReader.Load(
                "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">" + xaml + "</DataTemplate>");

        private static string Columns((string Header, double Width)[] columns, double first)
        {
            var sb = new StringBuilder("<Grid.ColumnDefinitions>");
            if (first > 0) sb.Append("<ColumnDefinition Width=\"").Append(first.ToString(CultureInfo.InvariantCulture)).Append("\"/>");
            foreach (var c in columns) sb.Append("<ColumnDefinition Width=\"").Append(c.Width.ToString(CultureInfo.InvariantCulture)).Append("\"/>");
            return sb.Append("</Grid.ColumnDefinitions>").ToString();
        }

        /// <summary>
        /// A ListView with columns: a header row, and an item template whose cells are filled when a container is
        /// realized (ContainerContentChanging), so a long or virtual source costs only the rows on screen. With
        /// <paramref name="checks"/> the first column is a check box (the template's first child).
        /// </summary>
        public static Table Table(string id, string name, (string Header, double Width)[] columns, object items, bool checks = false, Action<ListView>? configure = null)
        {
            var checkWidth = checks ? 36.0 : 0;
            var header = new Grid { Padding = new Thickness(12, 4, 12, 4), Background = new SolidColorBrush(Colors.Gainsboro) };
            if (checks) header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(checkWidth) });
            for (var i = 0; i < columns.Length; i++)
            {
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(columns[i].Width) });
                var t = new TextBlock { Text = columns[i].Header, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
                Grid.SetColumn(t, i + (checks ? 1 : 0));
                header.Children.Add(t);
            }
            var cells = new StringBuilder();
            if (checks) cells.Append("<CheckBox MinWidth=\"0\" Padding=\"0\" Grid.Column=\"0\"/>");
            for (var i = 0; i < columns.Length; i++)
                cells.Append("<TextBlock VerticalAlignment=\"Center\" Grid.Column=\"").Append(i + (checks ? 1 : 0)).Append("\"/>");
            var list = new ListView
            {
                ItemTemplate = Template("<Grid>" + Columns(columns, checkWidth) + cells + "</Grid>"),
                BorderThickness = new Thickness(1),
                BorderBrush = Border,
            }.Id(id, name);
            configure?.Invoke(list);
            list.ContainerContentChanging += (s, args) =>
            {
                if (args.InRecycleQueue || args.ItemContainer.ContentTemplateRoot is not Grid g) return;
                var row = (TableRow)args.Item;
                var offset = checks ? 1 : 0;
                for (var i = 0; i < row.Cells.Length && i + offset < g.Children.Count; i++)
                    ((TextBlock)g.Children[i + offset]).Text = row.Cells[i];
                if (checks && row is CheckedRow cr && g.Children[0] is CheckBox cb) cr.Bind(cb);
            };
            list.ItemsSource = items;
            var host = new Grid();
            host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            host.Children.Add(header);
            Grid.SetRow(list, 1);
            host.Children.Add(list);
            return new Table(host, list);
        }
    }

    /// <summary>A table row with a check box of its own (the check is not the selection).</summary>
    internal sealed class CheckedRow : TableRow
    {
        // Check boxes whose events are connected (a recycled container keeps its check box). Not the element's
        // Name: WinUI uses x:Name as the automation id when none is set.
        private static readonly System.Collections.Generic.HashSet<CheckBox> Wired = new System.Collections.Generic.HashSet<CheckBox>();

        private readonly Action<CheckedRow> _changed;
        private CheckBox? _box;

        public CheckedRow(Action<CheckedRow> changed, params string[] cells) : base(cells) { _changed = changed; }

        public bool Checked { get; private set; }

        /// <summary>Connects the (recycled) check box of the row's container to this row.</summary>
        public void Bind(CheckBox box)
        {
            if (box.Tag is CheckedRow previous) previous._box = null;
            box.Tag = this;
            _box = box;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, Cells[0]);
            box.IsChecked = Checked;
            if (Wired.Add(box))
            {
                box.Checked += (s, e) => ((CheckedRow)box.Tag).Set(true);
                box.Unchecked += (s, e) => ((CheckedRow)box.Tag).Set(false);
            }
        }

        private void Set(bool value)
        {
            if (Checked == value) return;
            Checked = value;
            _changed(this);
        }
    }

    /// <summary>100,000 rows made on demand: a row is made the first time something reads it, and kept (the list
    /// compares items by identity, so a row read twice must be the same object).</summary>
    internal sealed class VirtualRows : IList
    {
        private readonly int _count;
        private readonly System.Collections.Generic.Dictionary<int, TableRow> _made = new System.Collections.Generic.Dictionary<int, TableRow>();

        public VirtualRows(int count) { _count = count; }

        public object? this[int index]
        {
            get
            {
                if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException(nameof(index));
                if (!_made.TryGetValue(index, out var row))
                    _made[index] = row = new TableRow("Row " + (index + 1).ToString("D6", CultureInfo.InvariantCulture), (index * 7 % 1000).ToString(CultureInfo.InvariantCulture));
                return row;
            }
            set => throw new NotSupportedException();
        }

        public int Count => _count;
        public bool IsFixedSize => true;
        public bool IsReadOnly => true;
        public bool IsSynchronized => false;
        public object SyncRoot => this;

        public int IndexOf(object? value)
        {
            if (value is TableRow r && r.Cells[0].StartsWith("Row ", StringComparison.Ordinal)
                && int.TryParse(r.Cells[0].AsSpan(4), NumberStyles.None, CultureInfo.InvariantCulture, out var n)) return n - 1;
            return -1;
        }

        public bool Contains(object? value) => IndexOf(value) >= 0;
        public int Add(object? value) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
        public void Insert(int index, object? value) => throw new NotSupportedException();
        public void Remove(object? value) => throw new NotSupportedException();
        public void RemoveAt(int index) => throw new NotSupportedException();
        public void CopyTo(Array array, int index) { for (var i = 0; i < _count; i++) array.SetValue(this[i], index + i); }
        public IEnumerator GetEnumerator() { for (var i = 0; i < _count; i++) yield return this[i]; }
    }
}
