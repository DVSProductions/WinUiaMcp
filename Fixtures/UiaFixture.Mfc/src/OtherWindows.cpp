// The Windows page: a modeless tool window, MDI documents (CMDIFrameWnd), the system message box,
// color and font dialogs, and a pane with a feature-pack context menu; plus the "Open project" dialog.
#include "stdafx.h"
#include "Controls.h"
#include "resource.h"

namespace
{
/// "Tool window": a modeless dialog owned by the main window.
class CToolWindow : public THandlers<CDialogEx>
{
public:
    explicit CToolWindow(CWnd* owner) : THandlers<CDialogEx>(IDD_TOOL_WINDOW, owner) {}

protected:
    BOOL OnInitDialog() override
    {
        THandlers<CDialogEx>::OnInitDialog();
        auto* note = Edit(L"", CRect(12, 12, 282, 35), IDC_TOOL_NOTE);
        Name(note, L"Note");
        commands[IDC_TOOL_NOTE] = [note](UINT code) { if (code == EN_CHANGE) Fx::Changed(L"toolNote", Fx::WindowText(note)); };
        Button(L"Close", CRect(200, 70, 280, 95), IDC_TOOL_CLOSE, [this] { DestroyWindow(); });
        return FALSE;
    }
    void OnOK() override {}
    void OnCancel() override { DestroyWindow(); }
    void PostNcDestroy() override
    {
        Fx::Log(L"tool window closed");
        delete this;
    }
};

/// One MDI document: a multi-line edit box filling the child window.
class CDocumentChild : public CMDIChildWnd
{
public:
    explicit CDocumentChild(int n) : m_n(n) {}

protected:
    int OnCreate(LPCREATESTRUCT cs)
    {
        if (CMDIChildWnd::OnCreate(cs) == -1) return -1;
        m_text.CreateEx(0, L"EDIT", L"Document " + Fx::Int(m_n), WS_CHILD | WS_VISIBLE | WS_VSCROLL | ES_MULTILINE | ES_AUTOVSCROLL | ES_WANTRETURN,
                        CRect(0, 0, 10, 10), this, m_n == 1 ? IDC_DOCUMENT_TEXT_1 : IDC_DOCUMENT_TEXT_2);
        m_text.SetFont(CFont::FromHandle(Fx::Font()));
        Name(&m_text, L"Document text");
        return 0;
    }
    void OnSize(UINT type, int cx, int cy)
    {
        CMDIChildWnd::OnSize(type, cx, cy);
        if (m_text.GetSafeHwnd() != NULL) m_text.MoveWindow(0, 0, cx, cy);
    }
    BOOL OnCommand(WPARAM wParam, LPARAM lParam) override
    {
        if (lParam != 0 && (HWND)lParam == m_text.GetSafeHwnd())
        {
            if (HIWORD(wParam) == EN_CHANGE) Fx::Changed(L"document" + Fx::Int(m_n), Fx::WindowText(&m_text));
            return TRUE;
        }
        return CMDIChildWnd::OnCommand(wParam, lParam);
    }
    void OnMDIActivate(BOOL activate, CWnd* activated, CWnd* deactivated)
    {
        CMDIChildWnd::OnMDIActivate(activate, activated, deactivated);
        if (activate) Fx::Changed(L"mdiActive", L"Document " + Fx::Int(m_n));
    }
    DECLARE_MESSAGE_MAP()

private:
    int m_n;
    CEdit m_text;
};

BEGIN_MESSAGE_MAP(CDocumentChild, CMDIChildWnd)
    ON_WM_CREATE()
    ON_WM_SIZE()
    ON_WM_MDIACTIVATE()
END_MESSAGE_MAP()

/// "Documents": an MDI frame (MFC's CMDIFrameWnd) owned by the main window, with two documents.
class CDocumentsFrame : public CMDIFrameWnd
{
protected:
    BOOL OnCreateClient(LPCREATESTRUCT cs, CCreateContext*) override { return CreateClient(cs, nullptr); }
};

/// The pane whose context menu (the feature pack's CMFCPopupMenu) has "Copy value" and "Reset".
class CContextTarget : public CWnd
{
protected:
    afx_msg void OnContextMenu(CWnd*, CPoint pt)
    {
        if (pt.x == -1 && pt.y == -1) // from the keyboard (or a posted WM_CONTEXTMENU): at the pane
        {
            CRect r;
            GetWindowRect(&r);
            pt = CPoint(r.left + 8, r.top + 8);
        }
        CMenu menu;
        menu.CreatePopupMenu();
        menu.AppendMenu(MF_STRING, ID_CONTEXT_COPY, L"Copy value");
        menu.AppendMenu(MF_STRING, ID_CONTEXT_RESET, L"Reset");
        App().GetContextMenuManager()->ShowPopupMenu(menu.Detach(), pt.x, pt.y, this, TRUE, TRUE);
    }
    // In the message map, as MFC routes them: the menu enables an item only when its target has a handler.
    void OnCopy() { Fx::Log(L"menu contextCopy"); }
    void OnReset() { Fx::Log(L"menu contextReset"); }
    static CWinAppEx& App() { return *static_cast<CWinAppEx*>(AfxGetApp()); }
    DECLARE_MESSAGE_MAP()
};

BEGIN_MESSAGE_MAP(CContextTarget, CWnd)
    ON_WM_CONTEXTMENU()
    ON_COMMAND(ID_CONTEXT_COPY, &CContextTarget::OnCopy)
    ON_COMMAND(ID_CONTEXT_RESET, &CContextTarget::OnReset)
END_MESSAGE_MAP()

/// "Open project": a modal dialog with a project name.
class COpenProjectDialog : public THandlers<CDialogEx>
{
public:
    explicit COpenProjectDialog(CWnd* parent) : THandlers<CDialogEx>(IDD_OPEN_PROJECT, parent) {}
    CString name;

protected:
    BOOL OnInitDialog() override
    {
        THandlers<CDialogEx>::OnInitDialog();
        m_box = Edit(L"default.cfg", CRect(12, 12, 302, 35), IDC_PROJECT_NAME);
        Name(m_box, L"Project name");
        Button(L"OK", CRect(130, 70, 210, 95), IDOK, nullptr, BS_DEFPUSHBUTTON);
        Button(L"Cancel", CRect(220, 70, 300, 95), IDCANCEL, nullptr);
        CenterWindow();
        if (Fx::O.noActivate) ShowWindow(SW_SHOWNOACTIVATE);
        return FALSE;
    }
    void OnOK() override
    {
        name = Fx::WindowText(m_box);
        EndDialog(IDOK);
    }

private:
    CEdit* m_box = nullptr;
};

void OpenModeless(CFrameWnd* frame)
{
    auto* w = new CToolWindow(frame);
    w->Create(IDD_TOOL_WINDOW, frame);
    CRect r;
    frame->GetWindowRect(&r);
    w->SetWindowPos(NULL, r.left + 120, r.top + 120, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    Fx::Show(w);
    Fx::Log(L"tool window open");
}

void OpenMdi(CFrameWnd* frame)
{
    auto* host = new CDocumentsFrame;
    CRect owner;
    frame->GetWindowRect(&owner);
    CRect r(0, 0, 600, 400);
    AdjustWindowRectEx(&r, WS_OVERLAPPEDWINDOW, FALSE, 0);
    r.MoveToXY(owner.left + 80, owner.top + 80);
    // An owned frame stays off the taskbar, as the WinForms fixture's (ShowInTaskbar = false).
    host->Create(NULL, L"Documents", WS_OVERLAPPEDWINDOW | WS_CLIPCHILDREN, r, frame, NULL, 0);
    for (int i = 1; i <= 2; i++)
    {
        auto* child = new CDocumentChild(i);
        child->Create(NULL, L"Document " + Fx::Int(i), WS_CHILD | WS_VISIBLE | WS_OVERLAPPEDWINDOW,
                      CRect(20 * i, 20 * i, 20 * i + 280, 20 * i + 160), host);
    }
    Fx::Show(host);
    Fx::Log(L"mdi open");
}
}

CString OpenProjectDialog(CWnd* parent, bool& ok)
{
    COpenProjectDialog d(parent);
    ok = d.DoModal() == IDOK;
    return d.name;
}

void BuildWindowsPage(CPanel& page, CFrameWnd* frame)
{
    Rows rows{page};
    auto opener = [&](const CString& label, const CString& text, UINT id, std::function<void()> open) {
        auto* b = page.Button(text, rows.Next(label, 200, 25), id, open);
        Name(b, label);
    };
    opener(L"Modeless", L"Open tool window", IDC_OPEN_MODELESS, [frame] { OpenModeless(frame); });
    opener(L"MDI", L"Open documents", IDC_OPEN_MDI, [frame] { OpenMdi(frame); });
    opener(L"Message box", L"Ask a question", IDC_OPEN_MESSAGE_BOX, [frame] {
        int r = ::MessageBoxW(frame->GetSafeHwnd(), L"Discard the changes?", L"UIA Fixture", MB_YESNO | MB_ICONQUESTION);
        Fx::Changed(L"messageBox", r == IDYES ? L"Yes" : L"No");
    });
    opener(L"Color dialog", L"Choose color", IDC_OPEN_COLOR, [frame] {
        CColorDialog d(RGB(255, 0, 0), CC_FULLOPEN | CC_RGBINIT, frame);
        if (d.DoModal() == IDOK)
        {
            COLORREF c = d.GetColor();
            CString s;
            s.Format(L"#%02X%02X%02X", GetRValue(c), GetGValue(c), GetBValue(c));
            Fx::Changed(L"color", s);
        }
        else Fx::Changed(L"color", L"canceled");
    });
    opener(L"Font dialog", L"Choose font", IDC_OPEN_FONT, [frame] {
        LOGFONT lf = {};
        CClientDC dc(frame);
        lf.lfHeight = -MulDiv(10, dc.GetDeviceCaps(LOGPIXELSY), 72);
        wcscpy_s(lf.lfFaceName, L"Segoe UI");
        CFontDialog d(&lf, CF_SCREENFONTS | CF_INITTOLOGFONTSTRUCT, nullptr, frame);
        if (d.DoModal() == IDOK) Fx::Changed(L"font", d.GetFaceName() + L" " + Fx::Num(d.GetSize() / 10.0));
        else Fx::Changed(L"font", L"canceled");
    });
    auto* target = page.Add(new CContextTarget, PanelClass(), L"", WS_VISIBLE | WS_BORDER, rows.Next(L"Context menu", 200, 60), IDC_CONTEXT_TARGET);
    Name(target, L"Context menu target");
}
