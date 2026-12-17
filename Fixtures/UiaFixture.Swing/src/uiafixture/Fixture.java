package uiafixture;

import java.awt.Component;
import java.awt.Window;
import java.awt.event.ActionEvent;
import java.awt.event.KeyEvent;
import java.io.IOException;
import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardOpenOption;
import java.text.SimpleDateFormat;
import java.util.Calendar;
import java.util.Date;
import java.util.function.Consumer;
import javax.swing.AbstractAction;
import javax.swing.AbstractButton;
import javax.swing.JComponent;
import javax.swing.JDialog;
import javax.swing.JOptionPane;
import javax.swing.JRootPane;
import javax.swing.KeyStroke;
import javax.swing.RootPaneContainer;
import javax.swing.SwingUtilities;
import javax.swing.event.DocumentEvent;
import javax.swing.event.DocumentListener;
import javax.swing.text.BadLocationException;
import javax.swing.text.Document;
import javax.swing.text.JTextComponent;

/** Command line of the fixture (the contract's options). */
final class Options {
    String scenario = "settings";
    String out;
    int tabs = 20;
    int perTab = 12;
    int autoOpenMs = -1;
    int busyWorkMs;
    int busyPeriodMs;
    int slowMs;
    int hangMs;
    boolean doThrow;
    boolean cycle;
    int churnMs;
    int items = 10000;
    boolean noActivate;
    boolean minimized;

    static Options parse(String[] args) {
        Options o = new Options();
        int i = 0;
        if (args.length > 0 && !args[0].startsWith("--")) o.scenario = args[i++];
        for (; i < args.length; i++) {
            String a = args[i];
            switch (a) {
                case "--out" -> o.out = next(args, ++i, a);
                case "--tabs" -> o.tabs = Integer.parseInt(next(args, ++i, a));
                case "--per-tab" -> o.perTab = Integer.parseInt(next(args, ++i, a));
                case "--auto-open" -> o.autoOpenMs = Integer.parseInt(next(args, ++i, a));
                case "--slow-ms" -> o.slowMs = Integer.parseInt(next(args, ++i, a));
                case "--hang-ms" -> o.hangMs = Integer.parseInt(next(args, ++i, a));
                case "--throw" -> o.doThrow = true;
                case "--cycle" -> o.cycle = true;
                case "--churn-ms" -> o.churnMs = Integer.parseInt(next(args, ++i, a));
                case "--items" -> o.items = Integer.parseInt(next(args, ++i, a));
                case "--no-activate" -> o.noActivate = true;
                case "--minimized" -> o.minimized = true;
                case "--busy" -> {
                    String[] parts = next(args, ++i, a).split("/");
                    o.busyWorkMs = Integer.parseInt(parts[0]);
                    o.busyPeriodMs = Integer.parseInt(parts[1]);
                }
                default -> throw new IllegalArgumentException("unknown option " + a);
            }
        }
        return o;
    }

    private static String next(String[] args, int i, String option) {
        if (i >= args.length) throw new IllegalArgumentException("missing value after " + option);
        return args[i];
    }
}

/** Shared state of the running fixture, its event log and small Swing helpers. */
final class Fixture {
    private Fixture() { }

    /** The matrix column (fixture.json "key"). */
    static final String KEY = "java-swing";

    /** Client property that marks a component whose accessible name was set on purpose. */
    private static final String NAMED = "uiafixture.named";

    private static final long T0 = System.nanoTime();
    private static final Object GATE = new Object();

    static Options options = new Options();

    /** Appends "&lt;ms&gt; &lt;event&gt;" to the --out file: open, append, close per line, retried on a sharing error. */
    static void log(String evt) {
        if (options.out == null) return;
        long ms = (System.nanoTime() - T0) / 1_000_000L;
        byte[] line = (ms + " " + evt + System.lineSeparator()).getBytes(StandardCharsets.UTF_8);
        synchronized (GATE) {
            for (int attempt = 0; attempt < 20; attempt++) {
                try {
                    Files.write(Path.of(options.out), line, StandardOpenOption.CREATE, StandardOpenOption.APPEND);
                    return;
                } catch (IOException e) {
                    sleep(10);
                }
            }
        }
    }

    /** Logs "changed &lt;id&gt;=&lt;value&gt;", the value culture-invariant. */
    static void changed(String id, Object value) {
        log("changed " + id + "=" + invariant(value));
    }

    static String invariant(Object v) {
        if (v == null) return "";
        if (v instanceof Boolean b) return b ? "True" : "False";
        if (v instanceof Double || v instanceof Float || v instanceof BigDecimal) return plain(((Number) v).doubleValue());
        if (v instanceof Date d) return stamp(d);
        return v.toString();
    }

    /** A number as .NET's invariant decimal prints it: 12.5, 45, 0.9. */
    static String plain(double d) {
        BigDecimal b = BigDecimal.valueOf(d).stripTrailingZeros();
        return b.signum() == 0 ? "0" : b.toPlainString();
    }

    static String stamp(Date d) {
        return new SimpleDateFormat("yyyy-MM-dd HH:mm:ss").format(d);
    }

    static Date date(int y, int month, int day, int h, int m, int s) {
        Calendar c = Calendar.getInstance();
        c.clear();
        c.set(y, month - 1, day, h, m, s);
        return c.getTime();
    }

    static void sleep(long ms) {
        try {
            Thread.sleep(ms);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
    }

    /** Runs the action once after ms, from the event queue (outside whatever handler starts the timer). */
    static void after(int ms, Runnable action) {
        javax.swing.Timer t = new javax.swing.Timer(ms, e -> action.run());
        t.setRepeats(false);
        t.start();
    }

    /** --no-activate: the window opens without taking the foreground (Swing then shows it with SW_SHOWNA). */
    static <W extends Window> W noActivate(W w) {
        if (options.noActivate) w.setAutoRequestFocus(false);
        return w;
    }

    static void show(Window w) {
        noActivate(w);
        w.setVisible(true);
    }

    /** The contract's automation id, as the component's name (Component.setName). */
    static <T extends Component> T id(T c, String id) {
        c.setName(id);
        return c;
    }

    /** The contract's Name, as the accessible name. */
    static <T extends JComponent> T named(T c, String name) {
        c.getAccessibleContext().setAccessibleName(name);
        c.putClientProperty(NAMED, Boolean.TRUE);
        return c;
    }

    static boolean isNamed(JComponent c) {
        return c.getClientProperty(NAMED) != null;
    }

    /** Escape presses the cancel button (Enter is the root pane's default button). */
    static void escapeCloses(RootPaneContainer w, AbstractButton cancel) {
        JRootPane rp = w.getRootPane();
        rp.getInputMap(JComponent.WHEN_IN_FOCUSED_WINDOW).put(KeyStroke.getKeyStroke(KeyEvent.VK_ESCAPE, 0), "uiafixture-cancel");
        rp.getActionMap().put("uiafixture-cancel", new AbstractAction() {
            @Override
            public void actionPerformed(ActionEvent e) {
                cancel.doClick(0);
            }
        });
    }

    /** A modal option pane dialog that does not take the foreground with --no-activate; returns the chosen value. */
    static Object optionDialog(Component owner, JOptionPane pane, String title) {
        JDialog d = pane.createDialog(owner, title);
        show(d);
        d.dispose();
        return pane.getValue();
    }

    /** Calls the action with the text after each change (once per change: a setText's remove and insert count once). */
    static void onText(JTextComponent field, Consumer<String> action) {
        Document doc = field.getDocument();
        String[] last = {text(doc)};
        boolean[] pending = {false};
        doc.addDocumentListener(new DocumentListener() {
            private void schedule() {
                if (pending[0]) return;
                pending[0] = true;
                SwingUtilities.invokeLater(() -> {
                    pending[0] = false;
                    String now = text(doc);
                    if (now.equals(last[0])) return;
                    last[0] = now;
                    action.accept(now);
                });
            }

            @Override
            public void insertUpdate(DocumentEvent e) {
                schedule();
            }

            @Override
            public void removeUpdate(DocumentEvent e) {
                schedule();
            }

            @Override
            public void changedUpdate(DocumentEvent e) {
                // attributes only
            }
        });
    }

    private static String text(Document doc) {
        try {
            return doc.getText(0, doc.getLength());
        } catch (BadLocationException e) {
            return "";
        }
    }
}
