// Control ids. A Win32 control shows its control id to UI Automation as its AutomationId, so these
// numbers are what fixture.json's "ids" map gives for the contract's ids (keep the two in step).
// Windowless items (tool bar buttons, menu items, status bar panes, tabs) carry a command id only;
// UI Automation shows them through MFC's MSAA support, without an automation id.
#pragma once

// ---- window "settings"
#define IDC_OPEN_SETTINGS 1001
#define IDC_OPEN_SETTINGS_LATER 1002
#define IDC_FREEZE 1003
#define IDC_STATUS_LABEL 1004
#define IDC_MAIN_TOOLBAR 1100
#define ID_CONFIG 1101           // tool bar button "Configuration" (windowless)

// ---- fault controls
#define IDC_FROZEN_LABEL 1201
#define IDC_BROKEN_LABEL 1202
#define IDC_CYCLIC_PANE 1203
#define IDC_CHURN_PANEL 1204
#define IDC_CHURN_FIRST 3600     // churn labels cycle through 3600..3899

// ---- the Configuration dialog (a property sheet: tab control 0x3020, OK 1, Cancel 2)
#define IDC_SETTINGS_TABS 0x3020 // AFX_IDC_TAB_CONTROL, the sheet's own tab control
#define IDC_PAGE_FIRST 5000      // page p: 5000 + p
#define IDC_ROW_FIRST 10000      // page p, row r: label 10000 + 100 p + 2 r, control + 1
#define IDC_SPIN_FIRST 30000     // the up-down arrows of a spin box row: 30000 + 100 p + r
#define IDC_TIMER_TITLE 1401
#define IDC_TIMER_EVENTS 1402
#define IDC_ADD_EVENT 1403
#define IDC_REMOVE_EVENT 1404
#define IDC_REMOVE_ALL_EVENTS 1405

#ifndef RC_INVOKED
inline int RowLabelId(int page, int row) { return IDC_ROW_FIRST + 100 * page + 2 * row; }
inline int RowControlId(int page, int row) { return IDC_ROW_FIRST + 100 * page + 2 * row + 1; }
inline int RowSpinId(int page, int row) { return IDC_SPIN_FIRST + 100 * page + row; }
#endif

// ---- "New timer event" (OK and Cancel are IDOK and IDCANCEL)
#define IDC_EVENT_COMBO 1501
#define IDC_START_PICKER 1502
#define IDC_END_PICKER 1503
#define IDC_DURATION_CHECK 1504
#define IDC_DURATION_VALUE 1505
#define IDC_DURATION_UNIT 1506
#define IDC_REPEAT_CHECK 1507
#define IDC_REPEAT_VALUE 1508
#define IDC_REPEAT_UNIT 1509
#define IDC_DURATION_SPIN 1515
#define IDC_REPEAT_SPIN 1518

// ---- window "huge"
#define IDC_HUGE_LIST 1601
#define IDC_HUGE_VIEW 1602
#define IDC_DEEP_TREE 1603
#define IDC_BUTTON_PANEL 1604
#define IDC_PANEL_BUTTON_FIRST 20000 // button0001 = 20001 ... button1500 = 21500
#define IDC_LAST_BUTTON 21501

// ---- window "controls": bars
#define IDC_MAIN_TOOLS 2100
#define ID_TOOL_REFRESH 2101
#define ID_TOOL_PIN 2102
#define ID_TOOL_RECORD 2103
#define ID_TOOL_PALETTE 2105     // the combo box window the tool bar makes carries this id
#define ID_TOOL_SEARCH 2106      // so does the edit box
#define ID_EXPORT_CSV 2111
#define ID_EXPORT_TIFF 2112
#define ID_RECORD_10 2113
#define ID_RECORD_60 2114
#define ID_MENU_NEW 2201
#define ID_MENU_OPEN 2202
#define ID_RECENT_A 2203
#define ID_RECENT_B 2204
#define ID_MENU_EXIT 2205
#define ID_MENU_GRID 2206
#define ID_ZOOM_50 2207
#define ID_ZOOM_100 2208
#define ID_ZOOM_200 2209

// ---- window "controls": the tab control and its pages
#define IDC_KINDS 2300
#define IDC_TEXT_PAGE 2301
#define IDC_CHOICES_PAGE 2302
#define IDC_DATES_PAGE 2303
#define IDC_LISTS_PAGE 2304
#define IDC_GRID_PAGE 2305
#define IDC_PROPERTIES_PAGE 2306
#define IDC_SCROLL_PAGE 2307
#define IDC_ODD_PAGE 2308
#define IDC_WINDOWS_PAGE 2309

#define IDC_SINGLE_LINE 2401
#define IDC_MULTI_LINE 2402
#define IDC_MASKED_DATE 2403
#define IDC_RICH_TEXT 2404
#define IDC_PASSWORD 2405
#define IDC_READ_ONLY 2406
#define IDC_MANUAL_LINK 2407
#define IDC_SERIAL_NUMBER 2408

#define IDC_THREE_STATE 2501
#define IDC_UNIT_GROUP 2502
#define IDC_UNIT_CELSIUS 2503
#define IDC_UNIT_FAHRENHEIT 2504
#define IDC_UNIT_KELVIN 2505
#define IDC_EDITABLE_COMBO 2506
#define IDC_LIST_COMBO 2507
#define IDC_SIMPLE_COMBO 2508
#define IDC_MULTI_LIST 2509
#define IDC_CHECKED_LIST 2510
#define IDC_DOMAIN_UPDOWN 2511
#define IDC_DECIMAL_UPDOWN 2512
#define IDC_TRACK_BAR 2513
#define IDC_PROGRESS_BAR 2514
#define IDC_LOG_VALUES 2515
#define IDC_DOMAIN_SPIN 2521
#define IDC_DECIMAL_SPIN 2522

#define IDC_SHORT_DATE 2601
#define IDC_LONG_DATE 2602
#define IDC_TIME_ONLY 2603
#define IDC_CUSTOM_DATE 2604
#define IDC_OPTIONAL_DATE 2605
#define IDC_CALENDAR 2606

#define IDC_DETAILS_VIEW 2701
#define IDC_ICON_VIEW 2702
#define IDC_VIRTUAL_VIEW 2703
#define IDC_CHECK_TREE 2704

#define IDC_GRID 2801
#define IDC_GRID_EDIT 2802
#define IDC_GRID_COMBO 2803

#define IDC_PROPERTIES 2901

#define IDC_SCROLL_PANEL 3001
#define IDC_SCROLL_BUTTON_FIRST 3001 // scrollButton01 = 3002 ... scrollButton59 = 3060
#define IDC_FAR_BUTTON 3070

#define IDC_OWNER_DRAWN_LIST 3101
#define IDC_PAINTED_BUTTONS 3102
#define IDC_VIRTUAL_BUTTONS 3103
#define IDC_ICON_BUTTON 3104
#define IDC_APPLY_LEFT 3105
#define IDC_APPLY_RIGHT 3106
#define IDC_DISABLED_BUTTON 3107
#define IDC_HIDDEN_BUTTON 3108
#define IDC_MNEMONIC_BUTTON 3109

#define IDC_OPEN_MODELESS 3201
#define IDC_OPEN_MDI 3202
#define IDC_OPEN_MESSAGE_BOX 3203
#define IDC_OPEN_COLOR 3204
#define IDC_OPEN_FONT 3205
#define IDC_CONTEXT_TARGET 3206
#define ID_CONTEXT_COPY 3211
#define ID_CONTEXT_RESET 3212

#define IDC_TOOL_NOTE 3301
#define IDC_TOOL_CLOSE 3302
#define IDC_DOCUMENT_TEXT_1 3401
#define IDC_DOCUMENT_TEXT_2 3402
#define IDC_PROJECT_NAME 3501
