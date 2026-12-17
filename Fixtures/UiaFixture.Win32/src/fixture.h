// The native Win32 fixture app of the WinUiaMcp scenario suite: plain Windows API and common
// controls v6, no framework, so that Windows' own UI Automation proxies serve every control.
// See Fixtures/CONTRACT.md for what every window holds.
#pragma once

#ifndef UNICODE
#define UNICODE
#endif
#ifndef _UNICODE
#define _UNICODE
#endif
#ifndef NOMINMAX
#define NOMINMAX
#endif

#include <windows.h>
#include <windowsx.h>
#include <commctrl.h>
#include <commdlg.h>
#include <richedit.h>
#include <oleacc.h>
#include <uxtheme.h>

#include <algorithm>
#include <functional>
#include <map>
#include <string>
#include <vector>

// ---------------------------------------------------------------- options and log

struct Options
{
    std::wstring scenario = L"settings";
    std::wstring out;
    int tabs = 20;
    int perTab = 12;
    int autoOpenMs = -1;
    int busyWorkMs = 0;
    int busyPeriodMs = 0;
    int slowMs = 0;
    int hangMs = 0;
    bool throwing = false;
    bool cycle = false;
    int churnMs = 0;
    int items = 10000;
    bool noActivate = false;
};

extern Options g_opt;
extern HINSTANCE g_inst;
extern HFONT g_font;
extern HFONT g_boldFont;

/// The framework key: the matrix column and the end of every main window's title.
constexpr const wchar_t* kKey = L"win32-native";

/// Appends "<ms since start> <event>" to the --out file (UTF-8; open, append, close per line).
void Log(const std::wstring& evt);
/// "changed <id>=<value>", the line the scenarios wait for.
void Changed(const std::wstring& id, const std::wstring& value);

std::wstring Num(long long n);
std::wstring Pad(int n, int width);
std::wstring FormatDateTime(const SYSTEMTIME& st);  // yyyy-MM-dd HH:mm:ss
std::wstring FormatDate(const SYSTEMTIME& st);      // yyyy-MM-dd

// ---------------------------------------------------------------- layout and controls

/// Pixels at 96 dpi, scaled to the system dpi.
int S(int px);

/// A child control with the app's font; x, y, w, h are 96-dpi pixels.
HWND Make(HWND parent, const wchar_t* cls, const wchar_t* text, DWORD style, int x, int y, int w, int h, int id, DWORD exStyle = 0);
/// A static label (control id -1, as Win32 labels have).
HWND MakeLabel(HWND parent, const wchar_t* text, int x, int y, int w, int h = 20);
std::wstring TextOf(HWND h);
/// Sets the element's accessible name by Dynamic Annotation (IAccPropServices, PROPID_ACC_NAME):
/// what Win32 offers where the contract names a control otherwise than its label or text.
void SetAccName(HWND h, const std::wstring& name);
void SetFontAll(HWND parent);

/// An empty dialog (class #32770) from an in-memory template; its controls are added in
/// WM_INITDIALOG. A top-level one is created hidden: RunModal or ShowWindow shows it.
HWND CreateEmptyDialog(HWND parent, DWORD style, DWORD exStyle, const wchar_t* title, DLGPROC proc, LPARAM param,
                       const wchar_t* windowClass = nullptr);
/// Sizes a top-level window so that its client area is w x h (96-dpi pixels), at x, y.
void PlaceClient(HWND h, int x, int y, int w, int h2);
/// Centers a top-level window over its owner, without activating it.
void CenterOver(HWND h, HWND owner);

/// Shows a top-level window: without activation under --no-activate.
void ShowTop(HWND h);

/// Runs a modal loop for <dlg> (created hidden, owned by <owner>): the owner is disabled, the dialog
/// is shown (without activation under --no-activate), and the loop runs until EndModal.
INT_PTR RunModal(HWND owner, HWND dlg);
void EndModal(HWND dlg, INT_PTR result);
bool IsModalRunning();

/// Dispatches one message: IsDialogMessage for dialog windows, else Translate and Dispatch.
void DispatchOne(MSG& msg);

/// Runs <fn> once after <ms> from the message loop (a thread timer, so also inside modal loops).
void After(int ms, std::function<void()> fn);

/// Window classes of the app.
constexpr const wchar_t* kMainClass = L"UiaFixtureWindow";
constexpr const wchar_t* kPaneClass = L"UiaFixturePane";
constexpr const wchar_t* kScrollClass = L"UiaFixtureScrollPanel";
/// A tab page: a dialog (DefDlgProc) of a class of its own. UI Automation leaves a child dialog of
/// the class #32770 out of its control view and lifts its controls into the tab; a page of this
/// class is a Pane with the page's name, as the contract has it.
constexpr const wchar_t* kPageClass = L"UiaFixturePage";
void RegisterClasses();

/// A window of class kMainClass or kPaneClass runs this handler (set before CreateWindowEx returns).
using Handler = std::function<LRESULT(HWND, UINT, WPARAM, LPARAM, bool& handled)>;
HWND CreateHandled(const wchar_t* cls, DWORD exStyle, const wchar_t* title, DWORD style, int x, int y, int w, int h,
                   HWND parent, HMENU menuOrId, Handler handler);

/// A scrolling panel (kScrollClass): its children are laid out by the caller over a content
/// height; WM_COMMAND and WM_NOTIFY go to its parent.
HWND MakeScrollPanel(HWND parent, int x, int y, int w, int h, int id);
void SetScrollContent(HWND panel, int contentHeight);
/// Called with the new position whenever the panel scrolls (optional).
void OnPanelScroll(HWND panel, std::function<void(int)> fn);

// ---------------------------------------------------------------- windows

HWND CreateSettingsMain();
HWND CreateBigWindow();
HWND CreateHugeWindow();
HWND CreateControlsWindow();
/// The fault controls of the options (--hang-ms, --throw, --cycle, --churn-ms) in a row at <top>.
void AddFaultControls(HWND parent, int top);

// ---------------------------------------------------------------- accessibility (access.cpp)

/// A static label "Frozen label" whose accessible name blocks the UI thread --hang-ms ms.
HWND MakeFrozenLabel(HWND parent, int x, int y, int w, int h, int id);
/// A static label "Broken label" whose accessible name and children fail.
HWND MakeBrokenLabel(HWND parent, int x, int y, int w, int h, int id);
/// A pane "Cyclic pane" whose accessible child has the pane as its child.
HWND MakeCyclicPane(HWND parent, int x, int y, int w, int h, int id);
/// A pane whose accessible object reports three pressable children "Virtual 1..3".
HWND MakeVirtualButtons(HWND parent, int x, int y, int w, int h, int id, const std::wstring& name);
/// --slow-ms: the label, button or check box answers every accessibility call late.
void MakeSlow(HWND h);
/// Paints three raised boxes with the given labels over the window's client area (WM_PAINT).
void PaintThirds(HWND h, const wchar_t* const labels[3]);
