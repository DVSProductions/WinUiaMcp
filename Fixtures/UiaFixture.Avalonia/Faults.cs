using System;
using System.Collections.Generic;
using System.Threading;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;

namespace UiaFixture
{
    /// <summary>
    /// Controls whose accessibility misbehaves on purpose, through Avalonia's own hook: a control's
    /// automation peer (OnCreateAutomationPeer). Each keeps the base control's peer unless its fault is
    /// switched on, so a fixture without fault options behaves like a plain Avalonia app.
    /// </summary>
    internal static class Faults
    {
        public static void Delay()
        {
            var ms = Fixture.Options.SlowMs;
            if (ms > 0) Thread.Sleep(ms);
        }
    }

    // ------------------------------------------------------------------ --slow-ms

    /// <summary>A label (text block) that answers every accessibility call --slow-ms late.</summary>
    internal sealed class FixtureLabel : TextBlock
    {
        protected override AutomationPeer OnCreateAutomationPeer()
            => Fixture.Options.SlowMs > 0 ? new SlowTextPeer(this) : base.OnCreateAutomationPeer();

        private sealed class SlowTextPeer : TextBlockAutomationPeer
        {
            public SlowTextPeer(TextBlock owner) : base(owner) { }

            protected override string? GetNameCore() { Faults.Delay(); return base.GetNameCore(); }
            protected override string? GetAutomationIdCore() { Faults.Delay(); return base.GetAutomationIdCore(); }
            protected override AutomationControlType GetAutomationControlTypeCore() { Faults.Delay(); return base.GetAutomationControlTypeCore(); }
            protected override Rect GetBoundingRectangleCore() { Faults.Delay(); return base.GetBoundingRectangleCore(); }
            protected override string GetClassNameCore() { Faults.Delay(); return base.GetClassNameCore(); }
            protected override bool IsEnabledCore() { Faults.Delay(); return base.IsEnabledCore(); }
            protected override bool IsOffscreenCore() { Faults.Delay(); return base.IsOffscreenCore(); }
            protected override bool HasKeyboardFocusCore() { Faults.Delay(); return base.HasKeyboardFocusCore(); }
            protected override bool IsKeyboardFocusableCore() { Faults.Delay(); return base.IsKeyboardFocusableCore(); }
            protected override string? GetHelpTextCore() { Faults.Delay(); return base.GetHelpTextCore(); }
            protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() { Faults.Delay(); return base.GetChildrenCore(); }
        }
    }

    /// <summary>A button that answers every accessibility call --slow-ms late.</summary>
    internal class FixtureButton : Button
    {
        protected override Type StyleKeyOverride => typeof(Button);

        protected override AutomationPeer OnCreateAutomationPeer()
            => Fixture.Options.SlowMs > 0 ? new SlowButtonPeer(this) : base.OnCreateAutomationPeer();

        private sealed class SlowButtonPeer : ButtonAutomationPeer
        {
            public SlowButtonPeer(Button owner) : base(owner) { }

            protected override string? GetNameCore() { Faults.Delay(); return base.GetNameCore(); }
            protected override string? GetAutomationIdCore() { Faults.Delay(); return base.GetAutomationIdCore(); }
            protected override AutomationControlType GetAutomationControlTypeCore() { Faults.Delay(); return base.GetAutomationControlTypeCore(); }
            protected override Rect GetBoundingRectangleCore() { Faults.Delay(); return base.GetBoundingRectangleCore(); }
            protected override string GetClassNameCore() { Faults.Delay(); return base.GetClassNameCore(); }
            protected override bool IsEnabledCore() { Faults.Delay(); return base.IsEnabledCore(); }
            protected override bool IsOffscreenCore() { Faults.Delay(); return base.IsOffscreenCore(); }
            protected override bool HasKeyboardFocusCore() { Faults.Delay(); return base.HasKeyboardFocusCore(); }
            protected override bool IsKeyboardFocusableCore() { Faults.Delay(); return base.IsKeyboardFocusableCore(); }
            protected override string? GetHelpTextCore() { Faults.Delay(); return base.GetHelpTextCore(); }
            protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() { Faults.Delay(); return base.GetChildrenCore(); }
        }
    }

    /// <summary>A check box that answers every accessibility call --slow-ms late.</summary>
    internal sealed class FixtureCheckBox : CheckBox
    {
        protected override Type StyleKeyOverride => typeof(CheckBox);

        protected override AutomationPeer OnCreateAutomationPeer()
            => Fixture.Options.SlowMs > 0 ? new SlowTogglePeer(this) : base.OnCreateAutomationPeer();

        private sealed class SlowTogglePeer : ToggleButtonAutomationPeer
        {
            public SlowTogglePeer(ToggleButton owner) : base(owner) { }

            protected override string? GetNameCore() { Faults.Delay(); return base.GetNameCore(); }
            protected override string? GetAutomationIdCore() { Faults.Delay(); return base.GetAutomationIdCore(); }
            protected override AutomationControlType GetAutomationControlTypeCore() { Faults.Delay(); return AutomationControlType.CheckBox; }
            protected override Rect GetBoundingRectangleCore() { Faults.Delay(); return base.GetBoundingRectangleCore(); }
            protected override string GetClassNameCore() { Faults.Delay(); return base.GetClassNameCore(); }
            protected override bool IsEnabledCore() { Faults.Delay(); return base.IsEnabledCore(); }
            protected override bool IsOffscreenCore() { Faults.Delay(); return base.IsOffscreenCore(); }
            protected override bool HasKeyboardFocusCore() { Faults.Delay(); return base.HasKeyboardFocusCore(); }
            protected override bool IsKeyboardFocusableCore() { Faults.Delay(); return base.IsKeyboardFocusableCore(); }
            protected override string? GetHelpTextCore() { Faults.Delay(); return base.GetHelpTextCore(); }
            protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() { Faults.Delay(); return base.GetChildrenCore(); }
        }
    }

    // ------------------------------------------------------------------ --hang-ms, --throw, --cycle

    /// <summary>A label whose accessible name blocks the UI thread for --hang-ms every time it is read.</summary>
    internal sealed class FrozenLabel : TextBlock
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new FrozenPeer(this);

        private sealed class FrozenPeer : TextBlockAutomationPeer
        {
            public FrozenPeer(TextBlock owner) : base(owner) { }

            protected override string? GetNameCore()
            {
                Fixture.Log("frozen-name-read");
                Thread.Sleep(Fixture.Options.HangMs);
                return "Frozen label";
            }
        }
    }

    /// <summary>A label whose accessible name, help text and children throw.</summary>
    internal sealed class BrokenLabel : TextBlock
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new BrokenPeer(this);

        private sealed class BrokenPeer : TextBlockAutomationPeer
        {
            public BrokenPeer(TextBlock owner) : base(owner) { }

            protected override string? GetNameCore() => throw new InvalidOperationException("broken accessible name");
            protected override string? GetHelpTextCore() => throw new InvalidOperationException("broken accessible description");
            protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => throw new InvalidOperationException("broken children");
        }
    }

    /// <summary>A pane whose accessible child has the pane as its own child: an endless tree.</summary>
    internal sealed class CyclicPane : Border
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new PanePeer(this);

        private sealed class PanePeer : ControlAutomationPeer
        {
            private readonly LoopPeer _child;

            public PanePeer(Control owner) : base(owner) { _child = new LoopPeer(this); }

            protected override string? GetNameCore() => "Cyclic pane";
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
            protected override bool IsControlElementCore() => true;
            protected override bool IsContentElementCore() => true;
            protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => new AutomationPeer[] { _child };
        }

        /// <summary>A peer without a control of its own (like an MSAA child object): its child is the pane again.</summary>
        private sealed class LoopPeer : AutomationPeer
        {
            private readonly AutomationPeer _pane;

            public LoopPeer(AutomationPeer pane) { _pane = pane; }

            protected override void BringIntoViewCore() { }
            protected override string? GetAcceleratorKeyCore() => null;
            protected override string? GetAccessKeyCore() => null;
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
            protected override string? GetAutomationIdCore() => "loopItem";
            protected override Rect GetBoundingRectangleCore() => _pane.GetBoundingRectangle();
            protected override IReadOnlyList<AutomationPeer> GetOrCreateChildrenCore() => new[] { _pane };
            protected override string GetClassNameCore() => "LoopItem";
            protected override AutomationPeer? GetLabeledByCore() => null;
            protected override string? GetNameCore() => "Loop item";
            protected override AutomationPeer? GetParentCore() => _pane;
            protected override bool HasKeyboardFocusCore() => false;
            protected override bool IsContentElementCore() => true;
            protected override bool IsControlElementCore() => true;
            protected override bool IsEnabledCore() => true;
            protected override bool IsKeyboardFocusableCore() => false;
            protected override void SetFocusCore() { }
            protected override bool ShowContextMenuCore() => false;
            protected override bool TrySetParent(AutomationPeer? parent) => false;
        }
    }

    /// <summary>Adds the controls the fault options ask for (--hang-ms, --throw, --cycle, --churn-ms), in one row.</summary>
    internal static class FaultControls
    {
        public static Control Row()
        {
            var o = Fixture.Options;
            var row = Ui.Horizontal(8);
            row.Margin = new Thickness(12, 8, 12, 8);
            if (o.HangMs > 0) row.Children.Add(new FrozenLabel { Text = "Frozen label", Width = 100 }.Id("frozenLabel"));
            if (o.Throw) row.Children.Add(new BrokenLabel { Text = "Broken label", Width = 100 }.Id("brokenLabel"));
            if (o.Cycle) row.Children.Add(new CyclicPane { Width = 100, Height = 24, BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray }.Id("cyclicPane"));
            if (o.ChurnMs > 0)
            {
                var panel = new WrapPanel { Width = 300, Height = 24, ClipToBounds = true }.Id("churnPanel", "Churn panel").As(AutomationControlType.Pane);
                row.Children.Add(panel);
                var n = 0;
                var t = new DispatcherTimer(TimeSpan.FromMilliseconds(o.ChurnMs), DispatcherPriority.Normal, (s, e) =>
                {
                    n++;
                    panel.Children.Add(new TextBlock { Text = "Churn " + n, Width = 70 }.Id("churn" + n));
                    while (panel.Children.Count > 30) panel.Children.RemoveAt(0);
                });
                panel.AttachedToVisualTree += (s, e) => t.Start();
                panel.DetachedFromVisualTree += (s, e) => t.Stop();
            }
            return row;
        }
    }
}
