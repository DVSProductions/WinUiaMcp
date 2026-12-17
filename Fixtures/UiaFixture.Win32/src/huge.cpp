// The "huge" scenario: a 10,000-item list box, a 5,000-row list view, a deep tree and a scrolling
// panel of 1,500 buttons.
#include "fixture.h"

namespace
{
enum : int
{
    IdHugeList = 501,
    IdHugeView = 502,
    IdDeepTree = 503,
    IdButtonPanel = 504,
    IdButtonFirst = 2000,  // button0001 = 2001, ...
    IdLastButton = 3501,
};

HTREEITEM AddNode(HWND tree, HTREEITEM parent, const std::wstring& text)
{
    TVINSERTSTRUCTW ins{};
    ins.hParent = parent;
    ins.hInsertAfter = TVI_LAST;
    ins.item.mask = TVIF_TEXT;
    ins.item.pszText = const_cast<wchar_t*>(text.c_str());
    return reinterpret_cast<HTREEITEM>(SendMessageW(tree, TVM_INSERTITEMW, 0, reinterpret_cast<LPARAM>(&ins)));
}
}  // namespace

HWND CreateHugeWindow()
{
    const std::wstring title = L"UIA Fixture: huge (" + std::wstring(kKey) + L")";
    HWND w = CreateHandled(kMainClass, 0, title.c_str(), WS_OVERLAPPEDWINDOW | WS_CLIPCHILDREN, 0, 0, 100, 100, nullptr, nullptr,
                           [](HWND, UINT m, WPARAM wp, LPARAM, bool& handled) -> LRESULT {
                               if (m == WM_COMMAND && LOWORD(wp) == IdLastButton)
                               {
                                   handled = true;
                                   Log(L"last-button");
                               }
                               else if (m == WM_DESTROY) PostQuitMessage(0);
                               return 0;
                           });
    if (!w) return nullptr;
    PlaceClient(w, 60, 60, 1000, 700);

    HWND list = Make(w, WC_LISTBOXW, L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | LBS_NOTIFY | LBS_NOINTEGRALHEIGHT, 10, 10, 220, 300, IdHugeList,
                     WS_EX_CLIENTEDGE);
    SetAccName(list, L"Huge list");
    SendMessageW(list, WM_SETREDRAW, FALSE, 0);
    SendMessageW(list, LB_INITSTORAGE, static_cast<WPARAM>(g_opt.items), static_cast<LPARAM>(g_opt.items) * 24);
    for (int i = 1; i <= g_opt.items; i++)
    {
        const std::wstring t = L"Item " + Pad(i, 5);
        SendMessageW(list, LB_ADDSTRING, 0, reinterpret_cast<LPARAM>(t.c_str()));
    }
    SendMessageW(list, WM_SETREDRAW, TRUE, 0);

    HWND view = Make(w, WC_LISTVIEWW, L"", WS_VISIBLE | WS_TABSTOP | LVS_REPORT | LVS_SHOWSELALWAYS, 240, 10, 360, 300, IdHugeView,
                     WS_EX_CLIENTEDGE);
    SetAccName(view, L"Huge view");
    ListView_SetExtendedListViewStyle(view, LVS_EX_FULLROWSELECT | LVS_EX_DOUBLEBUFFER);
    const wchar_t* const columns[] = {L"Row", L"Value", L"State"};
    for (int c = 0; c < 3; c++)
    {
        LVCOLUMNW col{LVCF_TEXT | LVCF_WIDTH};
        col.pszText = const_cast<wchar_t*>(columns[c]);
        col.cx = S(100);
        SendMessageW(view, LVM_INSERTCOLUMNW, static_cast<WPARAM>(c), reinterpret_cast<LPARAM>(&col));
    }
    SendMessageW(view, WM_SETREDRAW, FALSE, 0);
    SendMessageW(view, LVM_SETITEMCOUNT, static_cast<WPARAM>(g_opt.items / 2), 0);
    for (int i = 1; i <= g_opt.items / 2; i++)
    {
        std::wstring row = L"Row " + Pad(i, 5), value = Num(static_cast<long long>(i) * 3), state = i % 2 == 0 ? L"on" : L"off";
        LVITEMW it{LVIF_TEXT};
        it.iItem = i - 1;
        it.pszText = row.data();
        const int at = static_cast<int>(SendMessageW(view, LVM_INSERTITEMW, 0, reinterpret_cast<LPARAM>(&it)));
        LVITEMW sub{};
        sub.iSubItem = 1;
        sub.pszText = value.data();
        SendMessageW(view, LVM_SETITEMTEXTW, static_cast<WPARAM>(at), reinterpret_cast<LPARAM>(&sub));
        sub.iSubItem = 2;
        sub.pszText = state.data();
        SendMessageW(view, LVM_SETITEMTEXTW, static_cast<WPARAM>(at), reinterpret_cast<LPARAM>(&sub));
    }
    SendMessageW(view, WM_SETREDRAW, TRUE, 0);

    HWND tree = Make(w, WC_TREEVIEWW, L"", WS_VISIBLE | WS_TABSTOP | TVS_HASBUTTONS | TVS_HASLINES | TVS_LINESATROOT | TVS_SHOWSELALWAYS, 610,
                     10, 370, 300, IdDeepTree, WS_EX_CLIENTEDGE);
    SetAccName(tree, L"Deep tree");
    std::vector<HTREEITEM> chain;
    HTREEITEM node = TVI_ROOT;
    for (int d = 1; d <= 40; d++)
    {
        node = AddNode(tree, node, L"Level " + Pad(d, 2));
        chain.push_back(node);
    }
    for (int s = 1; s <= 200; s++) AddNode(tree, TVI_ROOT, L"Sibling " + Pad(s, 3));
    for (HTREEITEM n : chain) SendMessageW(tree, TVM_EXPAND, TVE_EXPAND, reinterpret_cast<LPARAM>(n));

    // 1,500 buttons in rows, as a flow layout panel lays them out (90 x 24 with a 3 px margin).
    HWND panel = MakeScrollPanel(w, 10, 320, 970, 330, IdButtonPanel);
    SetAccName(panel, L"Button panel");
    RECT pc;
    GetClientRect(panel, &pc);
    const int perRow = std::max(1, (MulDiv(pc.right, 96, static_cast<int>(GetDpiForWindow(panel))) - 6) / 96);
    SendMessageW(panel, WM_SETREDRAW, FALSE, 0);
    int b = 0;
    for (; b < 1501; b++)
    {
        const int x = 3 + (b % perRow) * 96, y = 3 + (b / perRow) * 30;
        const bool last = b == 1500;
        const std::wstring text = last ? L"Last button" : L"Button " + Pad(b + 1, 4);
        Make(panel, WC_BUTTONW, text.c_str(), WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, x, y, 90, 24, last ? IdLastButton : IdButtonFirst + b + 1);
    }
    SetScrollContent(panel, 3 + ((b + perRow - 1) / perRow) * 30 + 3);
    SendMessageW(panel, WM_SETREDRAW, TRUE, 0);
    InvalidateRect(panel, nullptr, TRUE);

    AddFaultControls(w, 660);
    return w;
}
