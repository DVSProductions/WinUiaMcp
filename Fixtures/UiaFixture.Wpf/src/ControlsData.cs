using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;

namespace UiaFixture.Wpf
{
    /// <summary>Raises PropertyChanged, so the controls bound to an object follow it.</summary>
    internal abstract class Notifier : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
            return true;
        }
    }

    /// <summary>An item of the checked list: a name and a check box.</summary>
    internal sealed class CheckItem : Notifier
    {
        private bool _isChecked;

        public CheckItem(string name) { Name = name; }

        public string Name { get; }

        public bool IsChecked
        {
            get => _isChecked;
            set { if (Set(ref _isChecked, value)) CheckedChanged?.Invoke(this, EventArgs.Empty); }
        }

        public event EventHandler? CheckedChanged;

        public override string ToString() => Name;
    }

    /// <summary>A row of the "Cameras" list view.</summary>
    internal sealed class CameraRow : Notifier
    {
        private bool _isChecked;

        public CameraRow(int i)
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

        public bool IsChecked
        {
            get => _isChecked;
            set { if (Set(ref _isChecked, value)) Fixture.Changed("detailsView.checked", Serial + "=" + value); }
        }

        public override string ToString() => Serial;
    }

    /// <summary>A row of the virtual list, made when asked for.</summary>
    internal sealed class VirtualRow
    {
        public VirtualRow(int index) { Index = index; }

        public int Index { get; }
        public string Row => "Row " + (Index + 1).ToString("D6", CultureInfo.InvariantCulture);
        public string Value => (Index * 7 % 1000).ToString(CultureInfo.InvariantCulture);

        public override bool Equals(object? obj) => obj is VirtualRow r && r.Index == Index;
        public override int GetHashCode() => Index;
        public override string ToString() => Row;
    }

    /// <summary>100,000 rows that exist only when the list asks for one (WinForms' VirtualMode list view).</summary>
    internal sealed class VirtualRows : IList
    {
        private const int Size = 100000;

        public object? this[int index]
        {
            get => index >= 0 && index < Size ? new VirtualRow(index) : throw new ArgumentOutOfRangeException(nameof(index));
            set => throw new NotSupportedException();
        }

        public int Count => Size;
        public bool IsFixedSize => true;
        public bool IsReadOnly => true;
        public bool IsSynchronized => false;
        public object SyncRoot => this;
        public int Add(object? value) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
        public bool Contains(object? value) => IndexOf(value) >= 0;
        public int IndexOf(object? value) => value is VirtualRow r && r.Index >= 0 && r.Index < Size ? r.Index : -1;
        public void Insert(int index, object? value) => throw new NotSupportedException();
        public void Remove(object? value) => throw new NotSupportedException();
        public void RemoveAt(int index) => throw new NotSupportedException();

        public void CopyTo(Array array, int index)
        {
            for (var i = 0; i < Size; i++) array.SetValue(new VirtualRow(i), index + i);
        }

        public IEnumerator GetEnumerator()
        {
            for (var i = 0; i < Size; i++) yield return new VirtualRow(i);
        }
    }

    /// <summary>A node of the "Channels" tree.</summary>
    internal sealed class TreeNode : Notifier
    {
        private bool _isChecked;
        private bool _isExpanded;

        public TreeNode(string text, TreeNode? parent = null)
        {
            Text = text;
            Parent = parent;
        }

        public string Text { get; }
        public TreeNode? Parent { get; }
        public ObservableCollection<TreeNode> Children { get; } = new ObservableCollection<TreeNode>();

        /// <summary>Set on the node whose children come on first expand ("(loading)" until then).</summary>
        public bool Lazy { get; set; }

        public TreeNode Add(string text)
        {
            var n = new TreeNode(text, this);
            Children.Add(n);
            return n;
        }

        public string Path => Parent is null ? Text : Parent.Path + "\\" + Text;

        public bool IsChecked
        {
            get => _isChecked;
            set { if (Set(ref _isChecked, value)) Fixture.Changed("checkTree.checked", Text + "=" + value); }
        }

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (value && Lazy && Children.Count == 1 && Children[0].Text == "(loading)")
                {
                    Children.Clear();
                    for (var i = 1; i <= 3; i++) Add("Lazy item " + i.ToString(CultureInfo.InvariantCulture));
                    Fixture.Log("tree loaded lazy");
                }
                Set(ref _isExpanded, value);
            }
        }

        public override string ToString() => Text;
    }

    /// <summary>A row of the data grid; a committed change logs "changed grid[&lt;name&gt;,&lt;column&gt;]=&lt;value&gt;".</summary>
    internal sealed class GridRow : Notifier
    {
        private string _name;
        private bool _enabled;
        private string _mode = "Auto";
        private string _value;

        public GridRow(int i)
        {
            _name = "Item " + i.ToString("D3", CultureInfo.InvariantCulture);
            _enabled = i % 2 == 0;
            _value = (i * 10).ToString(CultureInfo.InvariantCulture);
        }

        public string Name { get => _name; set { var old = _name; if (Set(ref _name, value)) Log(old, "Name", value); } }
        public bool Enabled { get => _enabled; set { if (Set(ref _enabled, value)) Log(_name, "Enabled", value); } }
        public string Mode { get => _mode; set { if (Set(ref _mode, value)) Log(_name, "Mode", value); } }
        public string Value { get => _value; set { if (Set(ref _value, value)) Log(_name, "Value", value); } }

        private static void Log(string row, string column, object value) => Fixture.Changed("grid[" + row + "," + column + "]", value);

        public override string ToString() => _name;
    }

    /// <summary>What the property editor edits; a committed change logs "changed prop.&lt;property&gt;=&lt;value&gt;".</summary>
    internal sealed class CameraSettings : Notifier
    {
        public static readonly string[] Modes = { "Auto", "Manual", "Off" };

        private string _name = "Model A";
        private string _emissivity = 0.95.ToString(CultureInfo.CurrentCulture);
        private bool _enabled = true;
        private string _mode = "Auto";
        private string _color = "Red";
        private string _started = new DateTime(2026, 6, 15, 8, 30, 0).ToString("g", CultureInfo.CurrentCulture);

        public string Name { get => _name; set { if (Set(ref _name, value)) Fixture.Changed("prop.Name", value); } }

        /// <summary>The emissivity as the user reads and types it (system culture); logged invariant.</summary>
        public string Emissivity
        {
            get => _emissivity;
            set
            {
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out var d)) return;
                if (Set(ref _emissivity, value)) Fixture.Changed("prop.Emissivity", d);
            }
        }

        public bool Enabled { get => _enabled; set { if (Set(ref _enabled, value)) Fixture.Changed("prop.Enabled", value); } }
        public string Mode { get => _mode; set { if (Set(ref _mode, value)) Fixture.Changed("prop.Mode", value); } }
        public string Color { get => _color; set { if (Set(ref _color, value)) Fixture.Changed("prop.Color", value); } }

        public string Started
        {
            get => _started;
            set
            {
                if (!DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out var d)) return;
                if (Set(ref _started, value)) Fixture.Changed("prop.Started", d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            }
        }
    }
}
