// The fixture's main windows, one per scenario: each is created hidden and shown by the app.
#pragma once
#include "stdafx.h"

CWnd* MakeSettingsWindow(); // "settings": tool bar and buttons that open the Configuration dialog
CWnd* MakeBigWindow();      // "big": the Configuration dialog itself as the main window
CWnd* MakeHugeWindow();     // "huge": long lists, a deep tree, 1,500 buttons
CWnd* MakeControlsWindow(); // "controls": every kind of element, one tab page per family

/// Called once the main window is shown (the settings window's --auto-open starts here).
void OnMainWindowShown(CWnd* main);
