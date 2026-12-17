package uiafixture;

import java.awt.BorderLayout;
import java.awt.Color;
import java.awt.Component;
import java.awt.Dialog;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.Graphics;
import java.awt.Point;
import java.awt.Rectangle;
import java.awt.event.ItemEvent;
import java.awt.event.KeyEvent;
import java.awt.event.MouseAdapter;
import java.awt.event.MouseEvent;
import java.text.NumberFormat;
import java.text.ParseException;
import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Date;
import java.util.List;
import java.util.function.Consumer;
import javax.swing.AbstractAction;
import javax.swing.AbstractCellEditor;
import javax.swing.BorderFactory;
import javax.swing.ButtonGroup;
import javax.swing.DefaultCellEditor;
import javax.swing.DefaultListCellRenderer;
import javax.swing.Icon;
import javax.swing.JButton;
import javax.swing.JCheckBox;
import javax.swing.JCheckBoxMenuItem;
import javax.swing.JColorChooser;
import javax.swing.JComboBox;
import javax.swing.JComponent;
import javax.swing.JDesktopPane;
import javax.swing.JDialog;
import javax.swing.JFormattedTextField;
import javax.swing.JFrame;
import javax.swing.JInternalFrame;
import javax.swing.JLabel;
import javax.swing.JList;
import javax.swing.JMenu;
import javax.swing.JMenuBar;
import javax.swing.JMenuItem;
import javax.swing.JOptionPane;
import javax.swing.JPanel;
import javax.swing.JPasswordField;
import javax.swing.JPopupMenu;
import javax.swing.JProgressBar;
import javax.swing.JRadioButton;
import javax.swing.JScrollPane;
import javax.swing.JSlider;
import javax.swing.JSpinner;
import javax.swing.JTabbedPane;
import javax.swing.JTable;
import javax.swing.JTextArea;
import javax.swing.JTextField;
import javax.swing.JTextPane;
import javax.swing.JToggleButton;
import javax.swing.JToolBar;
import javax.swing.JTree;
import javax.swing.KeyStroke;
import javax.swing.ListSelectionModel;
import javax.swing.RowSorter;
import javax.swing.SortOrder;
import javax.swing.SpinnerListModel;
import javax.swing.SpinnerNumberModel;
import javax.swing.SwingConstants;
import javax.swing.UIManager;
import javax.swing.WindowConstants;
import javax.swing.event.InternalFrameAdapter;
import javax.swing.event.InternalFrameEvent;
import javax.swing.event.TreeExpansionEvent;
import javax.swing.event.TreeWillExpandListener;
import javax.swing.table.AbstractTableModel;
import javax.swing.table.DefaultTableCellRenderer;
import javax.swing.table.TableCellEditor;
import javax.swing.table.TableCellRenderer;
import javax.swing.table.TableRowSorter;
import javax.swing.text.MaskFormatter;
import javax.swing.text.SimpleAttributeSet;
import javax.swing.text.StyleConstants;
import javax.swing.text.StyledDocument;
import javax.swing.tree.DefaultMutableTreeNode;
import javax.swing.tree.DefaultTreeModel;
import javax.swing.tree.TreePath;

/**
 * The "controls" scenario: every kind of Swing element, one tab page per family, each with a fixed
 * name (Component.setName, the contract's automation id), an accessible name, a fixed starting
 * value and a log line "changed &lt;id&gt;=&lt;value&gt;" for every change.
 */
final class ControlsFrame extends JFrame {
    private static final Date START = Fixture.date(2026, 6, 15, 8, 30, 0);
    private final JLabel status = Fixture.id(new JLabel("Ready"), "statusText");

    ControlsFrame() {
        super("UIA Fixture: controls (" + Fixture.KEY + ")");
        Fixture.id(this, "controlsForm");

        JTabbedPane tabs = Fixture.id(new JTabbedPane(), "kinds");
        addPage(tabs, "Text", "textPage", textPage());
        addPage(tabs, "Choices", "choicesPage", choicesPage());
        addPage(tabs, "Dates", "datesPage", datesPage());
        addPage(tabs, "Lists", "listsPage", listsPage());
        tabs.addTab("Grid", gridPage());
        tabs.addTab("Properties", propertiesPage());
        addPage(tabs, "Scrolling", "scrollPage", scrollPage());
        addPage(tabs, "Odd", "oddPage", oddPage());
        addPage(tabs, "Windows", "windowsPage", windowsPage());
        tabs.addChangeListener(e -> Fixture.changed("kinds", tabs.getTitleAt(tabs.getSelectedIndex())));

        JPanel statusBar = Fixture.id(new JPanel(new BorderLayout(8, 0)), "statusBar");
        statusBar.setBorder(BorderFactory.createEmptyBorder(2, 6, 2, 6));
        JProgressBar progress = Fixture.id(new JProgressBar(0, 100), "statusProgress");
        progress.setValue(40);
        statusBar.add(status, BorderLayout.CENTER);
        statusBar.add(progress, BorderLayout.EAST);

        setJMenuBar(menu());
        JPanel root = new JPanel(new BorderLayout());
        root.add(tools(), BorderLayout.NORTH);
        root.add(tabs, BorderLayout.CENTER);
        root.add(statusBar, BorderLayout.SOUTH);
        root.setPreferredSize(new Dimension(1100, 740));
        setContentPane(root);
        pack();
        setLocation(40, 40);
    }

    private static void addPage(JTabbedPane tabs, String title, String id, JPanel page) {
        JScrollPane scroll = Fixture.id(new JScrollPane(page), id);
        scroll.setBorder(null);
        tabs.addTab(title, scroll);
    }

    private void status(String text) {
        status.setText(text);
        Fixture.changed("statusText", text);
    }

    // ------------------------------------------------------------------ bars

    private static JMenuItem item(String text, String id, Runnable also) {
        JMenuItem item = Fixture.id(new JMenuItem(text), id);
        item.addActionListener(e -> {
            Fixture.log("menu " + id);
            if (also != null) also.run();
        });
        return item;
    }

    private JMenuBar menu() {
        JMenuBar bar = Fixture.id(new JMenuBar(), "mainMenu");
        JMenu file = Fixture.id(new JMenu("File"), "fileMenu");
        file.setMnemonic('F');
        file.add(item("New", "menuNew", () -> status("New project"))).setMnemonic('N');
        file.add(item("Open project...", "menuOpen", this::openProjectDialog)).setMnemonic('O');
        JMenu recent = Fixture.id(new JMenu("Recent"), "menuRecent");
        recent.setMnemonic('R');
        recent.add(item("project-a.cfg", "recentA", null));
        recent.add(item("project-b.cfg", "recentB", null));
        file.add(recent);
        file.addSeparator();
        file.add(item("Exit", "menuExit", null)).setMnemonic('x');

        JMenu view = Fixture.id(new JMenu("View"), "viewMenu");
        view.setMnemonic('V');
        JCheckBoxMenuItem grid = Fixture.id(new JCheckBoxMenuItem("Show grid"), "menuGrid");
        grid.setMnemonic('g');
        grid.addItemListener(e -> Fixture.changed("menuGrid", grid.isSelected()));
        view.add(grid);
        JMenu zoom = Fixture.id(new JMenu("Zoom"), "menuZoom");
        zoom.setMnemonic('Z');
        for (String z : new String[] {"50 %", "100 %", "200 %"}) {
            JMenuItem zi = Fixture.id(new JMenuItem(z), "zoom" + z.replace(" %", ""));
            zi.addActionListener(e -> Fixture.changed("zoom", z));
            zoom.add(zi);
        }
        view.add(zoom);
        bar.add(file);
        bar.add(view);
        return bar;
    }

    private void openProjectDialog() {
        JDialog d = new JDialog(this, "Open project", Dialog.ModalityType.APPLICATION_MODAL);
        Fixture.id(d, "openProjectDialog");
        d.setDefaultCloseOperation(WindowConstants.DISPOSE_ON_CLOSE);
        d.setResizable(false);
        JPanel p = new JPanel(null);
        JTextField box = Fixture.named(Fixture.id(new JTextField("default.cfg"), "projectName"), "Project name");
        box.setBounds(12, 12, 290, 26);
        JButton ok = Fixture.id(new JButton("OK"), "projectOk");
        JButton cancel = Fixture.id(new JButton("Cancel"), "projectCancel");
        ok.setBounds(130, 70, 80, 26);
        cancel.setBounds(220, 70, 80, 26);
        boolean[] accepted = {false};
        ok.addActionListener(e -> {
            accepted[0] = true;
            d.dispose();
        });
        cancel.addActionListener(e -> d.dispose());
        p.add(box);
        p.add(ok);
        p.add(cancel);
        p.setPreferredSize(new Dimension(320, 120));
        d.setContentPane(p);
        d.getRootPane().setDefaultButton(ok);
        Fixture.escapeCloses(d, cancel);
        d.pack();
        d.setLocationRelativeTo(this);
        Fixture.show(d);
        Fixture.changed("openProject", accepted[0] ? box.getText() : "canceled");
    }

    private JToolBar tools() {
        JToolBar tools = Fixture.id(new JToolBar(), "mainTools");
        tools.setFloatable(false);
        JButton refresh = Fixture.id(new JButton("Refresh"), "toolRefresh");
        refresh.setFocusable(false);
        refresh.addActionListener(e -> status("Refreshed"));
        JToggleButton pin = Fixture.id(new JToggleButton("Pin"), "toolPin");
        pin.setFocusable(false);
        pin.addItemListener(e -> Fixture.changed("toolPin", pin.isSelected()));

        JPopupMenu exportMenu = Fixture.id(new JPopupMenu(), "exportMenu");
        exportMenu.add(item("CSV", "exportCsv", null));
        exportMenu.add(item("TIFF", "exportTiff", null));
        DropDownButton export = Fixture.id(new DropDownButton("Export", exportMenu), "toolExport");

        JPopupMenu recordMenu = Fixture.id(new JPopupMenu(), "recordMenu");
        recordMenu.add(item("Record 10 s", "record10", null));
        recordMenu.add(item("Record 60 s", "record60", null));
        SplitButton record = Fixture.id(new SplitButton("Record", recordMenu), "toolRecord");
        record.addActionListener(e -> Fixture.log("tool record"));

        JComboBox<String> palette = Fixture.named(Fixture.id(new JComboBox<>(new String[] {"Iron", "Rainbow", "Gray"}), "toolPalette"), "Palette");
        palette.setMaximumSize(new Dimension(120, 26));
        palette.addItemListener(e -> {
            if (e.getStateChange() == ItemEvent.SELECTED) Fixture.changed("toolPalette", e.getItem());
        });
        JTextField search = Fixture.named(Fixture.id(new JTextField(12), "toolSearch"), "Search");
        search.setMaximumSize(new Dimension(160, 26));
        Fixture.onText(search, t -> Fixture.changed("toolSearch", t));

        tools.add(refresh);
        tools.add(pin);
        tools.addSeparator();
        tools.add(export);
        tools.add(record);
        tools.addSeparator();
        tools.add(palette);
        tools.add(search);
        return tools;
    }

    // ------------------------------------------------------------------ page layout

    /** Rows of a label and a control; the control gets the label as its accessible name unless named is false. */
    private static final class Rows {
        final JPanel page = new JPanel(null);
        int top = 12;
        int right = 0;

        void row(String label, JComponent control, int width, int height, boolean named) {
            row(label, control, control, width, height, named);
        }

        /** The control may sit inside an outer component (a scroll pane) that takes the bounds. */
        void row(String label, JComponent control, JComponent outer, int width, int height, boolean named) {
            JLabel l = new JLabel(label);
            l.setBounds(12, top + 4, 150, 20);
            page.add(l);
            if (named && !Fixture.isNamed(control)) Fixture.named(control, label);
            int h = height > 0 ? height : Math.max(26, outer.getPreferredSize().height);
            outer.setBounds(170, top, width, h);
            page.add(outer);
            top += Math.max(h, 24) + 8;
            right = Math.max(right, 170 + width);
        }

        JPanel done() {
            page.setPreferredSize(new Dimension(right + 12, top + 12));
            return page;
        }
    }

    // ------------------------------------------------------------------ pages

    private static JPanel textPage() {
        Rows rows = new Rows();
        JTextField single = Fixture.id(new JTextField("Model A"), "singleLine");
        Fixture.onText(single, t -> Fixture.changed("singleLine", t));
        rows.row("Single line", single, 260, 0, true);

        JTextArea multi = Fixture.id(new JTextArea("line 1\nline 2\nline 3"), "multiLine");
        Fixture.onText(multi, t -> Fixture.changed("multiLine", t.replace("\r\n", "|").replace("\n", "|")));
        rows.row("Multi line", multi, new JScrollPane(multi), 260, 60, true);

        JFormattedTextField masked;
        try {
            MaskFormatter mask = new MaskFormatter("##.##.####");
            mask.setPlaceholderCharacter('_');
            masked = new JFormattedTextField(mask);
        } catch (ParseException e) {
            throw new IllegalStateException(e);
        }
        Fixture.id(masked, "maskedDate");
        masked.setValue("15.06.2026");
        Fixture.onText(masked, t -> Fixture.changed("maskedDate", t));
        rows.row("Masked date", masked, 120, 0, true);

        JTextPane rich = Fixture.id(new JTextPane(), "richText");
        rich.setText("Plain and bold text.");
        SimpleAttributeSet bold = new SimpleAttributeSet();
        StyleConstants.setBold(bold, true);
        ((StyledDocument) rich.getDocument()).setCharacterAttributes(10, 4, bold, false);
        Fixture.onText(rich, t -> Fixture.changed("richText", t));
        rows.row("Rich text", rich, new JScrollPane(rich), 260, 60, true);

        JPasswordField password = Fixture.id(new JPasswordField("secret"), "password");
        Fixture.onText(password, t -> Fixture.changed("password", "length " + t.length()));
        rows.row("Password", password, 160, 0, true);

        JTextField readOnly = Fixture.id(new JTextField("fixed value"), "readOnly");
        readOnly.setEditable(false);
        rows.row("Read only", readOnly, 160, 0, true);

        LinkLabel link = Fixture.id(new LinkLabel("Open the manual", () -> Fixture.log("link manual")), "manualLink");
        Fixture.named(link, "Open the manual");
        rows.row("Link", link, 160, 0, true);

        // No accessible name of its own: Swing takes it from the label that names it (JLabel.setLabelFor).
        JLabel serialLabel = new JLabel("Serial number:");
        serialLabel.setDisplayedMnemonic('S');
        serialLabel.setBounds(12, rows.top + 4, 150, 20);
        JTextField serial = Fixture.id(new JTextField(), "serialNumber");
        serialLabel.setLabelFor(serial);
        serial.setBounds(170, rows.top, 160, 26);
        Fixture.onText(serial, t -> Fixture.changed("serialNumber", t));
        rows.page.add(serialLabel);
        rows.page.add(serial);
        rows.top += 34;
        return rows.done();
    }

    private static JPanel choicesPage() {
        Rows rows = new Rows();
        TriStateCheckBox three = Fixture.id(new TriStateCheckBox("Use reference"), "threeState");
        three.onState(s -> Fixture.changed("threeState", s.name()));
        rows.row("Three-state", three, 260, 0, true);

        JPanel unit = Fixture.id(new JPanel(null), "unitGroup");
        unit.setBorder(BorderFactory.createTitledBorder("Unit"));
        ButtonGroup units = new ButtonGroup();
        int x = 10;
        for (String u : new String[] {"Celsius", "Fahrenheit", "Kelvin"}) {
            JRadioButton rb = Fixture.id(new JRadioButton(u, u.equals("Celsius")), "unit" + u);
            rb.setBounds(x, 20, 90, 24);
            rb.addItemListener(e -> {
                if (e.getStateChange() == ItemEvent.SELECTED) Fixture.changed("unit", u);
            });
            units.add(rb);
            unit.add(rb);
            x += 95;
        }
        rows.row("Unit", unit, 300, 52, true);

        JComboBox<String> editable = Fixture.id(new JComboBox<>(new String[] {"Model A", "Model B", "Model C"}), "editableCombo");
        editable.setEditable(true);
        editable.setSelectedItem("Model A");
        Fixture.onText((JTextField) editable.getEditor().getEditorComponent(), t -> Fixture.changed("editableCombo", t));
        rows.row("Editable combo", editable, 200, 0, true);

        JComboBox<String> list = Fixture.id(new JComboBox<>(new String[] {"Low", "Medium", "High"}), "listCombo");
        list.setSelectedIndex(1);
        list.addItemListener(e -> {
            if (e.getStateChange() == ItemEvent.SELECTED) Fixture.changed("listCombo", e.getItem());
        });
        rows.row("List combo", list, 200, 0, true);

        SimpleCombo simple = Fixture.id(new SimpleCombo(new String[] {"Alpha", "Beta", "Gamma"}, s -> Fixture.changed("simpleCombo", s)), "simpleCombo");
        rows.row("Simple combo", simple, 200, 80, true);

        JList<String> multi = Fixture.id(new JList<>(new String[] {"Channel 1", "Channel 2", "Channel 3", "Channel 4", "Channel 5", "Channel 6", "Channel 7", "Channel 8"}), "multiList");
        multi.setSelectionMode(ListSelectionModel.MULTIPLE_INTERVAL_SELECTION);
        multi.addListSelectionListener(e -> {
            if (!e.getValueIsAdjusting()) Fixture.changed("multiList", String.join("|", multi.getSelectedValuesList()));
        });
        rows.row("Multi-select list", multi, new JScrollPane(multi), 200, 90, true);

        CheckList[] checks = new CheckList[1];
        checks[0] = Fixture.id(new CheckList(List.of("Alarm 1", "Alarm 2", "Alarm 3", "Alarm 4", "Alarm 5"),
            () -> Fixture.changed("checkedList", checks[0].checkedJoined())), "checkedList");
        rows.row("Checked list", checks[0], new JScrollPane(checks[0]), 200, 90, true);

        JSpinner domain = Fixture.id(new JSpinner(new SpinnerListModel(List.of("High", "Medium", "Low"))), "domainUpDown");
        domain.setValue("Low");
        domain.addChangeListener(e -> Fixture.changed("domainUpDown", domain.getValue()));
        rows.row("Domain up-down", domain, 120, 0, true);

        JSpinner dec = Fixture.id(new JSpinner(new SpinnerNumberModel(12.5, 0.0, 1000.0, 1.0)), "decimalUpDown");
        dec.setEditor(new JSpinner.NumberEditor(dec, "0.00"));
        dec.addChangeListener(e -> Fixture.changed("decimalUpDown", dec.getValue()));
        rows.row("Decimal up-down", dec, 120, 0, true);

        JSlider track = Fixture.id(new JSlider(0, 100, 30), "trackBar");
        track.setMajorTickSpacing(10);
        track.setPaintTicks(true);
        int[] lastTrack = {30};
        track.addChangeListener(e -> {
            if (track.getValue() == lastTrack[0]) return;
            lastTrack[0] = track.getValue();
            Fixture.changed("trackBar", track.getValue());
        });
        rows.row("Track bar", track, 260, 45, true);

        JProgressBar progress = Fixture.id(new JProgressBar(0, 100), "progressBar");
        progress.setValue(65);
        rows.row("Progress", progress, 260, 0, true);

        // What the app reads when it next looks: a spin box takes typed text on that read.
        JButton log = Fixture.id(new JButton("Log values"), "logValues");
        log.addActionListener(e -> Fixture.log("values decimalUpDown=" + Fixture.invariant(Widgets.committedValue(dec))
            + " domainUpDown=" + ((JSpinner.DefaultEditor) domain.getEditor()).getTextField().getText()));
        rows.row("Check", log, 120, 0, false);
        return rows.done();
    }

    private static JPanel datesPage() {
        Rows rows = new Rows();
        rows.row("Short date", picker("shortDate", Widgets.shortDatePattern()), 160, 0, true);
        rows.row("Long date", picker("longDate", Widgets.longDatePattern()), 260, 0, true);
        rows.row("Time only", picker("timeOnly", Widgets.timePattern()), 120, 0, true);
        rows.row("Custom", picker("customDate", "dd.MM.yyyy HH:mm"), 160, 0, true);
        OptionalDate optional = Fixture.id(new OptionalDate(Widgets.shortDatePattern(), START, v -> Fixture.changed("optionalDate", v)), "optionalDate");
        Fixture.named(Fixture.id(optional.check, "optionalDateCheck"), "Optional date enabled");
        Fixture.named(Fixture.id(optional.spinner, "optionalDateValue"), "Optional date value");
        rows.row("Optional date", optional, 180, 0, true);
        CalendarGrid calendar = Fixture.id(new CalendarGrid(START, d -> Fixture.changed("calendar", new SimpleDateFormat("yyyy-MM-dd").format(d))), "calendar");
        rows.row("Calendar", calendar, 280, 200, true);
        return rows.done();
    }

    private static JSpinner picker(String id, String pattern) {
        JSpinner s = Fixture.id(Widgets.dateSpinner(pattern, START), id);
        s.addChangeListener(e -> Fixture.changed(id, Fixture.stamp((Date) s.getValue())));
        return s;
    }

    private static JPanel listsPage() {
        JPanel page = new JPanel(null);

        // The cameras: a check box column, Serial, Model, Status and the group (Swing's table has no groups).
        Object[][] cameras = new Object[200][5];
        for (int i = 1; i <= 200; i++) {
            cameras[i - 1] = new Object[] {Boolean.FALSE, String.format("Camera %03d", i), i % 3 == 0 ? "Model B" : "Model A",
                i % 2 == 0 ? "connected" : "offline", i % 4 == 0 ? "Ethernet" : "USB"};
        }
        String[] cameraColumns = {"", "Serial", "Model", "Status", "Group"};
        AbstractTableModel cameraModel = new AbstractTableModel() {
            @Override public int getRowCount() { return cameras.length; }
            @Override public int getColumnCount() { return cameraColumns.length; }
            @Override public String getColumnName(int c) { return cameraColumns[c]; }
            @Override public Class<?> getColumnClass(int c) { return c == 0 ? Boolean.class : String.class; }
            @Override public boolean isCellEditable(int r, int c) { return c == 0; }
            @Override public Object getValueAt(int r, int c) { return cameras[r][c]; }

            @Override
            public void setValueAt(Object v, int r, int c) {
                if (c != 0 || v.equals(cameras[r][0])) return;
                cameras[r][0] = v;
                fireTableCellUpdated(r, c);
                Fixture.changed("detailsView.checked", cameras[r][1] + "=" + Fixture.invariant(v));
            }
        };
        JTable details = Fixture.named(Fixture.id(new JTable(cameraModel), "detailsView"), "Cameras");
        details.setSelectionMode(ListSelectionModel.SINGLE_SELECTION);
        details.getColumnModel().getColumn(0).setMaxWidth(30);
        details.getSelectionModel().addListSelectionListener(e -> {
            int r = details.getSelectedRow();
            if (!e.getValueIsAdjusting() && r >= 0) Fixture.changed("detailsView", cameras[r][1]);
        });
        JScrollPane detailsScroll = new JScrollPane(details);
        detailsScroll.setBounds(12, 12, 520, 260);

        String[] iconItems = new String[30];
        for (int i = 1; i <= 30; i++) iconItems[i - 1] = String.format("Icon %02d", i);
        JList<String> icons = Fixture.named(Fixture.id(new JList<>(iconItems), "iconView"), "Icons");
        icons.setLayoutOrientation(JList.HORIZONTAL_WRAP);
        icons.setVisibleRowCount(-1);
        icons.setSelectionMode(ListSelectionModel.SINGLE_SELECTION);
        Icon square = new SquareIcon();
        icons.setCellRenderer(new DefaultListCellRenderer() {
            @Override
            public Component getListCellRendererComponent(JList<?> l, Object v, int i, boolean sel, boolean focus) {
                JLabel c = (JLabel) super.getListCellRendererComponent(l, v, i, sel, focus);
                c.setIcon(square);
                c.setVerticalTextPosition(SwingConstants.BOTTOM);
                c.setHorizontalTextPosition(SwingConstants.CENTER);
                c.setHorizontalAlignment(SwingConstants.CENTER);
                c.setPreferredSize(new Dimension(76, 64));
                return c;
            }
        });
        icons.addListSelectionListener(e -> {
            if (!e.getValueIsAdjusting() && icons.getSelectedValue() != null) Fixture.changed("iconView", icons.getSelectedValue());
        });
        JScrollPane iconScroll = new JScrollPane(icons);
        iconScroll.setBounds(545, 12, 520, 260);

        // 100,000 rows made on demand by the model.
        JTable virt = Fixture.named(Fixture.id(new JTable(new AbstractTableModel() {
            @Override public int getRowCount() { return 100000; }
            @Override public int getColumnCount() { return 2; }
            @Override public String getColumnName(int c) { return c == 0 ? "Row" : "Value"; }

            @Override
            public Object getValueAt(int r, int c) {
                return c == 0 ? String.format("Row %06d", r + 1) : Integer.toString((r * 7) % 1000);
            }
        }), "virtualView"), "Virtual rows");
        virt.setSelectionMode(ListSelectionModel.SINGLE_SELECTION);
        virt.getSelectionModel().addListSelectionListener(e -> {
            int r = virt.getSelectedRow();
            if (!e.getValueIsAdjusting() && r >= 0) Fixture.changed("virtualView", String.format("Row %06d", r + 1));
        });
        JScrollPane virtScroll = new JScrollPane(virt);
        virtScroll.setBounds(12, 285, 520, 300);

        JTree tree = checkTree();
        JScrollPane treeScroll = new JScrollPane(tree);
        treeScroll.setBounds(545, 285, 520, 300);

        page.add(detailsScroll);
        page.add(iconScroll);
        page.add(virtScroll);
        page.add(treeScroll);
        page.setPreferredSize(new Dimension(1077, 597));
        return page;
    }

    /** A tree node with a check box. */
    private static final class CheckNode extends DefaultMutableTreeNode {
        boolean checked;

        CheckNode(String text) {
            super(text);
        }
    }

    private static JTree checkTree() {
        CheckNode root = new CheckNode("Channels");
        CheckNode sensors = new CheckNode("Sensors");
        sensors.add(new CheckNode("Sensor A"));
        sensors.add(new CheckNode("Sensor B"));
        CheckNode lazy = new CheckNode("Lazy group");
        lazy.add(new CheckNode("(loading)"));
        root.add(sensors);
        root.add(lazy);
        CheckNode chain = new CheckNode("Level 1");
        root.add(chain);
        for (int d = 2; d <= 5; d++) {
            CheckNode next = new CheckNode("Level " + d);
            chain.add(next);
            chain = next;
        }
        DefaultTreeModel model = new DefaultTreeModel(root);
        JTree tree = Fixture.named(Fixture.id(new JTree(model), "checkTree"), "Channels");
        tree.setRootVisible(false);
        tree.setShowsRootHandles(true);
        JCheckBox stamp = new JCheckBox();
        tree.setCellRenderer((t, value, selected, expanded, leaf, row, focus) -> {
            CheckNode n = (CheckNode) value;
            stamp.setText(String.valueOf(n.getUserObject()));
            stamp.setSelected(n.checked);
            stamp.setOpaque(selected);
            stamp.setBackground(selected ? UIManager.getColor("Tree.selectionBackground") : t.getBackground());
            stamp.setForeground(selected ? UIManager.getColor("Tree.selectionForeground") : t.getForeground());
            return stamp;
        });
        Consumer<CheckNode> toggle = n -> {
            n.checked = !n.checked;
            model.nodeChanged(n);
            Fixture.changed("checkTree.checked", n.getUserObject() + "=" + Fixture.invariant(n.checked));
        };
        int box = UIManager.getIcon("CheckBox.icon") == null ? 16 : UIManager.getIcon("CheckBox.icon").getIconWidth() + 4;
        tree.addMouseListener(new MouseAdapter() {
            @Override
            public void mousePressed(MouseEvent e) {
                TreePath path = tree.getPathForLocation(e.getX(), e.getY());
                if (path == null) return;
                Rectangle r = tree.getPathBounds(path);
                if (r != null && e.getX() < r.x + box) toggle.accept((CheckNode) path.getLastPathComponent());
            }
        });
        tree.getInputMap().put(KeyStroke.getKeyStroke(KeyEvent.VK_SPACE, 0), "uiafixture-toggle");
        tree.getActionMap().put("uiafixture-toggle", new AbstractAction() {
            @Override
            public void actionPerformed(java.awt.event.ActionEvent e) {
                TreePath p = tree.getSelectionPath();
                if (p != null) toggle.accept((CheckNode) p.getLastPathComponent());
            }
        });
        tree.addTreeWillExpandListener(new TreeWillExpandListener() {
            @Override
            public void treeWillExpand(TreeExpansionEvent e) {
                CheckNode n = (CheckNode) e.getPath().getLastPathComponent();
                if (n != lazy || n.getChildCount() != 1 || !"(loading)".equals(((CheckNode) n.getChildAt(0)).getUserObject())) return;
                CheckNode placeholder = (CheckNode) n.getChildAt(0);
                for (int i = 1; i <= 3; i++) model.insertNodeInto(new CheckNode("Lazy item " + i), n, n.getChildCount());
                model.removeNodeFromParent(placeholder);
                Fixture.log("tree loaded lazy");
            }

            @Override
            public void treeWillCollapse(TreeExpansionEvent e) {
                // nothing to unload
            }
        });
        tree.addTreeSelectionListener(e -> {
            TreePath p = e.getNewLeadSelectionPath();
            if (p == null) return;
            List<String> parts = new ArrayList<>();
            for (int i = 1; i < p.getPathCount(); i++) parts.add(String.valueOf(((CheckNode) p.getPathComponent(i)).getUserObject()));
            Fixture.changed("checkTree", String.join("\\", parts));
        });
        return tree;
    }

    /** A blue square, the icons of the icon view. */
    private static final class SquareIcon implements Icon {
        @Override
        public void paintIcon(Component c, Graphics g, int x, int y) {
            g.setColor(new Color(70, 130, 180));
            g.fillRect(x + 4, y + 4, 24, 24);
        }

        @Override public int getIconWidth() { return 32; }
        @Override public int getIconHeight() { return 32; }
    }

    // ------------------------------------------------------------------ grid and properties

    private static JScrollPane gridPage() {
        String[] columns = {"Name", "Enabled", "Mode", "Value", "Action"};
        Object[][] rows = new Object[500][];
        for (int i = 1; i <= 500; i++) rows[i - 1] = new Object[] {String.format("Item %03d", i), i % 2 == 0, "Auto", Integer.toString(i * 10), "Run"};
        AbstractTableModel model = new AbstractTableModel() {
            @Override public int getRowCount() { return rows.length; }
            @Override public int getColumnCount() { return columns.length; }
            @Override public String getColumnName(int c) { return columns[c]; }
            @Override public Class<?> getColumnClass(int c) { return c == 1 ? Boolean.class : String.class; }
            @Override public boolean isCellEditable(int r, int c) { return true; }
            @Override public Object getValueAt(int r, int c) { return rows[r][c]; }

            @Override
            public void setValueAt(Object v, int r, int c) {
                if (c == 4 || v == null || v.equals(rows[r][c])) return;
                rows[r][c] = v;
                fireTableCellUpdated(r, c);
                Fixture.changed("grid[" + rows[r][0] + "," + columns[c] + "]", v);
            }
        };
        JTable grid = Fixture.named(Fixture.id(new JTable(model), "grid"), "Items");
        grid.setRowHeight(22);
        grid.setSurrendersFocusOnKeystroke(true);
        grid.getColumnModel().getColumn(2).setCellEditor(new DefaultCellEditor(new JComboBox<>(new String[] {"Auto", "Manual", "Off"})));
        ButtonColumn run = new ButtonColumn(r -> Fixture.log("grid run " + model.getValueAt(r, 0)));
        grid.getColumnModel().getColumn(4).setCellRenderer(run);
        grid.getColumnModel().getColumn(4).setCellEditor(run);
        TableRowSorter<AbstractTableModel> sorter = new TableRowSorter<>(model);
        sorter.setSortable(4, false);
        grid.setRowSorter(sorter);
        sorter.addRowSorterListener(e -> {
            if (e.getType() != javax.swing.event.RowSorterEvent.Type.SORTED) return;
            List<? extends RowSorter.SortKey> keys = sorter.getSortKeys();
            if (keys.isEmpty() || keys.get(0).getSortOrder() == SortOrder.UNSORTED) return;
            RowSorter.SortKey k = keys.get(0);
            Fixture.changed("grid.sort", columns[k.getColumn()] + " " + (k.getSortOrder() == SortOrder.ASCENDING ? "Ascending" : "Descending"));
        });
        return Fixture.id(new JScrollPane(grid), "gridPage");
    }

    /** A cell that shows a "Run" button and runs the action for its (model) row when pressed. */
    private static final class ButtonColumn extends AbstractCellEditor implements TableCellRenderer, TableCellEditor {
        private final JButton renderer = new JButton("Run");
        private final JButton editor = new JButton("Run");
        private final Consumer<Integer> action;
        private int row = -1;

        ButtonColumn(Consumer<Integer> action) {
            this.action = action;
            editor.addActionListener(e -> {
                int r = row;
                fireEditingStopped();
                if (r >= 0) action.accept(r);
            });
        }

        @Override
        public Component getTableCellRendererComponent(JTable t, Object v, boolean sel, boolean focus, int r, int c) {
            return renderer;
        }

        @Override
        public Component getTableCellEditorComponent(JTable t, Object v, boolean sel, int r, int c) {
            row = t.convertRowIndexToModel(r);
            return editor;
        }

        @Override
        public Object getCellEditorValue() {
            return "Run";
        }
    }

    /** The property grid's equivalent: a two-column table of the camera's properties, grouped by category rows. */
    private static JScrollPane propertiesPage() {
        // name, value, category row?
        List<Object[]> props = new ArrayList<>();
        props.add(new Object[] {"Camera", null, true});
        props.add(new Object[] {"Name", "Model A", false});
        props.add(new Object[] {"Emissivity", 0.95, false});
        props.add(new Object[] {"Enabled", Boolean.TRUE, false});
        props.add(new Object[] {"Mode", "Auto", false});
        props.add(new Object[] {"Look", null, true});
        props.add(new Object[] {"Color", "Red", false});
        props.add(new Object[] {"Started", START, false});
        NumberFormat number = NumberFormat.getNumberInstance();
        SimpleDateFormat started = new SimpleDateFormat("dd.MM.yyyy HH:mm");

        AbstractTableModel model = new AbstractTableModel() {
            @Override public int getRowCount() { return props.size(); }
            @Override public int getColumnCount() { return 2; }
            @Override public String getColumnName(int c) { return c == 0 ? "Property" : "Value"; }
            @Override public boolean isCellEditable(int r, int c) { return c == 1 && !(Boolean) props.get(r)[2]; }

            @Override
            public Object getValueAt(int r, int c) {
                Object[] p = props.get(r);
                if (c == 0) return p[0];
                Object v = p[1];
                if (v == null) return "";
                if (v instanceof Double d) return number.format(d);
                if (v instanceof Boolean b) return b ? "True" : "False";
                if (v instanceof Date d) return started.format(d);
                return v.toString();
            }

            @Override
            public void setValueAt(Object v, int r, int c) {
                Object[] p = props.get(r);
                Object old = p[1];
                Object now;
                String text = String.valueOf(v).trim();
                try {
                    if (old instanceof Double) now = number.parse(text).doubleValue();
                    else if (old instanceof Boolean) now = Boolean.parseBoolean(text);
                    else if (old instanceof Date) now = started.parse(text);
                    else now = text;
                } catch (ParseException e) {
                    JOptionPane pane = new JOptionPane("Property value is not valid.", JOptionPane.ERROR_MESSAGE);
                    Fixture.optionDialog(null, pane, "Properties");
                    return;
                }
                if (now.equals(old)) return;
                p[1] = now;
                fireTableCellUpdated(r, c);
                Fixture.changed("prop." + p[0], now);
            }
        };
        JComboBox<String> yesNo = new JComboBox<>(new String[] {"True", "False"});
        JComboBox<String> modes = new JComboBox<>(new String[] {"Auto", "Manual", "Off"});
        JComboBox<String> colors = new JComboBox<>(new String[] {"Red", "Green", "Blue", "Black", "White"});
        JTable table = new JTable(model) {
            @Override
            public TableCellEditor getCellEditor(int row, int column) {
                String name = (String) props.get(convertRowIndexToModel(row))[0];
                return switch (name) {
                    case "Enabled" -> new DefaultCellEditor(yesNo);
                    case "Mode" -> new DefaultCellEditor(modes);
                    case "Color" -> new DefaultCellEditor(colors);
                    default -> super.getCellEditor(row, column);
                };
            }
        };
        Fixture.named(Fixture.id(table, "properties"), "Properties");
        table.setRowHeight(22);
        table.setSurrendersFocusOnKeystroke(true);
        table.setDefaultRenderer(Object.class, new DefaultTableCellRenderer() {
            @Override
            public Component getTableCellRendererComponent(JTable t, Object v, boolean sel, boolean focus, int r, int c) {
                Component comp = super.getTableCellRendererComponent(t, v, sel, focus, r, c);
                boolean category = (Boolean) props.get(t.convertRowIndexToModel(r))[2];
                comp.setFont(category ? comp.getFont().deriveFont(Font.BOLD) : comp.getFont().deriveFont(Font.PLAIN));
                if (!sel) comp.setBackground(category ? new Color(230, 230, 230) : t.getBackground());
                return comp;
            }
        });
        return Fixture.id(new JScrollPane(table), "propertiesPage");
    }

    // ------------------------------------------------------------------ scrolling, odd ones

    private static JPanel scrollPage() {
        JPanel page = new JPanel(null);
        JPanel inner = new JPanel(null);
        for (int i = 1; i <= 59; i++) {
            int n = i;
            JButton b = Fixture.id(new JButton(String.format("Button %02d", i)), String.format("scrollButton%02d", i));
            b.setBounds(8, 8 + (i - 1) * 32, 160, 26);
            b.addActionListener(e -> Fixture.log("scroll button " + n));
            inner.add(b);
        }
        JButton far = Fixture.id(new JButton("Far button"), "farButton");
        far.setBounds(8, 8 + 59 * 32, 160, 26);
        far.addActionListener(e -> Fixture.log("far button"));
        inner.add(far);
        inner.setPreferredSize(new Dimension(380, 8 + 60 * 32 + 8));
        JScrollPane panel = Fixture.named(Fixture.id(new JScrollPane(inner), "scrollPanel"), "Scrolling panel");
        panel.getVerticalScrollBar().setUnitIncrement(32);
        int[] last = {0};
        panel.getVerticalScrollBar().addAdjustmentListener(e -> {
            if (e.getValue() == last[0]) return;
            last[0] = e.getValue();
            Fixture.changed("scrollPanel", e.getValue());
        });
        panel.setBounds(12, 12, 420, 220);
        page.add(panel);
        page.setPreferredSize(new Dimension(444, 244));
        return page;
    }

    private static JPanel oddPage() {
        Rows rows = new Rows();
        // Owner-drawn: a renderer of its own (a color swatch and the name).
        JList<String> owner = Fixture.id(new JList<>(new String[] {"Red", "Green", "Blue"}), "ownerDrawnList");
        owner.setSelectionMode(ListSelectionModel.SINGLE_SELECTION);
        owner.setFixedCellHeight(20);
        owner.setCellRenderer(new DefaultListCellRenderer() {
            @Override
            public Component getListCellRendererComponent(JList<?> l, Object v, int i, boolean sel, boolean focus) {
                JLabel c = (JLabel) super.getListCellRendererComponent(l, v, i, sel, focus);
                Color swatch = switch (String.valueOf(v)) {
                    case "Red" -> Color.RED;
                    case "Green" -> new Color(0, 160, 0);
                    default -> Color.BLUE;
                };
                c.setIcon(new Icon() {
                    @Override
                    public void paintIcon(Component cc, Graphics g, int x, int y) {
                        g.setColor(swatch);
                        g.fillRect(x, y + 2, 12, 12);
                    }

                    @Override public int getIconWidth() { return 16; }
                    @Override public int getIconHeight() { return 16; }
                });
                return c;
            }
        });
        owner.addListSelectionListener(e -> {
            if (!e.getValueIsAdjusting() && owner.getSelectedValue() != null) Fixture.changed("ownerDrawnList", owner.getSelectedValue());
        });
        rows.row("Owner-drawn list", owner, new JScrollPane(owner), 160, 70, true);
        rows.row("Painted buttons", Fixture.id(new PaintedButtons(), "paintedButtons"), 300, 32, true);
        rows.row("Virtual buttons", Fixture.id(new VirtualButtons(), "virtualButtons"), 300, 32, true);

        JButton icon = Fixture.id(new JButton(new Icon() {
            @Override
            public void paintIcon(Component c, Graphics g, int x, int y) {
                g.setColor(new Color(70, 130, 180));
                g.fillOval(x + 1, y + 1, 14, 14);
            }

            @Override public int getIconWidth() { return 16; }
            @Override public int getIconHeight() { return 16; }
        }), "iconButton");
        icon.addActionListener(e -> Fixture.log("icon button"));
        rows.row("Icon-only button", icon, 40, 32, false);

        JButton left = Fixture.id(new JButton("Apply"), "applyLeft");
        left.addActionListener(e -> Fixture.log("apply left"));
        JButton right = Fixture.id(new JButton("Apply"), "applyRight");
        right.addActionListener(e -> Fixture.log("apply right"));
        rows.row("Duplicate (left)", left, 100, 0, false);
        rows.row("Duplicate (right)", right, 100, 0, false);
        JButton disabled = Fixture.id(new JButton("Disabled action"), "disabledButton");
        disabled.setEnabled(false);
        disabled.addActionListener(e -> Fixture.log("disabled clicked"));
        rows.row("Disabled", disabled, 160, 0, false);
        JButton hidden = Fixture.id(new JButton("Hidden action"), "hiddenButton");
        hidden.setVisible(false);
        rows.row("Hidden", hidden, 160, 0, false);
        JButton mnemonic = Fixture.id(new JButton("Save settings"), "mnemonicButton");
        mnemonic.setMnemonic('S');
        mnemonic.addActionListener(e -> Fixture.log("save settings"));
        rows.row("Mnemonic", mnemonic, 160, 0, false);
        return rows.done();
    }

    // ------------------------------------------------------------------ windows

    private JPanel windowsPage() {
        Rows rows = new Rows();
        rows.row("Modeless", opener("Open tool window", "openModeless", this::openModeless), 200, 0, true);
        rows.row("MDI", opener("Open documents", "openMdi", this::openMdi), 200, 0, true);
        rows.row("Message box", opener("Ask a question", "openMessageBox", () -> {
            JOptionPane pane = new JOptionPane("Discard the changes?", JOptionPane.QUESTION_MESSAGE, JOptionPane.YES_NO_OPTION);
            Object v = Fixture.optionDialog(this, pane, "UIA Fixture");
            Fixture.changed("messageBox", Integer.valueOf(JOptionPane.YES_OPTION).equals(v) ? "Yes" : "No");
        }), 200, 0, true);
        rows.row("Color dialog", opener("Choose color", "openColor", () -> {
            JColorChooser chooser = Fixture.id(new JColorChooser(Color.RED), "colorChooser");
            Color[] chosen = {null};
            JDialog d = JColorChooser.createDialog(this, "Color", true, chooser, e -> chosen[0] = chooser.getColor(), null);
            Fixture.show(d);
            d.dispose();
            Fixture.changed("color", chosen[0] == null ? "canceled" : String.format("#%02X%02X%02X", chosen[0].getRed(), chosen[0].getGreen(), chosen[0].getBlue()));
        }), 200, 0, true);
        rows.row("Font dialog", opener("Choose font", "openFont", () -> {
            String font = FontChooser.choose(this, "Segoe UI", 10);
            Fixture.changed("font", font == null ? "canceled" : font);
        }), 200, 0, true);

        JPanel target = Fixture.named(Fixture.id(new JPanel(), "contextTarget"), "Context menu target");
        target.setBorder(BorderFactory.createLineBorder(Color.GRAY));
        target.setBackground(new Color(245, 245, 245));
        JPopupMenu menu = Fixture.id(new JPopupMenu(), "contextMenu");
        menu.add(item("Copy value", "contextCopy", null));
        menu.add(item("Reset", "contextReset", null));
        target.setComponentPopupMenu(menu);
        rows.row("Context menu", target, 200, 60, true);
        return rows.done();
    }

    private static JButton opener(String text, String id, Runnable open) {
        JButton b = Fixture.id(new JButton(text), id);
        b.addActionListener(e -> open.run());
        return b;
    }

    private void openModeless() {
        JDialog w = new JDialog(this, "Tool window", Dialog.ModalityType.MODELESS);
        Fixture.id(w, "toolWindow");
        w.setDefaultCloseOperation(WindowConstants.DISPOSE_ON_CLOSE);
        JPanel p = new JPanel(null);
        JTextField box = Fixture.named(Fixture.id(new JTextField(), "toolNote"), "Note");
        box.setBounds(12, 12, 270, 26);
        Fixture.onText(box, t -> Fixture.changed("toolNote", t));
        JButton close = Fixture.id(new JButton("Close"), "toolClose");
        close.setBounds(200, 70, 80, 26);
        close.addActionListener(e -> w.dispose());
        p.add(box);
        p.add(close);
        p.setPreferredSize(new Dimension(300, 120));
        w.setContentPane(p);
        w.addWindowListener(new java.awt.event.WindowAdapter() {
            @Override
            public void windowClosed(java.awt.event.WindowEvent e) {
                Fixture.log("tool window closed");
            }
        });
        w.pack();
        Point at = getLocation();
        w.setLocation(at.x + 120, at.y + 120);
        Fixture.show(w);
        Fixture.log("tool window open");
    }

    /** Swing's MDI: a desktop pane with two internal frames, in an owned window "Documents". */
    private void openMdi() {
        JDialog host = new JDialog(this, "Documents", Dialog.ModalityType.MODELESS);
        Fixture.id(host, "mdiHost");
        host.setDefaultCloseOperation(WindowConstants.DISPOSE_ON_CLOSE);
        JDesktopPane desktop = Fixture.id(new JDesktopPane(), "mdiDesktop");
        for (int i = 1; i <= 2; i++) {
            int n = i;
            JInternalFrame child = Fixture.id(new JInternalFrame("Document " + i, true, true, true, true), "document" + i);
            JTextArea box = Fixture.named(Fixture.id(new JTextArea("Document " + i), "documentText" + i), "Document text");
            Fixture.onText(box, t -> Fixture.changed("document" + n, t));
            child.setContentPane(new JScrollPane(box));
            child.addInternalFrameListener(new InternalFrameAdapter() {
                @Override
                public void internalFrameActivated(InternalFrameEvent e) {
                    Fixture.changed("mdiActive", child.getTitle());
                }
            });
            child.setBounds(20 + (i - 1) * 30, 20 + (i - 1) * 30, 270, 150);
            desktop.add(child);
            child.setVisible(true);
        }
        desktop.setPreferredSize(new Dimension(600, 400));
        host.setContentPane(desktop);
        host.pack();
        Point at = getLocation();
        host.setLocation(at.x + 80, at.y + 80);
        Fixture.show(host);
        Fixture.log("mdi open");
    }
}
