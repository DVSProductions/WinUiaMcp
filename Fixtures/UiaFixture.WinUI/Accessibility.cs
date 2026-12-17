using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace UiaFixture
{
    /// <summary>
    /// Controls whose automation peers misbehave on purpose (the fault options), and the few elements
    /// that need a peer of their own to be seen at all (a named pane). The fault controls exist only
    /// when their option is given, so a fixture without options is a plain WinUI app.
    /// </summary>
    internal static class Faults
    {
        public static void Delay()
        {
            var ms = Fixture.Options.SlowMs;
            if (ms > 0) Thread.Sleep(ms);
        }
    }

    /// <summary>A button whose peer answers every call --slow-ms late (only created with --slow-ms).</summary>
    internal sealed class SlowButton : Button
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : ButtonAutomationPeer
        {
            public Peer(Button owner) : base(owner) { }

            protected override string GetNameCore() { Faults.Delay(); return base.GetNameCore(); }
            protected override AutomationControlType GetAutomationControlTypeCore() { Faults.Delay(); return base.GetAutomationControlTypeCore(); }
            protected override IList<AutomationPeer> GetChildrenCore() { Faults.Delay(); return base.GetChildrenCore(); }
            protected override Rect GetBoundingRectangleCore() { Faults.Delay(); return base.GetBoundingRectangleCore(); }
            protected override bool IsEnabledCore() { Faults.Delay(); return base.IsEnabledCore(); }
            protected override object GetPatternCore(PatternInterface patternInterface) { Faults.Delay(); return base.GetPatternCore(patternInterface); }
        }
    }

    /// <summary>A check box whose peer answers every call --slow-ms late (only created with --slow-ms).</summary>
    internal sealed class SlowCheckBox : CheckBox
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : CheckBoxAutomationPeer
        {
            public Peer(CheckBox owner) : base(owner) { }

            protected override string GetNameCore() { Faults.Delay(); return base.GetNameCore(); }
            protected override AutomationControlType GetAutomationControlTypeCore() { Faults.Delay(); return base.GetAutomationControlTypeCore(); }
            protected override IList<AutomationPeer> GetChildrenCore() { Faults.Delay(); return base.GetChildrenCore(); }
            protected override Rect GetBoundingRectangleCore() { Faults.Delay(); return base.GetBoundingRectangleCore(); }
            protected override bool IsEnabledCore() { Faults.Delay(); return base.IsEnabledCore(); }
            protected override object GetPatternCore(PatternInterface patternInterface) { Faults.Delay(); return base.GetPatternCore(patternInterface); }
        }
    }

    /// <summary>
    /// A label with a peer of its own (TextBlock is sealed in WinUI, so its peer cannot be replaced):
    /// a Text element named by its text, without children. Used for the slow labels (--slow-ms) and the
    /// frozen and broken labels.
    /// </summary>
    internal class PeerLabel : ContentControl
    {
        public PeerLabel(string text)
        {
            Text = text;
            Content = text;
            VerticalAlignment = VerticalAlignment.Center;
        }

        public string Text { get; }

        protected virtual string AccessibleName() { Faults.Delay(); return Text; }
        protected virtual IList<AutomationPeer>? AccessibleChildren() { Faults.Delay(); return new List<AutomationPeer>(); }
        protected virtual string AccessibleHelp() => "";

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : FrameworkElementAutomationPeer
        {
            private readonly PeerLabel _owner;

            public Peer(PeerLabel owner) : base(owner) { _owner = owner; }

            protected override AutomationControlType GetAutomationControlTypeCore() { Faults.Delay(); return AutomationControlType.Text; }
            protected override string GetClassNameCore() => "TextBlock";
            protected override string GetNameCore() => _owner.AccessibleName();
            protected override string GetHelpTextCore() => _owner.AccessibleHelp();
            protected override IList<AutomationPeer>? GetChildrenCore() => _owner.AccessibleChildren();
            protected override Rect GetBoundingRectangleCore() { Faults.Delay(); return base.GetBoundingRectangleCore(); }
            protected override bool IsControlElementCore() => true;
            protected override bool IsContentElementCore() => true;
        }
    }

    /// <summary>"Frozen label": reading its name blocks the UI thread for --hang-ms.</summary>
    internal sealed class FrozenLabel : PeerLabel
    {
        public FrozenLabel() : base("Frozen label") { }

        protected override string AccessibleName()
        {
            Fixture.Log("frozen-name-read");
            Thread.Sleep(Fixture.Options.HangMs);
            return Text;
        }
    }

    /// <summary>"Broken label": its name, help text and children throw.</summary>
    internal sealed class BrokenLabel : PeerLabel
    {
        public BrokenLabel() : base("Broken label") { }

        protected override string AccessibleName() => throw new InvalidOperationException("broken accessible name");
        protected override string AccessibleHelp() => throw new InvalidOperationException("broken accessible description");
        protected override IList<AutomationPeer>? AccessibleChildren() => throw new InvalidOperationException("broken children");
    }

    /// <summary>A panel UIA sees as a pane with the name and id it is given (a plain WinUI panel has no peer
    /// and is not in the UIA tree at all; its children show up under its parent).</summary>
    internal sealed class NamedPane : Grid
    {
        private readonly AutomationControlType _type;

        public NamedPane(AutomationControlType type = AutomationControlType.Pane) { _type = type; }

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : FrameworkElementAutomationPeer
        {
            private readonly NamedPane _owner;

            public Peer(NamedPane owner) : base(owner) { _owner = owner; }

            protected override AutomationControlType GetAutomationControlTypeCore() => _owner._type;
            protected override string GetClassNameCore() => "NamedPane";
            protected override bool IsControlElementCore() => true;
        }
    }

    /// <summary>"Cyclic pane": its peer's child ("Loop item") reports the pane as its own child, an endless tree.</summary>
    internal sealed class CyclicPane : Grid
    {
        public CyclicPane()
        {
            BorderThickness = new Thickness(1);
            BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Gray);
            Children.Add(new TextBlock { Text = "cyclic", Margin = new Thickness(4, 2, 4, 2) });
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new PanePeer(this);

        private sealed class PanePeer : FrameworkElementAutomationPeer
        {
            private readonly LoopPeer _loop;

            public PanePeer(CyclicPane owner) : base(owner) { _loop = new LoopPeer(this); }

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
            protected override string GetNameCore() => "Cyclic pane";
            protected override string GetClassNameCore() => "CyclicPane";
            protected override bool IsControlElementCore() => true;
            protected override IList<AutomationPeer> GetChildrenCore() => new List<AutomationPeer> { _loop };
        }

        private sealed class LoopPeer : AutomationPeer
        {
            private readonly FrameworkElementAutomationPeer _pane;

            public LoopPeer(FrameworkElementAutomationPeer pane) { _pane = pane; }

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
            protected override string GetNameCore() => "Loop item";
            protected override string GetClassNameCore() => "LoopItem";
            protected override bool IsControlElementCore() => true;
            protected override bool IsContentElementCore() => true;
            protected override bool IsEnabledCore() => true;
            protected override bool IsOffscreenCore() => false;
            protected override Rect GetBoundingRectangleCore() => _pane.GetBoundingRectangle();
            protected override IList<AutomationPeer> GetChildrenCore() => new List<AutomationPeer> { _pane };
        }
    }

    /// <summary>"Painted buttons": three buttons drawn on one element whose peer has no children, so UIA sees
    /// one pane; a press is found by its position only.</summary>
    internal sealed class PaintedButtons : Grid
    {
        private static readonly string[] Labels = { "One", "Two", "Three" };

        public PaintedButtons()
        {
            Height = 32;
            Width = 300;
            for (var i = 0; i < Labels.Length; i++)
            {
                ColumnDefinitions.Add(new ColumnDefinition());
                var face = new Border
                {
                    Margin = new Thickness(2),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Gray),
                    Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Gainsboro),
                    Child = new TextBlock { Text = Labels[i], HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                };
                SetColumn(face, i);
                Children.Add(face);
            }
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
            PointerReleased += (s, e) =>
            {
                var x = e.GetCurrentPoint(this).Position.X;
                var i = (int)(x / (ActualWidth / 3));
                if (i >= 0 && i < Labels.Length) Fixture.Log("painted " + Labels[i]);
            };
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : FrameworkElementAutomationPeer
        {
            public Peer(PaintedButtons owner) : base(owner) { }

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
            protected override string GetClassNameCore() => "PaintedButtons";
            protected override bool IsControlElementCore() => true;
            protected override IList<AutomationPeer> GetChildrenCore() => new List<AutomationPeer>();
        }
    }

    /// <summary>"Virtual buttons": one element whose peer reports three pressable children ("Virtual 1..3")
    /// that are peers only, without elements of their own.</summary>
    internal sealed class VirtualButtons : Grid
    {
        public VirtualButtons()
        {
            Height = 32;
            Width = 300;
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.WhiteSmoke);
            for (var i = 1; i <= 3; i++)
            {
                ColumnDefinitions.Add(new ColumnDefinition());
                var t = new TextBlock { Text = "Virtual " + i, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                SetColumn(t, i - 1);
                Children.Add(t);
            }
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new Owner(this);

        private sealed class Owner : FrameworkElementAutomationPeer
        {
            private readonly List<AutomationPeer> _children = new List<AutomationPeer>();

            public Owner(VirtualButtons owner) : base(owner)
            {
                for (var i = 1; i <= 3; i++) _children.Add(new Child(this, i));
            }

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
            protected override string GetClassNameCore() => "VirtualButtons";
            protected override bool IsControlElementCore() => true;
            protected override IList<AutomationPeer> GetChildrenCore() => _children;

            private sealed class Child : AutomationPeer, IInvokeProvider
            {
                private readonly Owner _parent;
                private readonly int _n;

                public Child(Owner parent, int n)
                {
                    _parent = parent;
                    _n = n;
                }

                protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
                protected override string GetNameCore() => "Virtual " + _n;
                protected override string GetClassNameCore() => "VirtualButton";
                protected override string GetAutomationIdCore() => "virtual" + _n;
                protected override bool IsControlElementCore() => true;
                protected override bool IsContentElementCore() => true;
                protected override bool IsEnabledCore() => true;
                protected override bool IsOffscreenCore() => false;
                protected override bool IsKeyboardFocusableCore() => false;
                protected override object? GetPatternCore(PatternInterface patternInterface) => patternInterface == PatternInterface.Invoke ? this : null;
                protected override IList<AutomationPeer>? GetChildrenCore() => null;

                protected override Rect GetBoundingRectangleCore()
                {
                    var b = _parent.GetBoundingRectangle();
                    var w = b.Width / 3;
                    return new Rect(b.X + (_n - 1) * w, b.Y, w, b.Height);
                }

                public void Invoke() => Fixture.Log("virtual " + _n);
            }
        }
    }
}
