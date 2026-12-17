using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UiaFixture.Wpf
{
    internal enum SpinKind { Number, Domain, DateTime }

    /// <summary>
    /// WPF has no spin box: this is the usual stand-in (a text box with up and down buttons, like the
    /// WPF Toolkit's up-down controls), in three kinds: a number (WinForms' NumericUpDown), a word from a
    /// list (DomainUpDown) and a date and time in a fixed format (a DateTimePicker with a custom format
    /// or spin buttons). UIA shows it as a Spinner with a Value pattern (a number also RangeValue), with
    /// its edit and its two buttons as children.
    /// A number or a word takes typed text when the app reads it, when Enter is pressed or when focus
    /// leaves the field, as WinForms' spin boxes do; a date and time takes it as soon as it parses, as a
    /// date/time picker does.
    /// </summary>
    internal sealed class SpinBox : Grid
    {
        private readonly TextBox _text = new TextBox { VerticalContentAlignment = VerticalAlignment.Center, BorderThickness = new Thickness(0) };
        private bool _setting;
        private decimal _value;
        private int _index = -1;
        private DateTime _date;

        public SpinKind Kind { get; }
        public decimal Minimum { get; set; }
        public decimal Maximum { get; set; } = 100;
        public int Decimals { get; set; }
        public IReadOnlyList<string> Items { get; }
        public string Format { get; }

        /// <summary>Raised when the committed value changes (not on every keystroke of a number or a word).</summary>
        public event EventHandler? ValueChanged;

        private SpinBox(SpinKind kind, IReadOnlyList<string>? items, string? format)
        {
            Kind = kind;
            Items = items ?? Array.Empty<string>();
            Format = format ?? "";
            Height = 24;
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            var border = new Border { BorderBrush = SystemColors.ControlDarkBrush, BorderThickness = new Thickness(1), Child = _text };
            Grid.SetColumnSpan(border, 2);
            Children.Add(border);
            var buttons = new UniformGrid { Rows = 2, Columns = 1, Margin = new Thickness(0, 1, 1, 1) };
            var up = new RepeatButton { Content = "▴", FontSize = 8, Padding = new Thickness(0) }.Named("Up");
            var down = new RepeatButton { Content = "▾", FontSize = 8, Padding = new Thickness(0) }.Named("Down");
            up.Click += (s, e) => Step(+1);
            down.Click += (s, e) => Step(-1);
            buttons.Children.Add(up);
            buttons.Children.Add(down);
            Grid.SetColumn(buttons, 1);
            Children.Add(buttons);
            _text.Margin = new Thickness(0, 0, 18, 0);
            _text.LostKeyboardFocus += (s, e) => Commit();
            _text.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) Commit();
                else if (e.Key == Key.Up) { Step(+1); e.Handled = true; }
                else if (e.Key == Key.Down) { Step(-1); e.Handled = true; }
            };
            _text.TextChanged += (s, e) =>
            {
                if (!_setting && Kind == SpinKind.DateTime) CommitDate(restore: false);
            };
        }

        public static SpinBox Number(decimal min, decimal max, decimal value, int decimals = 0)
        {
            var b = new SpinBox(SpinKind.Number, null, null) { Minimum = min, Maximum = max, Decimals = decimals };
            b.SetNumber(value, raise: false);
            return b;
        }

        public static SpinBox Domain(IReadOnlyList<string> items, int selected)
        {
            var b = new SpinBox(SpinKind.Domain, items, null);
            b.SetIndex(selected, raise: false);
            return b;
        }

        public static SpinBox DateAndTime(string format, DateTime value)
        {
            var b = new SpinBox(SpinKind.DateTime, null, format);
            b.SetDate(value, raise: false);
            return b;
        }

        /// <summary>What the field shows now (typed text included).</summary>
        public string Text => _text.Text;

        /// <summary>The number; reading it takes typed text first, as WinForms' NumericUpDown does.</summary>
        public decimal Value
        {
            get
            {
                Commit();
                return _value;
            }
            set => SetNumber(value, raise: true);
        }

        /// <summary>The number as last taken, without reading typed text.</summary>
        public decimal CommittedValue => _value;

        /// <summary>The selected word, or null.</summary>
        public string? SelectedItem => _index >= 0 && _index < Items.Count ? Items[_index] : null;

        public DateTime Date
        {
            get => _date;
            set => SetDate(value, raise: true);
        }

        /// <summary>A decimal without the trailing zeros its scale keeps (12.50 is logged as 12.5).</summary>
        public static string Invariant(decimal d) => (d / 1.000000000000000000000000000000000m).ToString(CultureInfo.InvariantCulture);

        private void SetText(string text)
        {
            _setting = true;
            try { _text.Text = text; }
            finally { _setting = false; }
        }

        private void SetNumber(decimal value, bool raise)
        {
            value = Math.Max(Minimum, Math.Min(Maximum, value));
            var changed = value != _value;
            _value = value;
            SetText(value.ToString("F" + Decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentCulture));
            if (changed && raise) ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        private void SetIndex(int index, bool raise)
        {
            if (Items.Count == 0) return;
            index = Math.Max(0, Math.Min(Items.Count - 1, index));
            var changed = index != _index;
            _index = index;
            SetText(Items[index]);
            if (changed && raise) ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        private void SetDate(DateTime value, bool raise)
        {
            value = new DateTime(value.Year, value.Month, value.Day, value.Hour, value.Minute, value.Second);
            var changed = value != _date;
            _date = value;
            SetText(value.ToString(Format, CultureInfo.CurrentCulture));
            if (changed && raise) ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Takes typed text: a number or a word that fits, else the field shows the value again.</summary>
        public void Commit()
        {
            switch (Kind)
            {
                case SpinKind.Number:
                    if (decimal.TryParse(_text.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var d)) SetNumber(d, raise: true);
                    else SetNumber(_value, raise: false);
                    break;
                case SpinKind.Domain:
                    var t = _text.Text.Trim();
                    var i = IndexOf(t, exact: true);
                    if (i < 0) i = IndexOf(t, exact: false);
                    if (i >= 0) SetIndex(i, raise: true);
                    // A word that is not in the list stays as typed (DomainUpDown keeps it too).
                    break;
                default:
                    CommitDate(restore: true);
                    break;
            }
        }

        private int IndexOf(string text, bool exact)
        {
            for (var i = 0; i < Items.Count; i++)
            {
                if (exact ? string.Equals(Items[i], text, StringComparison.CurrentCultureIgnoreCase)
                          : text.Length > 0 && Items[i].StartsWith(text, StringComparison.CurrentCultureIgnoreCase))
                    return i;
            }
            return -1;
        }

        private void CommitDate(bool restore)
        {
            if (DateTime.TryParseExact(_text.Text, Format, CultureInfo.CurrentCulture, DateTimeStyles.None, out var parsed))
            {
                // A format without a date keeps the date (a time-only picker changes the time of its day).
                if (!Format.Contains("d") && !Format.Contains("y")) parsed = _date.Date + parsed.TimeOfDay;
                if (parsed != _date)
                {
                    _date = parsed;
                    ValueChanged?.Invoke(this, EventArgs.Empty);
                }
            }
            else if (restore) SetDate(_date, raise: false);
        }

        private void Step(int direction)
        {
            switch (Kind)
            {
                case SpinKind.Number:
                    Commit();
                    SetNumber(_value + direction, raise: true);
                    break;
                case SpinKind.Domain:
                    // DomainUpDown lists from the top: "up" goes to the previous item.
                    SetIndex(_index - direction, raise: true);
                    break;
                default:
                    CommitDate(restore: true);
                    var hasDate = Format.Contains("d");
                    SetDate(hasDate ? _date.AddDays(direction) : _date.AddMinutes(direction), raise: true);
                    break;
            }
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new SpinBoxPeer(this);

        /// <summary>UIA's view of the spin box: a Spinner whose Value is the field's text.</summary>
        private sealed class SpinBoxPeer : FrameworkElementAutomationPeer, IValueProvider, IRangeValueProvider
        {
            public SpinBoxPeer(SpinBox owner) : base(owner) { }

            private SpinBox Box => (SpinBox)Owner;

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Spinner;
            protected override string GetClassNameCore() => "SpinBox";

            public override object? GetPattern(PatternInterface patternInterface)
            {
                if (patternInterface == PatternInterface.Value) return this;
                if (patternInterface == PatternInterface.RangeValue && Box.Kind == SpinKind.Number) return this;
                return base.GetPattern(patternInterface);
            }

            // Value
            bool IValueProvider.IsReadOnly => !Box.IsEnabled;
            string IValueProvider.Value => Box.Text;

            void IValueProvider.SetValue(string value)
            {
                if (!IsEnabled()) throw new ElementNotEnabledException();
                Box._text.Text = value;
            }

            // RangeValue (numbers only)
            double IRangeValueProvider.Value => (double)Box.CommittedValue;
            bool IRangeValueProvider.IsReadOnly => !Box.IsEnabled;
            double IRangeValueProvider.Maximum => (double)Box.Maximum;
            double IRangeValueProvider.Minimum => (double)Box.Minimum;
            double IRangeValueProvider.LargeChange => 10;
            double IRangeValueProvider.SmallChange => 1;

            void IRangeValueProvider.SetValue(double value)
            {
                if (!IsEnabled()) throw new ElementNotEnabledException();
                if (value < (double)Box.Minimum || value > (double)Box.Maximum) throw new ArgumentOutOfRangeException(nameof(value));
                Box.Value = (decimal)value;
            }
        }
    }
}
