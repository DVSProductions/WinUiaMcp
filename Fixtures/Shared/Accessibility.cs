using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace UiaFixture
{
    /// <summary>
    /// Controls whose accessibility misbehaves on purpose. Each subclass keeps the base control's
    /// own accessible object unless its fault is switched on, so a fixture without fault options
    /// behaves like a plain WinForms app.
    /// </summary>
    internal static class Faults
    {
        public static void Delay()
        {
            var ms = Fixture.Options.SlowMs;
            if (ms > 0) Thread.Sleep(ms);
        }

        public static AccessibleObject Wrap(Control owner, AccessibleObject inner)
            => Fixture.Options.SlowMs > 0 ? new SlowAccessible(owner, inner) : inner;
    }

    /// <summary>Answers every accessibility call <see cref="Options.SlowMs"/> late, otherwise like the control's own object.</summary>
    internal sealed class SlowAccessible : Control.ControlAccessibleObject
    {
        private readonly AccessibleObject _inner;

        public SlowAccessible(Control owner, AccessibleObject inner) : base(owner) { _inner = inner; }

        public override string? Name { get { Faults.Delay(); return _inner.Name; } set { _inner.Name = value; } }
        public override string? Value { get { Faults.Delay(); return _inner.Value; } set { _inner.Value = value; } }
        public override AccessibleRole Role { get { Faults.Delay(); return _inner.Role; } }
        public override AccessibleStates State { get { Faults.Delay(); return _inner.State; } }
        public override string? Description { get { Faults.Delay(); return _inner.Description; } }
        public override string? DefaultAction { get { Faults.Delay(); return _inner.DefaultAction; } }
        public override Rectangle Bounds { get { Faults.Delay(); return _inner.Bounds; } }
        public override void DoDefaultAction() { Faults.Delay(); _inner.DoDefaultAction(); }
        public override int GetChildCount() { Faults.Delay(); return _inner.GetChildCount(); }
        public override AccessibleObject? GetChild(int index) { Faults.Delay(); return _inner.GetChild(index); }
    }

    internal sealed class FixtureLabel : Label
    {
        protected override AccessibleObject CreateAccessibilityInstance() => Faults.Wrap(this, base.CreateAccessibilityInstance());
    }

    internal sealed class FixtureButton : Button
    {
        protected override AccessibleObject CreateAccessibilityInstance() => Faults.Wrap(this, base.CreateAccessibilityInstance());
    }

    internal sealed class FixtureCheckBox : CheckBox
    {
        protected override AccessibleObject CreateAccessibilityInstance() => Faults.Wrap(this, base.CreateAccessibilityInstance());
    }

    /// <summary>A label whose accessible name blocks the UI thread for --hang-ms every time it is read.</summary>
    internal sealed class FrozenLabel : Label
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Frozen(this);

        private sealed class Frozen : ControlAccessibleObject
        {
            public Frozen(Control owner) : base(owner) { }

            public override string? Name
            {
                get
                {
                    Fixture.Log("frozen-name-read");
                    Thread.Sleep(Fixture.Options.HangMs);
                    return "Frozen label";
                }
                set { }
            }
        }
    }

    /// <summary>A label whose accessible name and children throw.</summary>
    internal sealed class BrokenLabel : Label
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new Broken(this);

        private sealed class Broken : ControlAccessibleObject
        {
            public Broken(Control owner) : base(owner) { }

            public override string? Name { get => throw new InvalidOperationException("broken accessible name"); set { } }
            public override string? Description => throw new InvalidOperationException("broken accessible description");
            public override int GetChildCount() => throw new InvalidOperationException("broken child count");
            public override AccessibleObject GetChild(int index) => throw new InvalidOperationException("broken child");
        }
    }

    /// <summary>A pane whose accessible child has the pane as its own child: an endless tree.</summary>
    internal sealed class CyclicPane : Panel
    {
        protected override AccessibleObject CreateAccessibilityInstance() => new PaneObject(this);

        private sealed class PaneObject : ControlAccessibleObject
        {
            private readonly Loop _child;

            public PaneObject(Control owner) : base(owner) { _child = new Loop(this); }

            public override string? Name { get => "Cyclic pane"; set { } }
            public override AccessibleRole Role => AccessibleRole.Pane;
            public override int GetChildCount() => 1;
            public override AccessibleObject GetChild(int index) => _child;
        }

        private sealed class Loop : AccessibleObject
        {
            private readonly AccessibleObject _pane;

            public Loop(AccessibleObject pane) { _pane = pane; }

            public override string? Name { get => "Loop item"; set { } }
            public override AccessibleRole Role => AccessibleRole.Grouping;
            public override AccessibleObject Parent => _pane;
            public override Rectangle Bounds => _pane.Bounds;
            public override int GetChildCount() => 1;
            public override AccessibleObject GetChild(int index) => _pane;
        }
    }
}
