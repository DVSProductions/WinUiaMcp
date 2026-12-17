package uiafixture;

import java.awt.BorderLayout;
import java.awt.Dialog;
import java.awt.Dimension;
import java.awt.FlowLayout;
import java.awt.Window;
import java.awt.event.WindowAdapter;
import java.awt.event.WindowEvent;
import java.util.ArrayList;
import java.util.Date;
import java.util.List;
import javax.swing.DefaultListModel;
import javax.swing.JButton;
import javax.swing.JCheckBox;
import javax.swing.JComboBox;
import javax.swing.JComponent;
import javax.swing.JDialog;
import javax.swing.JFrame;
import javax.swing.JLabel;
import javax.swing.JList;
import javax.swing.JOptionPane;
import javax.swing.JPanel;
import javax.swing.JScrollPane;
import javax.swing.JSpinner;
import javax.swing.JTabbedPane;
import javax.swing.JTextField;
import javax.swing.JToolBar;
import javax.swing.ListSelectionModel;
import javax.swing.SwingUtilities;
import javax.swing.WindowConstants;

/** The "settings" scenario's main window: a tool bar and buttons that open the Configuration dialog. */
final class MainFrame extends JFrame {
    private final JLabel status;

    MainFrame() {
        super("UIA Fixture: settings (" + Fixture.KEY + ")");
        Fixture.id(this, "mainForm");
        JToolBar tools = Fixture.id(new JToolBar(), "mainToolbar");
        tools.setFloatable(false);
        JButton config = Fixture.id(new FixtureButton("Configuration"), "configButton");
        config.setFocusable(false);
        config.addActionListener(e -> openSettings("toolbar"));
        tools.add(config);

        JPanel body = new JPanel(null);
        JButton open = place(body, Fixture.id(new FixtureButton("Open settings"), "openSettings"), 20, 20, 160);
        open.addActionListener(e -> openSettings("button"));
        JButton later = place(body, Fixture.id(new FixtureButton("Open settings later"), "openSettingsLater"), 200, 20, 160);
        later.addActionListener(e -> Fixture.after(300, () -> openSettings("later")));
        JButton freeze = place(body, Fixture.id(new FixtureButton("Freeze UI 15 s"), "freezeButton"), 380, 20, 160);
        freeze.addActionListener(e -> {
            Fixture.log("freeze-start");
            Fixture.sleep(15000);
            Fixture.log("freeze-end");
        });
        status = Fixture.id(new FixtureLabel("Ready"), "statusLabel");
        status.setBounds(20, 60, 560, 24);
        body.add(status);
        Faults.addControls(body, 100);

        JPanel root = new JPanel(new BorderLayout());
        root.add(tools, BorderLayout.NORTH);
        root.add(body, BorderLayout.CENTER);
        root.setPreferredSize(new Dimension(640, 400));
        setContentPane(root);
        pack();
        setLocation(60, 60);

        if (Fixture.options.autoOpenMs >= 0) {
            addWindowListener(new WindowAdapter() {
                @Override
                public void windowOpened(WindowEvent e) {
                    Fixture.after(Math.max(1, Fixture.options.autoOpenMs), () -> openSettings("auto"));
                }
            });
        }
    }

    private static JButton place(JPanel body, JButton b, int x, int y, int width) {
        b.setBounds(x, y, width, 26);
        body.add(b);
        return b;
    }

    private void openSettings(String how) {
        SettingsDialog d = new SettingsDialog(this);
        Fixture.log("settings-open " + how);
        String r = d.showModal();
        status.setText("Settings closed: " + r);
        Fixture.log("settings-closed " + r);
    }
}

/** The Configuration dialog: modal and owned in "settings", the main window itself in "big". */
final class SettingsDialog extends JDialog {
    private String result = "Cancel";

    SettingsDialog(Window owner) {
        super(owner, "Configuration", Dialog.ModalityType.APPLICATION_MODAL);
        Fixture.id(this, "settingsDialog");
        setDefaultCloseOperation(WindowConstants.DISPOSE_ON_CLOSE);
        setResizable(false);
        SettingsContent content = new SettingsContent(false, () -> {
            result = "OK";
            dispose();
        }, this::dispose);
        setContentPane(content);
        getRootPane().setDefaultButton(content.ok);
        Fixture.escapeCloses(this, content.cancel);
        pack();
        setLocationRelativeTo(owner);
    }

    /** Shows the dialog (blocking, in a nested event loop) and returns OK or Cancel. */
    String showModal() {
        Fixture.show(this);
        return result;
    }

    /** Scenario "big": the same content as a main window, not modal, the fault controls on its first page. */
    static JFrame standalone() {
        JFrame f = new JFrame("UIA Fixture: big (" + Fixture.KEY + ")");
        Fixture.id(f, "settingsDialog");
        f.setContentPane(new SettingsContent(true, () -> { }, () -> { }));
        f.pack();
        f.setLocation(60, 60);
        return f;
    }
}

/**
 * The Configuration dialog's content: --tabs pages of --per-tab labelled controls, all created up
 * front, a "Trig. Recording / Snapshots" page with timer events, and OK / Cancel.
 */
final class SettingsContent extends JPanel {
    private static final String[] PAGE_NAMES = {
        "General", "Measure Area", "Temperature Profile", "Alarms", "Process Interface", "Snapshots",
        "Text Export", "Recording", "Layout", "Extended",
    };

    static final String TIMER_PAGE = "Trig. Recording / Snapshots";
    private static final String[] KINDS = {"Option", "Mode", "Value", "Name", "Time", "Action"};

    final JButton ok = Fixture.id(new FixtureButton("OK"), "okButton");
    final JButton cancel = Fixture.id(new FixtureButton("Cancel"), "cancelButton");
    private final DefaultListModel<String> events = new DefaultListModel<>();
    private final JList<String> eventList = Fixture.named(Fixture.id(new JList<>(events), "timerEvents"), "Timer events");
    private final List<JComponent> firstPage = new ArrayList<>();

    SettingsContent(boolean standalone, Runnable onOk, Runnable onCancel) {
        super(new BorderLayout());
        Options o = Fixture.options;
        JTabbedPane tabs = Fixture.id(new JTabbedPane(JTabbedPane.TOP, JTabbedPane.WRAP_TAB_LAYOUT), "settingsTabs");
        int pageCount = Math.max(1, o.tabs);
        int timerIndex = Math.min(10, pageCount - 1);
        for (int p = 0; p < pageCount; p++) {
            String title = p == timerIndex ? TIMER_PAGE : p < PAGE_NAMES.length ? PAGE_NAMES[p] : "Page " + two(p + 1);
            JPanel page = new JPanel(null);
            int height;
            if (p == timerIndex) height = buildTimerPage(page);
            else height = buildGenericPage(page, p, title, o.perTab);
            if (standalone && p == 0) {
                Faults.addControls(page, height);
                height += 32;
            }
            page.setPreferredSize(new Dimension(700, height + 12));
            JScrollPane scroll = Fixture.id(new JScrollPane(page), "page" + two(p));
            scroll.setBorder(null);
            tabs.addTab(title, scroll);
        }

        ok.addActionListener(e -> {
            List<String> all = new ArrayList<>();
            for (int i = 0; i < events.size(); i++) all.add(events.get(i));
            Fixture.log("settings-ok events=" + String.join("|", all));
            Fixture.log("settings-values " + firstPageValues());
            onOk.run();
        });
        cancel.addActionListener(e -> {
            Fixture.log("settings-cancel");
            onCancel.run();
        });
        ok.setPreferredSize(new Dimension(90, 26));
        cancel.setPreferredSize(new Dimension(90, 26));
        JPanel bottom = Fixture.id(new JPanel(new FlowLayout(FlowLayout.RIGHT, 8, 8)), "dialogButtons");
        bottom.add(ok);
        bottom.add(cancel);
        add(tabs, BorderLayout.CENTER);
        add(bottom, BorderLayout.SOUTH);
        setPreferredSize(new Dimension(760, 560));
    }

    private static String two(int n) {
        return String.format("%02d", n);
    }

    /** "id=value" of the first page's controls (labels and buttons left out). */
    private String firstPageValues() {
        List<String> parts = new ArrayList<>();
        for (JComponent c : firstPage) {
            String v;
            if (c instanceof JCheckBox cb) v = cb.isSelected() ? "on" : "off";
            else if (c instanceof JComboBox<?> co) v = String.valueOf(co.getSelectedItem());
            else if (c instanceof JSpinner s) v = Fixture.invariant(Widgets.committedValue(s));
            else if (c instanceof JTextField t) v = t.getText();
            else continue;
            parts.add(c.getName() + "=" + v);
        }
        return String.join(";", parts);
    }

    /** Rows of a label and a control, kind by row % 6; returns the height used. */
    private int buildGenericPage(JPanel page, int p, String title, int rows) {
        for (int r = 0; r < rows; r++) {
            int top = 12 + r * 32;
            int kind = r % 6;
            String labelText = KINDS[kind] + " " + (r + 1);
            String id = "p" + two(p) + "r" + two(r);
            FixtureLabel label = Fixture.id(new FixtureLabel(labelText), id + "label");
            label.setBounds(12, top + 4, 120, 20);
            page.add(label);
            JComponent c;
            int width;
            switch (kind) {
                case 0 -> {
                    c = new FixtureCheckBox("Enable " + labelText.toLowerCase(java.util.Locale.ROOT));
                    width = 220;
                }
                case 1 -> {
                    c = new JComboBox<>(new String[] {"Mode A", "Mode B", "Mode C", "Mode D", "Mode E"});
                    width = 200;
                }
                case 2 -> {
                    c = Widgets.intSpinner(r, 0, 10000);
                    width = 100;
                }
                case 3 -> {
                    c = new JTextField("Text " + (r + 1));
                    width = 200;
                }
                case 4 -> {
                    c = Widgets.dateSpinner("dd.MM.yyyy HH:mm:ss", new Date());
                    width = 200;
                }
                default -> {
                    FixtureButton b = new FixtureButton("Apply " + (r + 1));
                    b.addActionListener(e -> Fixture.log("apply " + id));
                    c = b;
                    width = 120;
                }
            }
            Fixture.id(c, id + "control");
            Fixture.named(c, labelText + " (" + title + ")");
            c.setBounds(140, top, width, 26);
            page.add(c);
            if (p == 0) firstPage.add(c);
        }
        return 12 + rows * 32;
    }

    private int buildTimerPage(JPanel page) {
        FixtureLabel title = Fixture.id(new FixtureLabel("Time controlled recording / snapshotting events"), "timerTitle");
        title.setBounds(12, 12, 400, 20);
        page.add(title);
        eventList.setSelectionMode(ListSelectionModel.SINGLE_SELECTION);
        JScrollPane scroll = new JScrollPane(eventList);
        scroll.setBounds(12, 40, 500, 200);
        page.add(scroll);
        FixtureButton add = Fixture.id(new FixtureButton("Add"), "addEvent");
        FixtureButton remove = Fixture.id(new FixtureButton("Remove"), "removeEvent");
        FixtureButton removeAll = Fixture.id(new FixtureButton("Remove all"), "removeAllEvents");
        add.setBounds(530, 40, 100, 26);
        remove.setBounds(530, 76, 100, 26);
        removeAll.setBounds(530, 112, 100, 26);
        add.addActionListener(e -> {
            TimerEventDialog d = new TimerEventDialog(SwingUtilities.getWindowAncestor(this));
            Fixture.log("timer-dialog-open");
            String summary = d.showModal();
            if (summary != null) {
                events.addElement(summary);
                Fixture.log("timer-ok " + summary);
            } else {
                Fixture.log("timer-cancel");
            }
        });
        remove.addActionListener(e -> {
            int i = eventList.getSelectedIndex();
            if (i >= 0) events.remove(i);
        });
        removeAll.addActionListener(e -> events.clear());
        page.add(add);
        page.add(remove);
        page.add(removeAll);
        return 250;
    }
}

/** A "New timer event" dialog: event kind, start and end, duration, repeat. */
final class TimerEventDialog extends JDialog {
    private static final String[] UNITS = {"seconds", "minutes", "hours", "days", "weeks"};
    private static final String PATTERN = "dd.MM.yyyy HH:mm:ss";

    private final JComboBox<String> event = Fixture.named(Fixture.id(new JComboBox<>(new String[] {"Start recording", "Take a snapshot"}), "eventCombo"), "Event");
    private final JSpinner start;
    private final JSpinner end;
    private final JCheckBox durationOn = Fixture.id(new FixtureCheckBox("Recording duration"), "durationCheck");
    private final JSpinner duration = Fixture.named(Fixture.id(Widgets.intSpinner(10, 1, 100000), "durationValue"), "Duration");
    private final JComboBox<String> durationUnit = Fixture.named(Fixture.id(new JComboBox<>(new String[] {"seconds", "minutes", "hours", "days"}), "durationUnit"), "Duration unit");
    private final JCheckBox repeatOn = Fixture.id(new FixtureCheckBox("Repeat any"), "repeatCheck");
    private final JSpinner repeat = Fixture.named(Fixture.id(Widgets.intSpinner(1, 1, 100000), "repeatValue"), "Repeat");
    private final JComboBox<String> repeatUnit = Fixture.named(Fixture.id(new JComboBox<>(UNITS), "repeatUnit"), "Repeat unit");
    private String summary;

    TimerEventDialog(Window owner) {
        super(owner, "New timer event", Dialog.ModalityType.APPLICATION_MODAL);
        Fixture.id(this, "timerEventDialog");
        setDefaultCloseOperation(WindowConstants.DISPOSE_ON_CLOSE);
        setResizable(false);
        Date now = new Date();
        start = Fixture.named(Fixture.id(Widgets.dateSpinner(PATTERN, now), "startPicker"), "Start time");
        end = Fixture.named(Fixture.id(Widgets.dateSpinner(PATTERN, new Date(now.getTime() + 60_000)), "endPicker"), "End time");
        repeatUnit.setSelectedIndex(3);

        JPanel p = new JPanel(null);
        row(p, "Event", 12, event);
        row(p, "Start time", 44, start);
        row(p, "End time", 76, end);
        durationOn.setBounds(12, 108, 130, 24);
        repeatOn.setBounds(12, 140, 130, 24);
        duration.setBounds(150, 108, 80, 26);
        durationUnit.setBounds(240, 108, 100, 26);
        repeat.setBounds(150, 140, 80, 26);
        repeatUnit.setBounds(240, 140, 100, 26);
        p.add(durationOn);
        p.add(repeatOn);
        p.add(duration);
        p.add(durationUnit);
        p.add(repeat);
        p.add(repeatUnit);
        JButton ok = Fixture.id(new FixtureButton("OK"), "timerOk");
        JButton cancel = Fixture.id(new FixtureButton("Cancel"), "timerCancel");
        ok.setBounds(240, 196, 90, 26);
        cancel.setBounds(340, 196, 90, 26);
        ok.addActionListener(e -> accept());
        cancel.addActionListener(e -> dispose());
        p.add(ok);
        p.add(cancel);
        p.setPreferredSize(new Dimension(440, 240));
        setContentPane(p);
        getRootPane().setDefaultButton(ok);
        Fixture.escapeCloses(this, cancel);
        pack();
        setLocationRelativeTo(owner);
    }

    private static void row(JPanel p, String label, int top, JComponent c) {
        JLabel l = new FixtureLabel(label);
        l.setBounds(12, top + 4, 110, 20);
        p.add(l);
        c.setBounds(130, top, 200, 26);
        p.add(c);
    }

    /** Shows the dialog and returns the event's text, or null when canceled. */
    String showModal() {
        Fixture.show(this);
        return summary;
    }

    private static long spanMs(int n, String unit) {
        long s = switch (unit) {
            case "seconds" -> 1L;
            case "minutes" -> 60L;
            case "hours" -> 3600L;
            case "days" -> 86400L;
            default -> 7L * 86400L;
        };
        return n * s * 1000L;
    }

    private void accept() {
        Date s = (Date) Widgets.committedValue(start);
        Date e = (Date) Widgets.committedValue(end);
        int rep = (Integer) Widgets.committedValue(repeat);
        int dur = (Integer) Widgets.committedValue(duration);
        long window = e.getTime() - s.getTime();
        if (repeatOn.isSelected() && spanMs(rep, (String) repeatUnit.getSelectedItem()) > window) {
            // The dialog's only check, with its message unchanged.
            JOptionPane pane = new JOptionPane("Estimated EventTime > Timespan EndTime - StartTime ! Check Repeat Setting", JOptionPane.WARNING_MESSAGE);
            Fixture.optionDialog(this, pane, "Timer event");
            return;
        }
        summary = event.getSelectedItem() + "; " + Fixture.stamp(s) + " to " + Fixture.stamp(e)
            + "; duration " + (durationOn.isSelected() ? dur + " " + durationUnit.getSelectedItem() : "none")
            + "; repeat " + (repeatOn.isSelected() ? rep + " " + repeatUnit.getSelectedItem() : "none");
        dispose();
    }
}
