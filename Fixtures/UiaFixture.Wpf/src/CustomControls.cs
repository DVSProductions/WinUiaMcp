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
using System.Windows.Media;
using System.Windows.Threading;

namespace UiaFixture.Wpf
{
    /// <summary>
    /// WPF has no split button: a button part and an arrow part side by side, the arrow opening a menu.
    /// UIA shows it as one SplitButton with Invoke (the button part) and ExpandCollapse (the menu), as
    /// WinForms' ToolStripSplitButton is shown; the two parts are not children of their own.
    /// </summary>
    internal sealed class SplitButton : StackPanel
    {
        private readonly Button _main;
        private readonly ContextMenu _menu = new ContextMenu();

        public event RoutedEventHandler? ButtonClick;

        public SplitButton(string text)
        {
            Orientation = Orientation.Horizontal;
            _main = new Button { Content = text, Padding = new Thickness(4, 1, 4, 1) };
            var arrow = new Button { Content = "▾", Padding = new Thickness(2, 1, 2, 1) };
            _main.Click += (s, e) => ButtonClick?.Invoke(this, e);
            arrow.Click += (s, e) => IsDropDownOpen = true;
            Children.Add(_main);
            Children.Add(arrow);
            _menu.PlacementTarget = this;
            _menu.Placement = PlacementMode.Bottom;
            _menu.Opened += (s, e) => Peer()?.RaiseExpandCollapse(false, true);
            _menu.Closed += (s, e) => Peer()?.RaiseExpandCollapse(true, false);
            this.Named(text);
        }

        public ItemCollection Items => _menu.Items;

        public bool IsDropDownOpen
        {
            get => _menu.IsOpen;
            set => _menu.IsOpen = value;
        }

        private SplitButtonPeer? Peer() => UIElementAutomationPeer.FromElement(this) as SplitButtonPeer;

        protected override AutomationPeer OnCreateAutomationPeer() => new SplitButtonPeer(this);

        private sealed class SplitButtonPeer : FrameworkElementAutomationPeer, IInvokeProvider, IExpandCollapseProvider
        {
            public SplitButtonPeer(SplitButton owner) : base(owner) { }

            private SplitButton Split => (SplitButton)Owner;

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.SplitButton;
            protected override string GetClassNameCore() => "SplitButton";
            protected override List<AutomationPeer>? GetChildrenCore() => null;
            protected override bool IsKeyboardFocusableCore() => true;

            public override object? GetPattern(PatternInterface patternInterface)
                => patternInterface == PatternInterface.Invoke || patternInterface == PatternInterface.ExpandCollapse ? this : base.GetPattern(patternInterface);

            void IInvokeProvider.Invoke()
            {
                if (!IsEnabled()) throw new ElementNotEnabledException();
                // As WPF's own buttons do: the click runs from the dispatcher, after the UIA call returned.
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => Split.ButtonClick?.Invoke(Split, new RoutedEventArgs())));
            }

            ExpandCollapseState IExpandCollapseProvider.ExpandCollapseState => Split.IsDropDownOpen ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

            void IExpandCollapseProvider.Expand()
            {
                if (!IsEnabled()) throw new ElementNotEnabledException();
                Split.IsDropDownOpen = true;
            }

            void IExpandCollapseProvider.Collapse() => Split.IsDropDownOpen = false;

            public void RaiseExpandCollapse(bool wasOpen, bool isOpen)
                => RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty,
                    wasOpen ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed,
                    isOpen ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed);
        }
    }

    /// <summary>
    /// WPF has no masked text box: a text box that keeps the mask "00.00.0000" (digits, literal dots,
    /// '_' for a digit not entered yet). Typing overwrites the next digit, Backspace clears one, a paste
    /// or a text set from outside (UIA's Value pattern) is taken when it fits the mask, else the text
    /// before it comes back.
    /// </summary>
    internal sealed class MaskedTextBox : TextBox
    {
        private const string Mask = "00.00.0000";
        private string _good;
        private bool _fixing;

        public MaskedTextBox(string text)
        {
            _good = Fits(text) ? text : "__.__.____";
            Text = _good;
            MaxLength = Mask.Length;
            DataObject.AddPastingHandler(this, OnPaste);
        }

        /// <summary>Raised when the text changes to one that fits the mask.</summary>
        public event EventHandler? MaskedTextChanged;

        private static bool Fits(string text)
        {
            if (text.Length != Mask.Length) return false;
            for (var i = 0; i < Mask.Length; i++)
            {
                if (Mask[i] == '0' ? !(char.IsDigit(text[i]) || text[i] == '_') : text[i] != Mask[i]) return false;
            }
            return true;
        }

        protected override void OnTextChanged(TextChangedEventArgs e)
        {
            base.OnTextChanged(e);
            if (_fixing) return;
            if (Fits(Text))
            {
                if (Text == _good) return;
                _good = Text;
                MaskedTextChanged?.Invoke(this, EventArgs.Empty);
            }
            else Put(_good, CaretIndex);
        }

        private void Put(string text, int caret)
        {
            _fixing = true;
            try
            {
                Text = text;
                CaretIndex = Math.Min(Math.Max(0, caret), text.Length);
            }
            finally { _fixing = false; }
            if (text != _good && Fits(text))
            {
                _good = text;
                MaskedTextChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnPreviewTextInput(TextCompositionEventArgs e)
        {
            e.Handled = true;
            var pos = CaretIndex;
            foreach (var ch in e.Text)
            {
                if (!char.IsDigit(ch)) continue;
                while (pos < Mask.Length && Mask[pos] != '0') pos++;
                if (pos >= Mask.Length) break;
                var chars = Text.ToCharArray();
                chars[pos] = ch;
                pos++;
                while (pos < Mask.Length && Mask[pos] != '0') pos++;
                Put(new string(chars), pos);
            }
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Back || e.Key == Key.Delete)
            {
                e.Handled = true;
                var pos = e.Key == Key.Back ? CaretIndex - 1 : CaretIndex;
                while (pos >= 0 && pos < Mask.Length && Mask[pos] != '0') pos += e.Key == Key.Back ? -1 : 1;
                if (pos < 0 || pos >= Mask.Length) return;
                var chars = Text.ToCharArray();
                chars[pos] = '_';
                Put(new string(chars), e.Key == Key.Back ? pos : pos + 1);
            }
            else if (e.Key == Key.Space) e.Handled = true;
            else base.OnPreviewKeyDown(e);
        }

        private void OnPaste(object sender, DataObjectPastingEventArgs e)
        {
            e.CancelCommand();
            if (!(e.DataObject.GetData(DataFormats.UnicodeText) is string pasted)) return;
            var digits = new string(pasted.Where(char.IsDigit).ToArray());
            var chars = Mask.Select(m => m == '0' ? '_' : m).ToArray();
            var d = 0;
            for (var i = 0; i < chars.Length && d < digits.Length; i++)
                if (Mask[i] == '0') chars[i] = digits[d++];
            Put(new string(chars), Mask.Length);
        }
    }

    /// <summary>
    /// A date picker with a check box (WinForms' DateTimePicker with ShowCheckBox): WPF's DatePicker has
    /// none, so the check box sits before it. UIA shows the pair as one date picker with Toggle (the check
    /// box) and Value (the date text) patterns, as one control.
    /// </summary>
    internal sealed class OptionalDatePicker : StackPanel
    {
        private readonly CheckBox _check = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
        private readonly DatePicker _picker = new DatePicker { SelectedDateFormat = DatePickerFormat.Short, Width = 140 };
        private DateTime _value;

        public event EventHandler? ValueChanged;

        public OptionalDatePicker(DateTime value)
        {
            Orientation = Orientation.Horizontal;
            _value = value;
            _picker.SelectedDate = value.Date;
            _picker.IsEnabled = false;
            Children.Add(_check);
            Children.Add(_picker);
            _check.Checked += (s, e) => { _picker.IsEnabled = true; ValueChanged?.Invoke(this, EventArgs.Empty); };
            _check.Unchecked += (s, e) => { _picker.IsEnabled = false; ValueChanged?.Invoke(this, EventArgs.Empty); };
            _picker.SelectedDateChanged += (s, e) =>
            {
                if (_picker.SelectedDate is DateTime d && d.Date != _value.Date)
                {
                    _value = d.Date + _value.TimeOfDay;
                    ValueChanged?.Invoke(this, EventArgs.Empty);
                }
            };
        }

        public bool IsChecked => _check.IsChecked == true;
        public DateTime Value => _value;

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : FrameworkElementAutomationPeer, IToggleProvider, IValueProvider
        {
            public Peer(OptionalDatePicker owner) : base(owner) { }

            private OptionalDatePicker Box => (OptionalDatePicker)Owner;

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Custom;
            protected override string GetLocalizedControlTypeCore() => "date picker";
            protected override string GetClassNameCore() => "OptionalDatePicker";
            protected override List<AutomationPeer>? GetChildrenCore() => null;

            public override object? GetPattern(PatternInterface patternInterface)
                => patternInterface == PatternInterface.Toggle || patternInterface == PatternInterface.Value ? this : base.GetPattern(patternInterface);

            ToggleState IToggleProvider.ToggleState => Box.IsChecked ? ToggleState.On : ToggleState.Off;

            void IToggleProvider.Toggle()
            {
                if (!IsEnabled()) throw new ElementNotEnabledException();
                Box._check.IsChecked = !Box.IsChecked;
            }

            bool IValueProvider.IsReadOnly => !Box.IsChecked;
            string IValueProvider.Value => Box._picker.Text;

            void IValueProvider.SetValue(string value)
            {
                if (!Box.IsChecked) throw new ElementNotEnabledException();
                Box._picker.Text = value;
            }
        }
    }

    /// <summary>Text drawn by the control itself, with no automation peer: a property grid paints its
    /// property names, so UIA sees only the value fields, each named after its property.</summary>
    internal sealed class PaintedText : FrameworkElement
    {
        private readonly string _text;

        public PaintedText(string text)
        {
            _text = text;
            Height = 22;
        }

        private FormattedText Formatted() =>
            new FormattedText(_text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        protected override Size MeasureOverride(Size availableSize) => new Size(Formatted().Width, 22);

        protected override void OnRender(DrawingContext dc) => dc.DrawText(Formatted(), new Point(0, 3));
    }

    /// <summary>Three buttons painted on one control, with no accessibility of their own: UIA sees one pane.</summary>
    internal sealed class PaintedButtons : FrameworkElement
    {
        private static readonly string[] Labels = { "One", "Two", "Three" };

        private Rect Box(int i) => new Rect(i * (ActualWidth / 3) + 2, 2, Math.Max(0, ActualWidth / 3 - 4), Math.Max(0, ActualHeight - 4));

        protected override void OnRender(DrawingContext dc)
        {
            for (var i = 0; i < Labels.Length; i++)
            {
                var r = Box(i);
                dc.DrawRectangle(SystemColors.ControlBrush, new Pen(SystemColors.ControlDarkBrush, 1), r);
                var text = new FormattedText(Labels[i], CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(text, new Point(r.X + (r.Width - text.Width) / 2, r.Y + (r.Height - text.Height) / 2));
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            var p = e.GetPosition(this);
            for (var i = 0; i < Labels.Length; i++)
                if (Box(i).Contains(p)) Fixture.Log("painted " + Labels[i]);
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : FrameworkElementAutomationPeer
        {
            public Peer(FrameworkElement owner) : base(owner) { }

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
            protected override string GetClassNameCore() => "PaintedButtons";
        }
    }

    /// <summary>A control whose automation peer reports three pressable children that are no elements of their own.</summary>
    internal sealed class VirtualButtons : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            var w = ActualWidth / 3;
            for (var i = 0; i < 3; i++)
            {
                var r = new Rect(i * w + 2, 2, Math.Max(0, w - 4), Math.Max(0, ActualHeight - 4));
                dc.DrawRectangle(SystemColors.ControlLightBrush, new Pen(SystemColors.ControlDarkBrush, 1), r);
            }
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new Owner(this);

        private sealed class Owner : FrameworkElementAutomationPeer
        {
            private readonly List<AutomationPeer> _children;

            public Owner(VirtualButtons owner) : base(owner)
            {
                _children = Enumerable.Range(1, 3).Select(i => (AutomationPeer)new Child(this, i)).ToList();
            }

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
            protected override string GetClassNameCore() => "VirtualButtons";
            protected override List<AutomationPeer> GetChildrenCore() => _children;

            /// <summary>The owner's bounds in screen coordinates (what UIA wants from a peer).</summary>
            public Rect ScreenBounds => GetBoundingRectangle();
        }

        private sealed class Child : AutomationPeer, IInvokeProvider
        {
            private readonly Owner _owner;
            private readonly int _n;

            public Child(Owner owner, int n)
            {
                _owner = owner;
                _n = n;
            }

            public override object? GetPattern(PatternInterface patternInterface) => patternInterface == PatternInterface.Invoke ? this : null;

            void IInvokeProvider.Invoke() => Fixture.Log("virtual " + _n);

            protected override string GetNameCore() => "Virtual " + _n.ToString(CultureInfo.InvariantCulture);
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
            protected override string GetAutomationIdCore() => "";
            protected override string GetClassNameCore() => "VirtualButton";
            protected override string GetLocalizedControlTypeCore() => "button";
            protected override string GetAcceleratorKeyCore() => "";
            protected override string GetAccessKeyCore() => "";
            protected override string GetHelpTextCore() => "";
            protected override string GetItemStatusCore() => "";
            protected override string GetItemTypeCore() => "";
            protected override AutomationPeer? GetLabeledByCore() => null;
            protected override AutomationOrientation GetOrientationCore() => AutomationOrientation.None;
            protected override List<AutomationPeer>? GetChildrenCore() => null;
            protected override bool HasKeyboardFocusCore() => false;
            protected override bool IsContentElementCore() => true;
            protected override bool IsControlElementCore() => true;
            protected override bool IsEnabledCore() => true;
            protected override bool IsKeyboardFocusableCore() => false;
            protected override bool IsOffscreenCore() => _owner.IsOffscreen();
            protected override bool IsPasswordCore() => false;
            protected override bool IsRequiredForFormCore() => false;
            protected override void SetFocusCore() { }
            protected override Point GetClickablePointCore()
            {
                var r = GetBoundingRectangleCore();
                return new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            }

            protected override Rect GetBoundingRectangleCore()
            {
                var b = _owner.ScreenBounds;
                if (b.IsEmpty) return b;
                var w = b.Width / 3;
                return new Rect(b.X + (_n - 1) * w, b.Y, w, b.Height);
            }
        }
    }
}
