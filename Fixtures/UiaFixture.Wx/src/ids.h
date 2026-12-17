// The fixed window ids of the wxWidgets fixture. A native wx control shows its window id as UIA
// AutomationId, so every contract id this fixture implements has a number here, and
// fixture.json's "ids" maps the contract id to it (UiaFixtureWx --print-ids prints that map).
// Kept below wx's own range (wxID_LOWEST = 4999) and far from the auto ids (negative).
#pragma once

namespace Id
{
    // ---- window "settings"
    constexpr int mainToolbar = 100, configButton = 101, openSettings = 102, openSettingsLater = 103,
                  freezeButton = 104, statusLabel = 105;

    // ---- fault controls
    constexpr int frozenLabel = 110, brokenLabel = 111, cyclicPane = 112, churnPanel = 113;

    // ---- the Configuration dialog (also window "big")
    constexpr int settingsTabs = 200, timerTitle = 201, timerEvents = 202, addEvent = 203,
                  removeEvent = 204, removeAllEvents = 205, okButton = 206, cancelButton = 207;
    inline int Page(int p) { return 300 + p; }                           // page00 ... page99
    inline int RowLabel(int p, int r) { return 10000 + p * 100 + r * 2; } // p{pp}r{rr}label
    inline int RowControl(int p, int r) { return RowLabel(p, r) + 1; }   // p{pp}r{rr}control

    // ---- the "New timer event" dialog
    constexpr int eventCombo = 401, startPicker = 402, endPicker = 403, durationCheck = 404,
                  durationValue = 405, durationUnit = 406, repeatCheck = 407, repeatValue = 408,
                  repeatUnit = 409, timerOk = 410, timerCancel = 411;

    // ---- window "huge"
    constexpr int hugeList = 501, hugeView = 502, deepTree = 503, buttonPanel = 504;
    inline int HugeButton(int b) { return 1000 + b; } // button0001 ... button1500
    constexpr int lastButton = 2501;

    // ---- window "controls"
    constexpr int kinds = 3000, textPage = 3001, choicesPage = 3002, datesPage = 3003, listsPage = 3004,
                  gridPage = 3005, propertiesPage = 3006, scrollPage = 3007, oddPage = 3008,
                  windowsPage = 3009;
    // menu bar (menu command ids)
    constexpr int menuNew = 3101, menuOpen = 3102, menuRecent = 3103, recentA = 3104, recentB = 3105,
                  menuExit = 3106, menuGrid = 3107, menuZoom = 3108, zoom50 = 3109, zoom100 = 3110,
                  zoom200 = 3111;
    // "Open project" dialog
    constexpr int projectName = 3121, projectOk = 3122, projectCancel = 3123;
    // tool bar and its drop-down menus
    constexpr int mainTools = 3200, toolRefresh = 3201, toolPin = 3202, toolExport = 3203,
                  exportCsv = 3204, exportTiff = 3205, toolRecord = 3206, record10 = 3207,
                  record60 = 3208, toolPalette = 3209, toolSearch = 3210;
    // status bar
    constexpr int statusBar = 3220, statusProgress = 3221;
    // Text page
    constexpr int singleLine = 3301, multiLine = 3302, maskedDate = 3303, richText = 3304,
                  password = 3305, readOnly = 3306, manualLink = 3307, serialNumber = 3308;
    // Choices page
    constexpr int threeState = 3401, unitGroup = 3402, unitCelsius = 3403, unitFahrenheit = 3404,
                  unitKelvin = 3405, editableCombo = 3406, listCombo = 3407, simpleCombo = 3408,
                  multiList = 3409, checkedList = 3410, domainUpDown = 3411, decimalUpDown = 3412,
                  trackBar = 3413, progressBar = 3414, logValues = 3415, domainUpDownSpin = 3416;
    // Dates page
    constexpr int shortDate = 3501, longDate = 3502, timeOnly = 3503, customDate = 3504,
                  optionalDate = 3505, calendar = 3506;
    // Lists page
    constexpr int detailsView = 3601, iconView = 3602, virtualView = 3603, checkTree = 3604;
    // Grid and Properties pages
    constexpr int grid = 3701, properties = 3801;
    // Scrolling page
    constexpr int scrollPanel = 3901;
    inline int ScrollButton(int n) { return 3910 + n; } // scrollButton01 ... scrollButton59
    constexpr int farButton = 3970;
    // Odd page
    constexpr int ownerDrawnList = 4001, paintedButtons = 4002, virtualButtons = 4003, iconButton = 4004,
                  applyLeft = 4005, applyRight = 4006, disabledButton = 4007, hiddenButton = 4008,
                  mnemonicButton = 4009;
    // Windows page, the tool window and the documents (not 4100 and up: the MDI client numbers
    // its document windows from 4100)
    constexpr int openModeless = 4201, openMdi = 4202, openMessageBox = 4203, openColor = 4204,
                  openFont = 4205, contextTarget = 4206, contextCopy = 4207, contextReset = 4208,
                  toolNote = 4211, toolClose = 4212, documentText1 = 4221, documentText2 = 4222;
}
