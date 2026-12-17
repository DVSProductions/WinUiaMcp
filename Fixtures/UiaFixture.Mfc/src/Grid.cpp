// The Grid and Properties pages. MFC has no data grid: "Items" is a report-mode CMFCListCtrl with
// in-place editing, as MFC apps build one: a click on a cell edits it (an edit box over Name and
// Value, a drop-down list over Mode), toggles Enabled or runs Action; a header click sorts.
#include "stdafx.h"
#include "Controls.h"

namespace
{
const wchar_t* const kColumns[] = {L"Name", L"Enabled", L"Mode", L"Value", L"Action"};

class CGridList : public CMFCListCtrl
{
public:
    struct Row
    {
        CString name;
        bool enabled;
        CString mode;
        CString value;
    };

    void Populate()
    {
        SetExtendedStyle(LVS_EX_FULLROWSELECT | LVS_EX_GRIDLINES | LVS_EX_DOUBLEBUFFER);
        const int widths[] = {160, 90, 120, 120, 90};
        for (int c = 0; c < 5; c++) InsertColumn(c, kColumns[c], LVCFMT_LEFT, widths[c]);
        SetRedraw(FALSE);
        for (int i = 1; i <= 500; i++)
        {
            m_rows.push_back({L"Item " + Fx::Pad(i, 3), i % 2 == 0, L"Auto", Fx::Int(i * 10)});
            int item = InsertItem(i - 1, m_rows.back().name);
            SetItemData(item, (DWORD_PTR)(i - 1));
            for (int c = 1; c < 5; c++) SetItemText(item, c, Cell(m_rows.back(), c));
        }
        SetRedraw(TRUE);
    }

protected:
    int OnCompareItems(LPARAM a, LPARAM b, int column) override
    {
        const Row& x = m_rows[(size_t)a];
        const Row& y = m_rows[(size_t)b];
        switch (column)
        {
        case 1: return (int)x.enabled - (int)y.enabled;
        case 2: return x.mode.Compare(y.mode);
        case 3:
        {
            double u = 0, v = 0;
            Fx::ParseNumber(x.value, u);
            Fx::ParseNumber(y.value, v);
            return u < v ? -1 : u > v ? 1 : 0;
        }
        case 4: return 0;
        default: return x.name.Compare(y.name);
        }
    }

    void Sort(int column, BOOL ascending, BOOL add) override
    {
        EndEdit(true);
        CMFCListCtrl::Sort(column, ascending, add);
        if (column >= 0 && column < 5) Fx::Changed(L"grid.sort", CString(kColumns[column]) + (ascending ? L" Ascending" : L" Descending"));
    }

    afx_msg BOOL OnClick(NMHDR* h, LRESULT* result)
    {
        auto* nm = reinterpret_cast<NMITEMACTIVATE*>(h);
        LVHITTESTINFO hit = {};
        hit.pt = nm->ptAction;
        SubItemHitTest(&hit);
        *result = 0;
        if (hit.iItem < 0 || hit.iSubItem < 0) return FALSE;
        Row& row = m_rows[(size_t)GetItemData(hit.iItem)];
        switch (hit.iSubItem)
        {
        case 1:
            row.enabled = !row.enabled;
            SetItemText(hit.iItem, 1, Cell(row, 1));
            Fx::Changed(L"grid[" + row.name + L",Enabled]", row.enabled ? L"True" : L"False");
            break;
        case 4: Fx::Log(L"grid run " + row.name); break;
        default: BeginEdit(hit.iItem, hit.iSubItem); break;
        }
        return FALSE;
    }

    afx_msg BOOL OnBeginScroll(NMHDR*, LRESULT* result)
    {
        EndEdit(true);
        *result = 0;
        return FALSE;
    }

    BOOL OnCommand(WPARAM wParam, LPARAM lParam) override
    {
        UINT id = LOWORD(wParam), code = HIWORD(wParam);
        if (id == IDC_GRID_EDIT && code == EN_KILLFOCUS) { EndEdit(true); return TRUE; }
        if (id == IDC_GRID_COMBO)
        {
            if (code == CBN_SELENDOK || code == CBN_KILLFOCUS) EndEdit(true);
            else if (code == CBN_SELENDCANCEL) EndEdit(false);
            return TRUE;
        }
        return CMFCListCtrl::OnCommand(wParam, lParam);
    }

    BOOL PreTranslateMessage(MSG* msg) override
    {
        if (msg->message == WM_KEYDOWN && m_item >= 0 && (msg->wParam == VK_RETURN || msg->wParam == VK_ESCAPE))
        {
            EndEdit(msg->wParam == VK_RETURN);
            return TRUE;
        }
        return CMFCListCtrl::PreTranslateMessage(msg);
    }

    DECLARE_MESSAGE_MAP()

private:
    static CString Cell(const Row& r, int column)
    {
        switch (column)
        {
        case 0: return r.name;
        case 1: return r.enabled ? L"True" : L"False";
        case 2: return r.mode;
        case 3: return r.value;
        default: return L"Run";
        }
    }

    void BeginEdit(int item, int column)
    {
        EndEdit(true);
        EnsureVisible(item, FALSE);
        CRect r;
        GetSubItemRect(item, column, LVIR_LABEL, r);
        const Row& row = m_rows[(size_t)GetItemData(item)];
        m_item = item;
        m_column = column;
        if (column == 2)
        {
            if (m_combo.GetSafeHwnd() == NULL)
            {
                m_combo.Create(WS_CHILD | WS_VSCROLL | CBS_DROPDOWNLIST, CRect(0, 0, 10, 10), this, IDC_GRID_COMBO);
                m_combo.SetFont(CFont::FromHandle(Fx::Font()));
                for (auto* m : {L"Auto", L"Manual", L"Off"}) m_combo.AddString(m);
            }
            m_combo.SelectString(-1, row.mode);
            m_combo.MoveWindow(r.left, r.top - 2, r.Width(), r.Height() + 120);
            m_combo.ShowWindow(SW_SHOW);
            m_combo.SetFocus();
            m_combo.ShowDropDown(TRUE);
        }
        else
        {
            if (m_edit.GetSafeHwnd() == NULL)
            {
                m_edit.Create(WS_CHILD | WS_BORDER | ES_AUTOHSCROLL, CRect(0, 0, 10, 10), this, IDC_GRID_EDIT);
                m_edit.SetFont(CFont::FromHandle(Fx::Font()));
            }
            m_edit.SetWindowText(Cell(row, column));
            m_edit.MoveWindow(&r);
            m_edit.ShowWindow(SW_SHOW);
            m_edit.SetFocus();
            m_edit.SetSel(0, -1);
        }
    }

    void EndEdit(bool commit)
    {
        if (m_item < 0) return;
        int item = m_item, column = m_column;
        m_item = m_column = -1;
        CString value;
        if (column == 2)
        {
            int sel = m_combo.GetCurSel();
            if (sel >= 0) m_combo.GetLBText(sel, value);
            m_combo.ShowWindow(SW_HIDE);
        }
        else
        {
            m_edit.GetWindowText(value);
            m_edit.ShowWindow(SW_HIDE);
        }
        if (!commit || item >= GetItemCount()) return;
        Row& row = m_rows[(size_t)GetItemData(item)];
        CString& field = column == 0 ? row.name : column == 2 ? row.mode : row.value;
        if (value == field || (column == 2 && value.IsEmpty())) return;
        CString name = row.name;
        field = value;
        SetItemText(item, column, value);
        Fx::Changed(L"grid[" + name + L"," + kColumns[column] + L"]", value);
    }

    std::vector<Row> m_rows;
    CEdit m_edit;
    CComboBox m_combo;
    int m_item = -1;
    int m_column = -1;
};

BEGIN_MESSAGE_MAP(CGridList, CMFCListCtrl)
    ON_NOTIFY_REFLECT_EX(NM_CLICK, &CGridList::OnClick)
    ON_NOTIFY_REFLECT_EX(LVN_BEGINSCROLL, &CGridList::OnBeginScroll)
END_MESSAGE_MAP()

CString PropertyText(CMFCPropertyGridProperty* p)
{
    if (auto* color = DYNAMIC_DOWNCAST(CMFCPropertyGridColorProperty, p))
    {
        COLORREF c = color->GetColor();
        CString s;
        s.Format(L"#%02X%02X%02X", GetRValue(c), GetGValue(c), GetBValue(c));
        return s;
    }
    const COleVariant& v = p->GetValue();
    switch (v.vt)
    {
    case VT_BOOL: return v.boolVal != VARIANT_FALSE ? L"True" : L"False";
    case VT_R8: return Fx::Num(v.dblVal);
    case VT_R4: return Fx::Num(v.fltVal);
    case VT_I4: return Fx::Int(v.lVal);
    case VT_BSTR: return CString(v.bstrVal);
    default: return CString();
    }
}
}

void BuildGridPage(CPanel& page)
{
    auto* grid = page.Add(new CGridList, WC_LISTVIEW, L"", WS_VISIBLE | WS_TABSTOP | LVS_REPORT | LVS_SHOWSELALWAYS | LVS_SINGLESEL,
                          CRect(0, 0, 1080, 640), IDC_GRID, WS_EX_CLIENTEDGE);
    Name(grid, L"Items");
    grid->Populate();
    page.messages[WM_SIZE] = [grid](WPARAM, LPARAM l) -> LRESULT {
        grid->SetWindowPos(NULL, 0, 0, LOWORD(l), HIWORD(l), SWP_NOZORDER | SWP_NOACTIVATE);
        return 0;
    };
}

void BuildPropertiesPage(CPanel& page)
{
    // CMFCPropertyGridCtrl: the feature pack's property grid.
    auto* grid = page.Own(new CMFCPropertyGridCtrl);
    grid->Create(WS_CHILD | WS_VISIBLE | WS_TABSTOP | WS_BORDER, CRect(0, 0, 1080, 640), &page, IDC_PROPERTIES);
    grid->SetWindowText(L"Properties");
    grid->EnableHeaderCtrl(FALSE);
    grid->EnableDescriptionArea();
    grid->SetVSDotNetLook();
    grid->MarkModifiedProperties();

    auto* camera = new CMFCPropertyGridProperty(L"Camera");
    camera->AddSubItem(new CMFCPropertyGridProperty(L"Name", COleVariant(L"Model A"), L"The camera's name"));
    camera->AddSubItem(new CMFCPropertyGridProperty(L"Emissivity", COleVariant(0.95), L"The emissivity of the measured surface"));
    camera->AddSubItem(new CMFCPropertyGridProperty(L"Enabled", COleVariant((long)1, VT_BOOL), L"Whether the camera is used"));
    auto* mode = new CMFCPropertyGridProperty(L"Mode", COleVariant(L"Auto"), L"How the camera is driven");
    for (auto* m : {L"Auto", L"Manual", L"Off"}) mode->AddOption(m);
    mode->AllowEdit(FALSE);
    camera->AddSubItem(mode);
    grid->AddProperty(camera);

    auto* look = new CMFCPropertyGridProperty(L"Look");
    look->AddSubItem(new CMFCPropertyGridColorProperty(L"Color", RGB(255, 0, 0), NULL, L"The color of the frame"));
    look->AddSubItem(new CMFCPropertyGridProperty(L"Started", COleVariant(L"15.06.2026 08:30"), L"When the camera was started"));
    grid->AddProperty(look);
    Name(grid, L"Properties");

    page.messages[AFX_WM_PROPERTY_CHANGED] = [](WPARAM, LPARAM l) -> LRESULT {
        auto* p = reinterpret_cast<CMFCPropertyGridProperty*>(l);
        if (p != nullptr) Fx::Changed(L"prop." + CString(p->GetName()), PropertyText(p));
        return 0;
    };
    page.messages[WM_SIZE] = [grid](WPARAM, LPARAM l) -> LRESULT {
        grid->SetWindowPos(NULL, 0, 0, LOWORD(l), HIWORD(l), SWP_NOZORDER | SWP_NOACTIVATE);
        return 0;
    };
}
