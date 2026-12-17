// The app: options, the event log, --busy, shared window helpers, the accessibility wrappers and
// the fault controls.
#include "fixture.h"
#include "target_state.h"

#include <wx/modalhook.h>
#include <wx/notebook.h>
#include <wx/uilocale.h>
#include <wx/wrapsizer.h>

#include <charconv>
#include <chrono>
#include <cstdio>

Options g_opt;

namespace
{
const auto g_start = std::chrono::steady_clock::now();
}

// ---------------------------------------------------------------------------- log

void Log(const wxString& evt)
{
    if (g_opt.out.empty()) return;
    const long long ms = std::chrono::duration_cast<std::chrono::milliseconds>(std::chrono::steady_clock::now() - g_start).count();
    const std::string line = std::to_string(ms) + " " + evt.utf8_string() + "\r\n";
    for (int attempt = 0; attempt < 20; attempt++)
    {
        HANDLE h = ::CreateFileW(g_opt.out.wc_str(), FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
                                 nullptr, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
        if (h != INVALID_HANDLE_VALUE)
        {
            DWORD written = 0;
            ::WriteFile(h, line.data(), static_cast<DWORD>(line.size()), &written, nullptr);
            ::CloseHandle(h);
            return;
        }
        ::Sleep(10);
    }
}

void Changed(const wxString& id, const wxString& value) { Log("changed " + id + "=" + value); }

wxString Inv(double v)
{
    char buf[64];
    auto r = std::to_chars(buf, buf + sizeof buf, v);
    return wxString::FromAscii(buf, r.ptr - buf);
}

wxString Bool(bool v) { return v ? "True" : "False"; }
wxString TwoDigits(int n) { return Digits(n, 2); }
wxString Digits(int n, int width) { return wxString::Format("%0*d", width, n); }

wxString LogDateTime(const SYSTEMTIME& st)
{
    return wxString::Format("%04d-%02d-%02d %02d:%02d:%02d", st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond);
}

wxString LogDate(const wxDateTime& d)
{
    return wxString::Format("%04d-%02d-%02d", d.GetYear(), static_cast<int>(d.GetMonth()) + 1, d.GetDay());
}

// ---------------------------------------------------------------------------- windows

void ShowFx(wxTopLevelWindow* w)
{
    if (g_opt.noActivate) w->ShowWithoutActivating();
    else w->Show();
}

wxNotebook* NewNotebook(wxWindow* parent, int id, long style)
{
    const char* v = std::getenv("UIAFIXTURE_WX_NATIVE_TABS");
    if (v && *v && *v != '0') style |= wxFULL_REPAINT_ON_RESIZE;
    auto* nb = new wxNotebook();
    nb->SetWindowStyleFlag(style);
    nb->Create(parent, id, wxDefaultPosition, wxDefaultSize, style);
    return nb;
}

namespace
{
class OneShot : public wxTimer
{
public:
    explicit OneShot(std::function<void()> action) : m_action(std::move(action)) {}

    void Notify() override
    {
        Stop();
        auto action = std::move(m_action);
        wxTheApp->CallAfter([this] { delete this; });
        action();
    }

private:
    std::function<void()> m_action;
};
}

void After(int ms, std::function<void()> action)
{
    (new OneShot(std::move(action)))->StartOnce(ms);
}

std::vector<FxDialog*> FxDialog::s_modal;
bool FxDialog::s_closeTop = false;

FxDialog::FxDialog(wxWindow* parent, const wxString& title, const wxSize& client)
    : wxDialog(parent, wxID_ANY, title, wxDefaultPosition, wxDefaultSize, wxDEFAULT_DIALOG_STYLE)
{
    SetClientSize(client);
}

FxDialog::~FxDialog()
{
    std::erase(s_modal, this);
}

bool FxDialog::Show(bool show)
{
    if (show && g_opt.noActivate)
    {
        // What wxDialog::Show does, with SW_SHOWNA instead of SW_SHOW.
        if (IsShown()) return false;
        InitDialog();
        ShowWithoutActivating();
        const wxSize size = GetClientSize();
        ::SendMessage(static_cast<HWND>(GetHWND()), WM_SIZE, SIZE_RESTORED, MAKELPARAM(size.x, size.y));
        return true;
    }
    return wxDialog::Show(show);
}

int FxDialog::ShowModal()
{
    s_modal.push_back(this);
    const int r = wxDialog::ShowModal();
    std::erase(s_modal, this);
    if (s_closeTop && s_modal.empty())
    {
        // The last of the dialogs EndAllModal ended has returned: now the main window may close.
        s_closeTop = false;
        if (wxWindow* top = wxTheApp->GetTopWindow()) top->CallAfter([top] { top->Close(); });
    }
    return r;
}

bool FxDialog::EndAllModal()
{
    if (s_modal.empty()) return false;
    const auto open = s_modal;
    for (auto it = open.rbegin(); it != open.rend(); ++it)
        if ((*it)->IsModal()) (*it)->EndModal(wxID_CANCEL);
    s_closeTop = true;
    return true;
}

// ---------------------------------------------------------------------------- accessibility

namespace
{
// wxWindowAccessible's constructor makes itself the window's accessible object, and the window's
// SetAccessible deletes the one it replaces: the wrapper takes the inner object off the window
// (through the window's own member) before it is set in its place.
struct AccessibleSlot : wxWindowBase
{
    static void Release(wxWindowBase* w, wxAccessible* a)
    {
        constexpr wxAccessible* wxWindowBase::* slot = &AccessibleSlot::m_accessible;
        if (w->*slot == a) w->*slot = nullptr;
    }
};
}

FxAccessible::FxAccessible(wxWindow* win, const wxString& name, bool slow)
    : wxAccessible(win),
      // The window's own accessible object, if wx gives it one (check boxes, radio buttons, check
      // list boxes, grids, data views, rich text): kept, so that only the name changes.
      m_inner(static_cast<wxWindowBase*>(win)->CreateAccessible()),
      m_name(name),
      m_slow(slow)
{
    if (m_inner) AccessibleSlot::Release(win, m_inner);
}

FxAccessible::~FxAccessible() { delete m_inner; }

void FxAccessible::Delay() const
{
    if (m_slow) ::Sleep(g_opt.slowMs);
}

#define FX_FORWARD(call) (m_inner ? m_inner->call : wxACC_NOT_IMPLEMENTED)

wxAccStatus FxAccessible::HitTest(const wxPoint& pt, int* childId, wxAccessible** childObject)
{
    Delay();
    const auto s = FX_FORWARD(HitTest(pt, childId, childObject));
    if (s == wxACC_OK && childObject) *childObject = Self(*childObject);
    return s;
}

wxAccStatus FxAccessible::GetLocation(wxRect& rect, int elementId) { Delay(); return FX_FORWARD(GetLocation(rect, elementId)); }

wxAccStatus FxAccessible::Navigate(wxNavDir navDir, int fromId, int* toId, wxAccessible** toObject)
{
    Delay();
    const auto s = FX_FORWARD(Navigate(navDir, fromId, toId, toObject));
    if (s == wxACC_OK && toObject) *toObject = Self(*toObject);
    return s;
}

wxAccStatus FxAccessible::GetName(int childId, wxString* name)
{
    Delay();
    if (childId == wxACC_SELF && !m_name.empty())
    {
        *name = m_name;
        return wxACC_OK;
    }
    return FX_FORWARD(GetName(childId, name));
}

wxAccStatus FxAccessible::GetChildCount(int* childCount) { Delay(); return FX_FORWARD(GetChildCount(childCount)); }

wxAccStatus FxAccessible::GetChild(int childId, wxAccessible** child)
{
    Delay();
    const auto s = FX_FORWARD(GetChild(childId, child));
    if (s == wxACC_OK && child) *child = Self(*child);
    return s;
}

wxAccStatus FxAccessible::GetParent(wxAccessible** parent) { Delay(); return FX_FORWARD(GetParent(parent)); }
wxAccStatus FxAccessible::DoDefaultAction(int childId) { Delay(); return FX_FORWARD(DoDefaultAction(childId)); }
wxAccStatus FxAccessible::GetDefaultAction(int childId, wxString* actionName) { Delay(); return FX_FORWARD(GetDefaultAction(childId, actionName)); }
wxAccStatus FxAccessible::GetDescription(int childId, wxString* description) { Delay(); return FX_FORWARD(GetDescription(childId, description)); }
wxAccStatus FxAccessible::GetHelpText(int childId, wxString* helpText) { Delay(); return FX_FORWARD(GetHelpText(childId, helpText)); }
wxAccStatus FxAccessible::GetKeyboardShortcut(int childId, wxString* shortcut) { Delay(); return FX_FORWARD(GetKeyboardShortcut(childId, shortcut)); }
wxAccStatus FxAccessible::GetRole(int childId, wxAccRole* role) { Delay(); return FX_FORWARD(GetRole(childId, role)); }
wxAccStatus FxAccessible::GetState(int childId, long* state) { Delay(); return FX_FORWARD(GetState(childId, state)); }
wxAccStatus FxAccessible::GetValue(int childId, wxString* strValue) { Delay(); return FX_FORWARD(GetValue(childId, strValue)); }
wxAccStatus FxAccessible::Select(int childId, wxAccSelectionFlags selectFlags) { Delay(); return FX_FORWARD(Select(childId, selectFlags)); }

wxAccStatus FxAccessible::GetFocus(int* childId, wxAccessible** child)
{
    Delay();
    const auto s = FX_FORWARD(GetFocus(childId, child));
    if (s == wxACC_OK && child) *child = Self(*child);
    return s;
}

wxAccStatus FxAccessible::GetSelections(wxVariant* selections) { Delay(); return FX_FORWARD(GetSelections(selections)); }

#undef FX_FORWARD

// ---------------------------------------------------------------------------- fault controls

namespace
{
// "Frozen label": every read of its accessible name blocks the UI thread for --hang-ms.
class FrozenAccessible : public wxAccessible
{
public:
    using wxAccessible::wxAccessible;

    wxAccStatus GetName(int childId, wxString* name) override
    {
        if (childId != wxACC_SELF) return wxACC_NOT_IMPLEMENTED;
        Log("frozen-name-read");
        ::Sleep(g_opt.hangMs);
        *name = "Frozen label";
        return wxACC_OK;
    }
};

// "Broken label": its accessible name, description and children fail (a COM error, what a
// throwing accessible object gives its caller).
class BrokenAccessible : public wxAccessible
{
public:
    using wxAccessible::wxAccessible;

    wxAccStatus GetName(int, wxString*) override { return wxACC_FAIL; }
    wxAccStatus GetDescription(int, wxString*) override { return wxACC_FAIL; }
    wxAccStatus GetChildCount(int*) override { return wxACC_FAIL; }
    wxAccStatus GetChild(int, wxAccessible**) override { return wxACC_FAIL; }
};

class CyclicAccessible;

// The pane's one accessible child, whose own child is the pane again: an endless tree.
class LoopAccessible : public wxAccessible
{
public:
    explicit LoopAccessible(CyclicAccessible* pane, wxWindow* paneWindow) : wxAccessible(nullptr), m_pane(pane), m_window(paneWindow) {}

    wxAccStatus GetName(int childId, wxString* name) override
    {
        if (childId != wxACC_SELF) return wxACC_FAIL;
        *name = "Loop item";
        return wxACC_OK;
    }
    wxAccStatus GetRole(int, wxAccRole* role) override { *role = wxROLE_SYSTEM_GROUPING; return wxACC_OK; }
    wxAccStatus GetState(int, long* state) override { *state = 0; return wxACC_OK; }
    wxAccStatus GetValue(int, wxString* v) override { v->clear(); return wxACC_OK; }
    wxAccStatus GetDescription(int, wxString* d) override { d->clear(); return wxACC_OK; }
    wxAccStatus GetDefaultAction(int, wxString* a) override { a->clear(); return wxACC_OK; }
    wxAccStatus GetLocation(wxRect& rect, int) override
    {
        rect = m_window->GetScreenRect();
        return wxACC_OK;
    }
    wxAccStatus GetChildCount(int* count) override { *count = 1; return wxACC_OK; }
    wxAccStatus GetChild(int childId, wxAccessible** child) override;
    wxAccStatus GetParent(wxAccessible** parent) override;

private:
    CyclicAccessible* m_pane;
    wxWindow* m_window;
};

class CyclicAccessible : public wxAccessible
{
public:
    explicit CyclicAccessible(wxWindow* win) : wxAccessible(win), m_loop(this, win) {}

    wxAccStatus GetName(int childId, wxString* name) override
    {
        if (childId != wxACC_SELF) return wxACC_NOT_IMPLEMENTED;
        *name = "Cyclic pane";
        return wxACC_OK;
    }
    wxAccStatus GetRole(int childId, wxAccRole* role) override
    {
        if (childId != wxACC_SELF) return wxACC_NOT_IMPLEMENTED;
        *role = wxROLE_SYSTEM_PANE;
        return wxACC_OK;
    }
    wxAccStatus GetChildCount(int* count) override { *count = 1; return wxACC_OK; }
    wxAccStatus GetChild(int childId, wxAccessible** child) override
    {
        *child = childId == wxACC_SELF ? static_cast<wxAccessible*>(this) : &m_loop;
        return wxACC_OK;
    }

private:
    LoopAccessible m_loop;
};

wxAccStatus LoopAccessible::GetChild(int childId, wxAccessible** child)
{
    *child = childId == wxACC_SELF ? static_cast<wxAccessible*>(this) : m_pane;
    return wxACC_OK;
}

wxAccStatus LoopAccessible::GetParent(wxAccessible** parent)
{
    *parent = m_pane;
    return wxACC_OK;
}
}

void AddFaultControls(wxWindow* parent, int top)
{
    int left = 12;
    auto place = [&](wxWindow* c, int width)
    {
        c->SetSize(left, top, width, 24);
        left += width + 8;
    };
    if (g_opt.hangMs > 0)
    {
        auto* l = new wxStaticText(parent, Id::frozenLabel, "Frozen label");
        l->SetAccessible(new FrozenAccessible(l));
        place(l, 100);
    }
    if (g_opt.doThrow)
    {
        auto* l = new wxStaticText(parent, Id::brokenLabel, "Broken label");
        l->SetAccessible(new BrokenAccessible(l));
        place(l, 100);
    }
    if (g_opt.cycle)
    {
        auto* p = new wxPanel(parent, Id::cyclicPane, wxDefaultPosition, wxDefaultSize, wxBORDER_SIMPLE);
        p->SetAccessible(new CyclicAccessible(p));
        place(p, 100);
    }
    if (g_opt.churnMs > 0)
    {
        auto* panel = new wxPanel(parent, Id::churnPanel);
        panel->SetLabel("Churn panel");
        panel->SetSizer(new wxWrapSizer(wxHORIZONTAL));
        place(panel, 300);
        auto* timer = new wxTimer();
        auto n = std::make_shared<int>(0);
        timer->Bind(wxEVT_TIMER, [panel, n](wxTimerEvent&)
        {
            ++*n;
            auto* label = new wxStaticText(panel, wxID_ANY, wxString::Format("Churn %d", *n), wxDefaultPosition, wxSize(70, -1));
            panel->GetSizer()->Add(label);
            while (panel->GetChildren().GetCount() > 30)
            {
                wxWindow* oldest = panel->GetChildren().GetFirst()->GetData();
                panel->GetSizer()->Detach(oldest);
                oldest->Destroy();
            }
            panel->Layout();
        });
        panel->Bind(wxEVT_DESTROY, [timer, panel](wxWindowDestroyEvent& e)
        {
            if (e.GetEventObject() == panel)
            {
                timer->Stop();
                delete timer;
            }
            e.Skip();
        });
        timer->Start(g_opt.churnMs);
    }
}

// ---------------------------------------------------------------------------- date/time pickers

SYSTEMTIME MakeSystemTime(int y, int mo, int d, int h, int mi, int s)
{
    SYSTEMTIME st{};
    st.wYear = static_cast<WORD>(y);
    st.wMonth = static_cast<WORD>(mo);
    st.wDay = static_cast<WORD>(d);
    st.wHour = static_cast<WORD>(h);
    st.wMinute = static_cast<WORD>(mi);
    st.wSecond = static_cast<WORD>(s);
    const wxDateTime dt(st.wDay, static_cast<wxDateTime::Month>(mo - 1), y, h, mi, s);
    st.wDayOfWeek = static_cast<WORD>(dt.GetWeekDay());
    return st;
}

SYSTEMTIME NowSystemTime(int addSeconds)
{
    wxDateTime now = wxDateTime::Now();
    now.SetMillisecond(0);
    now += wxTimeSpan::Seconds(addSeconds);
    return MakeSystemTime(now.GetYear(), static_cast<int>(now.GetMonth()) + 1, now.GetDay(), now.GetHour(), now.GetMinute(), now.GetSecond());
}

template <class Base>
DateTimePickerT<Base>::DateTimePickerT(wxWindow* parent, int id, const wxPoint& pos, const wxSize& size, long style,
                                       const wchar_t* format, long extraMswStyle)
    : m_extra(extraMswStyle)
{
    Base::Create(parent, id, wxDefaultDateTime, pos, size, style);
    if (format) SetFormat(format);
}

template <class Base> void DateTimePickerT<Base>::SetFormat(const wchar_t* format)
{
    ::SendMessage(static_cast<HWND>(this->GetHWND()), DTM_SETFORMATW, 0, reinterpret_cast<LPARAM>(format));
}

template <class Base> void DateTimePickerT<Base>::SetSystemTime(const SYSTEMTIME* st)
{
    ::SendMessage(static_cast<HWND>(this->GetHWND()), DTM_SETSYSTEMTIME, st ? GDT_VALID : GDT_NONE, reinterpret_cast<LPARAM>(st));
}

template <class Base> bool DateTimePickerT<Base>::GetSystemTime(SYSTEMTIME& st) const
{
    return ::SendMessage(static_cast<HWND>(this->GetHWND()), DTM_GETSYSTEMTIME, 0, reinterpret_cast<LPARAM>(&st)) == GDT_VALID;
}

template <class Base> wxString DateTimePickerT<Base>::LogValue() const
{
    SYSTEMTIME st;
    return GetSystemTime(st) ? LogDateTime(st) : wxString("unchecked");
}

template <class Base> WXDWORD DateTimePickerT<Base>::MSWGetStyle(long style, WXDWORD* exstyle) const
{
    return Base::MSWGetStyle(style, exstyle) | m_extra;
}

template <class Base> bool DateTimePickerT<Base>::MSWOnNotify(int idCtrl, WXLPARAM lParam, WXLPARAM* result)
{
    const auto* hdr = reinterpret_cast<const NMHDR*>(lParam);
    const bool processed = Base::MSWOnNotify(idCtrl, lParam, result);
    if (hdr->code == DTN_DATETIMECHANGE && onChange) onChange();
    return processed;
}

template class DateTimePickerT<wxDatePickerCtrl>;
template class DateTimePickerT<wxTimePickerCtrl>;

// ---------------------------------------------------------------------------- the app

namespace
{
// --busy W/P: the UI thread sleeps W ms every P ms, also inside modal loops (a live picture
// painted on the UI thread).
class BusyTimer : public wxTimer
{
public:
    void Notify() override { ::Sleep(g_opt.busyWorkMs); }
};

// wx's own messages (asserts, logged errors) go to the event log instead of message boxes, which
// would take the foreground.
class LogTarget : public wxLog
{
protected:
    void DoLogTextAtLevel(wxLogLevel level, const wxString& msg) override
    {
        if (level <= wxLOG_Warning) Log("wx-log " + msg);
    }
};

void AssertHandler(const wxString& file, int line, const wxString& func, const wxString& cond, const wxString& msg)
{
    Log(wxString::Format("wx-assert %s(%d) %s: %s %s", file, line, func, cond, msg));
}

bool ParseInt(const wxString& s, int& v)
{
    long l;
    if (!s.ToLong(&l)) return false;
    v = static_cast<int>(l);
    return true;
}

bool Parse(const wxArrayString& argv, Options& o, wxString& error)
{
    const int argc = static_cast<int>(argv.size());
    int i = 1;
    if (argc > 1 && !wxString(argv[1]).StartsWith("--")) o.scenario = argv[i++];
    for (; i < argc; i++)
    {
        const wxString a = argv[i];
        auto next = [&](wxString& v) -> bool
        {
            if (i + 1 >= argc) { error = "missing value after " + a; return false; }
            v = argv[++i];
            return true;
        };
        auto nextInt = [&](int& v) -> bool
        {
            wxString s;
            if (!next(s)) return false;
            if (!ParseInt(s, v)) { error = "not a number after " + a; return false; }
            return true;
        };
        int taken = 0;
        const std::string narrowNext = i + 1 < argc ? std::string(argv[i + 1].ToStdString()) : std::string();
        if (TargetState_Take(a.ToStdString(), i + 1 < argc ? narrowNext.c_str() : nullptr, taken)) i += taken;
        else if (a == "--out") { if (!next(o.out)) return false; }
        else if (a == "--tabs") { if (!nextInt(o.tabs)) return false; }
        else if (a == "--per-tab") { if (!nextInt(o.perTab)) return false; }
        else if (a == "--auto-open") { if (!nextInt(o.autoOpenMs)) return false; }
        else if (a == "--slow-ms") { if (!nextInt(o.slowMs)) return false; }
        else if (a == "--hang-ms") { if (!nextInt(o.hangMs)) return false; }
        else if (a == "--throw") o.doThrow = true;
        else if (a == "--cycle") o.cycle = true;
        else if (a == "--churn-ms") { if (!nextInt(o.churnMs)) return false; }
        else if (a == "--items") { if (!nextInt(o.items)) return false; }
        else if (a == "--no-activate") o.noActivate = true;
        else if (a == "--busy")
        {
            wxString v;
            if (!next(v)) return false;
            if (!ParseInt(v.BeforeFirst('/'), o.busyWorkMs) || !ParseInt(v.AfterFirst('/'), o.busyPeriodMs))
            {
                error = "--busy needs W/P";
                return false;
            }
        }
        else
        {
            error = "unknown option " + a;
            return false;
        }
    }
    return true;
}

void PrintIds(const wxString& file);

class App : public wxApp
{
public:
    bool OnInit() override
    {
        // Not wxApp::OnInit: it would parse the command line as its own.
        const wxArrayString args = argv.GetArguments();
        if (args.size() == 3 && args[1] == "--print-ids")
        {
            PrintIds(args[2]);
            return false;
        }
        wxString error;
        if (!Parse(args, g_opt, error))
        {
            std::fwprintf(stderr, L"%ls\n", error.wc_str());
            return false;
        }
        TargetState_Install();
        wxSetAssertHandler(AssertHandler);
        delete wxLog::SetActiveTarget(new LogTarget);
        wxUILocale::UseDefault();

        wxFrame* main = nullptr;
        if (g_opt.scenario == "settings") main = CreateSettingsFrame();
        else if (g_opt.scenario == "big") main = CreateBigFrame();
        else if (g_opt.scenario == "huge") main = CreateHugeFrame();
        else if (g_opt.scenario == "controls") main = CreateControlsFrame();
        else
        {
            std::fwprintf(stderr, L"unknown scenario %ls\n", g_opt.scenario.wc_str());
            return false;
        }
        SetTopWindow(main);
        // Closing the main window (WM_CLOSE) ends an open menu and a modal dialog of ours, then
        // closes once that dialog's loop has returned (wx refuses to close a window while a modal
        // dialog is open).
        main->Bind(wxEVT_CLOSE_WINDOW, [main](wxCloseEvent& e)
        {
            // An open popup or menu bar menu runs a modal menu loop that a window in the
            // background never leaves by itself: end it first.
            ::EndMenu();
            if (FxDialog::EndAllModal())
            {
                e.Veto();
                return;
            }
            e.Skip();
        });
        if (g_opt.busyPeriodMs > 0 && g_opt.busyWorkMs > 0)
        {
            m_busy = std::make_unique<BusyTimer>();
            m_busy->Start(g_opt.busyPeriodMs);
        }
        Log(wxString::Format("started %s %s pid=%lu", g_opt.scenario, FrameworkKey(), ::GetCurrentProcessId()));
        ShowFx(main);
        Log("shown " + main->GetTitle());
        return true;
    }

    int OnExit() override
    {
        m_busy.reset();
        Log("exited");
        return wxApp::OnExit();
    }

private:
    std::unique_ptr<BusyTimer> m_busy;
};

// The contract's automation ids and this fixture's numbers, as fixture.json's "ids" map, written
// to a file (a GUI program has no console).
void PrintIds(const wxString& file)
{
    std::vector<std::pair<std::string, int>> ids = {
        {"mainToolbar", Id::mainToolbar}, {"configButton", Id::configButton}, {"openSettings", Id::openSettings},
        {"openSettingsLater", Id::openSettingsLater}, {"freezeButton", Id::freezeButton}, {"statusLabel", Id::statusLabel},
        {"frozenLabel", Id::frozenLabel}, {"brokenLabel", Id::brokenLabel}, {"cyclicPane", Id::cyclicPane}, {"churnPanel", Id::churnPanel},
        {"settingsTabs", Id::settingsTabs}, {"timerTitle", Id::timerTitle}, {"timerEvents", Id::timerEvents}, {"addEvent", Id::addEvent},
        {"removeEvent", Id::removeEvent}, {"removeAllEvents", Id::removeAllEvents}, {"okButton", Id::okButton}, {"cancelButton", Id::cancelButton},
    };
    for (int p = 0; p < 20; p++)
    {
        ids.emplace_back("page" + TwoDigits(p).utf8_string(), Id::Page(p));
        for (int r = 0; r < 12; r++)
        {
            const std::string row = "p" + TwoDigits(p).utf8_string() + "r" + TwoDigits(r).utf8_string();
            ids.emplace_back(row + "label", Id::RowLabel(p, r));
            ids.emplace_back(row + "control", Id::RowControl(p, r));
        }
    }
    const std::vector<std::pair<std::string, int>> more = {
        {"eventCombo", Id::eventCombo}, {"startPicker", Id::startPicker}, {"endPicker", Id::endPicker}, {"durationCheck", Id::durationCheck},
        {"durationValue", Id::durationValue}, {"durationUnit", Id::durationUnit}, {"repeatCheck", Id::repeatCheck}, {"repeatValue", Id::repeatValue},
        {"repeatUnit", Id::repeatUnit}, {"timerOk", Id::timerOk}, {"timerCancel", Id::timerCancel},
        {"hugeList", Id::hugeList}, {"hugeView", Id::hugeView}, {"deepTree", Id::deepTree}, {"buttonPanel", Id::buttonPanel},
    };
    ids.insert(ids.end(), more.begin(), more.end());
    for (int b = 1; b <= 1500; b++) ids.emplace_back("button" + Digits(b, 4).utf8_string(), Id::HugeButton(b));
    const std::vector<std::pair<std::string, int>> controls = {
        {"lastButton", Id::lastButton},
        {"kinds", Id::kinds}, {"textPage", Id::textPage}, {"choicesPage", Id::choicesPage}, {"datesPage", Id::datesPage},
        {"listsPage", Id::listsPage}, {"gridPage", Id::gridPage}, {"propertiesPage", Id::propertiesPage}, {"scrollPage", Id::scrollPage},
        {"oddPage", Id::oddPage}, {"windowsPage", Id::windowsPage},
        {"menuNew", Id::menuNew}, {"menuOpen", Id::menuOpen}, {"menuRecent", Id::menuRecent}, {"recentA", Id::recentA},
        {"recentB", Id::recentB}, {"menuExit", Id::menuExit}, {"menuGrid", Id::menuGrid}, {"menuZoom", Id::menuZoom},
        {"projectName", Id::projectName}, {"projectOk", Id::projectOk}, {"projectCancel", Id::projectCancel},
        {"mainTools", Id::mainTools}, {"toolRefresh", Id::toolRefresh}, {"toolPin", Id::toolPin}, {"toolExport", Id::toolExport},
        {"exportCsv", Id::exportCsv}, {"exportTiff", Id::exportTiff}, {"toolRecord", Id::toolRecord}, {"record10", Id::record10},
        {"record60", Id::record60}, {"toolPalette", Id::toolPalette}, {"toolSearch", Id::toolSearch},
        {"statusBar", Id::statusBar}, {"statusProgress", Id::statusProgress},
        {"singleLine", Id::singleLine}, {"multiLine", Id::multiLine}, {"maskedDate", Id::maskedDate}, {"richText", Id::richText},
        {"password", Id::password}, {"readOnly", Id::readOnly}, {"manualLink", Id::manualLink}, {"serialNumber", Id::serialNumber},
        {"threeState", Id::threeState}, {"unitGroup", Id::unitGroup}, {"unitCelsius", Id::unitCelsius}, {"unitFahrenheit", Id::unitFahrenheit},
        {"unitKelvin", Id::unitKelvin}, {"editableCombo", Id::editableCombo}, {"listCombo", Id::listCombo}, {"simpleCombo", Id::simpleCombo},
        {"multiList", Id::multiList}, {"checkedList", Id::checkedList}, {"domainUpDown", Id::domainUpDown}, {"decimalUpDown", Id::decimalUpDown},
        {"trackBar", Id::trackBar}, {"progressBar", Id::progressBar}, {"logValues", Id::logValues},
        {"shortDate", Id::shortDate}, {"longDate", Id::longDate}, {"timeOnly", Id::timeOnly}, {"customDate", Id::customDate},
        {"optionalDate", Id::optionalDate}, {"calendar", Id::calendar},
        {"detailsView", Id::detailsView}, {"iconView", Id::iconView}, {"virtualView", Id::virtualView}, {"checkTree", Id::checkTree},
        {"grid", Id::grid}, {"properties", Id::properties}, {"scrollPanel", Id::scrollPanel},
    };
    ids.insert(ids.end(), controls.begin(), controls.end());
    for (int n = 1; n <= 59; n++) ids.emplace_back("scrollButton" + TwoDigits(n).utf8_string(), Id::ScrollButton(n));
    const std::vector<std::pair<std::string, int>> rest = {
        {"farButton", Id::farButton},
        {"ownerDrawnList", Id::ownerDrawnList}, {"paintedButtons", Id::paintedButtons}, {"virtualButtons", Id::virtualButtons},
        {"iconButton", Id::iconButton}, {"applyLeft", Id::applyLeft}, {"applyRight", Id::applyRight}, {"disabledButton", Id::disabledButton},
        {"hiddenButton", Id::hiddenButton}, {"mnemonicButton", Id::mnemonicButton},
        {"openModeless", Id::openModeless}, {"openMdi", Id::openMdi}, {"openMessageBox", Id::openMessageBox}, {"openColor", Id::openColor},
        {"openFont", Id::openFont}, {"contextTarget", Id::contextTarget}, {"contextCopy", Id::contextCopy}, {"contextReset", Id::contextReset},
        {"toolNote", Id::toolNote}, {"toolClose", Id::toolClose}, {"documentText1", Id::documentText1}, {"documentText2", Id::documentText2},
    };
    ids.insert(ids.end(), rest.begin(), rest.end());
    std::string json = "{";
    for (size_t i = 0; i < ids.size(); i++)
        json += (i ? ", " : "") + std::string("\"") + ids[i].first + "\": \"" + std::to_string(ids[i].second) + "\"";
    json += "}\n";
    if (FILE* f = _wfopen(file.wc_str(), L"wb"))
    {
        std::fputs(json.c_str(), f);
        std::fclose(f);
    }
}
}

wxIMPLEMENT_APP(App);
