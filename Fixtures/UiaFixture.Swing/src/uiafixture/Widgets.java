package uiafixture;

import java.awt.BorderLayout;
import java.awt.Color;
import java.awt.Component;
import java.awt.Cursor;
import java.awt.Dimension;
import java.awt.FlowLayout;
import java.awt.Font;
import java.awt.GraphicsEnvironment;
import java.awt.GridLayout;
import java.awt.Graphics;
import java.awt.Graphics2D;
import java.awt.Point;
import java.awt.Rectangle;
import java.awt.RenderingHints;
import java.awt.Window;
import java.awt.event.KeyEvent;
import java.awt.event.MouseAdapter;
import java.awt.event.MouseEvent;
import java.text.DateFormat;
import java.text.ParseException;
import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Calendar;
import java.util.Date;
import java.util.List;
import java.util.Locale;
import java.util.function.Consumer;
import javax.accessibility.Accessible;
import javax.accessibility.AccessibleAction;
import javax.accessibility.AccessibleComponent;
import javax.accessibility.AccessibleContext;
import javax.accessibility.AccessibleRole;
import javax.accessibility.AccessibleState;
import javax.accessibility.AccessibleStateSet;
import javax.swing.AbstractAction;
import javax.swing.ButtonGroup;
import javax.swing.DefaultListModel;
import javax.swing.Icon;
import javax.swing.JButton;
import javax.swing.JCheckBox;
import javax.swing.JComponent;
import javax.swing.JDialog;
import javax.swing.JFormattedTextField;
import javax.swing.JLabel;
import javax.swing.JList;
import javax.swing.JPanel;
import javax.swing.JPopupMenu;
import javax.swing.JScrollPane;
import javax.swing.JSpinner;
import javax.swing.JTextField;
import javax.swing.JToggleButton;
import javax.swing.KeyStroke;
import javax.swing.ListCellRenderer;
import javax.swing.ListSelectionModel;
import javax.swing.SpinnerDateModel;
import javax.swing.SpinnerNumberModel;
import javax.swing.SwingConstants;
import javax.swing.UIManager;
import javax.swing.text.DateFormatter;
import javax.swing.text.DefaultFormatterFactory;

/** Small Swing building blocks of the fixture: spinners, bar buttons and stand-ins for what Swing lacks. */
final class Widgets {
    private Widgets() { }

    /** An integer spin box, shown without grouping (like a WinForms NumericUpDown). */
    static JSpinner intSpinner(int value, int min, int max) {
        JSpinner s = new JSpinner(new SpinnerNumberModel(value, min, max, 1));
        s.setEditor(new JSpinner.NumberEditor(s, "0"));
        return s;
    }

    /** A date/time spin box in the given pattern. Text that names only some fields keeps the others (a date keeps its time). */
    static JSpinner dateSpinner(String pattern, Date value) {
        SpinnerDateModel model = new SpinnerDateModel(value, null, null, Calendar.MINUTE);
        JSpinner s = new JSpinner(model);
        JSpinner.DateEditor editor = new JSpinner.DateEditor(s, pattern);
        s.setEditor(editor);
        JFormattedTextField ftf = editor.getTextField();
        MergingDateFormatter f = new MergingDateFormatter(new SimpleDateFormat(pattern), model);
        f.setCommitsOnValidEdit(true);
        ftf.setFormatterFactory(new DefaultFormatterFactory(f));
        ftf.setValue(value);
        return s;
    }

    /** The value a spin box has once its typed text is taken (what the app reads when it looks). */
    static Object committedValue(JSpinner s) {
        try {
            s.commitEdit();
        } catch (ParseException e) {
            // keeps the last valid value, like a person's invalid typing
        }
        return s.getValue();
    }

    /** The system's short date pattern with a four-digit year (de: dd.MM.yyyy). */
    static String shortDatePattern() {
        String p = ((SimpleDateFormat) DateFormat.getDateInstance(DateFormat.SHORT)).toPattern();
        return p.contains("yyyy") ? p : p.replaceAll("y+", "yyyy");
    }

    static String longDatePattern() {
        return ((SimpleDateFormat) DateFormat.getDateInstance(DateFormat.FULL)).toPattern();
    }

    static String timePattern() {
        return ((SimpleDateFormat) DateFormat.getTimeInstance(DateFormat.MEDIUM)).toPattern();
    }

    /** Parses with the pattern, then takes from the parsed date only the fields the pattern shows. */
    private static final class MergingDateFormatter extends DateFormatter {
        private final SpinnerDateModel model;
        private final boolean date;
        private final boolean hour;
        private final boolean minute;
        private final boolean second;

        MergingDateFormatter(SimpleDateFormat format, SpinnerDateModel model) {
            super(format);
            this.model = model;
            String fields = format.toPattern().replaceAll("'[^']*'", "");
            date = fields.matches(".*[yMd].*");
            hour = fields.matches(".*[Hhk].*");
            minute = fields.contains("m");
            second = fields.contains("s");
        }

        @Override
        public Object stringToValue(String text) throws ParseException {
            Object v = super.stringToValue(text);
            if (!(v instanceof Date parsed)) return v;
            Calendar p = Calendar.getInstance();
            p.setTime(parsed);
            Calendar c = Calendar.getInstance();
            c.setTime(model.getDate());
            if (date) c.set(p.get(Calendar.YEAR), p.get(Calendar.MONTH), p.get(Calendar.DAY_OF_MONTH));
            if (hour) c.set(Calendar.HOUR_OF_DAY, p.get(Calendar.HOUR_OF_DAY));
            if (minute) c.set(Calendar.MINUTE, p.get(Calendar.MINUTE));
            if (second) c.set(Calendar.SECOND, p.get(Calendar.SECOND));
            c.set(Calendar.MILLISECOND, 0);
            return c.getTime();
        }
    }

    /** A small down arrow, the drop-down mark of a bar button. */
    static final class ArrowIcon implements Icon {
        @Override
        public void paintIcon(Component c, Graphics g, int x, int y) {
            g.setColor(c.isEnabled() ? Color.DARK_GRAY : Color.GRAY);
            int[] xs = {x, x + 7, x + 3};
            int[] ys = {y + 2, y + 2, y + 6};
            g.fillPolygon(xs, ys, 3);
        }

        @Override public int getIconWidth() { return 8; }
        @Override public int getIconHeight() { return 8; }
    }

    static void togglePopup(JPopupMenu popup, JComponent under) {
        if (popup.isVisible()) popup.setVisible(false);
        else popup.show(under, 0, under.getHeight());
    }

    static void addExpandState(AccessibleStateSet states, JPopupMenu popup) {
        states.add(AccessibleState.EXPANDABLE);
        states.add(popup.isVisible() ? AccessibleState.EXPANDED : AccessibleState.COLLAPSED);
    }
}

/** A tool bar button that opens a menu (the WinForms ToolStripDropDownButton). */
final class DropDownButton extends JButton {
    private final JPopupMenu popup;

    DropDownButton(String text, JPopupMenu popup) {
        super(text, new Widgets.ArrowIcon());
        this.popup = popup;
        setHorizontalTextPosition(SwingConstants.LEADING);
        setFocusable(false);
        addActionListener(e -> Widgets.togglePopup(popup, this));
    }

    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null) {
            accessibleContext = new AccessibleJButton() {
                @Override
                public AccessibleStateSet getAccessibleStateSet() {
                    AccessibleStateSet s = super.getAccessibleStateSet();
                    Widgets.addExpandState(s, popup);
                    return s;
                }
            };
        }
        return accessibleContext;
    }
}

/**
 * A split button (Swing has none): a press on the text part runs the button's action, a press on
 * the arrow part opens its menu. Its accessible actions are "click" and "toggle popup".
 */
final class SplitButton extends JButton {
    private static final int ARROW = 16;
    private final JPopupMenu popup;

    SplitButton(String text, JPopupMenu popup) {
        super(text);
        this.popup = popup;
        setFocusable(false);
    }

    void togglePopup() {
        Widgets.togglePopup(popup, this);
    }

    @Override
    public java.awt.Insets getInsets() {
        java.awt.Insets i = super.getInsets();
        return new java.awt.Insets(i.top, i.left, i.bottom, i.right + ARROW);
    }

    @Override
    public Dimension getMaximumSize() {
        return getPreferredSize();
    }

    @Override
    protected void processMouseEvent(MouseEvent e) {
        boolean arrow = e.getX() >= getWidth() - ARROW;
        if (arrow && e.getID() != MouseEvent.MOUSE_ENTERED && e.getID() != MouseEvent.MOUSE_EXITED) {
            if (e.getID() == MouseEvent.MOUSE_PRESSED && e.getButton() == MouseEvent.BUTTON1) togglePopup();
            e.consume();
            return;
        }
        super.processMouseEvent(e);
    }

    @Override
    protected void paintComponent(Graphics g) {
        super.paintComponent(g);
        int x = getWidth() - ARROW;
        g.setColor(Color.GRAY);
        g.drawLine(x, 4, x, getHeight() - 5);
        new Widgets.ArrowIcon().paintIcon(this, g, x + 4, getHeight() / 2 - 3);
    }

    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null) {
            accessibleContext = new AccessibleJButton() {
                @Override public int getAccessibleActionCount() { return 2; }

                @Override
                public String getAccessibleActionDescription(int i) {
                    return i == 1 ? "toggle popup" : super.getAccessibleActionDescription(i);
                }

                @Override
                public boolean doAccessibleAction(int i) {
                    if (i != 1) return super.doAccessibleAction(i);
                    togglePopup();
                    return true;
                }

                @Override
                public AccessibleStateSet getAccessibleStateSet() {
                    AccessibleStateSet s = super.getAccessibleStateSet();
                    Widgets.addExpandState(s, popup);
                    return s;
                }
            };
        }
        return accessibleContext;
    }
}

/** A check box with a third state (Swing's has two): Unchecked, Checked, Indeterminate, in that cycle. */
final class TriStateCheckBox extends JCheckBox {
    enum State { Unchecked, Checked, Indeterminate }

    private State state = State.Unchecked;
    private final List<Consumer<State>> listeners = new ArrayList<>();

    TriStateCheckBox(String text) {
        super(text);
        addActionListener(e -> {
            setState(switch (state) {
                case Unchecked -> State.Checked;
                case Checked -> State.Indeterminate;
                case Indeterminate -> State.Unchecked;
            });
        });
    }

    State getState() {
        return state;
    }

    void setState(State s) {
        state = s;
        setSelected(s != State.Unchecked);
        repaint();
        for (Consumer<State> l : listeners) l.accept(s);
    }

    void onState(Consumer<State> listener) {
        listeners.add(listener);
    }

    @Override
    protected void paintComponent(Graphics g) {
        super.paintComponent(g);
        if (state != State.Indeterminate) return;
        Icon icon = UIManager.getIcon("CheckBox.icon");
        int size = icon == null ? 13 : icon.getIconHeight();
        int x = getInsets().left;
        int y = (getHeight() - size) / 2;
        g.setColor(getBackground());
        g.fillRect(x + 2, y + 2, size - 4, size - 4);
        g.setColor(Color.DARK_GRAY);
        g.fillRect(x + 3, y + size / 2 - 1, size - 6, 3);
    }

    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null) {
            accessibleContext = new AccessibleJCheckBox() {
                @Override
                public AccessibleStateSet getAccessibleStateSet() {
                    AccessibleStateSet s = super.getAccessibleStateSet();
                    if (state == State.Indeterminate) {
                        s.remove(AccessibleState.CHECKED);
                        s.add(AccessibleState.INDETERMINATE);
                    }
                    return s;
                }
            };
        }
        return accessibleContext;
    }
}

/** A link (Swing has no link label): blue underlined text, a hand cursor, the hyperlink role and a "click" action. */
final class LinkLabel extends JLabel {
    private final Runnable action;

    LinkLabel(String text, Runnable action) {
        super("<html><u>" + text + "</u></html>");
        this.action = action;
        setForeground(new Color(0, 102, 204));
        setCursor(Cursor.getPredefinedCursor(Cursor.HAND_CURSOR));
        getAccessibleContext().setAccessibleName(text);
        addMouseListener(new MouseAdapter() {
            @Override
            public void mouseClicked(MouseEvent e) {
                action.run();
            }
        });
    }

    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null) accessibleContext = new AccessibleLink();
        return accessibleContext;
    }

    private final class AccessibleLink extends AccessibleJLabel implements AccessibleAction {
        @Override public AccessibleRole getAccessibleRole() { return AccessibleRole.HYPERLINK; }
        @Override public AccessibleAction getAccessibleAction() { return this; }
        @Override public int getAccessibleActionCount() { return 1; }
        @Override public String getAccessibleActionDescription(int i) { return i == 0 ? AccessibleAction.CLICK : null; }

        @Override
        public boolean doAccessibleAction(int i) {
            if (i != 0) return false;
            action.run();
            return true;
        }
    }
}

/** A simple (always open) combo box, which Swing lacks: a text field over a list that is always shown. */
final class SimpleCombo extends JPanel {
    final JTextField text = new JTextField();
    final JList<String> list;

    SimpleCombo(String[] items, Consumer<String> onSelect) {
        super(new BorderLayout());
        list = new JList<>(items);
        list.setSelectionMode(ListSelectionModel.SINGLE_SELECTION);
        list.addListSelectionListener(e -> {
            if (e.getValueIsAdjusting() || list.getSelectedValue() == null) return;
            text.setText(list.getSelectedValue());
            onSelect.accept(list.getSelectedValue());
        });
        add(text, BorderLayout.NORTH);
        add(new JScrollPane(list), BorderLayout.CENTER);
    }

    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null) {
            accessibleContext = new AccessibleJPanel() {
                @Override public AccessibleRole getAccessibleRole() { return AccessibleRole.COMBO_BOX; }
            };
        }
        return accessibleContext;
    }
}

/** A list of check boxes (the WinForms CheckedListBox): a click on an item or Space toggles it. */
final class CheckList extends JList<CheckList.Item> {
    static final class Item {
        final String text;
        boolean checked;

        Item(String text) {
            this.text = text;
        }

        @Override
        public String toString() {
            return text;
        }
    }

    private final DefaultListModel<Item> items = new DefaultListModel<>();
    private final Runnable onChange;

    CheckList(List<String> texts, Runnable onChange) {
        this.onChange = onChange;
        for (String t : texts) items.addElement(new Item(t));
        setModel(items);
        setSelectionMode(ListSelectionModel.SINGLE_SELECTION);
        JCheckBox stamp = new JCheckBox();
        setCellRenderer((ListCellRenderer<Item>) (list, item, index, selected, focus) -> {
            stamp.setText(item.text);
            stamp.setSelected(item.checked);
            stamp.setOpaque(true);
            stamp.setBackground(selected ? list.getSelectionBackground() : list.getBackground());
            stamp.setForeground(selected ? list.getSelectionForeground() : list.getForeground());
            return stamp;
        });
        addMouseListener(new MouseAdapter() {
            @Override
            public void mousePressed(MouseEvent e) {
                int i = locationToIndex(e.getPoint());
                if (i >= 0 && getCellBounds(i, i).contains(e.getPoint())) toggle(i);
            }
        });
        getInputMap().put(KeyStroke.getKeyStroke(KeyEvent.VK_SPACE, 0), "uiafixture-toggle");
        getActionMap().put("uiafixture-toggle", new AbstractAction() {
            @Override
            public void actionPerformed(java.awt.event.ActionEvent e) {
                if (getSelectedIndex() >= 0) toggle(getSelectedIndex());
            }
        });
    }

    void toggle(int i) {
        Item it = items.get(i);
        it.checked = !it.checked;
        Rectangle r = getCellBounds(i, i);
        if (r != null) repaint(r);
        onChange.run();
    }

    String checkedJoined() {
        List<String> on = new ArrayList<>();
        for (int i = 0; i < items.size(); i++) if (items.get(i).checked) on.add(items.get(i).text);
        return String.join("|", on);
    }
}

/** A month calendar (Swing has none): a month's days as toggle buttons, one selected, and buttons for the months around. */
final class CalendarGrid extends JPanel {
    private final Calendar month = Calendar.getInstance();
    private final JLabel title = new JLabel("", SwingConstants.CENTER);
    private final JPanel days = new JPanel(new GridLayout(0, 7, 1, 1));
    private final Consumer<Date> onSelect;
    private Date selected;

    CalendarGrid(Date start, Consumer<Date> onSelect) {
        super(new BorderLayout());
        this.onSelect = onSelect;
        selected = start;
        month.setTime(start);
        JButton prev = Fixture.named(Fixture.id(new JButton("<"), "calendarPrevious"), "Previous month");
        JButton next = Fixture.named(Fixture.id(new JButton(">"), "calendarNext"), "Next month");
        prev.setMargin(new java.awt.Insets(0, 4, 0, 4));
        next.setMargin(new java.awt.Insets(0, 4, 0, 4));
        prev.addActionListener(e -> move(-1));
        next.addActionListener(e -> move(1));
        JPanel head = new JPanel(new BorderLayout());
        head.add(prev, BorderLayout.WEST);
        head.add(title, BorderLayout.CENTER);
        head.add(next, BorderLayout.EAST);
        add(head, BorderLayout.NORTH);
        add(days, BorderLayout.CENTER);
        build();
    }

    private void move(int months) {
        month.add(Calendar.MONTH, months);
        build();
    }

    private void build() {
        days.removeAll();
        Calendar c = (Calendar) month.clone();
        c.set(Calendar.DAY_OF_MONTH, 1);
        title.setText(new SimpleDateFormat("MMMM yyyy").format(c.getTime()));
        String[] names = new java.text.DateFormatSymbols().getShortWeekdays();
        int first = c.getFirstDayOfWeek();
        for (int i = 0; i < 7; i++) days.add(new JLabel(names[(first - 1 + i) % 7 + 1], SwingConstants.CENTER));
        int lead = (c.get(Calendar.DAY_OF_WEEK) - first + 7) % 7;
        for (int i = 0; i < lead; i++) days.add(new JLabel());
        Calendar sel = Calendar.getInstance();
        sel.setTime(selected);
        ButtonGroup group = new ButtonGroup();
        int max = c.getActualMaximum(Calendar.DAY_OF_MONTH);
        for (int d = 1; d <= max; d++) {
            c.set(Calendar.DAY_OF_MONTH, d);
            Date day = c.getTime();
            JToggleButton b = new JToggleButton(Integer.toString(d));
            b.setName("day" + new SimpleDateFormat("yyyyMMdd").format(day));
            b.getAccessibleContext().setAccessibleDescription(new SimpleDateFormat("yyyy-MM-dd").format(day));
            b.setMargin(new java.awt.Insets(0, 0, 0, 0));
            b.setSelected(c.get(Calendar.YEAR) == sel.get(Calendar.YEAR) && c.get(Calendar.DAY_OF_YEAR) == sel.get(Calendar.DAY_OF_YEAR));
            b.addActionListener(e -> {
                if (day.equals(selected)) return;
                selected = day;
                onSelect.accept(day);
            });
            group.add(b);
            days.add(b);
        }
        days.revalidate();
        days.repaint();
    }
}

/** A date spin box with a check box before it (the WinForms picker's ShowCheckBox), unticked: the date is off. */
final class OptionalDate extends JPanel {
    final JCheckBox check = new JCheckBox();
    final JSpinner spinner;

    OptionalDate(String pattern, Date value, Consumer<String> onChange) {
        super(new BorderLayout(4, 0));
        spinner = Widgets.dateSpinner(pattern, value);
        spinner.setEnabled(false);
        check.addItemListener(e -> {
            spinner.setEnabled(check.isSelected());
            onChange.accept(check.isSelected() ? Fixture.stamp((Date) spinner.getValue()) : "unchecked");
        });
        spinner.addChangeListener(e -> {
            if (check.isSelected()) onChange.accept(Fixture.stamp((Date) spinner.getValue()));
        });
        add(check, BorderLayout.WEST);
        add(spinner, BorderLayout.CENTER);
    }
}

/** Three buttons painted on one panel, with no accessibility of their own: a client sees one pane. */
final class PaintedButtons extends JPanel {
    private static final String[] LABELS = {"One", "Two", "Three"};

    PaintedButtons() {
        addMouseListener(new MouseAdapter() {
            @Override
            public void mouseReleased(MouseEvent e) {
                for (int i = 0; i < LABELS.length; i++)
                    if (box(i).contains(e.getPoint())) Fixture.log("painted " + LABELS[i]);
            }
        });
    }

    private Rectangle box(int i) {
        int w = getWidth() / 3;
        return new Rectangle(i * w + 2, 2, w - 4, getHeight() - 4);
    }

    @Override
    protected void paintComponent(Graphics g) {
        super.paintComponent(g);
        Graphics2D g2 = (Graphics2D) g;
        g2.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_ON);
        for (int i = 0; i < LABELS.length; i++) {
            Rectangle r = box(i);
            g.setColor(UIManager.getColor("Button.background"));
            g.fillRect(r.x, r.y, r.width, r.height);
            g.setColor(Color.GRAY);
            g.drawRect(r.x, r.y, r.width - 1, r.height - 1);
            g.setColor(getForeground());
            int tw = g.getFontMetrics().stringWidth(LABELS[i]);
            g.drawString(LABELS[i], r.x + (r.width - tw) / 2, r.y + (r.height + g.getFontMetrics().getAscent()) / 2 - 2);
        }
    }
}

/** A panel whose accessibility reports three pressable children "Virtual 1..3" without components of their own. */
final class VirtualButtons extends JPanel {
    @Override
    public AccessibleContext getAccessibleContext() {
        if (accessibleContext == null) accessibleContext = new Owner();
        return accessibleContext;
    }

    private final class Owner extends AccessibleJPanel {
        private final Child[] children = {new Child(1), new Child(2), new Child(3)};

        @Override public AccessibleRole getAccessibleRole() { return AccessibleRole.PANEL; }
        @Override public int getAccessibleChildrenCount() { return children.length; }
        @Override public Accessible getAccessibleChild(int i) { return i >= 0 && i < children.length ? children[i] : null; }
    }

    private final class Child extends AccessibleContext implements Accessible, AccessibleAction, AccessibleComponent {
        private final int n;

        Child(int n) {
            this.n = n;
            setAccessibleName("Virtual " + n);
            setAccessibleParent(VirtualButtons.this);
        }

        private Rectangle local() {
            int w = getWidth() / 3;
            return new Rectangle((n - 1) * w, 0, w, getHeight());
        }

        @Override public AccessibleContext getAccessibleContext() { return this; }
        @Override public AccessibleRole getAccessibleRole() { return AccessibleRole.PUSH_BUTTON; }

        @Override
        public AccessibleStateSet getAccessibleStateSet() {
            AccessibleStateSet s = new AccessibleStateSet();
            s.add(AccessibleState.ENABLED);
            s.add(AccessibleState.FOCUSABLE);
            if (isShowing()) {
                s.add(AccessibleState.VISIBLE);
                s.add(AccessibleState.SHOWING);
            }
            return s;
        }

        @Override public int getAccessibleIndexInParent() { return n - 1; }
        @Override public int getAccessibleChildrenCount() { return 0; }
        @Override public Accessible getAccessibleChild(int i) { return null; }
        @Override public Locale getLocale() { return VirtualButtons.this.getLocale(); }
        @Override public AccessibleAction getAccessibleAction() { return this; }
        @Override public AccessibleComponent getAccessibleComponent() { return this; }
        @Override public int getAccessibleActionCount() { return 1; }
        @Override public String getAccessibleActionDescription(int i) { return i == 0 ? AccessibleAction.CLICK : null; }

        @Override
        public boolean doAccessibleAction(int i) {
            if (i != 0) return false;
            Fixture.log("virtual " + n);
            return true;
        }

        // AccessibleComponent: the child's third of the panel.
        @Override public Color getBackground() { return VirtualButtons.this.getBackground(); }
        @Override public void setBackground(Color c) { }
        @Override public Color getForeground() { return VirtualButtons.this.getForeground(); }
        @Override public void setForeground(Color c) { }
        @Override public Cursor getCursor() { return VirtualButtons.this.getCursor(); }
        @Override public void setCursor(Cursor cursor) { }
        @Override public Font getFont() { return VirtualButtons.this.getFont(); }
        @Override public void setFont(Font f) { }
        @Override public java.awt.FontMetrics getFontMetrics(Font f) { return VirtualButtons.this.getFontMetrics(f); }
        @Override public boolean isEnabled() { return VirtualButtons.this.isEnabled(); }
        @Override public void setEnabled(boolean b) { }
        @Override public boolean isVisible() { return VirtualButtons.this.isVisible(); }
        @Override public void setVisible(boolean b) { }
        @Override public boolean isShowing() { return VirtualButtons.this.isShowing(); }
        @Override public boolean contains(Point p) { return local().contains(p.x + local().x, p.y); }

        @Override
        public Point getLocationOnScreen() {
            Point p = VirtualButtons.this.getLocationOnScreen();
            return new Point(p.x + local().x, p.y);
        }

        @Override public Point getLocation() { return new Point(local().x, 0); }
        @Override public void setLocation(Point p) { }

        @Override
        public Rectangle getBounds() {
            return local();
        }

        @Override public void setBounds(Rectangle r) { }
        @Override public Dimension getSize() { return local().getSize(); }
        @Override public void setSize(Dimension d) { }
        @Override public Accessible getAccessibleAt(Point p) { return null; }
        @Override public boolean isFocusTraversable() { return false; }
        @Override public void requestFocus() { }
        @Override public void addFocusListener(java.awt.event.FocusListener l) { }
        @Override public void removeFocusListener(java.awt.event.FocusListener l) { }
    }
}

/** A font chooser (Swing has none): a list of font families, a size and OK/Cancel. */
final class FontChooser {
    private FontChooser() { }

    /** Returns "name size", or null when canceled. */
    static String choose(Window owner, String family, int size) {
        JDialog d = new JDialog(owner, "Font", java.awt.Dialog.ModalityType.APPLICATION_MODAL);
        Fixture.id(d, "fontDialog");
        d.setDefaultCloseOperation(JDialog.DISPOSE_ON_CLOSE);
        String[] families = GraphicsEnvironment.getLocalGraphicsEnvironment().getAvailableFontFamilyNames();
        JList<String> list = Fixture.named(Fixture.id(new JList<>(families), "fontFamily"), "Font");
        list.setSelectionMode(ListSelectionModel.SINGLE_SELECTION);
        list.setSelectedValue(family, true);
        JSpinner sizes = Fixture.named(Fixture.id(Widgets.intSpinner(size, 1, 400), "fontSize"), "Size");
        JLabel sample = new JLabel("AaBbYyZz", SwingConstants.CENTER);
        Runnable preview = () -> sample.setFont(new Font(list.getSelectedValue() == null ? family : list.getSelectedValue(), Font.PLAIN, (Integer) sizes.getValue()));
        list.addListSelectionListener(e -> preview.run());
        sizes.addChangeListener(e -> preview.run());
        preview.run();
        JButton ok = Fixture.id(new JButton("OK"), "fontOk");
        JButton cancel = Fixture.id(new JButton("Cancel"), "fontCancel");
        String[] result = {null};
        ok.addActionListener(e -> {
            result[0] = (list.getSelectedValue() == null ? family : list.getSelectedValue()) + " " + Widgets.committedValue(sizes);
            d.dispose();
        });
        cancel.addActionListener(e -> d.dispose());
        JPanel side = new JPanel(new BorderLayout(4, 4));
        side.add(sizes, BorderLayout.NORTH);
        side.add(sample, BorderLayout.CENTER);
        JPanel buttons = new JPanel(new FlowLayout(FlowLayout.RIGHT));
        buttons.add(ok);
        buttons.add(cancel);
        JPanel root = new JPanel(new BorderLayout(8, 8));
        root.setBorder(javax.swing.BorderFactory.createEmptyBorder(8, 8, 8, 8));
        root.add(new JScrollPane(list), BorderLayout.CENTER);
        root.add(side, BorderLayout.EAST);
        root.add(buttons, BorderLayout.SOUTH);
        root.setPreferredSize(new Dimension(460, 320));
        d.setContentPane(root);
        d.getRootPane().setDefaultButton(ok);
        Fixture.escapeCloses(d, cancel);
        d.pack();
        d.setLocationRelativeTo(owner);
        Fixture.show(d);
        return result[0];
    }
}
