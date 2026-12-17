"""The "settings", "big" and "huge" windows: the settings dialog of the kind line-of-business apps have and its kin."""
import time

from PySide6 import QtCore, QtGui, QtWidgets

import common
from common import (FRAMEWORK, Fixture, FixtureButton, FixtureCheckBox, FixtureLabel, FixturePage,
                    after, close_main, exec_dialog, ident, log)

Qt = QtCore.Qt
STAMP = "yyyy-MM-dd HH:mm:ss"
PICKER = "dd.MM.yyyy HH:mm:ss"


class MainWindow(QtWidgets.QMainWindow):
    """The "settings" scenario's main window: a tool bar and buttons that open the Configuration dialog."""

    def __init__(self):
        super().__init__()
        self.setWindowTitle("UIA Fixture: settings (%s)" % FRAMEWORK)
        self.setObjectName("mainForm")
        self.resize(640, 400)
        self.move(60, 60)

        tools = ident(QtWidgets.QToolBar("Tools"), "mainToolbar")
        tools.setMovable(False)
        config = tools.addAction("Configuration")
        ident(tools.widgetForAction(config), "configButton")
        config.triggered.connect(lambda: self.open_settings("toolbar"))
        self.addToolBar(tools)

        central = QtWidgets.QWidget()
        central.setObjectName("central")
        self.setCentralWidget(central)

        def button(text, name, x, handler):
            b = ident(FixtureButton(text, central), name)
            b.setGeometry(x, 20, 160, 28)
            b.clicked.connect(handler)
            return b

        button("Open settings", "openSettings", 20, lambda: self.open_settings("button"))
        button("Open settings later", "openSettingsLater", 200, lambda: after(300, lambda: self.open_settings("later")))
        button("Freeze UI 15 s", "freezeButton", 380, self.freeze)
        self.status = ident(FixtureLabel("Ready", central), "statusLabel")
        self.status.setGeometry(20, 60, 560, 24)
        common.add_fault_controls(central, 100)

        if Fixture.options.auto_open_ms >= 0:
            after(max(1, Fixture.options.auto_open_ms), lambda: self.open_settings("auto"))

    def freeze(self):
        log("freeze-start")
        time.sleep(15)
        log("freeze-end")

    def open_settings(self, how):
        d = SettingsDialog(standalone=False, parent=self)
        log("settings-open " + how)
        r = exec_dialog(d)
        result = "OK" if r == QtWidgets.QDialog.Accepted else "Cancel"
        self.status.setText("Settings closed: " + result)
        log("settings-closed " + result)
        d.deleteLater()

    def closeEvent(self, event):
        close_main(event)


PAGE_NAMES = ["General", "Measure Area", "Temperature Profile", "Alarms", "Process Interface", "Snapshots",
              "Text Export", "Recording", "Layout", "Extended"]
TIMER_PAGE = "Trig. Recording / Snapshots"


class SettingsDialog(QtWidgets.QDialog):
    """A settings dialog of the kind line-of-business apps have: --tabs pages of --per-tab rows of labelled controls,
    all created up front, and a "Trig. Recording / Snapshots" page with a list of timer events."""

    def __init__(self, standalone, parent=None):
        super().__init__(parent)
        o = Fixture.options
        self.standalone = standalone
        self.setWindowTitle("UIA Fixture: big (%s)" % FRAMEWORK if standalone else "Configuration")
        self.setObjectName("settingsDialog")
        self.resize(760, 560)
        if standalone:
            self.move(60, 60)
        else:
            self.setWindowFlags(Qt.Dialog | Qt.WindowTitleHint | Qt.WindowCloseButtonHint)

        layout = QtWidgets.QVBoxLayout(self)
        self.tabs = ident(QtWidgets.QTabWidget(), "settingsTabs")
        layout.addWidget(self.tabs)
        page_count = max(1, o.tabs)
        timer_index = min(10, page_count - 1)
        self.events = ident(QtWidgets.QListWidget(), "timerEvents", "Timer events")
        self.first_page_controls = []
        for p in range(page_count):
            if p == timer_index:
                title = TIMER_PAGE
            elif p < len(PAGE_NAMES):
                title = PAGE_NAMES[p]
            else:
                title = "Page %02d" % (p + 1)
            page = ident(FixturePage(), "page%02d" % p, title)
            if p == timer_index:
                self.build_timer_page(page)
            else:
                controls = self.build_generic_page(page, p, title, o.per_tab)
                if p == 0:
                    self.first_page_controls = controls
            if standalone and p == 0:
                common.add_fault_controls(page, 20 + o.per_tab * 32)
            self.tabs.addTab(page, title)

        bottom = QtWidgets.QHBoxLayout()
        bottom.addStretch(1)
        ok = ident(FixtureButton("OK"), "okButton")
        cancel = ident(FixtureButton("Cancel"), "cancelButton")
        ok.setFixedWidth(90)
        cancel.setFixedWidth(90)
        bottom.addWidget(ok)
        bottom.addWidget(cancel)
        layout.addLayout(bottom)
        ok.clicked.connect(self.on_ok)
        cancel.clicked.connect(self.on_cancel)
        if not standalone:
            ok.setDefault(True)  # Enter is OK; Escape is Cancel (reject)
        else:
            ok.setAutoDefault(False)
            cancel.setAutoDefault(False)

    def on_ok(self):
        log("settings-ok events=" + "|".join(self.events.item(i).text() for i in range(self.events.count())))
        log("settings-values " + self.first_page_values())
        if not self.standalone:
            self.accept()

    def on_cancel(self):
        log("settings-cancel")
        if not self.standalone:
            super().reject()

    def reject(self):
        # Escape and the title bar's close button cancel too.
        if self.standalone:
            return
        log("settings-cancel")
        super().reject()

    def closeEvent(self, event):
        if self.standalone:
            close_main(event)
        else:
            super().closeEvent(event)

    def first_page_values(self):
        parts = []
        for cid, c in self.first_page_controls:
            if isinstance(c, QtWidgets.QCheckBox):
                v = "on" if c.isChecked() else "off"
            elif isinstance(c, QtWidgets.QComboBox):
                v = c.currentText()
            elif isinstance(c, QtWidgets.QDateTimeEdit):
                v = c.dateTime().toString(STAMP)
            elif isinstance(c, QtWidgets.QSpinBox):
                v = str(c.value())
            elif isinstance(c, QtWidgets.QLineEdit):
                v = c.text()
            else:
                continue
            parts.append(cid + "=" + v)
        return ";".join(parts)

    @staticmethod
    def build_generic_page(page, p, title, rows):
        controls = []
        kinds = ["Option", "Mode", "Value", "Name", "Time", "Action"]
        for r in range(rows):
            top = 12 + r * 32
            kind = r % 6
            label_text = "%s %d" % (kinds[kind], r + 1)
            cid = "p%02dr%02d" % (p, r)
            label = ident(FixtureLabel(label_text, page), cid + "label")
            label.setGeometry(12, top + 4, 120, 20)
            if kind == 0:
                c = FixtureCheckBox("Enable " + label_text.lower())
                width = 220
            elif kind == 1:
                c = QtWidgets.QComboBox()
                c.addItems(["Mode A", "Mode B", "Mode C", "Mode D", "Mode E"])
                width = 200
            elif kind == 2:
                c = QtWidgets.QSpinBox()
                c.setRange(0, 10000)
                c.setValue(r)
                width = 100
            elif kind == 3:
                c = QtWidgets.QLineEdit("Text %d" % (r + 1))
                width = 200
            elif kind == 4:
                c = QtWidgets.QDateTimeEdit(QtCore.QDateTime.currentDateTime())
                c.setDisplayFormat(PICKER)
                width = 200
            else:
                c = FixtureButton("Apply %d" % (r + 1))
                c.clicked.connect(lambda _=False, tag=cid: log("apply " + tag))
                width = 120
            ident(c, cid + "control", "%s (%s)" % (label_text, title))
            c.setParent(page)
            c.setGeometry(140, top, width, 26)
            controls.append((cid + "control", c))
        return controls

    def build_timer_page(self, page):
        title = ident(FixtureLabel("Time controlled recording / snapshotting events", page), "timerTitle")
        title.setGeometry(12, 12, 400, 20)
        self.events.setParent(page)
        self.events.setGeometry(12, 40, 500, 200)

        def button(text, name, y, handler):
            b = ident(FixtureButton(text, page), name)
            b.setGeometry(530, y, 100, 28)
            b.setAutoDefault(False)
            b.clicked.connect(handler)

        button("Add", "addEvent", 40, self.add_event)
        button("Remove", "removeEvent", 76, self.remove_event)
        button("Remove all", "removeAllEvents", 112, self.events.clear)

    def add_event(self):
        d = TimerEventDialog(self)
        log("timer-dialog-open")
        if exec_dialog(d) == QtWidgets.QDialog.Accepted:
            self.events.addItem(d.summary)
            log("timer-ok " + d.summary)
        else:
            log("timer-cancel")
        d.deleteLater()

    def remove_event(self):
        row = self.events.currentRow()
        if row >= 0:
            self.events.takeItem(row)


UNITS = ["seconds", "minutes", "hours", "days", "weeks"]
UNIT_SECONDS = {"seconds": 1, "minutes": 60, "hours": 3600, "days": 86400, "weeks": 7 * 86400}


class TimerEventDialog(QtWidgets.QDialog):
    """A "New timer event" dialog: event kind, start and end, duration, repeat."""

    def __init__(self, parent):
        super().__init__(parent)
        self.setWindowTitle("New timer event")
        self.setObjectName("timerEventDialog")
        self.setWindowFlags(Qt.Dialog | Qt.WindowTitleHint | Qt.WindowCloseButtonHint)
        self.resize(440, 240)
        self.summary = ""

        self.event = ident(QtWidgets.QComboBox(self), "eventCombo", "Event")
        self.event.addItems(["Start recording", "Take a snapshot"])
        now = QtCore.QDateTime.currentDateTime()
        self.start = ident(QtWidgets.QDateTimeEdit(now, self), "startPicker", "Start time")
        self.end = ident(QtWidgets.QDateTimeEdit(now.addSecs(60), self), "endPicker", "End time")
        for picker in (self.start, self.end):
            picker.setDisplayFormat(PICKER)
        self.duration_on = ident(FixtureCheckBox("Recording duration", self), "durationCheck")
        self.duration = ident(QtWidgets.QSpinBox(self), "durationValue", "Duration")
        self.duration.setRange(1, 100000)
        self.duration.setValue(10)
        self.duration_unit = ident(QtWidgets.QComboBox(self), "durationUnit", "Duration unit")
        self.duration_unit.addItems(UNITS[:4])
        self.repeat_on = ident(FixtureCheckBox("Repeat any", self), "repeatCheck")
        self.repeat = ident(QtWidgets.QSpinBox(self), "repeatValue", "Repeat")
        self.repeat.setRange(1, 100000)
        self.repeat.setValue(1)
        self.repeat_unit = ident(QtWidgets.QComboBox(self), "repeatUnit", "Repeat unit")
        self.repeat_unit.addItems(UNITS)
        self.repeat_unit.setCurrentIndex(3)

        for text, y, w in (("Event", 12, self.event), ("Start time", 44, self.start), ("End time", 76, self.end)):
            label = FixtureLabel(text, self)
            label.setGeometry(12, y + 4, 110, 20)
            w.setGeometry(130, y, 200, 26)
        self.duration_on.setGeometry(12, 108, 135, 24)
        self.repeat_on.setGeometry(12, 140, 135, 24)
        self.duration.setGeometry(150, 108, 80, 26)
        self.duration_unit.setGeometry(240, 108, 100, 26)
        self.repeat.setGeometry(150, 140, 80, 26)
        self.repeat_unit.setGeometry(240, 140, 100, 26)

        ok = ident(FixtureButton("OK", self), "timerOk")
        cancel = ident(FixtureButton("Cancel", self), "timerCancel")
        ok.setGeometry(240, 196, 90, 28)
        cancel.setGeometry(340, 196, 90, 28)
        ok.setDefault(True)
        ok.clicked.connect(self.on_ok)
        cancel.clicked.connect(self.reject)

    def on_ok(self):
        window = self.start.dateTime().secsTo(self.end.dateTime())
        repeat = self.repeat.value() * UNIT_SECONDS[self.repeat_unit.currentText()]
        if self.repeat_on.isChecked() and repeat > window:
            # The dialog's only check, with its message unchanged.
            box = QtWidgets.QMessageBox(QtWidgets.QMessageBox.Warning, "Timer event",
                                        "Estimated EventTime > Timespan EndTime - StartTime ! Check Repeat Setting",
                                        QtWidgets.QMessageBox.Ok, self)
            exec_dialog(box)
            box.deleteLater()
            return
        duration = "%d %s" % (self.duration.value(), self.duration_unit.currentText()) if self.duration_on.isChecked() else "none"
        rep = "%d %s" % (self.repeat.value(), self.repeat_unit.currentText()) if self.repeat_on.isChecked() else "none"
        self.summary = "%s; %s to %s; duration %s; repeat %s" % (
            self.event.currentText(), self.start.dateTime().toString(STAMP), self.end.dateTime().toString(STAMP), duration, rep)
        self.accept()


class HugeWindow(QtWidgets.QWidget):
    """The "huge" scenario: long lists, a deep tree and a panel of many buttons."""

    def __init__(self):
        super().__init__()
        o = Fixture.options
        self.setWindowTitle("UIA Fixture: huge (%s)" % FRAMEWORK)
        self.setObjectName("hugeForm")
        self.resize(1000, 700)
        self.move(60, 60)

        lst = ident(QtWidgets.QListWidget(self), "hugeList", "Huge list")
        lst.setGeometry(10, 10, 220, 300)
        lst.setUniformItemSizes(True)
        lst.addItems(["Item %05d" % i for i in range(1, o.items + 1)])

        view = ident(QtWidgets.QTreeWidget(self), "hugeView", "Huge view")
        view.setGeometry(240, 10, 360, 300)
        view.setRootIsDecorated(False)
        view.setUniformRowHeights(True)
        view.setHeaderLabels(["Row", "Value", "State"])
        view.addTopLevelItems([QtWidgets.QTreeWidgetItem(["Row %05d" % i, str(i * 3), "on" if i % 2 == 0 else "off"])
                               for i in range(1, o.items // 2 + 1)])

        tree = ident(QtWidgets.QTreeWidget(self), "deepTree", "Deep tree")
        tree.setGeometry(610, 10, 370, 300)
        tree.setHeaderHidden(True)
        node = QtWidgets.QTreeWidgetItem(["Level 01"])
        tree.addTopLevelItem(node)
        for d in range(2, 41):
            node = QtWidgets.QTreeWidgetItem(node, ["Level %02d" % d])
        tree.addTopLevelItems([QtWidgets.QTreeWidgetItem(["Sibling %03d" % s]) for s in range(1, 201)])
        tree.expandAll()

        panel = ident(QtWidgets.QScrollArea(self), "buttonPanel", "Button panel")
        panel.setGeometry(10, 320, 970, 330)
        inner = QtWidgets.QWidget()
        inner.setObjectName("buttonPanelContent")
        columns = 10
        count = 1501
        for b in range(1, count + 1):
            if b == count:
                btn = ident(FixtureButton("Last button", inner), "lastButton")
                btn.clicked.connect(lambda: log("last-button"))
            else:
                btn = ident(FixtureButton("Button %04d" % b, inner), "button%04d" % b)
            i = b - 1
            btn.setGeometry(4 + (i % columns) * 95, 4 + (i // columns) * 28, 90, 24)
        inner.resize(4 + columns * 95, 4 + ((count + columns - 1) // columns) * 28)
        panel.setWidget(inner)
        common.add_fault_controls(self, 660)

    def closeEvent(self, event):
        close_main(event)
