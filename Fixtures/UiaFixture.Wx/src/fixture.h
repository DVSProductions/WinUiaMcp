// The wxWidgets fixture app of the WinUiaMcp scenario suite (see Fixtures/CONTRACT.md).
#pragma once

#include <wx/wx.h>
#include <wx/access.h>
#include <wx/datectrl.h>
#include <wx/timectrl.h>
#include <commctrl.h>
#include <functional>
#include <string>
#include <vector>

#include "ids.h"

// ---------------------------------------------------------------------------- options and log

struct Options
{
    wxString scenario = "settings";
    wxString out;
    int tabs = 20;
    int perTab = 12;
    int autoOpenMs = -1;
    int busyWorkMs = 0;
    int busyPeriodMs = 0;
    int slowMs = 0;
    int hangMs = 0;
    bool doThrow = false;
    bool cycle = false;
    int churnMs = 0;
    int items = 10000;
    bool noActivate = false;
};

extern Options g_opt;

// The framework key, the matrix column.
inline const char* FrameworkKey() { return "wxwidgets"; }

// Appends "<ms since start> <event>" to the --out file (UTF-8, retried on a sharing error).
void Log(const wxString& evt);
// Logs "changed <id>=<value>".
void Changed(const wxString& id, const wxString& value);

// Culture-invariant formatting for the log.
wxString Inv(double v);
wxString Bool(bool v);
wxString TwoDigits(int n);
wxString Digits(int n, int width);
wxString LogDateTime(const SYSTEMTIME& st); // yyyy-MM-dd HH:mm:ss
wxString LogDate(const wxDateTime& d);      // yyyy-MM-dd

// ---------------------------------------------------------------------------- windows

// Shows a top-level window, without activating it under --no-activate.
void ShowFx(wxTopLevelWindow* w);

// A wxNotebook: wx's own tab control class (_wx_SysTabCtl32, a SysTabControl32 without
// CS_HREDRAW/CS_VREDRAW), or with UIAFIXTURE_WX_NATIVE_TABS=1 in the environment the native class
// itself (wxFULL_REPAINT_ON_RESIZE, set before Create, which reads it before it stores the
// style): a diagnostic switch for a server that knows only the latter.
class wxNotebook;
wxNotebook* NewNotebook(wxWindow* parent, int id, long style);

// Runs an action once after ms, from the message loop (a one-shot timer).
void After(int ms, std::function<void()> action);

// A dialog that, under --no-activate, shows without taking the foreground, also when modal.
// Every modal one is tracked, so the main window can end them when it is closed.
class FxDialog : public wxDialog
{
public:
    FxDialog(wxWindow* parent, const wxString& title, const wxSize& client);
    ~FxDialog() override;

    bool Show(bool show = true) override;
    int ShowModal() override;

    // Ends every modal dialog of ours (WM_CLOSE on the main window); true if there was one, and the
    // main window is then closed once the last of them has returned from ShowModal.
    static bool EndAllModal();

private:
    static std::vector<FxDialog*> s_modal;
    static bool s_closeTop;
};

// ---------------------------------------------------------------------------- accessibility

// Wraps a window's own accessible object (wx's, or none: then Windows' standard one answers):
// gives it an accessible name, and under --slow-ms answers every call that late.
class FxAccessible : public wxAccessible
{
public:
    FxAccessible(wxWindow* win, const wxString& name, bool slow);
    ~FxAccessible() override;

    wxAccStatus HitTest(const wxPoint& pt, int* childId, wxAccessible** childObject) override;
    wxAccStatus GetLocation(wxRect& rect, int elementId) override;
    wxAccStatus Navigate(wxNavDir navDir, int fromId, int* toId, wxAccessible** toObject) override;
    wxAccStatus GetName(int childId, wxString* name) override;
    wxAccStatus GetChildCount(int* childCount) override;
    wxAccStatus GetChild(int childId, wxAccessible** child) override;
    wxAccStatus GetParent(wxAccessible** parent) override;
    wxAccStatus DoDefaultAction(int childId) override;
    wxAccStatus GetDefaultAction(int childId, wxString* actionName) override;
    wxAccStatus GetDescription(int childId, wxString* description) override;
    wxAccStatus GetHelpText(int childId, wxString* helpText) override;
    wxAccStatus GetKeyboardShortcut(int childId, wxString* shortcut) override;
    wxAccStatus GetRole(int childId, wxAccRole* role) override;
    wxAccStatus GetState(int childId, long* state) override;
    wxAccStatus GetValue(int childId, wxString* strValue) override;
    wxAccStatus Select(int childId, wxAccSelectionFlags selectFlags) override;
    wxAccStatus GetFocus(int* childId, wxAccessible** child) override;
    wxAccStatus GetSelections(wxVariant* selections) override;

private:
    void Delay() const;
    wxAccessible* Self(wxAccessible* a) { return a == m_inner ? this : a; }

    wxAccessible* m_inner;
    wxString m_name;
    bool m_slow;
};

// Sets the accessible name of a control (empty: none of its own), the way wx does it: an
// accessible object. Under --slow-ms it is set on every fixture label, button and check box.
template <class T> T* Named(T* w, const wxString& name)
{
    if (!name.empty() || g_opt.slowMs > 0) w->SetAccessible(new FxAccessible(w, name, g_opt.slowMs > 0));
    return w;
}
// A fixture label, button or check box: slow under --slow-ms, otherwise untouched.
template <class T> T* Fx(T* w) { return Named(w, wxString()); }

// Adds the controls of the fault options in a row at (12, top) of parent.
void AddFaultControls(wxWindow* parent, int top);

// ---------------------------------------------------------------------------- date/time pickers

// A native date/time picker (SysDateTimePick32) with a custom format, set and read with its own
// messages (wx's value keeps only the date), reporting every change of date or time.
template <class Base> class DateTimePickerT : public Base
{
public:
    DateTimePickerT(wxWindow* parent, int id, const wxPoint& pos, const wxSize& size, long style,
                    const wchar_t* format, long extraMswStyle = 0);

    void SetFormat(const wchar_t* format);
    void SetSystemTime(const SYSTEMTIME* st); // null: unticked (a picker with a check box)
    bool GetSystemTime(SYSTEMTIME& st) const; // false: unticked
    wxString LogValue() const;                // yyyy-MM-dd HH:mm:ss, or "unchecked"

    std::function<void()> onChange;

protected:
    WXDWORD MSWGetStyle(long style, WXDWORD* exstyle) const override;
    bool MSWOnNotify(int idCtrl, WXLPARAM lParam, WXLPARAM* result) override;

private:
    long m_extra;
};

using DateTimePicker = DateTimePickerT<wxDatePickerCtrl>;
using TimePicker = DateTimePickerT<wxTimePickerCtrl>;

SYSTEMTIME MakeSystemTime(int y, int mo, int d, int h, int mi, int s);
SYSTEMTIME NowSystemTime(int addSeconds = 0);

// ---------------------------------------------------------------------------- the windows

wxFrame* CreateSettingsFrame();
wxFrame* CreateBigFrame();
wxFrame* CreateHugeFrame();
wxFrame* CreateControlsFrame();

// The Configuration dialog's content, on a dialog or (scenario "big") on a frame's panel.
class SettingsContent;
