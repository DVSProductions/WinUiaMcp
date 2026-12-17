#include "stdafx.h"
#include "Faults.h"
#include "Ids.h"
#include "Windows.h"

namespace
{
/// The "huge" window: a 10,000-item list, a 5,000-row list view, a deep tree and a panel of 1,500 buttons.
class CHugeFrame : public CFrameWnd
{
protected:
    int OnCreate(LPCREATESTRUCT cs);
    DECLARE_MESSAGE_MAP()

private:
    CPanel m_view;
};

BEGIN_MESSAGE_MAP(CHugeFrame, CFrameWnd)
    ON_WM_CREATE()
END_MESSAGE_MAP()

int CHugeFrame::OnCreate(LPCREATESTRUCT cs)
{
    if (CFrameWnd::OnCreate(cs) == -1) return -1;
    const auto& o = Fx::O;
    m_view.CreatePanel(this, CRect(0, 0, 0, 0), AFX_IDW_PANE_FIRST);

    auto* list = m_view.Add(new CListBox, L"LISTBOX", L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | LBS_NOTIFY | LBS_NOINTEGRALHEIGHT,
                            CRect(10, 10, 230, 310), IDC_HUGE_LIST, WS_EX_CLIENTEDGE);
    Name(list, L"Huge list");
    list->SetRedraw(FALSE);
    list->InitStorage(o.items, o.items * 12 * sizeof(wchar_t));
    for (int i = 1; i <= o.items; i++) list->AddString(L"Item " + Fx::Pad(i, 5));
    list->SetRedraw(TRUE);

    auto* view = m_view.Add(new CMFCListCtrl, WC_LISTVIEW, L"", WS_VISIBLE | WS_TABSTOP | LVS_REPORT | LVS_SHOWSELALWAYS,
                            CRect(240, 10, 600, 310), IDC_HUGE_VIEW, WS_EX_CLIENTEDGE);
    Name(view, L"Huge view");
    view->SetExtendedStyle(LVS_EX_FULLROWSELECT | LVS_EX_DOUBLEBUFFER);
    view->InsertColumn(0, L"Row", LVCFMT_LEFT, 100);
    view->InsertColumn(1, L"Value", LVCFMT_LEFT, 100);
    view->InsertColumn(2, L"State", LVCFMT_LEFT, 100);
    view->SetRedraw(FALSE);
    view->SetItemCount(o.items / 2);
    for (int i = 1; i <= o.items / 2; i++)
    {
        int item = view->InsertItem(i - 1, L"Row " + Fx::Pad(i, 5));
        view->SetItemText(item, 1, Fx::Int(i * 3));
        view->SetItemText(item, 2, i % 2 == 0 ? L"on" : L"off");
    }
    view->SetRedraw(TRUE);

    auto* tree = m_view.Add(new CTreeCtrl, WC_TREEVIEW, L"",
                            WS_VISIBLE | WS_TABSTOP | TVS_HASBUTTONS | TVS_HASLINES | TVS_LINESATROOT | TVS_SHOWSELALWAYS,
                            CRect(610, 10, 980, 310), IDC_DEEP_TREE, WS_EX_CLIENTEDGE);
    Name(tree, L"Deep tree");
    std::vector<HTREEITEM> chain;
    HTREEITEM node = TVI_ROOT;
    for (int d = 1; d <= 40; d++)
    {
        node = tree->InsertItem(L"Level " + Fx::Pad(d, 2), node);
        chain.push_back(node);
    }
    for (int s = 1; s <= 200; s++) tree->InsertItem(L"Sibling " + Fx::Pad(s, 3));
    for (HTREEITEM h : chain) tree->Expand(h, TVE_EXPAND);

    // The button panel scrolls (a flow of 90 x 24 buttons, 3 px apart, as WinForms' FlowLayoutPanel lays them out).
    auto* panel = m_view.Own(new CPanel);
    panel->CreatePanel(&m_view, CRect(10, 320, 980, 650), IDC_BUTTON_PANEL, WS_VSCROLL);
    Name(panel, L"Button panel");
    CRect client;
    panel->GetClientRect(&client);
    const int cellW = 96, cellH = 30;
    int perRow = max(1, (client.Width() - 3) / cellW);
    auto place = [&](int index) {
        int x = 3 + (index % perRow) * cellW, y = 3 + (index / perRow) * cellH;
        return CRect(x, y, x + 90, y + 24);
    };
    for (int b = 1; b <= 1500; b++)
        panel->Button(L"Button " + Fx::Pad(b, 4), place(b - 1), IDC_PANEL_BUTTON_FIRST + b, nullptr);
    panel->Button(L"Last button", place(1500), IDC_LAST_BUTTON, [] { Fx::Log(L"last-button"); });
    panel->SetExtent(3 + (1500 / perRow + 1) * cellH + 3);

    AddFaultControls(m_view, 660);
    return 0;
}
}

CWnd* MakeHugeWindow()
{
    auto* frame = new CHugeFrame;
    CRect r(0, 0, 1000, 700);
    AdjustWindowRectEx(&r, WS_OVERLAPPEDWINDOW, FALSE, 0);
    r.MoveToXY(60, 60);
    frame->Create(NULL, Fx::Title(L"huge"), WS_OVERLAPPEDWINDOW, r);
    return frame;
}
