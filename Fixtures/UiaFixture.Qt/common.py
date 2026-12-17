"""Options, the event log, accessibility hooks and the fault controls shared by every window."""
import os
import sys
import threading
import time
import traceback

from PySide6 import QtCore, QtGui, QtWidgets

FRAMEWORK = "qt6-pyside"
QA = QtGui.QAccessible
Qt = QtCore.Qt


class Options:
    """The command line: <scenario> --out FILE --no-activate and the options of Fixtures/CONTRACT.md."""

    def __init__(self):
        self.scenario = "settings"
        self.out = None
        self.tabs = 20
        self.per_tab = 12
        self.auto_open_ms = -1
        self.busy_work_ms = 0
        self.busy_period_ms = 0
        self.slow_ms = 0
        self.hang_ms = 0
        self.cycle = False
        self.churn_ms = 0
        self.items = 10000
        self.no_activate = False

    @staticmethod
    def parse(args):
        o = Options()
        i = 0
        if args and not args[0].startswith("--"):
            o.scenario = args[0]
            i = 1
        while i < len(args):
            a = args[i]

            def value():
                if i + 1 >= len(args):
                    raise ValueError("missing value after " + a)
                return args[i + 1]

            if a == "--out":
                o.out = value(); i += 1
            elif a == "--tabs":
                o.tabs = int(value()); i += 1
            elif a == "--per-tab":
                o.per_tab = int(value()); i += 1
            elif a == "--auto-open":
                o.auto_open_ms = int(value()); i += 1
            elif a == "--slow-ms":
                o.slow_ms = int(value()); i += 1
            elif a == "--hang-ms":
                o.hang_ms = int(value()); i += 1
            elif a == "--cycle":
                o.cycle = True
            elif a == "--churn-ms":
                o.churn_ms = int(value()); i += 1
            elif a == "--items":
                o.items = int(value()); i += 1
            elif a == "--no-activate":
                o.no_activate = True
            elif a == "--busy":
                work, period = value().split("/")
                o.busy_work_ms, o.busy_period_ms = int(work), int(period); i += 1
            else:
                raise ValueError("unknown option " + a)
            i += 1
        return o


class Fixture:
    options = Options()
    started = time.monotonic()
    main_window = None


_log_lock = threading.Lock()


def log(event):
    """Appends "<ms since start> <event>" to the --out file (open, append, close; retried on a sharing error)."""
    out = Fixture.options.out
    if not out:
        return
    line = "%d %s\n" % (int((time.monotonic() - Fixture.started) * 1000), event)
    with _log_lock:
        for _ in range(20):
            try:
                with open(out, "a", encoding="utf-8", newline="") as f:
                    f.write(line)
                return
            except OSError:
                time.sleep(0.01)


def changed(ident, value):
    """Logs "changed <id>=<value>" with the value culture-invariant."""
    log("changed %s=%s" % (ident, text_of(value)))


def text_of(value):
    if isinstance(value, bool):
        return "True" if value else "False"
    if isinstance(value, float):
        return format(value, ".10g")
    return "" if value is None else str(value)


def install_error_log():
    """A Python exception in a slot is logged (as "python-error ...") instead of going to a console nobody reads."""
    def hook(kind, value, tb):
        log("python-error " + " | ".join("".join(traceback.format_exception(kind, value, tb)).splitlines()))
    sys.excepthook = hook


# ---------------------------------------------------------------- windows

def mark_main(window):
    Fixture.main_window = window


def no_activate(widget):
    """--no-activate: the window opens without taking the foreground (dialogs included)."""
    if Fixture.options.no_activate:
        widget.setAttribute(Qt.WA_ShowWithoutActivating, True)
    return widget


def show(widget):
    no_activate(widget)
    widget.show()


def exec_dialog(dialog):
    """Runs a modal dialog without activating it under --no-activate."""
    no_activate(dialog)
    return dialog.exec()


def exit_now():
    """Logs "exited" and ends the process at once. Qt for Python's own teardown can crash once
    accessibility interfaces written in Python (the virtual buttons, the cyclic pane) are in Qt's
    cache, so the fixture does not run it: the log is written, the exit code is 0."""
    log("exited")
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(0)


def close_main(event):
    """The main window's closeEvent: a WM_CLOSE (or any close) ends the app."""
    event.accept()
    exit_now()


def after(ms, action):
    """Runs action once after ms, from the event loop (outside any handler running now)."""
    QtCore.QTimer.singleShot(max(0, ms), action)


def ident(widget, automation_id, name=None):
    """The contract's automation id (Qt's accessibleIdentifier, shown by UIA as AutomationId; also
    the objectName) and, when given, the accessible name (UIA Name)."""
    widget.setObjectName(automation_id)
    widget.setAccessibleIdentifier(automation_id)
    if name is not None:
        widget.setAccessibleName(name)
    return widget


_busy_timer = None


def start_busy():
    """--busy W/P: the UI thread sleeps W ms every P ms; a QTimer also ticks inside modal dialogs."""
    global _busy_timer
    o = Fixture.options
    if o.busy_period_ms <= 0 or o.busy_work_ms <= 0:
        return
    _busy_timer = QtCore.QTimer()
    _busy_timer.setInterval(o.busy_period_ms)
    _busy_timer.timeout.connect(lambda: time.sleep(o.busy_work_ms / 1000.0))
    _busy_timer.start()


# ---------------------------------------------------------------- widgets with accessibility of their own

class FixturePage(QtWidgets.QWidget):
    """A tab page. Qt shows a plain QWidget as an unnamed Group; this one is a Pane named by its
    title (setAccessibleName), like a tab page of the other frameworks."""


class FixtureLabel(QtWidgets.QLabel):
    pass


class FixtureButton(QtWidgets.QPushButton):
    pass


class FixtureCheckBox(QtWidgets.QCheckBox):
    pass


class FrozenLabel(QtWidgets.QLabel):
    pass


class CyclicPane(QtWidgets.QFrame):
    pass


class VirtualButtons(QtWidgets.QWidget):
    """One widget whose accessibility reports three pressable children "Virtual 1..3" that have
    no widget (and no window) of their own."""

    def paintEvent(self, event):
        p = QtGui.QPainter(self)
        w = self.width() // 3
        for i in range(3):
            r = QtCore.QRect(i * w + 2, 2, w - 4, self.height() - 4)
            p.drawRect(r)
            p.drawText(r, Qt.AlignCenter, "Virtual %d" % (i + 1))


def _strip_amp(text):
    return text.replace("&&", "\0").replace("&", "").replace("\0", "&")


def _delay():
    ms = Fixture.options.slow_ms
    if ms > 0:
        time.sleep(ms / 1000.0)


class SlowAccessible(QtWidgets.QAccessibleWidget):
    """--slow-ms: a label, button or check box whose every accessibility answer comes N ms late,
    otherwise like Qt's own (role, name, state, press and toggle)."""

    def __init__(self, widget, role):
        super().__init__(widget, role)
        self._w = widget

    def text(self, t):
        _delay()
        if t == QA.Name:
            if self._w.accessibleName():
                return self._w.accessibleName()
            return _strip_amp(self._w.text())
        return super().text(t)

    def role(self):
        _delay()
        return super().role()

    def state(self):
        _delay()
        s = super().state()
        if isinstance(self._w, QtWidgets.QCheckBox):
            s.checkable = True
            s.checked = self._w.checkState() == Qt.Checked
            s.checkStateMixed = self._w.checkState() == Qt.PartiallyChecked
        return s

    def rect(self):
        _delay()
        return super().rect()

    def childCount(self):
        _delay()
        return super().childCount()

    def actionNames(self):
        _delay()
        if isinstance(self._w, QtWidgets.QCheckBox):
            return [QtGui.QAccessibleActionInterface.toggleAction()]
        if isinstance(self._w, QtWidgets.QAbstractButton):
            return [QtGui.QAccessibleActionInterface.pressAction()]
        return []

    def doAction(self, name):
        _delay()
        if not self._w.isEnabled():
            return
        if name in (QtGui.QAccessibleActionInterface.pressAction(), QtGui.QAccessibleActionInterface.toggleAction()):
            self._w.animateClick()


class FrozenAccessible(QtWidgets.QAccessibleWidget):
    """--hang-ms: reading this label's name blocks the UI thread for N ms (and logs it)."""

    def __init__(self, widget):
        super().__init__(widget, QA.StaticText)

    def text(self, t):
        if t == QA.Name:
            log("frozen-name-read")
            time.sleep(Fixture.options.hang_ms / 1000.0)
            return "Frozen label"
        return super().text(t)


def _void_ptr_of_action_part(obj):
    """The C++ address of the QAccessibleActionInterface part of a Python object that derives from
    QAccessibleInterface and QAccessibleActionInterface. Qt asks an interface for its action part
    through interface_cast; a Python class has to hand that address back itself."""
    import shiboken6
    return shiboken6.VoidPtr(shiboken6.getCppPointer(obj)[1])


class ObjectlessChild(QtGui.QAccessibleInterface, QtGui.QAccessibleActionInterface):
    """An accessible element without a QObject: a virtual button, or the cyclic pane's loop item."""

    def __init__(self, parent_iface, name, role, index, of, pressable):
        QtGui.QAccessibleInterface.__init__(self)
        QtGui.QAccessibleActionInterface.__init__(self)
        self._parent = parent_iface
        self._name = name
        self._role = role
        self._index = index
        self._of = of
        self._pressable = pressable
        self.on_press = None
        self.children = []

    def isValid(self):
        return True

    def object(self):
        return None

    def window(self):
        return self._parent.window()

    def relations(self, match=QA.AllRelations):
        return []

    def focusChild(self):
        return None

    def childAt(self, x, y):
        return None

    def parent(self):
        return self._parent

    def child(self, i):
        return self.children[i] if 0 <= i < len(self.children) else None

    def childCount(self):
        return len(self.children)

    def indexOfChild(self, c):
        for i, k in enumerate(self.children):
            if k is c:
                return i
        return -1

    def text(self, t):
        return self._name if t == QA.Name else ""

    def setText(self, t, s):
        pass

    def rect(self):
        r = self._parent.rect()
        w = r.width() // self._of
        return QtCore.QRect(r.x() + self._index * w, r.y(), w, r.height())

    def role(self):
        return self._role

    def state(self):
        s = QA.State()
        s.focusable = self._pressable
        return s

    def actionNames(self):
        return [QtGui.QAccessibleActionInterface.pressAction()] if self._pressable else []

    def doAction(self, name):
        if name == QtGui.QAccessibleActionInterface.pressAction() and self.on_press:
            self.on_press()

    def keyBindingsForAction(self, name):
        return []

    def interface_cast(self, t):
        import shiboken6
        if t == QA.InterfaceType.ActionInterface and self._pressable:
            return _void_ptr_of_action_part(self)
        # A null pointer, not None: None does not convert to void*, and Qt then reads garbage
        # (every other pattern's availability answered RPC_E_SERVERFAULT).
        return shiboken6.VoidPtr(0)


class ParentAccessible(QtWidgets.QAccessibleWidget):
    """A widget's accessibility with children of our own (objectless) instead of its child widgets."""

    def __init__(self, widget, role, name):
        super().__init__(widget, role, name)
        self.kids = []

    def childCount(self):
        return len(self.kids)

    def child(self, i):
        return self.kids[i] if 0 <= i < len(self.kids) else None

    def indexOfChild(self, c):
        for i, k in enumerate(self.kids):
            if k is c:
                return i
        return -1


_keep = []  # Python-made interfaces stay alive as long as Qt's cache may hand them out


def _factory(key, obj):
    o = Fixture.options
    if key == "FixturePage":
        iface = QtWidgets.QAccessibleWidget(obj, QA.Pane)
    elif key == "VirtualButtons":
        iface = ParentAccessible(obj, QA.Grouping, obj.accessibleName())
        for n in (1, 2, 3):
            kid = ObjectlessChild(iface, "Virtual %d" % n, QA.Button, n - 1, 3, True)
            kid.on_press = (lambda n=n: log("virtual %d" % n))
            iface.kids.append(kid)
    elif key == "FrozenLabel":
        iface = FrozenAccessible(obj)
    elif key == "CyclicPane":
        iface = ParentAccessible(obj, QA.Pane, "Cyclic pane")
        loop = ObjectlessChild(iface, "Loop item", QA.Grouping, 0, 1, False)
        loop.children.append(iface)
        iface.kids.append(loop)
    elif o.slow_ms > 0 and key == "FixtureLabel":
        iface = SlowAccessible(obj, QA.StaticText)
    elif o.slow_ms > 0 and key == "FixtureButton":
        iface = SlowAccessible(obj, QA.Button)
    elif o.slow_ms > 0 and key == "FixtureCheckBox":
        iface = SlowAccessible(obj, QA.CheckBox)
    else:
        return None
    _keep.append(iface)
    return iface


def install_accessibility_factory():
    QA.installFactory(_factory)


# ---------------------------------------------------------------- fault controls

class _FlowPanel(QtWidgets.QWidget):
    """A panel that lays its labels out left to right, wrapping (the churn panel)."""

    def __init__(self):
        super().__init__()
        self._labels = []

    def add(self, label):
        label.setParent(self)
        self._labels.append(label)
        label.show()
        self._relayout()

    def remove_oldest(self):
        old = self._labels.pop(0)
        old.hide()
        old.setParent(None)
        old.deleteLater()

    def count(self):
        return len(self._labels)

    def _relayout(self):
        x, y = 0, 0
        for lab in self._labels:
            if x + 70 > self.width() and x > 0:
                x, y = 0, y + 18
            lab.setGeometry(x, y, 68, 16)
            x += 70


def add_fault_controls(parent, top):
    """The controls the fault options ask for, in a row at y=top of parent (absolute positions)."""
    o = Fixture.options
    left = [12]

    def place(w, width):
        w.setParent(parent)
        w.setGeometry(left[0], top, width, 24)
        left[0] += width + 8

    if o.hang_ms > 0:
        place(ident(FrozenLabel("Frozen label"), "frozenLabel"), 100)
    if o.cycle:
        pane = ident(CyclicPane(), "cyclicPane")
        pane.setFrameShape(QtWidgets.QFrame.Box)
        place(pane, 100)
    if o.churn_ms > 0:
        panel = ident(_FlowPanel(), "churnPanel", "Churn panel")
        place(panel, 300)
        state = {"n": 0}

        def tick():
            state["n"] += 1
            n = state["n"]
            panel.add(ident(QtWidgets.QLabel("Churn %d" % n), "churn%d" % n))
            while panel.count() > 30:
                panel.remove_oldest()

        timer = QtCore.QTimer(panel)
        timer.setInterval(o.churn_ms)
        timer.timeout.connect(tick)
        timer.start()
