// The MFC fixture app of the WinUiaMcp scenario suite: see Fixtures/CONTRACT.md.
//
//   UiaFixture.Mfc.exe <settings|big|huge|controls> --out <log> [--no-activate] [options]
#include "stdafx.h"
#include "Fixture.h"
#include "target_state.h"
#include "Windows.h"

class CFixtureApp : public CWinAppEx
{
public:
    BOOL InitInstance() override;
    int ExitInstance() override;

    // The feature pack keeps tool bar, docking and window placement state in the registry; this app
    // keeps none (the same layout on every start, nothing left behind).
    BOOL LoadState(LPCTSTR, CFrameImpl*) override { return TRUE; }
    BOOL SaveState(LPCTSTR, CFrameImpl*) override { return TRUE; }
    BOOL CleanState(LPCTSTR) override { return TRUE; }
    BOOL LoadWindowPlacement(CRect&, int&, int&) override { return FALSE; }
    BOOL StoreWindowPlacement(const CRect&, int, int) override { return TRUE; }
    BOOL ReloadWindowPlacement(CFrameWnd*) override { return FALSE; }
    void OnClosingMainFrame(CFrameImpl*) override {}

private:
    bool m_started = false;
};

CFixtureApp theApp;

BOOL CFixtureApp::InitInstance()
{
    INITCOMMONCONTROLSEX icc = {sizeof(icc), ICC_WIN95_CLASSES | ICC_DATE_CLASSES | ICC_LINK_CLASS | ICC_STANDARD_CLASSES |
                                                 ICC_USEREX_CLASSES | ICC_BAR_CLASSES | ICC_TAB_CLASSES | ICC_UPDOWN_CLASS |
                                                 ICC_PROGRESS_CLASS | ICC_LISTVIEW_CLASSES | ICC_TREEVIEW_CLASSES};
    InitCommonControlsEx(&icc);
    CWinAppEx::InitInstance();
    AfxOleInit();
    AfxInitRichEdit5();
    EnableLoadWindowPlacement(FALSE);
    InitContextMenuManager();
    InitTooltipManager();
    CMFCVisualManager::SetDefaultManager(RUNTIME_CLASS(CMFCVisualManagerWindows));
    CMFCPopupMenu::SetForceMenuFocus(FALSE);

    CString error;
    if (!Fx::Parse(__argc, __wargv, error))
    {
        Fx::Log(L"error " + error);
        return FALSE;
    }
    TargetState_Install();
    Fx::InstallActivationGuard();
    Fx::Log(L"started " + Fx::O.scenario + L" " + Fx::Key() + L" pid=" + Fx::Int(GetCurrentProcessId()));
    m_started = true;

    CWnd* main = nullptr;
    if (Fx::O.scenario == L"settings") main = MakeSettingsWindow();
    else if (Fx::O.scenario == L"big") main = MakeBigWindow();
    else if (Fx::O.scenario == L"huge") main = MakeHugeWindow();
    else if (Fx::O.scenario == L"controls") main = MakeControlsWindow();
    else
    {
        Fx::Log(L"error unknown scenario " + Fx::O.scenario);
        return FALSE;
    }
    if (main == nullptr || main->GetSafeHwnd() == NULL)
    {
        Fx::Log(L"error the main window was not created");
        return FALSE;
    }
    m_pMainWnd = main;

    // --busy W/P: the UI thread works W ms every P ms, like an app painting a live picture on it; a
    // thread timer, so it keeps ticking inside modal dialogs and message boxes.
    if (Fx::O.busyWorkMs > 0 && Fx::O.busyPeriodMs > 0)
    {
        int work = Fx::O.busyWorkMs;
        Fx::Every(Fx::O.busyPeriodMs, [work] { Sleep(work); return true; });
    }

    Fx::Show(main);
    Fx::Log(L"shown " + Fx::WindowText(main));
    OnMainWindowShown(main);
    return TRUE;
}

int CFixtureApp::ExitInstance()
{
    if (m_started) Fx::Log(L"exited");
    return CWinAppEx::ExitInstance();
}
