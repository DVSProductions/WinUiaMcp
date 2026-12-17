package uiafixture;

import java.awt.Window;
import java.awt.event.WindowAdapter;
import java.awt.event.WindowEvent;
import javax.swing.JFrame;
import javax.swing.SwingUtilities;
import javax.swing.WindowConstants;

/**
 * The Swing fixture app of the WinUiaMcp scenario suite (see Fixtures/CONTRACT.md):
 *
 * <pre>
 * java -cp out uiafixture.Main &lt;scenario&gt; [--out FILE] [--no-activate] [options]
 * </pre>
 *
 * Scenarios: settings, big, huge, controls. Options as in the contract: --tabs N, --per-tab N,
 * --auto-open MS, --busy W/P, --slow-ms N, --hang-ms N, --throw, --cycle, --churn-ms N, --items N.
 */
public final class Main {
    private Main() { }

    public static void main(String[] args) {
        Options o;
        try {
            o = Options.parse(args);
        } catch (IllegalArgumentException e) {
            System.err.println(e.getMessage());
            System.exit(2);
            return;
        }
        Fixture.options = o;
        try {
            SwingUtilities.invokeAndWait(() -> start(o));
        } catch (Exception e) {
            e.printStackTrace();
            System.exit(1);
        }
    }

    private static void start(Options o) {
        JFrame main;
        switch (o.scenario) {
            case "settings" -> main = new MainFrame();
            case "big" -> main = SettingsDialog.standalone();
            case "huge" -> main = new HugeFrame();
            case "controls" -> main = new ControlsFrame();
            default -> {
                System.err.println("unknown scenario " + o.scenario);
                System.exit(2);
                return;
            }
        }
        run(main);
    }

    /** Shows the main window and ends the process when it closes (WM_CLOSE from the harness included). */
    private static void run(JFrame main) {
        Options o = Fixture.options;
        main.setDefaultCloseOperation(WindowConstants.DISPOSE_ON_CLOSE);
        main.addWindowListener(new WindowAdapter() {
            @Override
            public void windowOpened(WindowEvent e) {
                Fixture.log("shown " + main.getTitle());
            }

            @Override
            public void windowClosed(WindowEvent e) {
                Fixture.log("exited");
                System.exit(0);
            }
        });
        startBusy(main);
        Fixture.log("started " + o.scenario + " " + Fixture.KEY + " pid=" + ProcessHandle.current().pid());
        if (o.minimized) {
            // Iconified before it shows, and never activated: the window is out of sight from the start.
            main.setAutoRequestFocus(false);
            main.setExtendedState(java.awt.Frame.ICONIFIED);
        }
        Fixture.show(main);
    }

    /**
     * --busy W/P: the event thread sleeps W ms every P ms, as an app that paints a live picture on
     * its UI thread does. A Swing timer fires on the event thread, also inside a modal dialog's loop.
     */
    private static void startBusy(Window main) {
        Options o = Fixture.options;
        if (o.busyPeriodMs <= 0 || o.busyWorkMs <= 0) return;
        javax.swing.Timer t = new javax.swing.Timer(o.busyPeriodMs, e -> Fixture.sleep(o.busyWorkMs));
        t.start();
    }
}
