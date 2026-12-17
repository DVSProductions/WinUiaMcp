#include "stdafx.h"
#include "Faults.h"
#include "Ids.h"
#include "Settings.h"
#include "Windows.h"

namespace
{
const wchar_t* const kPageNames[] = {L"General", L"Measure Area", L"Temperature Profile", L"Alarms", L"Process Interface",
                                     L"Snapshots", L"Text Export", L"Recording", L"Layout", L"Extended"};
const wchar_t* const kTimerPageName = L"Trig. Recording / Snapshots";

CString PageTitle(int p, int timerIndex)
{
    if (p == timerIndex) return kTimerPageName;
    if (p < _countof(kPageNames)) return kPageNames[p];
    return L"Page " + Fx::Pad(p + 1, 2);
}

/// The property sheet's own template carries WS_VISIBLE: comctl32 would show (and activate) the sheet
/// while creating it. Without it, the sheet shows itself in OnInitDialog (without activation under
/// --no-activate), and MFC's modal loop sees it visible and leaves it so.
int CALLBACK HiddenSheetCallback(HWND, UINT msg, LPARAM lParam)
{
    if (msg == PSCB_PRECREATE && lParam != 0)
    {
        auto* words = reinterpret_cast<WORD*>(lParam);
        bool extended = words[1] == 0xFFFF; // DLGTEMPLATEEX: style after dlgVer, signature, helpID, exStyle
        DWORD* style = extended ? reinterpret_cast<DWORD*>(words + 6) : &reinterpret_cast<DLGTEMPLATE*>(lParam)->style;
        DWORD old = 0;
        VirtualProtect(style, sizeof(DWORD), PAGE_READWRITE, &old);
        *style &= ~WS_VISIBLE;
    }
    return 0;
}

double UnitSeconds(const CString& unit)
{
    if (unit == L"seconds") return 1;
    if (unit == L"minutes") return 60;
    if (unit == L"hours") return 3600;
    if (unit == L"days") return 86400;
    return 7 * 86400.0;
}

ULONGLONG Seconds(const SYSTEMTIME& t)
{
    FILETIME ft;
    SystemTimeToFileTime(&t, &ft);
    ULARGE_INTEGER u;
    u.LowPart = ft.dwLowDateTime;
    u.HighPart = ft.dwHighDateTime;
    return u.QuadPart / 10000000ULL;
}

int EditInt(CEdit* e, int lower, int upper, int fallback)
{
    double v;
    if (!Fx::ParseNumber(Fx::WindowText(e), v)) return fallback;
    int n = (int)v;
    return n < lower ? lower : n > upper ? upper : n;
}

CString ComboText(CComboBox* c)
{
    int i = c->GetCurSel();
    CString s;
    if (i >= 0) c->GetLBText(i, s);
    return s;
}
}

// ======================================================================== the Configuration page

CConfigPage::CConfigPage(CConfigSheet* sheet, int index, const CString& title, bool timerPage)
    : THandlers<CMFCPropertyPage>(IDD_CONFIG_PAGE), m_sheet(sheet), m_index(index), m_title(title), m_timer(timerPage)
{
    m_strCaption = title;
    m_psp.pszTitle = m_strCaption;
    m_psp.dwFlags |= PSP_USETITLE | PSP_PREMATURE; // every page made with the sheet, as WinForms does
}

BOOL CConfigPage::OnInitDialog()
{
    THandlers<CMFCPropertyPage>::OnInitDialog();
    SetWindowText(m_title); // UI Automation names the page's pane by it
    SetDlgCtrlID(IDC_PAGE_FIRST + m_index);
    if (m_timer) BuildTimer();
    else BuildRows();
    if (m_sheet->standalone && m_index == 0) AddFaultControls(*this, 20 + Fx::O.perTab * 32);
    return FALSE; // no focus moves while the person works elsewhere
}

void CConfigPage::BuildRows()
{
    static const wchar_t* const kinds[] = {L"Option", L"Mode", L"Value", L"Name", L"Time", L"Action"};
    for (int r = 0; r < Fx::O.perTab; r++)
    {
        int top = 12 + r * 32;
        int kind = r % 6;
        CString labelText = CString(kinds[kind]) + L" " + Fx::Int(r + 1);
        CString id = L"p" + Fx::Pad(m_index, 2) + L"r" + Fx::Pad(r, 2);
        CString accessible = labelText + L" (" + m_title + L")";
        Label(labelText, CRect(12, top + 4, 132, top + 24), RowLabelId(m_index, r));
        UINT cid = RowControlId(m_index, r);
        CWnd* c = nullptr;
        switch (kind)
        {
        case 0:
        {
            CString text = labelText;
            text.MakeLower();
            c = Check(L"Enable " + text, CRect(140, top, 360, top + 24), cid);
            m_values.push_back({id + L"control", Kind::Check, c});
            break;
        }
        case 1:
        {
            auto* combo = Combo(CRect(140, top, 340, top + 23), cid, CBS_DROPDOWNLIST, {L"Mode A", L"Mode B", L"Mode C", L"Mode D", L"Mode E"});
            combo->SetCurSel(0);
            c = combo;
            m_values.push_back({id + L"control", Kind::Combo, c});
            break;
        }
        case 2:
        {
            auto* edit = Edit(Fx::Int(r), CRect(140, top, 240, top + 23), cid, ES_AUTOHSCROLL | ES_NUMBER);
            AddSpin(*this, edit, RowSpinId(m_index, r), 0, 10000, r);
            c = edit;
            m_values.push_back({id + L"control", Kind::Spin, c});
            break;
        }
        case 3:
            c = Edit(L"Text " + Fx::Int(r + 1), CRect(140, top, 340, top + 23), cid);
            m_values.push_back({id + L"control", Kind::Text, c});
            break;
        case 4:
        {
            auto* picker = Add(new CDateTimeCtrl, DATETIMEPICK_CLASS, L"", WS_VISIBLE | WS_TABSTOP | DTS_SHORTDATEFORMAT,
                               CRect(140, top, 340, top + 23), cid);
            picker->SetFormat(L"dd.MM.yyyy HH:mm:ss");
            SYSTEMTIME now = Fx::Now();
            picker->SetTime(&now);
            c = picker;
            m_values.push_back({id + L"control", Kind::Picker, c});
            break;
        }
        default:
        {
            CString tag = id;
            c = Button(L"Apply " + Fx::Int(r + 1), CRect(140, top, 260, top + 25), cid, [tag] { Fx::Log(L"apply " + tag); });
            break;
        }
        }
        Name(c, accessible);
    }
}

void CConfigPage::BuildTimer()
{
    Label(L"Time controlled recording / snapshotting events", CRect(12, 12, 412, 32), IDC_TIMER_TITLE);
    events = Add(new CListBox, L"LISTBOX", L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | LBS_NOTIFY | LBS_NOINTEGRALHEIGHT,
                 CRect(12, 40, 512, 240), IDC_TIMER_EVENTS, WS_EX_CLIENTEDGE);
    Name(events, L"Timer events");
    Button(L"Add", CRect(530, 40, 630, 65), IDC_ADD_EVENT, [this] {
        CTimerEventDialog d(this);
        Fx::Log(L"timer-dialog-open");
        if (d.DoModal() == IDOK)
        {
            events->AddString(d.summary);
            Fx::Log(L"timer-ok " + d.summary);
        }
        else Fx::Log(L"timer-cancel");
    });
    Button(L"Remove", CRect(530, 76, 630, 101), IDC_REMOVE_EVENT, [this] {
        int i = events->GetCurSel();
        if (i >= 0) events->DeleteString(i);
    });
    Button(L"Remove all", CRect(530, 112, 630, 137), IDC_REMOVE_ALL_EVENTS, [this] { events->ResetContent(); });
}

CString CConfigPage::Values() const
{
    CString all;
    for (const auto& v : m_values)
    {
        CString value;
        switch (v.kind)
        {
        case Kind::Check: value = static_cast<CButton*>(v.wnd)->GetCheck() == BST_CHECKED ? L"on" : L"off"; break;
        case Kind::Combo: value = ComboText(static_cast<CComboBox*>(v.wnd)); break;
        case Kind::Spin: value = Fx::Int(EditInt(static_cast<CEdit*>(v.wnd), 0, 10000, 0)); break;
        case Kind::Text: value = Fx::WindowText(v.wnd); break;
        case Kind::Picker:
        {
            SYSTEMTIME t = {};
            static_cast<CDateTimeCtrl*>(v.wnd)->GetTime(&t);
            value = Fx::Iso(t);
            break;
        }
        }
        if (!all.IsEmpty()) all += L";";
        all += v.id + L"=" + value;
    }
    return all;
}

// ======================================================================== the Configuration sheet

CConfigSheet::CConfigSheet(bool isStandalone, CWnd* parent)
    : CMFCPropertySheet(isStandalone ? (LPCTSTR)Fx::Title(L"big") : L"Configuration", parent), standalone(isStandalone)
{
    SetLook(PropSheetLook_Tabs);
    m_psh.dwFlags |= PSH_NOAPPLYNOW;
    m_psh.dwFlags &= ~PSH_HASHELP;
    if (!standalone)
    {
        m_psh.dwFlags |= PSH_USECALLBACK;
        m_psh.pfnCallback = HiddenSheetCallback;
    }
    int count = max(1, Fx::O.tabs);
    int timerIndex = min(10, count - 1);
    for (int p = 0; p < count; p++)
    {
        auto page = std::make_unique<CConfigPage>(this, p, PageTitle(p, timerIndex), p == timerIndex);
        if (p == timerIndex) timerPage = page.get();
        AddPage(page.get());
        m_pages.push_back(std::move(page));
    }
}

CConfigSheet::~CConfigSheet() = default;

BOOL CConfigSheet::CreateStandalone()
{
    return Create(NULL, WS_POPUP | WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX | DS_MODALFRAME | DS_3DLOOK | DS_SETFONT, 0);
}

BOOL CConfigSheet::OnInitDialog()
{
    BOOL result = CMFCPropertySheet::OnInitDialog();
    // comctl32 labels the sheet's buttons in the system's language ("Abbrechen" on a German PC); the
    // app's language is English.
    if (CWnd* cancel = GetDlgItem(IDCANCEL)) cancel->SetWindowText(L"Cancel");
    if (standalone)
    {
        // MFC hides a modeless sheet's buttons and cuts them off; the big window keeps OK and Cancel.
        CRect window, client, ok;
        GetWindowRect(&window);
        GetClientRect(&client);
        CWnd* okButton = GetDlgItem(IDOK);
        if (okButton != nullptr)
        {
            okButton->GetWindowRect(&ok);
            ScreenToClient(&ok);
            int height = window.Height() - client.Height() + ok.bottom + 8;
            SetWindowPos(NULL, 60, 60, window.Width(), height, SWP_NOZORDER | SWP_NOACTIVATE);
        }
        for (UINT id : {IDOK, IDCANCEL})
            if (CWnd* b = GetDlgItem(id))
            {
                b->EnableWindow(TRUE);
                b->ShowWindow(SW_SHOW);
            }
    }
    else if (Fx::O.noActivate) ShowWindow(SW_SHOWNOACTIVATE);
    return result;
}

BOOL CConfigSheet::OnCommand(WPARAM wParam, LPARAM lParam)
{
    UINT id = LOWORD(wParam);
    if (HIWORD(wParam) == BN_CLICKED && (id == IDOK || id == IDCANCEL))
    {
        if (id == IDOK)
        {
            CString joined;
            if (timerPage != nullptr && timerPage->events != nullptr)
                for (int i = 0; i < timerPage->events->GetCount(); i++)
                {
                    CString item;
                    timerPage->events->GetText(i, item);
                    if (i > 0) joined += L"|";
                    joined += item;
                }
            Fx::Log(L"settings-ok events=" + joined);
            Fx::Log(L"settings-values " + m_pages[0]->Values());
        }
        else Fx::Log(L"settings-cancel");
        if (standalone) return TRUE; // the big window's buttons only log, as a non-modal WinForms form's do
    }
    return CMFCPropertySheet::OnCommand(wParam, lParam);
}

LRESULT CConfigSheet::WindowProc(UINT msg, WPARAM wParam, LPARAM lParam)
{
    if (msg == WM_CLOSE && standalone)
    {
        DestroyWindow();
        return 0;
    }
    return CMFCPropertySheet::WindowProc(msg, wParam, lParam);
}

void CConfigSheet::PostNcDestroy()
{
    CMFCPropertySheet::PostNcDestroy();
    if (standalone) delete this;
}

// ======================================================================== New timer event

CTimerEventDialog::CTimerEventDialog(CWnd* parent) : THandlers<CDialogEx>(IDD_TIMER_EVENT, parent) {}

BOOL CTimerEventDialog::OnInitDialog()
{
    THandlers<CDialogEx>::OnInitDialog();
    auto row = [this](const CString& label, int top) { Label(label, CRect(12, top + 4, 122, top + 24)); };
    row(L"Event", 12);
    m_event = Combo(CRect(130, 12, 330, 35), IDC_EVENT_COMBO, CBS_DROPDOWNLIST, {L"Start recording", L"Take a snapshot"});
    m_event->SetCurSel(0);
    Name(m_event, L"Event");

    SYSTEMTIME now = Fx::Now();
    ULONGLONG ticks = 0;
    {
        FILETIME ft;
        SystemTimeToFileTime(&now, &ft);
        ticks = ((ULONGLONG)ft.dwHighDateTime << 32 | ft.dwLowDateTime) + 60ULL * 10000000ULL;
    }
    FILETIME endFt = {(DWORD)ticks, (DWORD)(ticks >> 32)};
    SYSTEMTIME end;
    FileTimeToSystemTime(&endFt, &end);

    row(L"Start time", 44);
    m_start = Add(new CDateTimeCtrl, DATETIMEPICK_CLASS, L"", WS_VISIBLE | WS_TABSTOP | DTS_SHORTDATEFORMAT, CRect(130, 44, 330, 67), IDC_START_PICKER);
    m_start->SetFormat(L"dd.MM.yyyy HH:mm:ss");
    m_start->SetTime(&now);
    Name(m_start, L"Start time");
    row(L"End time", 76);
    m_end = Add(new CDateTimeCtrl, DATETIMEPICK_CLASS, L"", WS_VISIBLE | WS_TABSTOP | DTS_SHORTDATEFORMAT, CRect(130, 76, 330, 99), IDC_END_PICKER);
    m_end->SetFormat(L"dd.MM.yyyy HH:mm:ss");
    m_end->SetTime(&end);
    Name(m_end, L"End time");

    m_durationOn = Check(L"Recording duration", CRect(12, 108, 142, 132), IDC_DURATION_CHECK);
    m_repeatOn = Check(L"Repeat any", CRect(12, 140, 142, 164), IDC_REPEAT_CHECK);
    m_duration = Edit(L"10", CRect(150, 108, 230, 131), IDC_DURATION_VALUE, ES_AUTOHSCROLL | ES_NUMBER);
    AddSpin(*this, m_duration, IDC_DURATION_SPIN, 1, 100000, 10);
    Name(m_duration, L"Duration");
    m_durationUnit = Combo(CRect(240, 108, 340, 131), IDC_DURATION_UNIT, CBS_DROPDOWNLIST, {L"seconds", L"minutes", L"hours", L"days"});
    m_durationUnit->SetCurSel(0);
    Name(m_durationUnit, L"Duration unit");
    m_repeat = Edit(L"1", CRect(150, 140, 230, 163), IDC_REPEAT_VALUE, ES_AUTOHSCROLL | ES_NUMBER);
    AddSpin(*this, m_repeat, IDC_REPEAT_SPIN, 1, 100000, 1);
    Name(m_repeat, L"Repeat");
    m_repeatUnit = Combo(CRect(240, 140, 340, 163), IDC_REPEAT_UNIT, CBS_DROPDOWNLIST, {L"seconds", L"minutes", L"hours", L"days", L"weeks"});
    m_repeatUnit->SetCurSel(3);
    Name(m_repeatUnit, L"Repeat unit");

    // OK and Cancel are IDOK and IDCANCEL: Enter is OK, Escape is Cancel, as in any dialog.
    Button(L"OK", CRect(240, 196, 330, 221), IDOK, nullptr, BS_DEFPUSHBUTTON);
    Button(L"Cancel", CRect(340, 196, 430, 221), IDCANCEL, nullptr);
    commands.erase(IDOK);
    commands.erase(IDCANCEL);

    CenterWindow();
    if (Fx::O.noActivate) ShowWindow(SW_SHOWNOACTIVATE);
    return FALSE;
}

void CTimerEventDialog::OnOK()
{
    SYSTEMTIME start = {}, end = {};
    m_start->GetTime(&start);
    m_end->GetTime(&end);
    double window = (double)(long long)(Seconds(end) - Seconds(start));
    int repeat = EditInt(m_repeat, 1, 100000, 1);
    int duration = EditInt(m_duration, 1, 100000, 10);
    CString repeatUnit = ComboText(m_repeatUnit);
    if (m_repeatOn->GetCheck() == BST_CHECKED && repeat * UnitSeconds(repeatUnit) > window)
    {
        // The dialog's only check, with its message unchanged.
        MessageBox(L"Estimated EventTime > Timespan EndTime - StartTime ! Check Repeat Setting", L"Timer event", MB_OK | MB_ICONWARNING);
        return;
    }
    summary = ComboText(m_event) + L"; " + Fx::Iso(start) + L" to " + Fx::Iso(end) + L"; duration " +
              (m_durationOn->GetCheck() == BST_CHECKED ? Fx::Int(duration) + L" " + ComboText(m_durationUnit) : CString(L"none")) +
              L"; repeat " + (m_repeatOn->GetCheck() == BST_CHECKED ? Fx::Int(repeat) + L" " + repeatUnit : CString(L"none"));
    EndDialog(IDOK);
}

// ======================================================================== the settings window

namespace
{
class CSettingsFrame : public CFrameWndEx
{
public:
    CSettingsFrame() = default;

protected:
    int OnCreate(LPCREATESTRUCT cs);
    void OnConfig() { OpenSettings(L"toolbar"); }
    DECLARE_MESSAGE_MAP()

public:
    void OpenSettings(const CString& how)
    {
        // Only locals after DoModal: a WM_CLOSE to this window can arrive through the dialog's modal
        // loop (the harness closes every window at once) and destroy this frame before DoModal returns.
        HWND status = m_status->GetSafeHwnd();
        INT_PTR r;
        {
            CConfigSheet sheet(false, this);
            Fx::Log(L"settings-open " + how);
            r = sheet.DoModal();
        }
        CString result = r == IDOK ? L"OK" : L"Cancel";
        if (::IsWindow(status)) ::SetWindowText(status, L"Settings closed: " + result);
        Fx::Log(L"settings-closed " + result);
    }

    /// Opens the dialog later from a timer, if this window still exists then.
    void OpenSettingsAfter(UINT ms, const CString& how)
    {
        HWND self = m_hWnd;
        Fx::After(ms, [self, how] {
            if (auto* frame = dynamic_cast<CSettingsFrame*>(CWnd::FromHandlePermanent(self))) frame->OpenSettings(how);
        });
    }

private:
    CMFCToolBar m_tools;
    CPanel m_view;
    CStatic* m_status = nullptr;
};

BEGIN_MESSAGE_MAP(CSettingsFrame, CFrameWndEx)
    ON_WM_CREATE()
    ON_COMMAND(ID_CONFIG, &CSettingsFrame::OnConfig)
END_MESSAGE_MAP()

int CSettingsFrame::OnCreate(LPCREATESTRUCT cs)
{
    if (CFrameWndEx::OnCreate(cs) == -1) return -1;
    m_tools.CreateEx(this, TBSTYLE_FLAT, WS_CHILD | WS_VISIBLE | CBRS_TOP | CBRS_GRIPPER | CBRS_TOOLTIPS | CBRS_FLYBY | CBRS_SIZE_DYNAMIC,
                     CRect(1, 1, 1, 1), IDC_MAIN_TOOLBAR);
    m_tools.SetWindowText(L"Main tool bar");
    CMFCToolBarButton config(ID_CONFIG, -1, L"Configuration");
    config.m_bText = TRUE;
    config.m_bImage = FALSE;
    m_tools.InsertButton(config);
    EnableDocking(CBRS_ALIGN_ANY);
    m_tools.EnableDocking(CBRS_ALIGN_ANY);
    DockPane(&m_tools);

    m_view.CreatePanel(this, CRect(0, 0, 0, 0), AFX_IDW_PANE_FIRST);
    m_view.Button(L"Open settings", CRect(20, 20, 180, 45), IDC_OPEN_SETTINGS, [this] { OpenSettings(L"button"); });
    m_view.Button(L"Open settings later", CRect(200, 20, 360, 45), IDC_OPEN_SETTINGS_LATER,
                  [this] { OpenSettingsAfter(300, L"later"); });
    m_view.Button(L"Freeze UI 15 s", CRect(380, 20, 540, 45), IDC_FREEZE, [] {
        Fx::Log(L"freeze-start");
        Sleep(15000);
        Fx::Log(L"freeze-end");
    });
    m_status = m_view.Label(L"Ready", CRect(20, 60, 580, 80), IDC_STATUS_LABEL);
    AddFaultControls(m_view, 100);
    RecalcLayout();
    return 0;
}
}

CWnd* MakeSettingsWindow()
{
    auto* frame = new CSettingsFrame;
    CRect r(0, 0, 640, 400);
    AdjustWindowRectEx(&r, WS_OVERLAPPEDWINDOW, FALSE, 0);
    r.MoveToXY(60, 60);
    frame->Create(NULL, Fx::Title(L"settings"), WS_OVERLAPPEDWINDOW, r);
    return frame;
}

CWnd* MakeBigWindow()
{
    auto* sheet = new CConfigSheet(true, nullptr);
    sheet->CreateStandalone();
    return sheet;
}

void OnMainWindowShown(CWnd* main)
{
    auto* settings = dynamic_cast<CSettingsFrame*>(main);
    if (settings != nullptr && Fx::O.autoOpenMs >= 0)
        settings->OpenSettingsAfter(max(1, Fx::O.autoOpenMs), L"auto");
}
