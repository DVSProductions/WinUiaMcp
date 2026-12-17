"""The "controls" window: every kind of Qt widget, one tab page per family, each with a fixed
automation id (accessibleIdentifier), an accessible name, a fixed starting value and a log line
"changed <id>=<value>" for every change, so a scenario can check what reached the app."""
from PySide6 import QtCore, QtGui, QtWidgets

import common
from common import FRAMEWORK, VirtualButtons, changed, close_main, exec_dialog, ident, log, no_activate

Qt = QtCore.Qt
START = QtCore.QDateTime(QtCore.QDate(2026, 6, 15), QtCore.QTime(8, 30, 0))
STAMP = "yyyy-MM-dd HH:mm:ss"


def action(text, name, parent, also=None):
    """A menu item: its click logs "menu <name>"."""
    a = QtGui.QAction(text, parent)
    a.setObjectName(name)

    def triggered():
        log("menu " + name)
        if also:
            also()
    a.triggered.connect(triggered)
    return a


class Page(QtWidgets.QScrollArea):
    """A tab page that scrolls when its rows do not fit (WinForms' AutoScroll)."""

    def __init__(self, name, title):
        super().__init__()
        ident(self, name, title)
        self.setFrameShape(QtWidgets.QFrame.NoFrame)
        self.content = QtWidgets.QWidget()
        self.content.setObjectName(name + "Content")
        self.setWidget(self.content)
        self.top = 12

    def row(self, label, widget, width=260, height=26, named=True):
        """A label and a control in one row; the control gets the label as its accessible name unless
        named is False (then UIA names it from its own text, or not at all)."""
        lab = QtWidgets.QLabel(label, self.content)
        lab.setGeometry(12, self.top + 4, 150, 20)
        if named and not widget.accessibleName():
            widget.setAccessibleName(label)
        widget.setParent(self.content)
        widget.setGeometry(170, self.top, width, height)
        self.top += max(height, 24) + 8
        return widget

    def finish(self, width=1060):
        self.content.resize(width, self.top + 12)


class ControlsWindow(QtWidgets.QMainWindow):
    def __init__(self):
        super().__init__()
        self.setWindowTitle("UIA Fixture: controls (%s)" % FRAMEWORK)
        self.setObjectName("controlsForm")
        self.resize(1100, 760)
        self.move(40, 40)
        self.keep = []

        self.build_menu()
        self.build_tools()
        status = ident(QtWidgets.QStatusBar(), "statusBar")
        self.status_text = ident(QtWidgets.QLabel("Ready"), "statusText")
        status.addWidget(self.status_text, 1)
        progress = ident(QtWidgets.QProgressBar(), "statusProgress")
        progress.setValue(40)
        progress.setFixedWidth(120)
        status.addPermanentWidget(progress)
        self.setStatusBar(status)

        self.tabs = ident(QtWidgets.QTabWidget(), "kinds")
        for page in (self.text_page(), self.choices_page(), self.dates_page(), self.lists_page(), self.grid_page(),
                     self.properties_page(), self.scroll_page(), self.odd_page(), self.windows_page()):
            self.tabs.addTab(page, page.accessibleName())
        self.tabs.currentChanged.connect(lambda i: changed("kinds", self.tabs.tabText(i)))
        self.setCentralWidget(self.tabs)

    def closeEvent(self, event):
        close_main(event)

    def set_status(self, text):
        self.status_text.setText(text)
        changed("statusText", text)

    # ------------------------------------------------------------------ bars

    def build_menu(self):
        bar = ident(self.menuBar(), "mainMenu")
        file_menu = bar.addMenu("&File")
        file_menu.setObjectName("fileMenu")
        file_menu.menuAction().setObjectName("fileMenu")
        file_menu.addAction(action("&New", "menuNew", file_menu, lambda: self.set_status("New project")))
        file_menu.addAction(action("&Open project...", "menuOpen", file_menu, self.open_project_dialog))
        recent = file_menu.addMenu("&Recent")
        recent.setObjectName("menuRecent")
        recent.menuAction().setObjectName("menuRecent")
        recent.addAction(action("project-a.cfg", "recentA", recent))
        recent.addAction(action("project-b.cfg", "recentB", recent))
        file_menu.addSeparator()
        file_menu.addAction(action("E&xit", "menuExit", file_menu))

        view_menu = bar.addMenu("&View")
        view_menu.setObjectName("viewMenu")
        view_menu.menuAction().setObjectName("viewMenu")
        grid = QtGui.QAction("Show &grid", view_menu)
        grid.setObjectName("menuGrid")
        grid.setCheckable(True)
        grid.toggled.connect(lambda on: changed("menuGrid", on))
        view_menu.addAction(grid)
        zoom = view_menu.addMenu("&Zoom")
        zoom.setObjectName("menuZoom")
        zoom.menuAction().setObjectName("menuZoom")
        for z in ("50 %", "100 %", "200 %"):
            a = QtGui.QAction(z, zoom)
            a.setObjectName("zoom" + z.replace(" %", ""))
            a.triggered.connect(lambda _=False, z=z: changed("zoom", z))
            zoom.addAction(a)

    def open_project_dialog(self):
        d = QtWidgets.QDialog(self)
        d.setWindowTitle("Open project")
        d.setObjectName("openProjectDialog")
        d.setWindowFlags(Qt.Dialog | Qt.WindowTitleHint | Qt.WindowCloseButtonHint)
        d.resize(320, 120)
        box = ident(QtWidgets.QLineEdit("default.cfg", d), "projectName", "Project name")
        box.setGeometry(12, 12, 290, 26)
        ok = ident(QtWidgets.QPushButton("OK", d), "projectOk")
        cancel = ident(QtWidgets.QPushButton("Cancel", d), "projectCancel")
        ok.setGeometry(130, 70, 80, 28)
        cancel.setGeometry(220, 70, 80, 28)
        ok.setDefault(True)
        ok.clicked.connect(d.accept)
        cancel.clicked.connect(d.reject)
        r = exec_dialog(d)
        changed("openProject", box.text() if r == QtWidgets.QDialog.Accepted else "canceled")
        d.deleteLater()

    def build_tools(self):
        tools = ident(QtWidgets.QToolBar("Tools"), "mainTools")
        tools.setMovable(False)
        refresh = tools.addAction("Refresh")
        ident(tools.widgetForAction(refresh), "toolRefresh")
        refresh.triggered.connect(lambda: self.set_status("Refreshed"))
        pin = tools.addAction("Pin")
        pin.setCheckable(True)
        ident(tools.widgetForAction(pin), "toolPin")
        pin.toggled.connect(lambda on: changed("toolPin", on))
        tools.addSeparator()

        export = ident(QtWidgets.QToolButton(), "toolExport")
        export.setText("Export")
        export.setPopupMode(QtWidgets.QToolButton.InstantPopup)
        export_menu = QtWidgets.QMenu(export)
        export_menu.setObjectName("exportMenu")
        export_menu.addAction(action("CSV", "exportCsv", export_menu))
        export_menu.addAction(action("TIFF", "exportTiff", export_menu))
        export.setMenu(export_menu)
        tools.addWidget(export)

        record = ident(QtWidgets.QToolButton(), "toolRecord")
        record.setText("Record")
        record.setPopupMode(QtWidgets.QToolButton.MenuButtonPopup)
        record_menu = QtWidgets.QMenu(record)
        record_menu.setObjectName("recordMenu")
        record_menu.addAction(action("Record 10 s", "record10", record_menu))
        record_menu.addAction(action("Record 60 s", "record60", record_menu))
        record.setMenu(record_menu)
        record.clicked.connect(lambda: log("tool record"))
        tools.addWidget(record)
        tools.addSeparator()

        palette = ident(QtWidgets.QComboBox(), "toolPalette", "Palette")
        palette.addItems(["Iron", "Rainbow", "Gray"])
        palette.currentTextChanged.connect(lambda t: changed("toolPalette", t))
        tools.addWidget(palette)
        search = ident(QtWidgets.QLineEdit(), "toolSearch", "Search")
        search.setFixedWidth(140)
        search.textChanged.connect(lambda t: changed("toolSearch", t))
        tools.addWidget(search)
        self.addToolBar(tools)

    # ------------------------------------------------------------------ pages

    def text_page(self):
        page = Page("textPage", "Text")
        single = ident(QtWidgets.QLineEdit("Model A"), "singleLine")
        single.textChanged.connect(lambda t: changed("singleLine", t))
        page.row("Single line", single)

        multi = ident(QtWidgets.QPlainTextEdit("line 1\nline 2\nline 3"), "multiLine")
        multi.textChanged.connect(lambda: changed("multiLine", "|".join(_lines(multi.toPlainText()))))
        page.row("Multi line", multi, height=60)

        masked = ident(QtWidgets.QLineEdit(), "maskedDate")
        masked.setInputMask("99.99.9999;_")
        masked.setText("15.06.2026")
        masked.textChanged.connect(lambda t: changed("maskedDate", t))
        page.row("Masked date", masked, 120)

        rich = ident(QtWidgets.QTextEdit(), "richText")
        rich.setHtml("Plain and <b>bold</b> text.")
        rich.textChanged.connect(lambda: changed("richText", rich.toPlainText()))
        page.row("Rich text", rich, height=60)

        password = ident(QtWidgets.QLineEdit("secret"), "password")
        password.setEchoMode(QtWidgets.QLineEdit.Password)
        password.textChanged.connect(lambda t: changed("password", "length %d" % len(t)))
        page.row("Password", password, 160)

        read_only = ident(QtWidgets.QLineEdit("fixed value"), "readOnly")
        read_only.setReadOnly(True)
        page.row("Read only", read_only, 160)

        link = ident(QtWidgets.QLabel('<a href="manual">Open the manual</a>'), "manualLink")
        link.setTextInteractionFlags(Qt.TextBrowserInteraction)
        link.linkActivated.connect(lambda _href: log("link manual"))
        page.row("Link", link, 160, named=False)

        # No accessible name: Qt names the field after its buddy label, as it does by itself.
        label = QtWidgets.QLabel("&Serial number:", page.content)
        label.setGeometry(12, page.top + 4, 150, 20)
        serial = ident(QtWidgets.QLineEdit(page.content), "serialNumber")
        serial.setGeometry(170, page.top, 160, 26)
        label.setBuddy(serial)
        serial.textChanged.connect(lambda t: changed("serialNumber", t))
        page.top += 34
        page.finish()
        return page

    def choices_page(self):
        page = Page("choicesPage", "Choices")
        three = ident(QtWidgets.QCheckBox("Use reference"), "threeState")
        three.setTristate(True)
        names = {Qt.Unchecked: "Unchecked", Qt.Checked: "Checked", Qt.PartiallyChecked: "Indeterminate"}
        three.checkStateChanged.connect(lambda s: changed("threeState", names[Qt.CheckState(s)]))
        page.row("Three-state", three)

        unit = ident(QtWidgets.QGroupBox("Unit"), "unitGroup")
        for i, u in enumerate(("Celsius", "Fahrenheit", "Kelvin")):
            rb = ident(QtWidgets.QRadioButton(u, unit), "unit" + u)
            rb.setGeometry(10 + i * 95, 22, 90, 22)
            rb.setChecked(u == "Celsius")
            rb.toggled.connect(lambda on, u=u: on and changed("unit", u))
        page.row("Unit", unit, 300, 52)

        editable = ident(QtWidgets.QComboBox(), "editableCombo")
        editable.setEditable(True)
        editable.addItems(["Model A", "Model B", "Model C"])
        editable.setCurrentText("Model A")
        editable.currentTextChanged.connect(lambda t: changed("editableCombo", t))
        page.row("Editable combo", editable, 200)

        lst = ident(QtWidgets.QComboBox(), "listCombo")
        lst.addItems(["Low", "Medium", "High"])
        lst.setCurrentIndex(1)
        lst.currentTextChanged.connect(lambda t: changed("listCombo", t))
        page.row("List combo", lst, 200)

        # Qt has no "simple" (always open) combo box: the nearest is an always-open list.
        simple = ident(QtWidgets.QListWidget(), "simpleCombo")
        simple.addItems(["Alpha", "Beta", "Gamma"])
        simple.itemSelectionChanged.connect(lambda: _log_selected(simple, "simpleCombo"))
        page.row("Simple combo", simple, 200, 80)

        multi = ident(QtWidgets.QListWidget(), "multiList")
        multi.setSelectionMode(QtWidgets.QAbstractItemView.ExtendedSelection)
        multi.addItems(["Channel %d" % i for i in range(1, 9)])
        multi.itemSelectionChanged.connect(lambda: changed("multiList", "|".join(
            multi.item(i).text() for i in range(multi.count()) if multi.item(i).isSelected())))
        # Tall enough to show every item: Qt shows UIA only the rows in view of a list.
        page.row("Multi-select list", multi, 200, 176)

        checks = ident(QtWidgets.QListWidget(), "checkedList")
        for i in range(1, 6):
            item = QtWidgets.QListWidgetItem("Alarm %d" % i, checks)
            item.setFlags(item.flags() | Qt.ItemIsUserCheckable)
            item.setCheckState(Qt.Unchecked)
        state = {"checked": ""}

        def checked_changed(_item):
            now = "|".join(checks.item(i).text() for i in range(checks.count()) if checks.item(i).checkState() == Qt.Checked)
            if now != state["checked"]:
                state["checked"] = now
                changed("checkedList", now)
        checks.itemChanged.connect(checked_changed)
        page.row("Checked list", checks, 200, 116)

        domain = ident(WordSpinBox(["High", "Medium", "Low"]), "domainUpDown")
        domain.setValue(2)
        domain.valueChanged.connect(lambda v: changed("domainUpDown", domain.words[v]))
        page.row("Domain up-down", domain, 120)

        dec = ident(QtWidgets.QDoubleSpinBox(), "decimalUpDown")
        dec.setDecimals(2)
        dec.setRange(0, 1000)
        dec.setValue(12.5)
        dec.valueChanged.connect(lambda v: changed("decimalUpDown", v))
        page.row("Decimal up-down", dec, 120)

        track = ident(QtWidgets.QSlider(Qt.Horizontal), "trackBar")
        track.setRange(0, 100)
        track.setValue(30)
        track.setTickInterval(10)
        track.setTickPosition(QtWidgets.QSlider.TicksBelow)
        track.valueChanged.connect(lambda v: changed("trackBar", v))
        page.row("Track bar", track, 260, 45)

        progress = ident(QtWidgets.QProgressBar(), "progressBar")
        progress.setValue(65)
        page.row("Progress", progress, 260)

        # What the app reads when it next looks: a spin box takes typed text then (interpretText),
        # as with a person's typing.
        def log_values():
            dec.interpretText()
            domain.interpretText()
            log("values decimalUpDown=%s domainUpDown=%s" % (common.text_of(dec.value()), domain.text()))
        log_button = ident(QtWidgets.QPushButton("Log values"), "logValues")
        log_button.clicked.connect(log_values)
        page.row("Check", log_button, 120, named=False)
        page.finish()
        return page

    def dates_page(self):
        page = Page("datesPage", "Dates")
        locale = QtCore.QLocale()

        def picker(name, editor, fmt):
            editor = ident(editor, name)
            editor.setDisplayFormat(fmt)
            editor.setDateTime(START)
            value = {"dt": QtCore.QDateTime(START)}

            def on_change(dt):
                # A date-only or time-only editor keeps the other part, as a WinForms picker does.
                old = value["dt"]
                if isinstance(editor, QtWidgets.QTimeEdit):
                    new = QtCore.QDateTime(old.date(), dt.time())
                elif isinstance(editor, QtWidgets.QDateEdit):
                    new = QtCore.QDateTime(dt.date(), old.time())
                else:
                    new = dt
                value["dt"] = new
                changed(name, new.toString(STAMP))
            editor.dateTimeChanged.connect(on_change)
            editor.value = value
            return editor

        page.row("Short date", picker("shortDate", QtWidgets.QDateEdit(), locale.dateFormat(QtCore.QLocale.ShortFormat)), 160)
        page.row("Long date", picker("longDate", QtWidgets.QDateEdit(), locale.dateFormat(QtCore.QLocale.LongFormat)), 260)
        page.row("Time only", picker("timeOnly", QtWidgets.QTimeEdit(), "HH:mm:ss"), 120)
        page.row("Custom", picker("customDate", QtWidgets.QDateTimeEdit(), "dd.MM.yyyy HH:mm"), 160)

        # Qt's date edit has no check box of its own: the nearest is a check box (the picker's id)
        # with the date edit beside it, enabled while ticked.
        optional = ident(QtWidgets.QCheckBox(), "optionalDate", "Optional date")
        page.row("Optional date", optional, 24)
        optional_date = ident(QtWidgets.QDateEdit(page.content), "optionalDateValue", "Optional date value")
        optional_date.setDisplayFormat(locale.dateFormat(QtCore.QLocale.ShortFormat))
        optional_date.setDateTime(START)
        optional_date.setEnabled(False)
        optional_date.setGeometry(200, optional.y(), 130, 26)

        def optional_value():
            return QtCore.QDateTime(optional_date.date(), START.time()).toString(STAMP)

        def ticked(on):
            optional_date.setEnabled(on)
            changed("optionalDate", optional_value() if on else "unchecked")
        optional.toggled.connect(ticked)
        optional_date.dateChanged.connect(lambda _d: optional.isChecked() and changed("optionalDate", optional_value()))

        calendar = ident(QtWidgets.QCalendarWidget(), "calendar", "Calendar")
        calendar.setSelectedDate(START.date())
        calendar.selectionChanged.connect(lambda: changed("calendar", calendar.selectedDate().toString("yyyy-MM-dd")))
        page.row("Calendar", calendar, 300, 200)
        page.finish()
        return page

    def lists_page(self):
        page = Page("listsPage", "Lists")
        c = page.content

        details = ident(QtWidgets.QTreeWidget(c), "detailsView", "Cameras")
        details.setGeometry(12, 12, 520, 260)
        details.setHeaderLabels(["Serial", "Model", "Status"])
        details.setUniformRowHeights(True)
        groups = {}
        for key, title in (("usb", "USB"), ("eth", "Ethernet")):
            g = QtWidgets.QTreeWidgetItem(details, [title])
            g.setFirstColumnSpanned(True)
            g.setFlags(Qt.ItemIsEnabled)
            groups[key] = g
        for i in range(1, 201):
            item = QtWidgets.QTreeWidgetItem(groups["eth" if i % 4 == 0 else "usb"],
                                             ["Camera %03d" % i, "Model B" if i % 3 == 0 else "Model A", "connected" if i % 2 == 0 else "offline"])
            item.setFlags(item.flags() | Qt.ItemIsUserCheckable)
            item.setCheckState(0, Qt.Unchecked)
        details.expandAll()
        checked_state = {}

        def details_changed(item, column):
            if column != 0 or item.parent() is None:
                return
            on = item.checkState(0) == Qt.Checked
            if checked_state.get(item.text(0), False) != on:
                checked_state[item.text(0)] = on
                changed("detailsView.checked", "%s=%s" % (item.text(0), on))
        details.itemChanged.connect(details_changed)
        def details_selected():
            rows = [i for i in details.selectedItems() if i.parent() is not None]
            if rows:
                changed("detailsView", rows[0].text(0))
        details.itemSelectionChanged.connect(details_selected)

        icons = ident(QtWidgets.QListWidget(c), "iconView", "Icons")
        icons.setGeometry(545, 12, 520, 260)
        icons.setViewMode(QtWidgets.QListView.IconMode)
        icons.setResizeMode(QtWidgets.QListView.Adjust)
        icons.setMovement(QtWidgets.QListView.Static)
        icon = _icon(QtGui.QColor("steelblue"), 32)
        for i in range(1, 31):
            QtWidgets.QListWidgetItem(icon, "Icon %02d" % i, icons)
        icons.itemSelectionChanged.connect(lambda: _log_selected(icons, "iconView"))

        virt = ident(QtWidgets.QTreeView(c), "virtualView", "Virtual rows")
        virt.setGeometry(12, 285, 520, 300)
        virt.setRootIsDecorated(False)
        virt.setUniformRowHeights(True)
        model = VirtualRows(virt)
        virt.setModel(model)
        virt.setColumnWidth(0, 160)
        def virt_selected(_sel, _desel):
            rows = sorted({i.row() for i in virt.selectionModel().selectedIndexes()})
            if rows:
                changed("virtualView", "Row %06d" % (rows[0] + 1))
        virt.selectionModel().selectionChanged.connect(virt_selected)

        tree = ident(QtWidgets.QTreeWidget(c), "checkTree", "Channels")
        tree.setGeometry(545, 285, 520, 300)
        tree.setHeaderHidden(True)

        def node(parent, text):
            n = QtWidgets.QTreeWidgetItem(parent, [text])
            n.setFlags(n.flags() | Qt.ItemIsUserCheckable)
            n.setCheckState(0, Qt.Unchecked)
            return n
        sensors = node(tree, "Sensors")
        node(sensors, "Sensor A")
        node(sensors, "Sensor B")
        lazy = node(tree, "Lazy group")
        node(lazy, "(loading)")
        chain = node(tree, "Level 1")
        for d in range(2, 6):
            chain = node(chain, "Level %d" % d)
        tree_checked = {}

        def expanded(item):
            if item is not lazy or item.childCount() != 1 or item.child(0).text(0) != "(loading)":
                return
            tree.blockSignals(True)
            item.takeChild(0)
            for i in range(1, 4):
                node(item, "Lazy item %d" % i)
            tree.blockSignals(False)
            log("tree loaded lazy")
        tree.itemExpanded.connect(expanded)

        def path(item):
            parts = []
            while item is not None:
                parts.insert(0, item.text(0))
                item = item.parent()
            return "\\".join(parts)
        def tree_selected():
            items = tree.selectedItems()
            if items:
                changed("checkTree", path(items[0]))
        tree.itemSelectionChanged.connect(tree_selected)

        def tree_changed(item, column):
            on = item.checkState(0) == Qt.Checked
            key = path(item)
            if tree_checked.get(key, False) != on:
                tree_checked[key] = on
                changed("checkTree.checked", "%s=%s" % (item.text(0), on))
        tree.itemChanged.connect(tree_changed)
        self.keep += [model]
        page.top = 600
        page.finish()
        return page

    def grid_page(self):
        page = ident(QtWidgets.QWidget(), "gridPage", "Grid")
        layout = QtWidgets.QVBoxLayout(page)
        columns = ["Name", "Enabled", "Mode", "Value", "Action"]
        grid = ident(QtWidgets.QTableWidget(500, len(columns)), "grid", "Items")
        grid.setHorizontalHeaderLabels(columns)
        grid.setItemDelegateForColumn(2, ComboDelegate(["Auto", "Manual", "Off"], grid))
        for r in range(500):
            i = r + 1
            grid.setItem(r, 0, QtWidgets.QTableWidgetItem("Item %03d" % i))
            enabled = QtWidgets.QTableWidgetItem()
            enabled.setFlags(Qt.ItemIsEnabled | Qt.ItemIsSelectable | Qt.ItemIsUserCheckable)
            enabled.setCheckState(Qt.Checked if i % 2 == 0 else Qt.Unchecked)
            grid.setItem(r, 1, enabled)
            grid.setItem(r, 2, QtWidgets.QTableWidgetItem("Auto"))
            grid.setItem(r, 3, QtWidgets.QTableWidgetItem(str(i * 10)))
            run = QtWidgets.QTableWidgetItem("Run")
            run.setFlags(Qt.ItemIsEnabled | Qt.ItemIsSelectable)
            grid.setItem(r, 4, run)
            button = QtWidgets.QPushButton("Run")
            button.setObjectName("run%03d" % i)
            button.clicked.connect(lambda _=False, item=grid.item(r, 0): log("grid run " + item.text()))
            grid.setCellWidget(r, 4, button)
        # No column sorted yet; a click on a header sorts by it, ascending first.
        grid.horizontalHeader().setSortIndicatorShown(True)
        grid.horizontalHeader().setSortIndicator(-1, Qt.AscendingOrder)
        grid.setSortingEnabled(True)

        def cell_changed(item):
            column = columns[item.column()]
            name = grid.item(item.row(), 0).text() if grid.item(item.row(), 0) else "?"
            if column == "Enabled":
                value = item.checkState() == Qt.Checked
            else:
                value = item.text()
            changed("grid[%s,%s]" % (name, column), value)
        grid.itemChanged.connect(cell_changed)
        grid.horizontalHeader().sortIndicatorChanged.connect(
            lambda section, order: section >= 0 and changed(
                "grid.sort", "%s %s" % (columns[section], "Ascending" if order == Qt.AscendingOrder else "Descending")))
        layout.addWidget(grid)
        return page

    def properties_page(self):
        page = ident(QtWidgets.QWidget(), "propertiesPage", "Properties")
        layout = QtWidgets.QVBoxLayout(page)
        props = ident(PropertyTree(), "properties", "Properties")
        layout.addWidget(props)
        return page

    def scroll_page(self):
        page = Page("scrollPage", "Scrolling")
        panel = ident(QtWidgets.QScrollArea(page.content), "scrollPanel", "Scrolling panel")
        panel.setGeometry(12, 12, 420, 220)
        inner = QtWidgets.QWidget()
        inner.setObjectName("scrollPanelContent")
        for i in range(1, 60):
            b = ident(QtWidgets.QPushButton("Button %02d" % i, inner), "scrollButton%02d" % i)
            b.setGeometry(8, 8 + (i - 1) * 32, 160, 26)
            b.clicked.connect(lambda _=False, n=i: log("scroll button %d" % n))
        far = ident(QtWidgets.QPushButton("Far button", inner), "farButton")
        far.setGeometry(8, 8 + 59 * 32, 160, 26)
        far.clicked.connect(lambda: log("far button"))
        inner.resize(380, 8 + 60 * 32 + 8)
        panel.setWidget(inner)
        panel.verticalScrollBar().valueChanged.connect(lambda v: changed("scrollPanel", v))
        page.top = 250
        page.finish()
        return page

    def odd_page(self):
        page = Page("oddPage", "Odd")
        owner = ident(QtWidgets.QListWidget(), "ownerDrawnList")
        owner.setItemDelegate(OwnerDrawnDelegate(owner))
        owner.addItems(["Red", "Green", "Blue"])
        owner.itemSelectionChanged.connect(lambda: _log_selected(owner, "ownerDrawnList"))
        page.row("Owner-drawn list", owner, 160, 70)
        page.row("Painted buttons", ident(PaintedButtons(), "paintedButtons"), 300, 32)
        page.row("Virtual buttons", ident(VirtualButtons(), "virtualButtons"), 300, 32)

        icon = ident(QtWidgets.QPushButton(), "iconButton")
        icon.setIcon(_icon(QtGui.QColor("steelblue"), 16))
        icon.clicked.connect(lambda: log("icon button"))
        page.row("Icon-only button", icon, 40, 32, named=False)

        left = ident(QtWidgets.QPushButton("Apply"), "applyLeft")
        left.clicked.connect(lambda: log("apply left"))
        right = ident(QtWidgets.QPushButton("Apply"), "applyRight")
        right.clicked.connect(lambda: log("apply right"))
        page.row("Duplicate (left)", left, 100, named=False)
        page.row("Duplicate (right)", right, 100, named=False)
        disabled = ident(QtWidgets.QPushButton("Disabled action"), "disabledButton")
        disabled.setEnabled(False)
        disabled.clicked.connect(lambda: log("disabled clicked"))
        page.row("Disabled", disabled, 160, named=False)
        hidden = ident(QtWidgets.QPushButton("Hidden action"), "hiddenButton")
        page.row("Hidden", hidden, 160, named=False)
        hidden.setVisible(False)
        mnemonic = ident(QtWidgets.QPushButton("&Save settings"), "mnemonicButton")
        mnemonic.clicked.connect(lambda: log("save settings"))
        page.row("Mnemonic", mnemonic, 160, named=False)
        page.finish()
        return page

    def windows_page(self):
        page = Page("windowsPage", "Windows")

        def opener(text, name, handler):
            b = ident(QtWidgets.QPushButton(text), name)
            b.clicked.connect(handler)
            return b
        page.row("Modeless", opener("Open tool window", "openModeless", self.open_modeless), 200)
        page.row("MDI", opener("Open documents", "openMdi", self.open_mdi), 200)
        page.row("Message box", opener("Ask a question", "openMessageBox", self.ask), 200)
        page.row("Color dialog", opener("Choose color", "openColor", self.choose_color), 200)
        page.row("Font dialog", opener("Choose font", "openFont", self.choose_font), 200)

        target = ident(QtWidgets.QFrame(), "contextTarget", "Context menu target")
        target.setFrameShape(QtWidgets.QFrame.Box)
        target.setAutoFillBackground(True)
        menu = QtWidgets.QMenu(target)
        menu.setObjectName("contextMenu")
        menu.addAction(action("Copy value", "contextCopy", menu))
        menu.addAction(action("Reset", "contextReset", menu))
        target.setContextMenuPolicy(Qt.CustomContextMenu)
        target.customContextMenuRequested.connect(lambda pos: menu.exec(target.mapToGlobal(pos)))
        page.row("Context menu", target, 200, 60)
        page.finish()
        return page

    def open_modeless(self):
        w = QtWidgets.QDialog(self)
        w.setWindowTitle("Tool window")
        w.setObjectName("toolWindow")
        w.setWindowFlags(Qt.Window | Qt.WindowTitleHint | Qt.WindowCloseButtonHint)
        w.setAttribute(Qt.WA_DeleteOnClose, True)
        w.resize(300, 120)
        w.move(self.x() + 120, self.y() + 120)
        box = ident(QtWidgets.QLineEdit(w), "toolNote", "Note")
        box.setGeometry(12, 12, 270, 26)
        box.textChanged.connect(lambda t: changed("toolNote", t))
        close = ident(QtWidgets.QPushButton("Close", w), "toolClose")
        close.setGeometry(200, 70, 80, 28)
        close.clicked.connect(w.close)
        w.finished.connect(lambda _r: log("tool window closed"))
        common.show(w)
        log("tool window open")

    def open_mdi(self):
        host = QtWidgets.QMainWindow(self)
        host.setWindowFlags(Qt.Window)
        host.setWindowTitle("Documents")
        host.setObjectName("mdiHost")
        host.setAttribute(Qt.WA_DeleteOnClose, True)
        host.resize(600, 400)
        host.move(self.x() + 80, self.y() + 80)
        area = ident(QtWidgets.QMdiArea(), "mdiArea")
        host.setCentralWidget(area)
        for i in (1, 2):
            box = ident(QtWidgets.QPlainTextEdit("Document %d" % i), "documentText%d" % i, "Document text")
            box.textChanged.connect(lambda n=i, b=box: changed("document%d" % n, b.toPlainText()))
            sub = area.addSubWindow(box)
            sub.setObjectName("document%d" % i)
            sub.setWindowTitle("Document %d" % i)
            sub.resize(260, 150)
            sub.move((i - 1) * 280, 0)
            sub.show()
        area.subWindowActivated.connect(lambda sub: sub is not None and changed("mdiActive", sub.windowTitle()))
        common.show(host)
        log("mdi open")

    def ask(self):
        box = QtWidgets.QMessageBox(QtWidgets.QMessageBox.Question, "UIA Fixture", "Discard the changes?",
                                    QtWidgets.QMessageBox.Yes | QtWidgets.QMessageBox.No, self)
        r = exec_dialog(box)
        changed("messageBox", "Yes" if r == QtWidgets.QMessageBox.Yes else "No")
        box.deleteLater()

    def choose_color(self):
        # Qt draws its own color dialog on Windows (there is no native one in Qt). Its red, green and
        # blue fields and its OK button get ids of their own; fixture.json maps the system dialog's
        # control ids (706, 707, 708, 1) to them.
        d = QtWidgets.QColorDialog(QtGui.QColor(255, 0, 0), self)
        d.setOption(QtWidgets.QColorDialog.DontUseNativeDialog, True)
        for label in d.findChildren(QtWidgets.QLabel):
            buddy = label.buddy()
            text = label.text().replace("&", "").rstrip(":").strip()
            if isinstance(buddy, QtWidgets.QSpinBox) and text in ("Red", "Green", "Blue"):
                ident(buddy, "color" + text)
        buttons = d.findChild(QtWidgets.QDialogButtonBox)
        if buttons is not None:
            ok = buttons.button(QtWidgets.QDialogButtonBox.Ok)
            if ok is not None:
                ident(ok, "colorOk")
            cancel = buttons.button(QtWidgets.QDialogButtonBox.Cancel)
            if cancel is not None:
                ident(cancel, "colorCancel")
        r = exec_dialog(d)
        changed("color", d.currentColor().name().upper() if r == QtWidgets.QDialog.Accepted else "canceled")
        d.deleteLater()

    def choose_font(self):
        # Qt draws its own font dialog on Windows too.
        d = QtWidgets.QFontDialog(QtGui.QFont("Segoe UI", 10), self)
        d.setOption(QtWidgets.QFontDialog.DontUseNativeDialog, True)
        r = exec_dialog(d)
        f = d.currentFont()
        changed("font", "%s %s" % (f.family(), common.text_of(f.pointSizeF())) if r == QtWidgets.QDialog.Accepted else "canceled")
        d.deleteLater()


# ---------------------------------------------------------------------- helpers and widgets

def _log_selected(lst, name):
    """A list's selection (what UIA's SelectionItem changes; it leaves the current item alone)."""
    items = lst.selectedItems()
    if items:
        changed(name, items[0].text())


def _lines(text):
    return text.replace("\r\n", "\n").replace("\r", "\n").replace(" ", "\n").split("\n")


def _icon(color, size):
    pm = QtGui.QPixmap(size, size)
    pm.fill(Qt.transparent)
    p = QtGui.QPainter(pm)
    p.setRenderHint(QtGui.QPainter.Antialiasing)
    p.setBrush(color)
    p.setPen(Qt.NoPen)
    p.drawEllipse(1, 1, size - 2, size - 2)
    p.end()
    return QtGui.QIcon(pm)


class WordSpinBox(QtWidgets.QSpinBox):
    """A spin box of words (WinForms' DomainUpDown): its value is the index of the shown word."""

    def __init__(self, words):
        super().__init__()
        self.words = words
        self.setRange(0, len(words) - 1)
        self.setWrapping(True)

    def textFromValue(self, v):
        return self.words[v] if 0 <= v < len(self.words) else ""

    def valueFromText(self, text):
        for i, w in enumerate(self.words):
            if w.lower() == text.strip().lower():
                return i
        return self.value()

    def validate(self, text, pos):
        t = text.strip().lower()
        if any(w.lower() == t for w in self.words):
            return QtGui.QValidator.Acceptable, text, pos
        if any(w.lower().startswith(t) for w in self.words):
            return QtGui.QValidator.Intermediate, text, pos
        return QtGui.QValidator.Invalid, text, pos


class VirtualRows(QtCore.QAbstractTableModel):
    """100,000 rows made on demand: "Row 000001" ..., Value (i*7) % 1000 for 0-based i."""

    ROWS = 100000

    def rowCount(self, parent=QtCore.QModelIndex()):
        return 0 if parent.isValid() else self.ROWS

    def columnCount(self, parent=QtCore.QModelIndex()):
        return 0 if parent.isValid() else 2

    def data(self, index, role=Qt.DisplayRole):
        if role != Qt.DisplayRole or not index.isValid():
            return None
        i = index.row()
        return "Row %06d" % (i + 1) if index.column() == 0 else str((i * 7) % 1000)

    def headerData(self, section, orientation, role=Qt.DisplayRole):
        if role == Qt.DisplayRole and orientation == Qt.Horizontal:
            return ["Row", "Value"][section]
        return None


class ComboDelegate(QtWidgets.QStyledItemDelegate):
    """A drop-down list as the cell editor; a choice is committed at once."""

    def __init__(self, items, parent):
        super().__init__(parent)
        self.items = items

    def createEditor(self, parent, option, index):
        combo = QtWidgets.QComboBox(parent)
        combo.addItems(self.items)
        combo.activated.connect(lambda _i, c=combo: (self.commitData.emit(c), self.closeEditor.emit(c)))
        return combo

    def setEditorData(self, editor, index):
        editor.setCurrentText(index.data())

    def setModelData(self, editor, model, index):
        model.setData(index, editor.currentText())


class OwnerDrawnDelegate(QtWidgets.QStyledItemDelegate):
    """Paints each item itself (the owner-drawn list)."""

    def paint(self, painter, option, index):
        painter.save()
        if option.state & QtWidgets.QStyle.State_Selected:
            painter.fillRect(option.rect, option.palette.highlight())
            painter.setPen(option.palette.highlightedText().color())
        painter.drawText(option.rect.adjusted(4, 0, 0, 0), Qt.AlignVCenter | Qt.AlignLeft, index.data())
        painter.restore()

    def sizeHint(self, option, index):
        return QtCore.QSize(100, 20)


class PaintedButtons(QtWidgets.QWidget):
    """Three buttons painted on one widget, with no accessibility of their own: UIA sees one element."""

    LABELS = ["One", "Two", "Three"]

    def box(self, i):
        w = self.width() // 3
        return QtCore.QRect(i * w + 2, 2, w - 4, self.height() - 4)

    def paintEvent(self, event):
        p = QtGui.QPainter(self)
        for i, text in enumerate(self.LABELS):
            r = self.box(i)
            p.fillRect(r, self.palette().button())
            p.drawRect(r)
            p.drawText(r, Qt.AlignCenter, text)

    def mouseReleaseEvent(self, event):
        for i, text in enumerate(self.LABELS):
            if self.box(i).contains(event.position().toPoint()):
                log("painted " + text)


class PropertyTree(QtWidgets.QTreeView):
    """The nearest Qt has to a property grid: a two-column tree (property, value) in categories, the
    value cell editable in place, the name cell not. A committed change logs
    "changed prop.<property>=<value>"."""

    MODES = ["Auto", "Manual", "Off"]
    COLORS = ["Red", "Green", "Blue", "Black", "White"]

    def __init__(self):
        super().__init__()
        self.model_ = QtGui.QStandardItemModel(0, 2, self)
        self.model_.setHorizontalHeaderLabels(["Property", "Value"])
        self.setModel(self.model_)
        self.setColumnWidth(0, 200)
        self.setEditTriggers(QtWidgets.QAbstractItemView.AllEditTriggers)
        self.setItemDelegateForColumn(1, PropertyDelegate(self))
        locale = QtCore.QLocale()
        self.values = {}
        self.kinds = {}
        groups = {}
        for title in ("Camera", "Look"):
            g = QtGui.QStandardItem(title)
            g.setEditable(False)
            filler = QtGui.QStandardItem()
            filler.setEditable(False)
            self.model_.appendRow([g, filler])
            groups[title] = g
        for group, name, kind, value, shown in (
                ("Camera", "Name", "text", "Model A", "Model A"),
                ("Camera", "Emissivity", "number", 0.95, locale.toString(0.95)),
                ("Camera", "Enabled", "bool", True, "True"),
                ("Camera", "Mode", "mode", "Auto", "Auto"),
                ("Look", "Color", "color", "Red", "Red"),
                ("Look", "Started", "date", START, START.toString("dd.MM.yyyy HH:mm"))):
            name_item = QtGui.QStandardItem(name)
            name_item.setEditable(False)
            value_item = QtGui.QStandardItem(shown)
            groups[group].appendRow([name_item, value_item])
            self.values[name] = value
            self.kinds[name] = kind
        self.expandAll()
        self.model_.itemChanged.connect(self.on_changed)

    normalizing = False

    def on_changed(self, item):
        if self.normalizing or item.column() != 1 or item.parent() is None:
            return
        name = item.parent().child(item.row(), 0).text()
        kind = self.kinds[name]
        text = item.text().strip()
        value = None
        locale = QtCore.QLocale()
        if kind == "text":
            value = text
        elif kind == "number":
            v, ok = locale.toDouble(text)
            if not ok:
                try:
                    v, ok = float(text), True
                except ValueError:
                    ok = False
            value = v if ok else None
        elif kind == "bool":
            value = {"true": True, "false": False}.get(text.lower())
        elif kind == "mode":
            value = next((m for m in self.MODES if m.lower() == text.lower()), None)
        elif kind == "color":
            value = next((m for m in self.COLORS if m.lower() == text.lower()), None)
        elif kind == "date":
            dt = QtCore.QDateTime.fromString(text, "dd.MM.yyyy HH:mm")
            value = dt if dt.isValid() else None
        self.normalizing = True  # shows the value as the app understood it, without logging that
        item.setText(self.shown(name, self.values[name] if value is None else value))
        self.normalizing = False
        if value is None or value == self.values[name]:  # not a value of this property, or no change
            return
        self.values[name] = value
        changed("prop." + name, value.toString(STAMP) if isinstance(value, QtCore.QDateTime) else value)

    def shown(self, name, value):
        kind = self.kinds[name]
        if kind == "number":
            return QtCore.QLocale().toString(float(value))
        if kind == "bool":
            return "True" if value else "False"
        if kind == "date":
            return value.toString("dd.MM.yyyy HH:mm")
        return str(value)


class PropertyDelegate(QtWidgets.QStyledItemDelegate):
    """The value column's editors: a text box, a decimal spin box, or a drop-down list."""

    def __init__(self, tree):
        super().__init__(tree)
        self.tree = tree

    def createEditor(self, parent, option, index):
        name = index.siblingAtColumn(0).data()
        kind = self.tree.kinds.get(name)
        if kind == "number":
            e = QtWidgets.QDoubleSpinBox(parent)
            e.setDecimals(2)
            e.setRange(0, 1)
            e.setSingleStep(0.01)
            return e
        if kind in ("bool", "mode", "color"):
            e = QtWidgets.QComboBox(parent)
            e.addItems({"bool": ["True", "False"], "mode": PropertyTree.MODES, "color": PropertyTree.COLORS}[kind])
            e.activated.connect(lambda _i, c=e: (self.commitData.emit(c), self.closeEditor.emit(c)))
            return e
        if kind == "date":
            e = QtWidgets.QDateTimeEdit(parent)
            e.setDisplayFormat("dd.MM.yyyy HH:mm")
            return e
        return QtWidgets.QLineEdit(parent)

    def setEditorData(self, editor, index):
        name = index.siblingAtColumn(0).data()
        value = self.tree.values.get(name)
        if isinstance(editor, QtWidgets.QDoubleSpinBox):
            editor.setValue(float(value))
        elif isinstance(editor, QtWidgets.QComboBox):
            editor.setCurrentText(index.data())
        elif isinstance(editor, QtWidgets.QDateTimeEdit):
            editor.setDateTime(value)
        else:
            editor.setText(index.data())

    def setModelData(self, editor, model, index):
        if isinstance(editor, QtWidgets.QDoubleSpinBox):
            model.setData(index, QtCore.QLocale().toString(editor.value()))
        elif isinstance(editor, QtWidgets.QComboBox):
            model.setData(index, editor.currentText())
        elif isinstance(editor, QtWidgets.QDateTimeEdit):
            model.setData(index, editor.dateTime().toString("dd.MM.yyyy HH:mm"))
        else:
            model.setData(index, editor.text())
