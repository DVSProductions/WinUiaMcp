"""
The WinUiaMcp fixture app in Qt 6 through Qt for Python (PySide6). See Fixtures/CONTRACT.md.

    python -I fixture.py <settings|big|huge|controls> --out <log> [--no-activate] [options]

Qt serves UI Automation itself (its own UIA backend, the same as C++ Qt apps). A widget's
accessibleIdentifier becomes its UIA AutomationId; without one Qt builds the id from the
objectName (or class name) of every accessible ancestor, joined by dots.
"""
import os
import site
import sys

# -I leaves out the script's folder and the user's site-packages, where PySide6 was installed
# (python -m pip install --user PySide6). Add both explicitly, nothing else.
sys.dont_write_bytecode = True  # no __pycache__ in the fixture folder
HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
site.addsitedir(site.getusersitepackages())

import common  # noqa: E402
import target_state  # noqa: E402
from common import Fixture, log  # noqa: E402


def main(argv):
    try:
        options = common.Options.parse(target_state.take(argv))
    except ValueError as e:
        sys.stderr.write(str(e) + "\n")
        return 2
    Fixture.options = options
    common.install_error_log()

    from PySide6 import QtWidgets  # imported after the path setup

    common.install_accessibility_factory()
    app = QtWidgets.QApplication([sys.argv[0]])
    app.setQuitOnLastWindowClosed(True)
    target_state.install()  # --minimized, --cloaked, --desktop: before the first window

    import forms
    import controls

    scenario = options.scenario
    if scenario == "settings":
        main_window = forms.MainWindow()
    elif scenario == "big":
        main_window = forms.SettingsDialog(standalone=True)
    elif scenario == "huge":
        main_window = forms.HugeWindow()
    elif scenario == "controls":
        main_window = controls.ControlsWindow()
    else:
        sys.stderr.write("unknown scenario " + scenario + "\n")
        return 2

    common.mark_main(main_window)
    common.start_busy()
    log("started %s %s pid=%d" % (scenario, common.FRAMEWORK, os.getpid()))
    common.show(main_window)
    common.after(0, lambda: log("shown " + main_window.windowTitle()))
    app.exec()
    common.exit_now()
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
