using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace UiaFixture.Wpf
{
    /// <summary>
    /// Controls whose accessibility misbehaves on purpose, through their automation peers. Each keeps
    /// the control's own peer unless its fault is switched on, so a fixture without fault options
    /// behaves like a plain WPF app.
    /// </summary>
    internal static class Faults
    {
        public static void Delay()
        {
            var ms = Fixture.Options.SlowMs;
            if (ms > 0) Thread.Sleep(ms);
        }

        public static bool Slow => Fixture.Options.SlowMs > 0;
    }

    /// <summary>Thrown by the broken label's peer (--throw).</summary>
    internal sealed class BrokenAccessibilityException : InvalidOperationException
    {
        public BrokenAccessibilityException(string what) : base(what) { }
    }

    // --slow-ms: labels, buttons and check boxes answer every accessibility call N ms late. WPF asks a
    // peer's *Core methods for every property and pattern a client reads, on the UI thread.

    internal sealed class FixtureLabel : Label
    {
        protected override AutomationPeer OnCreateAutomationPeer() => Faults.Slow ? new SlowPeer(this) : base.OnCreateAutomationPeer();

        private sealed class SlowPeer : LabelAutomationPeer
        {
            public SlowPeer(Label owner) : base(owner) { }

            protected override string GetNameCore() { Faults.Delay(); return base.GetNameCore(); }
            protected override string GetAutomationIdCore() { Faults.Delay(); return base.GetAutomationIdCore(); }
            protected override string GetClassNameCore() { Faults.Delay(); return base.GetClassNameCore(); }
            protected override AutomationControlType GetAutomationControlTypeCore() { Faults.Delay(); return base.GetAutomationControlTypeCore(); }
            protected override string GetLocalizedControlTypeCore() { Faults.Delay(); return base.GetLocalizedControlTypeCore(); }
            protected override Rect GetBoundingRectangleCore() { Faults.Delay(); return base.GetBoundingRectangleCore(); }
            protected override bool IsEnabledCore() { Faults.Delay(); return base.IsEnabledCore(); }
            protected override bool IsOffscreenCore() { Faults.Delay(); return base.IsOffscreenCore(); }
            protected override bool IsKeyboardFocusableCore() { Faults.Delay(); return base.IsKeyboardFocusableCore(); }
            protected override bool HasKeyboardFocusCore() { Faults.Delay(); return base.HasKeyboardFocusCore(); }
            protected override string GetHelpTextCore() { Faults.Delay(); return base.GetHelpTextCore(); }
            protected override string GetItemStatusCore() { Faults.Delay(); return base.GetItemStatusCore(); }
            protected override List<AutomationPeer> GetChildrenCore() { Faults.Delay(); return base.GetChildrenCore(); }
            public override object GetPattern(PatternInterface patternInterface) { Faults.Delay(); return base.GetPattern(patternInterface); }
        }
    }

    internal sealed class FixtureButton : Button
    {
        protected override AutomationPeer OnCreateAutomationPeer() => Faults.Slow ? new SlowPeer(this) : base.OnCreateAutomationPeer();

        private sealed class SlowPeer : ButtonAutomationPeer
        {
            public SlowPeer(Button owner) : base(owner) { }

            protected override string GetNameCore() { Faults.Delay(); return base.GetNameCore(); }
            protected override string GetAutomationIdCore() { Faults.Delay(); return base.GetAutomationIdCore(); }
            protected override string GetClassNameCore() { Faults.Delay(); return base.GetClassNameCore(); }
            protected override AutomationControlType GetAutomationControlTypeCore() { Faults.Delay(); return base.GetAutomationControlTypeCore(); }
            protected override string GetLocalizedControlTypeCore() { Faults.Delay(); return base.GetLocalizedControlTypeCore(); }
            protected override Rect GetBoundingRectangleCore() { Faults.Delay(); return base.GetBoundingRectangleCore(); }
            protected override bool IsEnabledCore() { Faults.Delay(); return base.IsEnabledCore(); }
            protected override bool IsOffscreenCore() { Faults.Delay(); return base.IsOffscreenCore(); }
            protected override bool IsKeyboardFocusableCore() { Faults.Delay(); return base.IsKeyboardFocusableCore(); }
            protected override bool HasKeyboardFocusCore() { Faults.Delay(); return base.HasKeyboardFocusCore(); }
            protected override string GetHelpTextCore() { Faults.Delay(); return base.GetHelpTextCore(); }
            protected override string GetItemStatusCore() { Faults.Delay(); return base.GetItemStatusCore(); }
            protected override List<AutomationPeer> GetChildrenCore() { Faults.Delay(); return base.GetChildrenCore(); }
            public override object GetPattern(PatternInterface patternInterface) { Faults.Delay(); return base.GetPattern(patternInterface); }
        }
    }

    internal sealed class FixtureCheckBox : CheckBox
    {
        protected override AutomationPeer OnCreateAutomationPeer() => Faults.Slow ? new SlowPeer(this) : base.OnCreateAutomationPeer();

        private sealed class SlowPeer : CheckBoxAutomationPeer
        {
            public SlowPeer(CheckBox owner) : base(owner) { }

            protected override string GetNameCore() { Faults.Delay(); return base.GetNameCore(); }
            protected override string GetAutomationIdCore() { Faults.Delay(); return base.GetAutomationIdCore(); }
            protected override string GetClassNameCore() { Faults.Delay(); return base.GetClassNameCore(); }
            protected override AutomationControlType GetAutomationControlTypeCore() { Faults.Delay(); return base.GetAutomationControlTypeCore(); }
            protected override string GetLocalizedControlTypeCore() { Faults.Delay(); return base.GetLocalizedControlTypeCore(); }
            protected override Rect GetBoundingRectangleCore() { Faults.Delay(); return base.GetBoundingRectangleCore(); }
            protected override bool IsEnabledCore() { Faults.Delay(); return base.IsEnabledCore(); }
            protected override bool IsOffscreenCore() { Faults.Delay(); return base.IsOffscreenCore(); }
            protected override bool IsKeyboardFocusableCore() { Faults.Delay(); return base.IsKeyboardFocusableCore(); }
            protected override bool HasKeyboardFocusCore() { Faults.Delay(); return base.HasKeyboardFocusCore(); }
            protected override string GetHelpTextCore() { Faults.Delay(); return base.GetHelpTextCore(); }
            protected override string GetItemStatusCore() { Faults.Delay(); return base.GetItemStatusCore(); }
            protected override List<AutomationPeer> GetChildrenCore() { Faults.Delay(); return base.GetChildrenCore(); }
            public override object GetPattern(PatternInterface patternInterface) { Faults.Delay(); return base.GetPattern(patternInterface); }
        }
    }

    /// <summary>--hang-ms: a label whose accessible name blocks the UI thread for N ms every time it is read.</summary>
    internal sealed class FrozenLabel : Label
    {
        public FrozenLabel() { Content = "Frozen label"; }

        protected override AutomationPeer OnCreateAutomationPeer() => new Frozen(this);

        private sealed class Frozen : LabelAutomationPeer
        {
            public Frozen(Label owner) : base(owner) { }

            protected override string GetNameCore()
            {
                Fixture.Log("frozen-name-read");
                Thread.Sleep(Fixture.Options.HangMs);
                return "Frozen label";
            }
        }
    }

    /// <summary>--throw: a label whose accessible name, description and children throw.</summary>
    internal sealed class BrokenLabel : Label
    {
        public BrokenLabel() { Content = "Broken label"; }

        protected override AutomationPeer OnCreateAutomationPeer() => new Broken(this);

        private sealed class Broken : LabelAutomationPeer
        {
            public Broken(Label owner) : base(owner) { }

            protected override string GetNameCore() => throw new BrokenAccessibilityException("broken accessible name");
            protected override string GetHelpTextCore() => throw new BrokenAccessibilityException("broken accessible description");
            protected override List<AutomationPeer> GetChildrenCore() => throw new BrokenAccessibilityException("broken children");
        }
    }

    /// <summary>
    /// --cycle: a pane whose accessible child has the pane as its own child, an endless tree. Built as a
    /// hosted child window with a raw UIA provider: in WPF's own peer tree a cycle would also cycle the
    /// parent links WPF keeps (it sets a child's parent when it asks for children), and WPF walks those
    /// itself; a raw provider cycles only for clients, like the WinForms fixture's accessible objects.
    /// The window's own element is an unnamed pane; inside it the pane "Cyclic pane" and its child
    /// "Loop item", whose child is "Cyclic pane" again (the same element, the same runtime id). The cycle
    /// stays below the window's element: a cycle through the window's element itself would make UIA
    /// take that window's siblings, up to other programs' windows, for the loop's.
    /// </summary>
    internal sealed class CyclicPaneHost : HwndHost
    {
        private HostProvider? _provider;

        protected override HandleRef BuildWindowCore(HandleRef hwndParent)
        {
            const int WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_BORDER = 0x00800000;
            var hwnd = Native.CreateWindowEx(0, "STATIC", "", WS_CHILD | WS_VISIBLE | WS_BORDER,
                0, 0, 100, 24, hwndParent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            return new HandleRef(this, hwnd);
        }

        protected override void DestroyWindowCore(HandleRef hwnd) => Native.DestroyWindow(hwnd.Handle);

        // UIA finds the child window by itself, as a child of the WPF window's element; WPF's peer for an
        // HwndHost would show it a second time.
        protected override AutomationPeer? OnCreateAutomationPeer() => null;

        protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_GETOBJECT = 0x003D;
            if (msg == WM_GETOBJECT && unchecked((int)(long)lParam) == AutomationInteropProvider.RootObjectId)
            {
                handled = true;
                _provider ??= new HostProvider(hwnd);
                return AutomationInteropProvider.ReturnRawElementProvider(hwnd, wParam, lParam, _provider);
            }
            return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
        }

        private static class Native
        {
            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            public static extern IntPtr CreateWindowEx(int exStyle, string className, string windowName, int style,
                int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

            [DllImport("user32.dll")]
            public static extern bool DestroyWindow(IntPtr hwnd);

            [DllImport("user32.dll")]
            public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

            [StructLayout(LayoutKind.Sequential)]
            public struct RECT { public int Left, Top, Right, Bottom; }
        }

        /// <summary>The hosted window's element: an unnamed pane holding "Cyclic pane".</summary>
        private sealed class HostProvider : IRawElementProviderFragmentRoot
        {
            private readonly IntPtr _hwnd;

            public HostProvider(IntPtr hwnd)
            {
                _hwnd = hwnd;
                Pane = new Element(this, "Cyclic pane", "cyclicPane", ControlType.Pane, 1);
                Loop = new Element(this, "Loop item", null, ControlType.Group, 2);
            }

            public Element Pane { get; }
            public Element Loop { get; }

            public Rect WindowRect
            {
                get
                {
                    Native.GetWindowRect(_hwnd, out var r);
                    return new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
                }
            }

            public ProviderOptions ProviderOptions => ProviderOptions.ServerSideProvider | ProviderOptions.UseComThreading;
            public IRawElementProviderSimple HostRawElementProvider => AutomationInteropProvider.HostProviderFromHandle(_hwnd);
            public object? GetPatternProvider(int patternId) => null;

            public object? GetPropertyValue(int propertyId)
                => propertyId == AutomationElementIdentifiers.ControlTypeProperty.Id ? ControlType.Pane.Id : (object?)null;

            public IRawElementProviderFragment? Navigate(NavigateDirection direction)
                => direction == NavigateDirection.FirstChild || direction == NavigateDirection.LastChild ? Pane : null;

            public int[]? GetRuntimeId() => null;
            public Rect BoundingRectangle => Rect.Empty;
            public IRawElementProviderSimple[]? GetEmbeddedFragmentRoots() => null;
            public void SetFocus() { }
            public IRawElementProviderFragmentRoot FragmentRoot => this;
            public IRawElementProviderFragment ElementProviderFromPoint(double x, double y) => Pane;
            public IRawElementProviderFragment? GetFocus() => null;
        }

        /// <summary>"Cyclic pane" (child: "Loop item") or "Loop item" (child: "Cyclic pane").</summary>
        private sealed class Element : IRawElementProviderFragment
        {
            private readonly HostProvider _host;
            private readonly string _name;
            private readonly string? _id;
            private readonly ControlType _type;
            private readonly int _key;

            public Element(HostProvider host, string name, string? id, ControlType type, int key)
            {
                _host = host;
                _name = name;
                _id = id;
                _type = type;
                _key = key;
            }

            private bool IsPane => _key == 1;

            public ProviderOptions ProviderOptions => ProviderOptions.ServerSideProvider | ProviderOptions.UseComThreading;
            public IRawElementProviderSimple? HostRawElementProvider => null;
            public object? GetPatternProvider(int patternId) => null;

            public object? GetPropertyValue(int propertyId)
            {
                if (propertyId == AutomationElementIdentifiers.NameProperty.Id) return _name;
                if (propertyId == AutomationElementIdentifiers.AutomationIdProperty.Id) return _id;
                if (propertyId == AutomationElementIdentifiers.ControlTypeProperty.Id) return _type.Id;
                if (propertyId == AutomationElementIdentifiers.IsEnabledProperty.Id) return true;
                if (propertyId == AutomationElementIdentifiers.IsControlElementProperty.Id) return true;
                if (propertyId == AutomationElementIdentifiers.IsContentElementProperty.Id) return true;
                return null;
            }

            public IRawElementProviderFragment? Navigate(NavigateDirection direction)
            {
                switch (direction)
                {
                    case NavigateDirection.Parent: return IsPane ? _host : (IRawElementProviderFragment)_host.Pane;
                    case NavigateDirection.FirstChild:
                    case NavigateDirection.LastChild: return IsPane ? _host.Loop : _host.Pane;
                    default: return null;
                }
            }

            public int[] GetRuntimeId() => new[] { AutomationInteropProvider.AppendRuntimeId, _key };
            public Rect BoundingRectangle => _host.WindowRect;
            public IRawElementProviderSimple[]? GetEmbeddedFragmentRoots() => null;
            public void SetFocus() { }
            public IRawElementProviderFragmentRoot FragmentRoot => _host;
        }
    }

    /// <summary>Adds the controls the fault options ask for (--hang-ms, --throw, --cycle, --churn-ms) to a row.</summary>
    internal static class FaultControls
    {
        public static void Add(Panel row)
        {
            var o = Fixture.Options;
            if (o.HangMs > 0) row.Children.Add(new FrozenLabel { Width = 100, Margin = new Thickness(0, 0, 8, 0) }.Id("frozenLabel"));
            if (o.Throw) row.Children.Add(new BrokenLabel { Width = 100, Margin = new Thickness(0, 0, 8, 0) }.Id("brokenLabel"));
            if (o.Cycle) row.Children.Add(new CyclicPaneHost { Width = 100, Height = 24, Margin = new Thickness(0, 0, 8, 0) });
            if (o.ChurnMs > 0)
            {
                var panel = new WrapPanel();
                var host = new PaneBorder { Width = 300, Height = 24, Child = panel }.Id("churnPanel").Named("Churn panel");
                row.Children.Add(host);
                var n = 0;
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(o.ChurnMs) };
                t.Tick += (s, e) =>
                {
                    n++;
                    panel.Children.Add(new Label { Content = "Churn " + n, Width = 70, Padding = new Thickness(0) }.Id("churn" + n));
                    while (panel.Children.Count > 30) panel.Children.RemoveAt(0);
                };
                host.Loaded += (s, e) => t.Start();
                host.Unloaded += (s, e) => t.Stop();
            }
        }
    }
}
