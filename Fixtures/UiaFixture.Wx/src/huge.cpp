// Window "huge": a 10,000-item list, a 5,000-row list view, a deep tree and a panel of 1,500 buttons.
#include "fixture.h"

#include <wx/listctrl.h>
#include <wx/treectrl.h>

namespace
{
class HugeFrame : public wxFrame
{
public:
    HugeFrame() : wxFrame(nullptr, wxID_ANY, wxString::Format("UIA Fixture: huge (%s)", FrameworkKey()), wxPoint(60, 60))
    {
        auto* panel = new wxPanel(this);

        // The native list box and list view (wxListBox, wxListCtrl): what wx uses for these on Windows.
        auto* list = Named(new wxListBox(panel, Id::hugeList, wxPoint(10, 10), wxSize(220, 300)), "Huge list");
        wxArrayString items;
        items.reserve(g_opt.items);
        for (int i = 1; i <= g_opt.items; i++) items.Add("Item " + Digits(i, 5));
        list->Append(items);

        auto* view = Named(new wxListCtrl(panel, Id::hugeView, wxPoint(240, 10), wxSize(360, 300), wxLC_REPORT), "Huge view");
        view->AppendColumn("Row", wxLIST_FORMAT_LEFT, 100);
        view->AppendColumn("Value", wxLIST_FORMAT_LEFT, 100);
        view->AppendColumn("State", wxLIST_FORMAT_LEFT, 100);
        view->Freeze();
        for (int i = 1; i <= g_opt.items / 2; i++)
        {
            const long row = view->InsertItem(i - 1, "Row " + Digits(i, 5));
            view->SetItem(row, 1, wxString::Format("%d", i * 3));
            view->SetItem(row, 2, i % 2 == 0 ? "on" : "off");
        }
        view->Thaw();

        // The native tree (wxTreeCtrl), fully expanded.
        auto* tree = Named(new wxTreeCtrl(panel, Id::deepTree, wxPoint(610, 10), wxSize(370, 300),
                                          wxTR_HAS_BUTTONS | wxTR_LINES_AT_ROOT | wxTR_HIDE_ROOT),
                           "Deep tree");
        const wxTreeItemId root = tree->AddRoot("");
        const wxTreeItemId first = tree->AppendItem(root, "Level 01");
        wxTreeItemId node = first;
        for (int d = 2; d <= 40; d++) node = tree->AppendItem(node, "Level " + TwoDigits(d));
        for (int s = 1; s <= 200; s++) tree->AppendItem(root, "Sibling " + Digits(s, 3));
        tree->ExpandAllChildren(first);

        // A scrolling panel of 1,500 buttons and "Last button", flowing in rows.
        auto* buttons = Named(new wxScrolledWindow(panel, Id::buttonPanel, wxPoint(10, 320), wxSize(970, 330), wxVSCROLL), "Button panel");
        const int perRow = 10;
        auto place = [&](int index, int id, const wxString& text)
        {
            const wxPoint at(3 + (index % perRow) * 96, 3 + (index / perRow) * 30);
            return Fx(new wxButton(buttons, id, text, at, wxSize(90, 24)));
        };
        for (int b = 1; b <= 1500; b++) place(b - 1, Id::HugeButton(b), "Button " + Digits(b, 4));
        auto* last = place(1500, Id::lastButton, "Last button");
        last->Bind(wxEVT_BUTTON, [](wxCommandEvent&) { Log("last-button"); });
        buttons->SetVirtualSize(perRow * 96 + 6, (1501 / perRow + 1) * 30 + 6);
        buttons->SetScrollRate(0, 10);

        AddFaultControls(panel, 660);
        SetClientSize(1000, 700);
    }
};
}

wxFrame* CreateHugeFrame() { return new HugeFrame(); }
