// The "settings" and "big" scenarios: a main window whose tool bar and buttons open a settings dialog of the kind
// line-of-business apps have (the "Configuration" dialog, modal, owned), its pages of labelled controls, the "Trig.
// Recording / Snapshots" page and the nested "New timer event" dialog.
#include "fixture.h"

#include <cwchar>

namespace
{
// Control ids (Win32 controls show them to UI Automation as their automation id; fixture.json maps
// the contract's ids to these).
enum : int
{
    IdMainToolbar = 100,
    IdConfigButton = 101,
    IdOpenSettings = 102,
    IdOpenSettingsLater = 103,
    IdFreezeButton = 104,
    IdStatusLabel = 105,

    IdSettingsTabs = 200,
    IdTimerTitle = 210,
    IdTimerEvents = 211,
    IdAddEvent = 212,
    IdRemoveEvent = 213,
    IdRemoveAllEvents = 214,
    IdPageFirst = 300,  // page00 = 300, page01 = 301, ...

    IdEventCombo = 401,
    IdStartPicker = 402,
    IdEndPicker = 403,
    IdDurationCheck = 404,
    IdDurationValue = 405,
    IdDurationUnit = 406,
    IdRepeatCheck = 407,
    IdRepeatValue = 408,
    IdRepeatUnit = 409,
    IdDurationSpin = 411,
    IdRepeatSpin = 412,

    IdRowFirst = 10000,   // row r of page p: label 10000 + p*200 + r*2, control one more
    IdSpinFirst = 50000,  // the up-down of a spin box row: 50000 + p*100 + r
};

int RowLabelId(int p, int r) { return p < 100 && r < 100 ? IdRowFirst + p * 200 + r * 2 : -1; }
int RowControlId(int p, int r) { return p < 100 && r < 100 ? IdRowFirst + p * 200 + r * 2 + 1 : -1; }
int RowSpinId(int p, int r) { return p < 100 && r < 100 ? IdSpinFirst + p * 100 + r : -1; }

const wchar_t* const kPageNames[] = {L"General", L"Measure Area", L"Temperature Profile", L"Alarms", L"Process Interface",
                                     L"Snapshots", L"Text Export", L"Recording", L"Layout", L"Extended"};
constexpr const wchar_t* kTimerPageName = L"Trig. Recording / Snapshots";
constexpr const wchar_t* kDateFormat = L"dd'.'MM'.'yyyy HH':'mm':'ss";

/// A spin box: an edit (ES_NUMBER) with an up-down control as its buddy. Returns the edit.
HWND MakeSpin(HWND parent, int x, int y, int w, int id, int spinId, int lo, int hi, int value)
{
    HWND edit = Make(parent, WC_EDITW, L"", WS_VISIBLE | WS_TABSTOP | ES_NUMBER | ES_AUTOHSCROLL, x, y, w, 23, id, WS_EX_CLIENTEDGE);
    HWND spin = Make(parent, UPDOWN_CLASSW, L"",
                     WS_VISIBLE | UDS_SETBUDDYINT | UDS_ALIGNRIGHT | UDS_ARROWKEYS | UDS_NOTHOUSANDS | UDS_HOTTRACK, 0, 0, 0, 0,
                     spinId);
    SendMessageW(spin, UDM_SETBUDDY, reinterpret_cast<WPARAM>(edit), 0);
    SendMessageW(spin, UDM_SETRANGE32, static_cast<WPARAM>(lo), static_cast<LPARAM>(hi));
    SendMessageW(spin, UDM_SETPOS32, 0, value);
    return edit;
}

HWND MakeList(HWND parent, int x, int y, int w, int id, std::initializer_list<const wchar_t*> items, int selected)
{
    HWND c = Make(parent, WC_COMBOBOXW, L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | CBS_DROPDOWNLIST, x, y, w, 200, id);
    for (auto* i : items) SendMessageW(c, CB_ADDSTRING, 0, reinterpret_cast<LPARAM>(i));
    SendMessageW(c, CB_SETCURSEL, static_cast<WPARAM>(selected), 0);
    return c;
}

HWND MakePicker(HWND parent, int x, int y, int w, int id, const SYSTEMTIME& value)
{
    HWND p = Make(parent, DATETIMEPICK_CLASSW, L"", WS_VISIBLE | WS_TABSTOP | DTS_SHORTDATEFORMAT, x, y, w, 23, id);
    SendMessageW(p, DTM_SETFORMATW, 0, reinterpret_cast<LPARAM>(kDateFormat));
    SendMessageW(p, DTM_SETSYSTEMTIME, GDT_VALID, reinterpret_cast<LPARAM>(&value));
    return p;
}

std::wstring ComboText(HWND c)
{
    const LRESULT i = SendMessageW(c, CB_GETCURSEL, 0, 0);
    if (i < 0) return L"";
    const LRESULT n = SendMessageW(c, CB_GETLBTEXTLEN, static_cast<WPARAM>(i), 0);
    std::wstring s(static_cast<size_t>(n > 0 ? n : 0) + 1, L'\0');
    SendMessageW(c, CB_GETLBTEXT, static_cast<WPARAM>(i), reinterpret_cast<LPARAM>(s.data()));
    s.resize(wcslen(s.c_str()));
    return s;
}

SYSTEMTIME PickerValue(HWND p)
{
    SYSTEMTIME st{};
    SendMessageW(p, DTM_GETSYSTEMTIME, 0, reinterpret_cast<LPARAM>(&st));
    return st;
}

long long Seconds(const SYSTEMTIME& st)
{
    FILETIME ft;
    SystemTimeToFileTime(&st, &ft);
    ULARGE_INTEGER u{ft.dwLowDateTime, ft.dwHighDateTime};
    return static_cast<long long>(u.QuadPart / 10000000ULL);
}

SYSTEMTIME NowPlus(int seconds)
{
    SYSTEMTIME st;
    GetLocalTime(&st);
    st.wMilliseconds = 0;
    FILETIME ft;
    SystemTimeToFileTime(&st, &ft);
    ULARGE_INTEGER u{ft.dwLowDateTime, ft.dwHighDateTime};
    u.QuadPart += static_cast<ULONGLONG>(seconds) * 10000000ULL;
    ft.dwLowDateTime = u.LowPart;
    ft.dwHighDateTime = u.HighPart;
    FileTimeToSystemTime(&ft, &st);
    return st;
}

// ================================================================ the "New timer event" dialog

struct TimerDialog
{
    HWND hwnd = nullptr;
    HWND event = nullptr, start = nullptr, end = nullptr, durationOn = nullptr, duration = nullptr, durationUnit = nullptr;
    HWND repeatOn = nullptr, repeat = nullptr, repeatUnit = nullptr;
    std::wstring summary;

    static long long Span(long long n, const std::wstring& unit)
    {
        if (unit == L"seconds") return n;
        if (unit == L"minutes") return n * 60;
        if (unit == L"hours") return n * 3600;
        if (unit == L"days") return n * 86400;
        return n * 7 * 86400;
    }

    void Accept()
    {
        const SYSTEMTIME s = PickerValue(start), e = PickerValue(end);
        const long long window = Seconds(e) - Seconds(s);
        const bool repeatChecked = Button_GetCheck(repeatOn) == BST_CHECKED;
        const long long repeatN = _wtoi64(TextOf(repeat).c_str());
        if (repeatChecked && Span(repeatN, ComboText(repeatUnit)) > window)
        {
            // The dialog's only check, with its message unchanged.
            MessageBoxW(hwnd, L"Estimated EventTime > Timespan EndTime - StartTime ! Check Repeat Setting", L"Timer event",
                        MB_OK | MB_ICONWARNING);
            return;
        }
        const bool durationChecked = Button_GetCheck(durationOn) == BST_CHECKED;
        summary = ComboText(event) + L"; " + FormatDateTime(s) + L" to " + FormatDateTime(e) + L"; duration " +
                  (durationChecked ? Num(_wtoi64(TextOf(duration).c_str())) + L" " + ComboText(durationUnit) : L"none") +
                  L"; repeat " + (repeatChecked ? Num(repeatN) + L" " + ComboText(repeatUnit) : L"none");
        EndModal(hwnd, IDOK);
    }

    static INT_PTR CALLBACK Proc(HWND h, UINT m, WPARAM w, LPARAM l)
    {
        auto* self = reinterpret_cast<TimerDialog*>(GetWindowLongPtrW(h, DWLP_USER));
        switch (m)
        {
        case WM_INITDIALOG:
            SetWindowLongPtrW(h, DWLP_USER, l);
            return FALSE;
        case WM_COMMAND:
            if (!self) break;
            if (LOWORD(w) == IDOK)
            {
                self->Accept();
                return TRUE;
            }
            if (LOWORD(w) == IDCANCEL)
            {
                EndModal(h, IDCANCEL);
                return TRUE;
            }
            break;
        default: break;
        }
        return FALSE;
    }

    void Build()
    {
        const SYSTEMTIME now = NowPlus(0), later = NowPlus(60);
        auto row = [&](const wchar_t* label, int top) { MakeLabel(hwnd, label, 12, top + 4, 110); };
        row(L"Event", 12);
        event = MakeList(hwnd, 130, 12, 200, IdEventCombo, {L"Start recording", L"Take a snapshot"}, 0);
        row(L"Start time", 44);
        start = MakePicker(hwnd, 130, 44, 200, IdStartPicker, now);
        row(L"End time", 76);
        end = MakePicker(hwnd, 130, 76, 200, IdEndPicker, later);
        durationOn = Make(hwnd, WC_BUTTONW, L"Recording duration", WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX, 12, 108, 130, 24, IdDurationCheck);
        duration = MakeSpin(hwnd, 150, 108, 80, IdDurationValue, IdDurationSpin, 1, 100000, 10);
        SetAccName(duration, L"Duration");
        durationUnit = MakeList(hwnd, 240, 108, 100, IdDurationUnit, {L"seconds", L"minutes", L"hours", L"days"}, 0);
        SetAccName(durationUnit, L"Duration unit");
        repeatOn = Make(hwnd, WC_BUTTONW, L"Repeat any", WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX, 12, 140, 130, 24, IdRepeatCheck);
        repeat = MakeSpin(hwnd, 150, 140, 80, IdRepeatValue, IdRepeatSpin, 1, 100000, 1);
        SetAccName(repeat, L"Repeat");
        repeatUnit = MakeList(hwnd, 240, 140, 100, IdRepeatUnit, {L"seconds", L"minutes", L"hours", L"days", L"weeks"}, 3);
        SetAccName(repeatUnit, L"Repeat unit");
        Make(hwnd, WC_BUTTONW, L"OK", WS_VISIBLE | WS_TABSTOP | BS_DEFPUSHBUTTON, 240, 196, 90, 25, IDOK);
        Make(hwnd, WC_BUTTONW, L"Cancel", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 340, 196, 90, 25, IDCANCEL);
        if (g_opt.slowMs > 0)
        {
            MakeSlow(durationOn);
            MakeSlow(repeatOn);
        }
    }
};

// ================================================================ the Configuration dialog

struct ConfigDialog
{
    struct Row
    {
        int kind;
        std::wstring id;
        HWND control;
    };

    bool standalone = false;
    HWND hwnd = nullptr;
    HWND tabs = nullptr;
    HWND events = nullptr;
    std::vector<HWND> pages;
    std::vector<Row> firstPage;
    std::map<int, std::wstring> applyIds;  // the Apply buttons' control ids -> "pXXrYY"

    void ShowPage(int index)
    {
        for (size_t i = 0; i < pages.size(); i++) ShowWindow(pages[i], static_cast<int>(i) == index ? SW_SHOWNA : SW_HIDE);
    }

    std::wstring FirstPageValues() const
    {
        std::wstring s;
        for (const auto& r : firstPage)
        {
            std::wstring v;
            switch (r.kind)
            {
            case 0: v = Button_GetCheck(r.control) == BST_CHECKED ? L"on" : L"off"; break;
            case 1: v = ComboText(r.control); break;
            case 2: v = Num(_wtoi64(TextOf(r.control).c_str())); break;
            case 3: v = TextOf(r.control); break;
            case 4: v = FormatDateTime(PickerValue(r.control)); break;
            default: continue;
            }
            if (!s.empty()) s += L";";
            s += r.id + L"=" + v;
        }
        return s;
    }

    std::wstring Events() const
    {
        std::wstring s;
        const LRESULT n = SendMessageW(events, LB_GETCOUNT, 0, 0);
        for (LRESULT i = 0; i < n; i++)
        {
            const LRESULT len = SendMessageW(events, LB_GETTEXTLEN, static_cast<WPARAM>(i), 0);
            std::wstring t(static_cast<size_t>(len > 0 ? len : 0) + 1, L'\0');
            SendMessageW(events, LB_GETTEXT, static_cast<WPARAM>(i), reinterpret_cast<LPARAM>(t.data()));
            t.resize(wcslen(t.c_str()));
            if (i > 0) s += L"|";
            s += t;
        }
        return s;
    }

    void AddEvent()
    {
        TimerDialog td;
        td.hwnd = CreateEmptyDialog(hwnd, WS_POPUP | WS_CAPTION | WS_SYSMENU | DS_MODALFRAME, WS_EX_DLGMODALFRAME, L"New timer event",
                                    TimerDialog::Proc, reinterpret_cast<LPARAM>(&td));
        PlaceClient(td.hwnd, 0, 0, 440, 240);
        CenterOver(td.hwnd, hwnd);
        td.Build();
        Log(L"timer-dialog-open");
        if (RunModal(hwnd, td.hwnd) == IDOK)
        {
            SendMessageW(events, LB_ADDSTRING, 0, reinterpret_cast<LPARAM>(td.summary.c_str()));
            Log(L"timer-ok " + td.summary);
        }
        else Log(L"timer-cancel");
    }

    static INT_PTR CALLBACK PageProc(HWND h, UINT m, WPARAM w, LPARAM l)
    {
        auto* self = reinterpret_cast<ConfigDialog*>(GetWindowLongPtrW(h, DWLP_USER));
        switch (m)
        {
        case WM_INITDIALOG:
            SetWindowLongPtrW(h, DWLP_USER, l);
            EnableThemeDialogTexture(h, ETDT_ENABLETAB);
            return FALSE;
        case WM_COMMAND:
            if (!self || HIWORD(w) != BN_CLICKED) break;
            switch (LOWORD(w))
            {
            case IdAddEvent: self->AddEvent(); return TRUE;
            case IdRemoveEvent:
            {
                const LRESULT sel = SendMessageW(self->events, LB_GETCURSEL, 0, 0);
                if (sel >= 0) SendMessageW(self->events, LB_DELETESTRING, static_cast<WPARAM>(sel), 0);
                return TRUE;
            }
            case IdRemoveAllEvents: SendMessageW(self->events, LB_RESETCONTENT, 0, 0); return TRUE;
            default:
            {
                auto it = self->applyIds.find(LOWORD(w));
                if (it != self->applyIds.end())
                {
                    Log(L"apply " + it->second);
                    return TRUE;
                }
            }
            }
            break;
        default: break;
        }
        return FALSE;
    }

    static INT_PTR CALLBACK Proc(HWND h, UINT m, WPARAM w, LPARAM l)
    {
        auto* self = reinterpret_cast<ConfigDialog*>(GetWindowLongPtrW(h, DWLP_USER));
        switch (m)
        {
        case WM_INITDIALOG:
            SetWindowLongPtrW(h, DWLP_USER, l);
            return FALSE;
        case WM_NOTIFY:
        {
            const auto* n = reinterpret_cast<NMHDR*>(l);
            if (self && n->hwndFrom == self->tabs && n->code == TCN_SELCHANGE)
                self->ShowPage(TabCtrl_GetCurSel(self->tabs));
            break;
        }
        case WM_COMMAND:
            if (!self) break;
            if (LOWORD(w) == IDOK && HIWORD(w) == BN_CLICKED)
            {
                Log(L"settings-ok events=" + self->Events());
                Log(L"settings-values " + self->FirstPageValues());
                if (!self->standalone) EndModal(h, IDOK);
                return TRUE;
            }
            if (LOWORD(w) == IDCANCEL && HIWORD(w) == BN_CLICKED)
            {
                // Only the Cancel button logs, as in the WinForms fixture; a WM_CLOSE also comes here.
                if (l != 0) Log(L"settings-cancel");
                if (!self->standalone) EndModal(h, IDCANCEL);
                return TRUE;
            }
            break;
        case WM_CLOSE:
            if (self && self->standalone)
            {
                DestroyWindow(h);
                return TRUE;
            }
            if (self) EndModal(h, IDCANCEL);
            return TRUE;
        case WM_DESTROY:
            if (self && self->standalone) PostQuitMessage(0);
            break;
        case WM_NCDESTROY:
            if (self && self->standalone) delete self;
            break;
        default: break;
        }
        return FALSE;
    }

    void BuildGenericPage(HWND page, int p, const std::wstring& title)
    {
        const SYSTEMTIME now = NowPlus(0);
        const wchar_t* const kinds[] = {L"Option", L"Mode", L"Value", L"Name", L"Time", L"Action"};
        for (int r = 0; r < g_opt.perTab; r++)
        {
            const int top = 12 + r * 32;
            const int kind = r % 6;
            const std::wstring labelText = std::wstring(kinds[kind]) + L" " + Num(r + 1);
            const std::wstring id = L"p" + Pad(p, 2) + L"r" + Pad(r, 2);
            const std::wstring accessible = labelText + L" (" + title + L")";
            HWND label = Make(page, WC_STATICW, labelText.c_str(), WS_VISIBLE | SS_LEFT, 12, top + 4, 120, 20, RowLabelId(p, r));
            if (g_opt.slowMs > 0) MakeSlow(label);
            HWND c = nullptr;
            const int cid = RowControlId(p, r);
            switch (kind)
            {
            case 0:
            {
                std::wstring text = L"Enable option " + Num(r + 1);
                c = Make(page, WC_BUTTONW, text.c_str(), WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX, 140, top, 220, 24, cid);
                if (g_opt.slowMs > 0) MakeSlow(c);
                break;
            }
            case 1: c = MakeList(page, 140, top, 200, cid, {L"Mode A", L"Mode B", L"Mode C", L"Mode D", L"Mode E"}, 0); break;
            case 2: c = MakeSpin(page, 140, top, 100, cid, RowSpinId(p, r), 0, 10000, r); break;
            case 3:
            {
                std::wstring text = L"Text " + Num(r + 1);
                c = Make(page, WC_EDITW, text.c_str(), WS_VISIBLE | WS_TABSTOP | ES_AUTOHSCROLL, 140, top, 200, 23, cid, WS_EX_CLIENTEDGE);
                break;
            }
            case 4: c = MakePicker(page, 140, top, 200, cid, now); break;
            default:
            {
                std::wstring text = L"Apply " + Num(r + 1);
                c = Make(page, WC_BUTTONW, text.c_str(), WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 140, top, 120, 25, cid);
                applyIds[cid] = id;
                if (g_opt.slowMs > 0) MakeSlow(c);
                break;
            }
            }
            SetAccName(c, accessible);
            if (p == 0) firstPage.push_back({kind, id + L"control", c});
        }
    }

    void BuildTimerPage(HWND page)
    {
        HWND title = Make(page, WC_STATICW, L"Time controlled recording / snapshotting events", WS_VISIBLE | SS_LEFT, 12, 12, 400, 20, IdTimerTitle);
        if (g_opt.slowMs > 0) MakeSlow(title);
        events = Make(page, WC_LISTBOXW, L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | LBS_NOTIFY | LBS_NOINTEGRALHEIGHT, 12, 40, 500, 200,
                      IdTimerEvents, WS_EX_CLIENTEDGE);
        SetAccName(events, L"Timer events");
        HWND add = Make(page, WC_BUTTONW, L"Add", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 530, 40, 100, 25, IdAddEvent);
        HWND remove = Make(page, WC_BUTTONW, L"Remove", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 530, 76, 100, 25, IdRemoveEvent);
        HWND removeAll = Make(page, WC_BUTTONW, L"Remove all", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 530, 112, 100, 25, IdRemoveAllEvents);
        if (g_opt.slowMs > 0)
        {
            MakeSlow(add);
            MakeSlow(remove);
            MakeSlow(removeAll);
        }
    }

    void Build()
    {
        RECT rc;
        GetClientRect(hwnd, &rc);
        const int bar = S(44);
        tabs = CreateWindowExW(WS_EX_CONTROLPARENT, WC_TABCONTROLW, L"",
                               WS_CHILD | WS_VISIBLE | WS_TABSTOP | WS_CLIPCHILDREN | WS_CLIPSIBLINGS | TCS_MULTILINE, 0, 0,
                               rc.right, rc.bottom - bar, hwnd, reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdSettingsTabs)), g_inst,
                               nullptr);
        SendMessageW(tabs, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
        const int pageCount = g_opt.tabs > 1 ? g_opt.tabs : 1;
        const int timerIndex = std::min(10, pageCount - 1);
        std::vector<std::wstring> titles;
        for (int p = 0; p < pageCount; p++)
        {
            std::wstring title = p == timerIndex ? kTimerPageName : p < 10 ? kPageNames[p] : L"Page " + Pad(p + 1, 2);
            TCITEMW item{TCIF_TEXT};
            item.pszText = title.data();
            SendMessageW(tabs, TCM_INSERTITEMW, static_cast<WPARAM>(p), reinterpret_cast<LPARAM>(&item));
            titles.push_back(std::move(title));
        }
        RECT display{0, 0, rc.right, rc.bottom - bar};
        TabCtrl_AdjustRect(tabs, FALSE, &display);
        for (int p = 0; p < pageCount; p++)
        {
            HWND page = CreateEmptyDialog(tabs, WS_CHILD | DS_CONTROL, WS_EX_CONTROLPARENT, titles[p].c_str(), PageProc,
                                          reinterpret_cast<LPARAM>(this), kPageClass);
            SetWindowLongPtrW(page, GWLP_ID, p < 100 ? IdPageFirst + p : 0);
            SetWindowPos(page, HWND_BOTTOM, display.left, display.top, display.right - display.left, display.bottom - display.top,
                         SWP_NOACTIVATE);
            if (p == timerIndex) BuildTimerPage(page);
            else BuildGenericPage(page, p, titles[p]);
            if (standalone && p == 0) AddFaultControls(page, 20 + g_opt.perTab * 32);
            SetAccName(page, titles[p]);  // a child dialog has no name of its own
            pages.push_back(page);
        }
        ShowPage(0);

        HWND ok = Make(hwnd, WC_BUTTONW, L"OK", WS_VISIBLE | WS_TABSTOP | (standalone ? BS_PUSHBUTTON : BS_DEFPUSHBUTTON), 0, 0, 90, 25, IDOK);
        HWND cancel = Make(hwnd, WC_BUTTONW, L"Cancel", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 0, 0, 90, 25, IDCANCEL);
        const int y = rc.bottom - bar + S(10);
        SetWindowPos(cancel, nullptr, rc.right - S(8 + 90), y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        SetWindowPos(ok, nullptr, rc.right - S(8 + 90 + 6 + 90), y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        if (g_opt.slowMs > 0)
        {
            MakeSlow(ok);
            MakeSlow(cancel);
        }
    }
};

HWND CreateConfiguration(ConfigDialog* cfg, HWND owner)
{
    if (cfg->standalone)
    {
        cfg->hwnd = CreateEmptyDialog(nullptr, WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX | WS_CLIPCHILDREN, WS_EX_APPWINDOW,
                                      (L"UIA Fixture: big (" + std::wstring(kKey) + L")").c_str(), ConfigDialog::Proc,
                                      reinterpret_cast<LPARAM>(cfg));
        PlaceClient(cfg->hwnd, 60, 60, 760, 560);
    }
    else
    {
        cfg->hwnd = CreateEmptyDialog(owner, WS_POPUP | WS_CAPTION | WS_SYSMENU | DS_MODALFRAME | WS_CLIPCHILDREN, WS_EX_DLGMODALFRAME,
                                      L"Configuration", ConfigDialog::Proc, reinterpret_cast<LPARAM>(cfg));
        PlaceClient(cfg->hwnd, 0, 0, 760, 560);
        CenterOver(cfg->hwnd, owner);
    }
    cfg->Build();
    return cfg->hwnd;
}

// ================================================================ the main window

struct SettingsMain
{
    HWND hwnd = nullptr;
    HWND toolbar = nullptr;
    HWND status = nullptr;

    void OpenSettings(const wchar_t* how)
    {
        ConfigDialog cfg;
        HWND d = CreateConfiguration(&cfg, hwnd);
        Log(std::wstring(L"settings-open ") + how);
        const INT_PTR r = RunModal(hwnd, d);
        const wchar_t* result = r == IDOK ? L"OK" : L"Cancel";
        if (IsWindow(status)) SetWindowTextW(status, (std::wstring(L"Settings closed: ") + result).c_str());
        Log(std::wstring(L"settings-closed ") + result);
    }

    LRESULT Handle(HWND h, UINT m, WPARAM w, LPARAM, bool& handled)
    {
        switch (m)
        {
        case WM_COMMAND:
            handled = true;
            switch (LOWORD(w))
            {
            case IdConfigButton: OpenSettings(L"toolbar"); break;
            case IdOpenSettings: OpenSettings(L"button"); break;
            case IdOpenSettingsLater: After(300, [this] { OpenSettings(L"later"); }); break;
            case IdFreezeButton:
                Log(L"freeze-start");
                Sleep(15000);
                Log(L"freeze-end");
                break;
            default: break;
            }
            return 0;
        case WM_APP + 1:
            After(std::max(1, g_opt.autoOpenMs), [this] { OpenSettings(L"auto"); });
            handled = true;
            return 0;
        case WM_SIZE:
            if (toolbar) SendMessageW(toolbar, TB_AUTOSIZE, 0, 0);
            break;
        case WM_DESTROY:
            PostQuitMessage(0);
            break;
        case WM_NCDESTROY:
            hwnd = nullptr;
            break;
        default: break;
        }
        (void)h;
        return 0;
    }

    void Build()
    {
        toolbar = CreateWindowExW(0, TOOLBARCLASSNAMEW, L"", WS_CHILD | WS_VISIBLE | TBSTYLE_FLAT | TBSTYLE_LIST | CCS_TOP, 0, 0, 0, 0, hwnd,
                                  reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdMainToolbar)), g_inst, nullptr);
        SendMessageW(toolbar, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
        SendMessageW(toolbar, TB_BUTTONSTRUCTSIZE, sizeof(TBBUTTON), 0);
        SendMessageW(toolbar, TB_SETEXTENDEDSTYLE, 0, TBSTYLE_EX_MIXEDBUTTONS);
        SendMessageW(toolbar, TB_LOADIMAGES, IDB_STD_SMALL_COLOR, reinterpret_cast<LPARAM>(HINST_COMMCTRL));
        TBBUTTON b{};
        b.iBitmap = STD_PROPERTIES;
        b.idCommand = IdConfigButton;
        b.fsState = TBSTATE_ENABLED;
        b.fsStyle = BTNS_BUTTON | BTNS_AUTOSIZE | BTNS_SHOWTEXT;
        b.iString = reinterpret_cast<INT_PTR>(L"Configuration");
        SendMessageW(toolbar, TB_ADDBUTTONSW, 1, reinterpret_cast<LPARAM>(&b));
        SendMessageW(toolbar, TB_AUTOSIZE, 0, 0);

        HWND open = Make(hwnd, WC_BUTTONW, L"Open settings", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 20, 50, 160, 25, IdOpenSettings);
        HWND later = Make(hwnd, WC_BUTTONW, L"Open settings later", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 200, 50, 160, 25, IdOpenSettingsLater);
        HWND freeze = Make(hwnd, WC_BUTTONW, L"Freeze UI 15 s", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 380, 50, 160, 25, IdFreezeButton);
        status = Make(hwnd, WC_STATICW, L"Ready", WS_VISIBLE | SS_LEFT, 20, 90, 560, 20, IdStatusLabel);
        if (g_opt.slowMs > 0)
        {
            MakeSlow(open);
            MakeSlow(later);
            MakeSlow(freeze);
            MakeSlow(status);
        }
        AddFaultControls(hwnd, 130);
    }
};

}  // namespace

HWND CreateSettingsMain()
{
    auto* self = new SettingsMain();
    const std::wstring title = L"UIA Fixture: settings (" + std::wstring(kKey) + L")";
    self->hwnd = CreateHandled(kMainClass, 0, title.c_str(), WS_OVERLAPPEDWINDOW | WS_CLIPCHILDREN, 0, 0, 100, 100, nullptr, nullptr,
                               [self](HWND h, UINT m, WPARAM w, LPARAM l, bool& handled) {
                                   const LRESULT r = self->Handle(h, m, w, l, handled);
                                   if (m == WM_NCDESTROY) delete self;
                                   return r;
                               });
    if (!self->hwnd) return nullptr;
    PlaceClient(self->hwnd, 60, 60, 640, 400);
    self->Build();
    return self->hwnd;
}

HWND CreateBigWindow()
{
    auto* cfg = new ConfigDialog();
    cfg->standalone = true;
    return CreateConfiguration(cfg, nullptr);
}

// ================================================================ fault controls

void AddFaultControls(HWND parent, int top)
{
    int left = 12;
    auto next = [&](int width) {
        const int x = left;
        left += width + 8;
        return x;
    };
    if (g_opt.hangMs > 0) MakeFrozenLabel(parent, next(100), top, 100, 24, 150);
    if (g_opt.throwing) MakeBrokenLabel(parent, next(100), top, 100, 24, 151);
    if (g_opt.cycle) MakeCyclicPane(parent, next(100), top, 100, 24, 152);
    if (g_opt.churnMs > 0)
    {
        struct Churn
        {
            int n = 0;
            std::vector<HWND> labels;
        };
        auto* churn = new Churn();
        HWND panel = CreateHandled(
            kPaneClass, WS_EX_CONTROLPARENT, L"Churn panel", WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN, S(next(300)), S(top), S(300), S(24), parent,
            reinterpret_cast<HMENU>(static_cast<INT_PTR>(153)), [churn](HWND h, UINT m, WPARAM, LPARAM, bool& handled) -> LRESULT {
                if (m == WM_TIMER)
                {
                    handled = true;
                    churn->n++;
                    const std::wstring text = L"Churn " + Num(churn->n);
                    churn->labels.push_back(Make(h, WC_STATICW, text.c_str(), WS_VISIBLE | SS_LEFT, 0, 4, 70, 20, 1000 + churn->n % 30000));
                    while (churn->labels.size() > 30)
                    {
                        DestroyWindow(churn->labels.front());
                        churn->labels.erase(churn->labels.begin());
                    }
                    for (size_t i = 0; i < churn->labels.size(); i++)
                        SetWindowPos(churn->labels[i], nullptr, S(static_cast<int>(i) * 70), S(4), 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                }
                else if (m == WM_NCDESTROY) delete churn;
                return 0;
            });
        SetAccName(panel, L"Churn panel");
        SetTimer(panel, 1, static_cast<UINT>(g_opt.churnMs), nullptr);
    }
}
