#include "stdafx.h"
#include "Controls.h"
#include "Windows.h"
#include "resource.h"

CString OpenProjectDialog(CWnd* parent, bool& ok); // OtherWindows.cpp

namespace
{
std::map<CString, CString>& LastValues()
{
    static std::map<CString, CString> last;
    return last;
}
}

void ChangedOnce(const CString& id, const CString& value)
{
    auto& last = LastValues();
    auto it = last.find(id);
    if (it != last.end() && it->second == value) return;
    last[id] = value;
    Fx::Changed(id, value);
}

void StartValue(const CString& id, const CString& value) { LastValues()[id] = value; }

namespace
{
/// The "controls" window: an MFC feature-pack frame (CFrameWndEx) with a CMFCMenuBar, a CMFCToolBar,
/// a CMFCStatusBar and a CMFCTabCtrl of nine pages.
class CControlsFrame : public CFrameWndEx
{
protected:
    int OnCreate(LPCREATESTRUCT cs);
    BOOL OnCommand(WPARAM wParam, LPARAM lParam) override;
    void OnDestroy();

    void OnMenuNew() { Fx::Log(L"menu menuNew"); Status(L"New project"); }
    void OnMenuOpen();
    void OnRecentA() { Fx::Log(L"menu recentA"); }
    void OnRecentB() { Fx::Log(L"menu recentB"); }
    void OnMenuExit() { Fx::Log(L"menu menuExit"); }
    void OnMenuGrid() { m_grid = !m_grid; Fx::Changed(L"menuGrid", m_grid ? L"True" : L"False"); }
    void OnUpdateMenuGrid(CCmdUI* ui) { ui->SetCheck(m_grid); }
    void OnZoom(UINT id);
    void OnRefresh() { Status(L"Refreshed"); }
    void OnPin() { m_pin = !m_pin; Fx::Changed(L"toolPin", m_pin ? L"True" : L"False"); }
    void OnUpdatePin(CCmdUI* ui) { ui->SetCheck(m_pin); }
    void OnRecord() { Fx::Log(L"tool record"); }
    void OnExportCsv() { Fx::Log(L"menu exportCsv"); }
    void OnExportTiff() { Fx::Log(L"menu exportTiff"); }
    void OnRecord10() { Fx::Log(L"menu record10"); }
    void OnRecord60() { Fx::Log(L"menu record60"); }
    void OnUpdateAlways(CCmdUI* ui) { ui->Enable(TRUE); }
    // The context menu's commands: its pane gets them from a click; MFC's accessibility (the menu's
    // default action) sends them to the frame instead, so the frame routes them as for any command.
    void OnContextCopy() { Fx::Log(L"menu contextCopy"); }
    void OnContextReset() { Fx::Log(L"menu contextReset"); }
    // The status text is the app's own: no menu prompts or idle message over it.
    LRESULT OnMessageString(WPARAM, LPARAM) { return 0; }
    DECLARE_MESSAGE_MAP()

private:
    void BuildMenu();
    void BuildTools();
    void BuildStatus();
    void BuildTabs();
    void Status(const CString& text);

    CMFCMenuBar m_menu;
    CMFCToolBar m_tools;
    CMFCStatusBar m_status;
    CPanel m_view;
    CMFCTabCtrl m_tabs;
    std::vector<std::unique_ptr<CPanel>> m_pages;
    std::vector<CString> m_titles;
    std::vector<HMENU> m_menus;
    bool m_grid = false;
    bool m_pin = false;
    bool m_ready = false;
};

BEGIN_MESSAGE_MAP(CControlsFrame, CFrameWndEx)
    ON_WM_CREATE()
    ON_WM_DESTROY()
    ON_COMMAND(ID_MENU_NEW, &CControlsFrame::OnMenuNew)
    ON_COMMAND(ID_MENU_OPEN, &CControlsFrame::OnMenuOpen)
    ON_COMMAND(ID_RECENT_A, &CControlsFrame::OnRecentA)
    ON_COMMAND(ID_RECENT_B, &CControlsFrame::OnRecentB)
    ON_COMMAND(ID_MENU_EXIT, &CControlsFrame::OnMenuExit)
    ON_COMMAND(ID_MENU_GRID, &CControlsFrame::OnMenuGrid)
    ON_UPDATE_COMMAND_UI(ID_MENU_GRID, &CControlsFrame::OnUpdateMenuGrid)
    ON_COMMAND_RANGE(ID_ZOOM_50, ID_ZOOM_200, &CControlsFrame::OnZoom)
    ON_COMMAND(ID_TOOL_REFRESH, &CControlsFrame::OnRefresh)
    ON_COMMAND(ID_TOOL_PIN, &CControlsFrame::OnPin)
    ON_UPDATE_COMMAND_UI(ID_TOOL_PIN, &CControlsFrame::OnUpdatePin)
    ON_COMMAND(ID_TOOL_RECORD, &CControlsFrame::OnRecord)
    ON_COMMAND(ID_EXPORT_CSV, &CControlsFrame::OnExportCsv)
    ON_COMMAND(ID_EXPORT_TIFF, &CControlsFrame::OnExportTiff)
    ON_COMMAND(ID_RECORD_10, &CControlsFrame::OnRecord10)
    ON_COMMAND(ID_RECORD_60, &CControlsFrame::OnRecord60)
    ON_UPDATE_COMMAND_UI(ID_TOOL_PALETTE, &CControlsFrame::OnUpdateAlways)
    ON_UPDATE_COMMAND_UI(ID_TOOL_SEARCH, &CControlsFrame::OnUpdateAlways)
    ON_COMMAND(ID_CONTEXT_COPY, &CControlsFrame::OnContextCopy)
    ON_COMMAND(ID_CONTEXT_RESET, &CControlsFrame::OnContextReset)
    ON_MESSAGE(WM_SETMESSAGESTRING, &CControlsFrame::OnMessageString)
    ON_MESSAGE(WM_POPMESSAGESTRING, &CControlsFrame::OnMessageString)
END_MESSAGE_MAP()

int CControlsFrame::OnCreate(LPCREATESTRUCT cs)
{
    if (CFrameWndEx::OnCreate(cs) == -1) return -1;
    EnableDocking(CBRS_ALIGN_ANY);
    BuildMenu();
    BuildTools();
    BuildStatus();
    BuildTabs();
    RecalcLayout();
    m_ready = true;
    return 0;
}

void CControlsFrame::OnDestroy()
{
    CFrameWndEx::OnDestroy();
    for (HMENU m : m_menus) DestroyMenu(m);
    m_menus.clear();
}

void CControlsFrame::BuildMenu()
{
    CMenu bar, file, recent, view, zoom;
    bar.CreateMenu();
    file.CreatePopupMenu();
    file.AppendMenu(MF_STRING, ID_MENU_NEW, L"&New");
    file.AppendMenu(MF_STRING, ID_MENU_OPEN, L"&Open project...");
    recent.CreatePopupMenu();
    recent.AppendMenu(MF_STRING, ID_RECENT_A, L"project-a.cfg");
    recent.AppendMenu(MF_STRING, ID_RECENT_B, L"project-b.cfg");
    file.AppendMenu(MF_POPUP, (UINT_PTR)recent.Detach(), L"&Recent");
    file.AppendMenu(MF_SEPARATOR);
    file.AppendMenu(MF_STRING, ID_MENU_EXIT, L"E&xit");
    view.CreatePopupMenu();
    view.AppendMenu(MF_STRING, ID_MENU_GRID, L"Show &grid");
    zoom.CreatePopupMenu();
    zoom.AppendMenu(MF_STRING, ID_ZOOM_50, L"50 %");
    zoom.AppendMenu(MF_STRING, ID_ZOOM_100, L"100 %");
    zoom.AppendMenu(MF_STRING, ID_ZOOM_200, L"200 %");
    view.AppendMenu(MF_POPUP, (UINT_PTR)zoom.Detach(), L"&Zoom");
    bar.AppendMenu(MF_POPUP, (UINT_PTR)file.Detach(), L"&File");
    bar.AppendMenu(MF_POPUP, (UINT_PTR)view.Detach(), L"&View");
    m_menus.push_back(bar.GetSafeHmenu());

    m_menu.Create(this);
    m_menu.CreateFromMenu(bar.Detach(), TRUE, TRUE);
    m_menu.SetPaneStyle(m_menu.GetPaneStyle() | CBRS_SIZE_DYNAMIC | CBRS_TOOLTIPS | CBRS_FLYBY);
    m_menu.EnableDocking(CBRS_ALIGN_ANY);
    DockPane(&m_menu);
}

void CControlsFrame::BuildTools()
{
    m_tools.CreateEx(this, TBSTYLE_FLAT, WS_CHILD | WS_VISIBLE | CBRS_TOP | CBRS_GRIPPER | CBRS_TOOLTIPS | CBRS_FLYBY | CBRS_SIZE_DYNAMIC,
                     CRect(1, 1, 1, 1), IDC_MAIN_TOOLS);
    m_tools.SetWindowText(L"Tools");
    auto text = [](CMFCToolBarButton& b) {
        b.m_bText = TRUE;
        b.m_bImage = FALSE;
    };
    CMFCToolBarButton refresh(ID_TOOL_REFRESH, -1, L"Refresh");
    text(refresh);
    m_tools.InsertButton(refresh);
    CMFCToolBarButton pin(ID_TOOL_PIN, -1, L"Pin");
    text(pin);
    m_tools.InsertButton(pin);
    m_tools.SetButtonStyle(m_tools.CommandToIndex(ID_TOOL_PIN), TBBS_CHECKBOX);
    m_tools.InsertSeparator();

    CMenu exportMenu, recordMenu;
    exportMenu.CreatePopupMenu();
    exportMenu.AppendMenu(MF_STRING, ID_EXPORT_CSV, L"CSV");
    exportMenu.AppendMenu(MF_STRING, ID_EXPORT_TIFF, L"TIFF");
    recordMenu.CreatePopupMenu();
    recordMenu.AppendMenu(MF_STRING, ID_RECORD_10, L"Record 10 s");
    recordMenu.AppendMenu(MF_STRING, ID_RECORD_60, L"Record 60 s");
    m_menus.push_back(exportMenu.GetSafeHmenu());
    m_menus.push_back(recordMenu.GetSafeHmenu());

    // A drop-down button (the whole button opens the menu: the command id -1, as MFC's samples do)
    // and a split button (its button part runs ID_TOOL_RECORD, its arrow opens the menu).
    CMFCToolBarMenuButton exportButton((UINT)-1, exportMenu.Detach(), -1, L"Export");
    text(exportButton);
    exportButton.SetMenuOnly(TRUE);
    m_tools.InsertButton(exportButton);
    CMFCToolBarMenuButton recordButton(ID_TOOL_RECORD, recordMenu.Detach(), -1, L"Record");
    text(recordButton);
    m_tools.InsertButton(recordButton);
    m_tools.InsertSeparator();

    CMFCToolBarComboBoxButton palette(ID_TOOL_PALETTE, -1, CBS_DROPDOWNLIST, 120);
    palette.AddItem(L"Iron");
    palette.AddItem(L"Rainbow");
    palette.AddItem(L"Gray");
    palette.SelectItem(0, FALSE);
    m_tools.InsertButton(palette);
    CMFCToolBarEditBoxButton search(ID_TOOL_SEARCH, -1, ES_AUTOHSCROLL, 140);
    m_tools.InsertButton(search);

    m_tools.EnableDocking(CBRS_ALIGN_ANY);
    DockPane(&m_tools);

    // The combo box and the edit box are real child windows of the tool bar: name them.
    int i = m_tools.CommandToIndex(ID_TOOL_PALETTE);
    if (auto* p = DYNAMIC_DOWNCAST(CMFCToolBarComboBoxButton, m_tools.GetButton(i)))
        if (p->GetComboBox() != nullptr) Fx::SetName(p->GetComboBox()->GetSafeHwnd(), L"Palette");
    i = m_tools.CommandToIndex(ID_TOOL_SEARCH);
    if (auto* s = DYNAMIC_DOWNCAST(CMFCToolBarEditBoxButton, m_tools.GetButton(i)))
        if (s->GetEditBox() != nullptr) Fx::SetName(s->GetEditBox()->GetSafeHwnd(), L"Search");
}

void CControlsFrame::BuildStatus()
{
    // Pane 0 is the message pane (ID_SEPARATOR), as in every MFC frame: the status bar's own text.
    static const UINT indicators[] = {ID_SEPARATOR, ID_STATUS_PROGRESS};
    m_status.Create(this);
    m_status.SetIndicators(indicators, _countof(indicators));
    m_status.SetPaneStyle(0, SBPS_STRETCH | SBPS_NOBORDERS);
    m_status.SetPaneText(0, L"Ready");
    m_status.SetPaneWidth(1, 120);
    m_status.EnablePaneProgressBar(1, 100);
    m_status.SetPaneProgress(1, 40);
}

void CControlsFrame::BuildTabs()
{
    m_view.CreatePanel(this, CRect(0, 0, 0, 0), AFX_IDW_PANE_FIRST);
    struct PageDef
    {
        const wchar_t* title;
        UINT id;
        std::function<void(CPanel&)> build;
    };
    std::vector<PageDef> defs = {
        {L"Text", IDC_TEXT_PAGE, BuildTextPage},
        {L"Choices", IDC_CHOICES_PAGE, BuildChoicesPage},
        {L"Dates", IDC_DATES_PAGE, BuildDatesPage},
        {L"Lists", IDC_LISTS_PAGE, BuildListsPage},
        {L"Grid", IDC_GRID_PAGE, BuildGridPage},
        {L"Properties", IDC_PROPERTIES_PAGE, BuildPropertiesPage},
        {L"Scrolling", IDC_SCROLL_PAGE, BuildScrollPage},
        {L"Odd", IDC_ODD_PAGE, BuildOddPage},
        {L"Windows", IDC_WINDOWS_PAGE, [this](CPanel& p) { BuildWindowsPage(p, this); }},
    };

    // Diagnostics only: UIAFIXTURE_MFC_KINDS=win32 puts the pages under a Win32 tab control (CTabCtrl)
    // instead of the feature pack's CMFCTabCtrl, to reach the pages while a CMFCTabCtrl tab cannot be
    // selected through UI Automation (see README.md). The suite runs the CMFCTabCtrl.
    wchar_t kind[16] = {};
    GetEnvironmentVariableW(L"UIAFIXTURE_MFC_KINDS", kind, 16);
    if (_wcsicmp(kind, L"win32") == 0)
    {
        auto* tabs = m_view.Add(new CTabCtrl, WC_TABCONTROL, L"", WS_VISIBLE | WS_TABSTOP | WS_CLIPSIBLINGS, CRect(0, 0, 100, 100), IDC_KINDS);
        for (size_t i = 0; i < defs.size(); i++)
        {
            auto page = std::make_unique<CPanel>();
            page->CreatePanel(&m_view, CRect(0, 0, 1080, 640), defs[i].id, 0, 0, defs[i].title);
            defs[i].build(*page);
            if (i > 0) page->ShowWindow(SW_HIDE);
            tabs->InsertItem((int)i, defs[i].title);
            m_titles.push_back(defs[i].title);
            m_pages.push_back(std::move(page));
        }
        tabs->SetWindowPos(&CWnd::wndBottom, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        m_view.messages[WM_SIZE] = [this, tabs](WPARAM, LPARAM l) -> LRESULT {
            tabs->SetWindowPos(NULL, 0, 0, LOWORD(l), HIWORD(l), SWP_NOZORDER | SWP_NOACTIVATE);
            CRect r(0, 0, LOWORD(l), HIWORD(l));
            tabs->AdjustRect(FALSE, &r);
            for (auto& p : m_pages) p->SetWindowPos(NULL, r.left, r.top, r.Width(), r.Height(), SWP_NOZORDER | SWP_NOACTIVATE);
            return 0;
        };
        m_view.notifies[IDC_KINDS] = [this, tabs](NMHDR* h, LRESULT*) {
            if (h->code != TCN_SELCHANGE) return false;
            int sel = tabs->GetCurSel();
            for (int i = 0; i < (int)m_pages.size(); i++) m_pages[i]->ShowWindow(i == sel ? SW_SHOW : SW_HIDE);
            if (m_ready && sel >= 0) Fx::Changed(L"kinds", m_titles[sel]);
            return true;
        };
        return;
    }

    m_tabs.Create(CMFCTabCtrl::STYLE_3D, CRect(0, 0, 100, 100), &m_view, IDC_KINDS, CMFCTabCtrl::LOCATION_TOP);
    m_tabs.EnableTabSwap(FALSE);
    for (auto& d : defs)
    {
        auto page = std::make_unique<CPanel>();
        page->CreatePanel(&m_tabs, CRect(0, 0, 1080, 640), d.id, 0, 0, d.title);
        d.build(*page);
        m_tabs.AddTab(page.get(), d.title, (UINT)-1, FALSE);
        m_titles.push_back(d.title);
        m_pages.push_back(std::move(page));
    }
    m_tabs.SetActiveTab(0);
    m_view.messages[WM_SIZE] = [this](WPARAM, LPARAM l) -> LRESULT {
        if (m_tabs.GetSafeHwnd() != NULL) m_tabs.SetWindowPos(NULL, 0, 0, LOWORD(l), HIWORD(l), SWP_NOZORDER | SWP_NOACTIVATE);
        return 0;
    };
    m_view.messages[AFX_WM_CHANGE_ACTIVE_TAB] = [this](WPARAM w, LPARAM) -> LRESULT {
        if (m_ready && (int)w >= 0 && (int)w < (int)m_titles.size()) Fx::Changed(L"kinds", m_titles[w]);
        return 0;
    };
}

void CControlsFrame::Status(const CString& text)
{
    m_status.SetPaneText(0, text);
    Fx::Changed(L"statusText", text);
}

void CControlsFrame::OnMenuOpen()
{
    Fx::Log(L"menu menuOpen");
    bool ok = false;
    CString name = OpenProjectDialog(this, ok);
    Fx::Changed(L"openProject", ok ? name : CString(L"canceled"));
}

void CControlsFrame::OnZoom(UINT id)
{
    Fx::Changed(L"zoom", id == ID_ZOOM_50 ? L"50 %" : id == ID_ZOOM_100 ? L"100 %" : L"200 %");
}

BOOL CControlsFrame::OnCommand(WPARAM wParam, LPARAM lParam)
{
    // The tool bar posts its combo box's and edit box's notifications to the frame (lParam: the control).
    UINT id = LOWORD(wParam), code = HIWORD(wParam);
    if (lParam != 0 && id == ID_TOOL_PALETTE)
    {
        if (m_ready && (code == CBN_SELENDOK || code == CBN_SELCHANGE))
        {
            HWND combo = (HWND)lParam;
            int sel = (int)::SendMessage(combo, CB_GETCURSEL, 0, 0);
            if (sel >= 0)
            {
                wchar_t item[64] = {};
                ::SendMessage(combo, CB_GETLBTEXT, sel, (LPARAM)item);
                ChangedOnce(L"toolPalette", item);
            }
        }
        return TRUE;
    }
    if (lParam != 0 && id == ID_TOOL_SEARCH)
    {
        if (m_ready && (code == EN_UPDATE || code == EN_CHANGE)) ChangedOnce(L"toolSearch", Fx::WindowText((HWND)lParam));
        return TRUE;
    }
    return CFrameWndEx::OnCommand(wParam, lParam);
}
}

CWnd* MakeControlsWindow()
{
    StartValue(L"toolPalette", L"Iron");
    StartValue(L"toolSearch", L"");
    auto* frame = new CControlsFrame;
    CRect r(0, 0, 1100, 760);
    AdjustWindowRectEx(&r, WS_OVERLAPPEDWINDOW, FALSE, 0);
    r.MoveToXY(40, 40);
    frame->Create(NULL, Fx::Title(L"controls"), WS_OVERLAPPEDWINDOW, r);
    return frame;
}
