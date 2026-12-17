package uiafixture;

import java.awt.Color;
import java.awt.Container;
import java.awt.FlowLayout;
import java.awt.Rectangle;
import java.util.Locale;
import javax.accessibility.Accessible;
import javax.accessibility.AccessibleContext;
import javax.accessibility.AccessibleRole;
import javax.accessibility.AccessibleStateSet;
import javax.swing.BorderFactory;
import javax.swing.JButton;
import javax.swing.JCheckBox;
import javax.swing.JComponent;
import javax.swing.JLabel;
import javax.swing.JPanel;

/**
 * Controls whose accessibility misbehaves on purpose, through custom AccessibleContext
 * subclasses (what a Java Access Bridge client reads). Each keeps Swing's own accessible
 * context unless its fault is switched on, so a fixture without fault options behaves like a
 * plain Swing app.
 */
final class Faults {
    private Faults() { }

    /** --slow-ms: every accessibility call of a fixture label, button or check box answers this late. */
    static void delay() {
        int ms = Fixture.options.slowMs;
        if (ms > 0) Fixture.sleep(ms);
    }

    static boolean slow() {
        return Fixture.options.slowMs > 0;
    }

    /** Adds the controls the fault options ask for, in a row at the given top (parent with a null layout). */
    static void addControls(Container parent, int top) {
        Options o = Fixture.options;
        int[] left = {12};
        java.util.function.BiConsumer<JComponent, Integer> place = (c, width) -> {
            c.setBounds(left[0], top, width, 24);
            left[0] += width + 8;
            parent.add(c);
        };
        if (o.hangMs > 0) place.accept(Fixture.id(new FrozenLabel(), "frozenLabel"), 100);
        if (o.doThrow) place.accept(Fixture.id(new BrokenLabel(), "brokenLabel"), 100);
        if (o.cycle) {
            CyclicPane pane = Fixture.id(new CyclicPane(), "cyclicPane");
            pane.setBorder(BorderFactory.createLineBorder(Color.GRAY));
            place.accept(pane, 100);
        }
        if (o.churnMs > 0) {
            JPanel panel = Fixture.named(Fixture.id(new JPanel(new FlowLayout(FlowLayout.LEFT, 2, 2)), "churnPanel"), "Churn panel");
            place.accept(panel, 300);
            int[] n = {0};
            javax.swing.Timer t = new javax.swing.Timer(o.churnMs, e -> {
                n[0]++;
                panel.add(Fixture.id(new JLabel("Churn " + n[0]), "churn" + n[0]));
                while (panel.getComponentCount() > 30) panel.remove(0);
                panel.revalidate();
                panel.repaint();
            });
            t.start();
        }
    }
}

final class FixtureLabel extends JLabel {
    FixtureLabel(String text) {
        super(text);
    }

    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null && Faults.slow()) accessibleContext = new Slow();
        return super.getAccessibleContext();
    }

    private final class Slow extends AccessibleJLabel {
        @Override public String getAccessibleName() { Faults.delay(); return super.getAccessibleName(); }
        @Override public String getAccessibleDescription() { Faults.delay(); return super.getAccessibleDescription(); }
        @Override public AccessibleRole getAccessibleRole() { Faults.delay(); return super.getAccessibleRole(); }
        @Override public AccessibleStateSet getAccessibleStateSet() { Faults.delay(); return super.getAccessibleStateSet(); }
        @Override public int getAccessibleChildrenCount() { Faults.delay(); return super.getAccessibleChildrenCount(); }
        @Override public Accessible getAccessibleChild(int i) { Faults.delay(); return super.getAccessibleChild(i); }
        @Override public Rectangle getBounds() { Faults.delay(); return super.getBounds(); }
    }
}

final class FixtureButton extends JButton {
    FixtureButton(String text) {
        super(text);
    }

    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null && Faults.slow()) accessibleContext = new Slow();
        return super.getAccessibleContext();
    }

    private final class Slow extends AccessibleJButton {
        @Override public String getAccessibleName() { Faults.delay(); return super.getAccessibleName(); }
        @Override public String getAccessibleDescription() { Faults.delay(); return super.getAccessibleDescription(); }
        @Override public AccessibleRole getAccessibleRole() { Faults.delay(); return super.getAccessibleRole(); }
        @Override public AccessibleStateSet getAccessibleStateSet() { Faults.delay(); return super.getAccessibleStateSet(); }
        @Override public int getAccessibleChildrenCount() { Faults.delay(); return super.getAccessibleChildrenCount(); }
        @Override public Accessible getAccessibleChild(int i) { Faults.delay(); return super.getAccessibleChild(i); }
        @Override public Rectangle getBounds() { Faults.delay(); return super.getBounds(); }
        @Override public boolean doAccessibleAction(int i) { Faults.delay(); return super.doAccessibleAction(i); }
    }
}

final class FixtureCheckBox extends JCheckBox {
    FixtureCheckBox(String text) {
        super(text);
    }

    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null && Faults.slow()) accessibleContext = new Slow();
        return super.getAccessibleContext();
    }

    private final class Slow extends AccessibleJCheckBox {
        @Override public String getAccessibleName() { Faults.delay(); return super.getAccessibleName(); }
        @Override public String getAccessibleDescription() { Faults.delay(); return super.getAccessibleDescription(); }
        @Override public AccessibleRole getAccessibleRole() { Faults.delay(); return super.getAccessibleRole(); }
        @Override public AccessibleStateSet getAccessibleStateSet() { Faults.delay(); return super.getAccessibleStateSet(); }
        @Override public int getAccessibleChildrenCount() { Faults.delay(); return super.getAccessibleChildrenCount(); }
        @Override public Accessible getAccessibleChild(int i) { Faults.delay(); return super.getAccessibleChild(i); }
        @Override public Rectangle getBounds() { Faults.delay(); return super.getBounds(); }
        @Override public boolean doAccessibleAction(int i) { Faults.delay(); return super.doAccessibleAction(i); }
    }
}

/** A label whose accessible name blocks the event thread for --hang-ms every time it is read. */
final class FrozenLabel extends JLabel {
    FrozenLabel() {
        super("Frozen label");
    }

    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null) {
            accessibleContext = new AccessibleJLabel() {
                @Override
                public String getAccessibleName() {
                    Fixture.log("frozen-name-read");
                    Fixture.sleep(Fixture.options.hangMs);
                    return "Frozen label";
                }
            };
        }
        return accessibleContext;
    }
}

/** A label whose accessible name, description and children throw. */
final class BrokenLabel extends JLabel {
    BrokenLabel() {
        super("Broken label");
    }

    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null) {
            accessibleContext = new AccessibleJLabel() {
                @Override public String getAccessibleName() { throw new IllegalStateException("broken accessible name"); }
                @Override public String getAccessibleDescription() { throw new IllegalStateException("broken accessible description"); }
                @Override public int getAccessibleChildrenCount() { throw new IllegalStateException("broken child count"); }
                @Override public Accessible getAccessibleChild(int i) { throw new IllegalStateException("broken child"); }
            };
        }
        return accessibleContext;
    }
}

/** A pane whose accessible child has the pane as its own child: an endless tree. */
final class CyclicPane extends JPanel {
    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null) accessibleContext = new PaneContext();
        return accessibleContext;
    }

    private final class PaneContext extends AccessibleJPanel {
        private final Loop loop = new Loop();

        @Override public String getAccessibleName() { return "Cyclic pane"; }
        @Override public AccessibleRole getAccessibleRole() { return AccessibleRole.PANEL; }
        @Override public int getAccessibleChildrenCount() { return 1; }
        @Override public Accessible getAccessibleChild(int i) { return loop; }
    }

    /** The pane's only child, whose only child is the pane again. */
    private final class Loop extends AccessibleContext implements Accessible {
        Loop() {
            setAccessibleName("Loop item");
            setAccessibleParent(CyclicPane.this);
        }

        @Override public AccessibleContext getAccessibleContext() { return this; }
        @Override public AccessibleRole getAccessibleRole() { return AccessibleRole.PANEL; }
        @Override public AccessibleStateSet getAccessibleStateSet() { return new AccessibleStateSet(); }
        @Override public int getAccessibleIndexInParent() { return 0; }
        @Override public int getAccessibleChildrenCount() { return 1; }
        @Override public Accessible getAccessibleChild(int i) { return CyclicPane.this; }
        @Override public Locale getLocale() { return Locale.getDefault(); }
    }
}
