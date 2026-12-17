#include "stdafx.h"
#include "Controls.h"

namespace
{
CString ListText(CListBox* list, int i)
{
    CString s;
    if (i >= 0) list->GetText(i, s);
    return s;
}

CString ComboItem(CComboBox* c)
{
    CString s;
    int i = c->GetCurSel();
    if (i >= 0) c->GetLBText(i, s);
    return s;
}

// ---------------------------------------------------------------- odd controls

/// A list box that draws its own items (owner-drawn, with strings).
class COwnerDrawnList : public CListBox
{
public:
    void MeasureItem(LPMEASUREITEMSTRUCT mis) override { mis->itemHeight = 20; }
    void DrawItem(LPDRAWITEMSTRUCT dis) override
    {
        if (dis->itemID == (UINT)-1) return;
        CDC dc;
        dc.Attach(dis->hDC);
        bool selected = (dis->itemState & ODS_SELECTED) != 0;
        dc.FillSolidRect(&dis->rcItem, GetSysColor(selected ? COLOR_HIGHLIGHT : COLOR_WINDOW));
        dc.SetTextColor(GetSysColor(selected ? COLOR_HIGHLIGHTTEXT : COLOR_WINDOWTEXT));
        dc.SetBkMode(TRANSPARENT);
        CString text;
        GetText(dis->itemID, text);
        CRect r = dis->rcItem;
        r.left += 4;
        dc.DrawText(text, &r, DT_LEFT | DT_VCENTER | DT_SINGLELINE);
        if (dis->itemState & ODS_FOCUS) dc.DrawFocusRect(&dis->rcItem);
        dc.Detach();
    }
};

/// Three buttons painted on one window, with no accessibility of their own: UIA sees one pane.
class CPaintedButtons : public CWnd
{
public:
    static constexpr const wchar_t* Labels[3] = {L"One", L"Two", L"Three"};

protected:
    CRect Box(int i) const
    {
        CRect c;
        GetClientRect(&c);
        int w = c.Width() / 3;
        return CRect(i * w + 2, 2, i * w + w - 2, c.Height() - 2);
    }
    afx_msg void OnPaint()
    {
        CPaintDC dc(this);
        CFont* old = dc.SelectObject(CFont::FromHandle(Fx::Font()));
        dc.SetBkMode(TRANSPARENT);
        for (int i = 0; i < 3; i++)
        {
            CRect r = Box(i);
            dc.DrawFrameControl(&r, DFC_BUTTON, DFCS_BUTTONPUSH);
            dc.DrawText(Labels[i], &r, DT_CENTER | DT_VCENTER | DT_SINGLELINE);
        }
        dc.SelectObject(old);
    }
    afx_msg void OnLButtonUp(UINT, CPoint pt)
    {
        for (int i = 0; i < 3; i++)
            if (Box(i).PtInRect(pt)) Fx::Log(CString(L"painted ") + Labels[i]);
    }
    DECLARE_MESSAGE_MAP()
};

BEGIN_MESSAGE_MAP(CPaintedButtons, CWnd)
    ON_WM_PAINT()
    ON_WM_LBUTTONUP()
END_MESSAGE_MAP()

/// One window whose accessible object (MFC's IAccessible support) reports three pressable children
/// "Virtual 1..3" (simple child ids) without windows of their own.
class CVirtualButtons : public CWnd
{
public:
    CVirtualButtons() { EnableActiveAccessibility(); }

    static bool Child(const VARIANT& v) { return v.vt == VT_I4 && v.lVal >= 1 && v.lVal <= 3; }
    static bool Self(const VARIANT& v) { return v.vt == VT_I4 && v.lVal == CHILDID_SELF; }

    CRect ChildRect(int n) const
    {
        CRect r;
        GetWindowRect(&r);
        int w = r.Width() / 3;
        return CRect(r.left + (n - 1) * w, r.top, r.left + n * w, r.bottom);
    }

    HRESULT get_accChildCount(long* p) override
    {
        *p = 3;
        return S_OK;
    }
    HRESULT get_accChild(VARIANT v, IDispatch** p) override
    {
        *p = nullptr;
        return Child(v) ? S_FALSE : E_INVALIDARG;
    }
    HRESULT get_accName(VARIANT v, BSTR* p) override
    {
        if (Self(v)) { *p = SysAllocString(L"Virtual buttons"); return S_OK; }
        if (!Child(v)) return E_INVALIDARG;
        *p = CString(L"Virtual " + Fx::Int(v.lVal)).AllocSysString();
        return S_OK;
    }
    HRESULT get_accRole(VARIANT v, VARIANT* p) override
    {
        if (!Self(v) && !Child(v)) return E_INVALIDARG;
        p->vt = VT_I4;
        p->lVal = Self(v) ? ROLE_SYSTEM_GROUPING : ROLE_SYSTEM_PUSHBUTTON;
        return S_OK;
    }
    HRESULT get_accState(VARIANT v, VARIANT* p) override
    {
        if (Self(v)) return CWnd::get_accState(v, p);
        if (!Child(v)) return E_INVALIDARG;
        p->vt = VT_I4;
        p->lVal = STATE_SYSTEM_FOCUSABLE;
        return S_OK;
    }
    HRESULT get_accDefaultAction(VARIANT v, BSTR* p) override
    {
        if (!Child(v)) return Self(v) ? S_FALSE : E_INVALIDARG;
        *p = SysAllocString(L"Press");
        return S_OK;
    }
    HRESULT accDoDefaultAction(VARIANT v) override
    {
        if (!Child(v)) return Self(v) ? DISP_E_MEMBERNOTFOUND : E_INVALIDARG;
        Fx::Log(L"virtual " + Fx::Int(v.lVal));
        return S_OK;
    }
    HRESULT accLocation(long* x, long* y, long* w, long* h, VARIANT v) override
    {
        if (Self(v)) return CWnd::accLocation(x, y, w, h, v);
        if (!Child(v)) return E_INVALIDARG;
        CRect r = ChildRect(v.lVal);
        *x = r.left;
        *y = r.top;
        *w = r.Width();
        *h = r.Height();
        return S_OK;
    }
    HRESULT accHitTest(long x, long y, VARIANT* p) override
    {
        for (int n = 1; n <= 3; n++)
            if (ChildRect(n).PtInRect(CPoint(x, y)))
            {
                p->vt = VT_I4;
                p->lVal = n;
                return S_OK;
            }
        return CWnd::accHitTest(x, y, p);
    }
    HRESULT accNavigate(long dir, VARIANT start, VARIANT* end) override
    {
        end->vt = VT_EMPTY;
        if (Self(start) && (dir == NAVDIR_FIRSTCHILD || dir == NAVDIR_LASTCHILD))
        {
            end->vt = VT_I4;
            end->lVal = dir == NAVDIR_FIRSTCHILD ? 1 : 3;
            return S_OK;
        }
        if (Child(start) && (dir == NAVDIR_NEXT || dir == NAVDIR_PREVIOUS))
        {
            long n = start.lVal + (dir == NAVDIR_NEXT ? 1 : -1);
            if (n < 1 || n > 3) return S_FALSE;
            end->vt = VT_I4;
            end->lVal = n;
            return S_OK;
        }
        return CWnd::accNavigate(dir, start, end);
    }

protected:
    afx_msg void OnPaint()
    {
        CPaintDC dc(this);
        CRect c;
        GetClientRect(&c);
        CFont* old = dc.SelectObject(CFont::FromHandle(Fx::Font()));
        dc.SetBkMode(TRANSPARENT);
        int w = c.Width() / 3;
        for (int i = 0; i < 3; i++)
        {
            CRect r(i * w + 2, 2, i * w + w - 2, c.Height() - 2);
            dc.DrawFrameControl(&r, DFC_BUTTON, DFCS_BUTTONPUSH);
            dc.DrawText(L"Virtual " + Fx::Int(i + 1), &r, DT_CENTER | DT_VCENTER | DT_SINGLELINE);
        }
        dc.SelectObject(old);
    }
    afx_msg void OnLButtonUp(UINT, CPoint pt)
    {
        CRect c;
        GetClientRect(&c);
        int n = pt.x / max(1, c.Width() / 3) + 1;
        if (n >= 1 && n <= 3) Fx::Log(L"virtual " + Fx::Int(n));
    }
    DECLARE_MESSAGE_MAP()
};

BEGIN_MESSAGE_MAP(CVirtualButtons, CWnd)
    ON_WM_PAINT()
    ON_WM_LBUTTONUP()
END_MESSAGE_MAP()

HICON CircleIcon()
{
    // A 16 x 16 blue circle, like the WinForms fixture's icon button.
    HDC screen = ::GetDC(NULL);
    HDC dc = CreateCompatibleDC(screen);
    BITMAPINFO bi = {};
    bi.bmiHeader.biSize = sizeof(bi.bmiHeader);
    bi.bmiHeader.biWidth = 16;
    bi.bmiHeader.biHeight = -16;
    bi.bmiHeader.biPlanes = 1;
    bi.bmiHeader.biBitCount = 32;
    void* bits = nullptr;
    HBITMAP color = CreateDIBSection(dc, &bi, DIB_RGB_COLORS, &bits, NULL, 0);
    auto* px = static_cast<DWORD*>(bits);
    for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
        {
            double dx = x - 7.5, dy = y - 7.5;
            px[y * 16 + x] = dx * dx + dy * dy <= 49.0 ? 0xFF4682B4 : 0x00000000; // steel blue, alpha
        }
    HBITMAP mask = CreateBitmap(16, 16, 1, 1, NULL);
    ICONINFO ii = {TRUE, 0, 0, mask, color};
    HICON icon = CreateIconIndirect(&ii);
    DeleteObject(color);
    DeleteObject(mask);
    DeleteDC(dc);
    ::ReleaseDC(NULL, screen);
    return icon;
}
}

// ==================================================================== 1. Text

void BuildTextPage(CPanel& page)
{
    Rows rows{page};
    auto* single = page.Edit(L"Model A", rows.Next(L"Single line", 260, 23), IDC_SINGLE_LINE);
    Name(single, L"Single line");
    page.commands[IDC_SINGLE_LINE] = [single](UINT code) { if (code == EN_CHANGE) Fx::Changed(L"singleLine", Fx::WindowText(single)); };

    auto* multi = page.Edit(L"line 1\r\nline 2\r\nline 3", rows.Next(L"Multi line", 260, 60), IDC_MULTI_LINE,
                            ES_MULTILINE | ES_AUTOVSCROLL | ES_WANTRETURN | WS_VSCROLL);
    Name(multi, L"Multi line");
    page.commands[IDC_MULTI_LINE] = [multi](UINT code) {
        if (code != EN_CHANGE) return;
        CString text = Fx::WindowText(multi);
        text.Replace(L"\r\n", L"|");
        Fx::Changed(L"multiLine", text);
    };

    // CMFCMaskedEdit: the feature pack's masked box (D = a digit; the dots are literals).
    auto* masked = new CMFCMaskedEdit;
    masked->EnableMask(L"DD DD DDDD", L"__.__.____", L'_');
    masked->EnableGetMaskedCharsOnly(FALSE);
    masked->SetValidChars(L"0123456789");
    page.Add(masked, L"EDIT", L"", WS_VISIBLE | WS_TABSTOP | ES_AUTOHSCROLL, rows.Next(L"Masked date", 120, 23), IDC_MASKED_DATE, WS_EX_CLIENTEDGE);
    masked->SetWindowText(L"15.06.2026");
    Name(masked, L"Masked date");
    page.commands[IDC_MASKED_DATE] = [masked](UINT code) {
        if (code != EN_CHANGE) return;
        CString text;
        masked->GetWindowText(text);
        Fx::Changed(L"maskedDate", text);
    };

    auto* rich = page.Add(new CRichEditCtrl, MSFTEDIT_CLASS, L"", WS_VISIBLE | WS_TABSTOP | ES_MULTILINE | ES_AUTOVSCROLL | WS_VSCROLL,
                          rows.Next(L"Rich text", 260, 60), IDC_RICH_TEXT, WS_EX_CLIENTEDGE);
    rich->SetWindowText(L"Plain and bold text.");
    rich->SetSel(10, 14);
    CHARFORMAT2 cf = {};
    cf.cbSize = sizeof(cf);
    cf.dwMask = CFM_BOLD;
    cf.dwEffects = CFE_BOLD;
    rich->SetSelectionCharFormat(cf);
    rich->SetSel(0, 0);
    rich->SetEventMask(ENM_CHANGE);
    Name(rich, L"Rich text");
    page.commands[IDC_RICH_TEXT] = [rich](UINT code) { if (code == EN_CHANGE) Fx::Changed(L"richText", Fx::WindowText(rich)); };

    auto* password = page.Edit(L"secret", rows.Next(L"Password", 160, 23), IDC_PASSWORD, ES_AUTOHSCROLL | ES_PASSWORD);
    Name(password, L"Password");
    page.commands[IDC_PASSWORD] = [password](UINT code) {
        if (code == EN_CHANGE) Fx::Changed(L"password", L"length " + Fx::Int(password->GetWindowTextLength()));
    };

    auto* readOnly = page.Edit(L"fixed value", rows.Next(L"Read only", 160, 23), IDC_READ_ONLY, ES_AUTOHSCROLL | ES_READONLY);
    Name(readOnly, L"Read only");

    auto* link = page.Add(new CLinkCtrl, WC_LINK, L"<a>Open the manual</a>", WS_VISIBLE | WS_TABSTOP, rows.Next(L"Link", 160, 20), IDC_MANUAL_LINK);
    Name(link, L"Link"); // the link inside it is named by its text
    page.notifies[IDC_MANUAL_LINK] = [](NMHDR* h, LRESULT*) {
        if (h->code != NM_CLICK && h->code != NM_RETURN) return false;
        Fx::Log(L"link manual");
        return true;
    };

    // No accessible name: UI Automation names the box from the label before it.
    page.Label(L"&Serial number:", CRect(12, rows.top + 4, 162, rows.top + 24));
    auto* serial = page.Edit(L"", CRect(170, rows.top, 330, rows.top + 23), IDC_SERIAL_NUMBER);
    page.commands[IDC_SERIAL_NUMBER] = [serial](UINT code) { if (code == EN_CHANGE) Fx::Changed(L"serialNumber", Fx::WindowText(serial)); };
}

// ==================================================================== 2. Choices

void BuildChoicesPage(CPanel& page)
{
    Rows rows{page};
    auto* three = page.Check(L"Use reference", rows.Next(L"Three-state", 260, 24), IDC_THREE_STATE, nullptr, BS_AUTO3STATE);
    Name(three, L"Three-state");
    page.OnClick(IDC_THREE_STATE, [three] {
        int s = three->GetCheck();
        Fx::Changed(L"threeState", s == BST_CHECKED ? L"Checked" : s == BST_INDETERMINATE ? L"Indeterminate" : L"Unchecked");
    });

    CRect group = rows.Next(L"Unit", 300, 52);
    page.Add(new CButton, L"BUTTON", L"Unit", WS_VISIBLE | BS_GROUPBOX, group, IDC_UNIT_GROUP);
    const wchar_t* units[] = {L"Celsius", L"Fahrenheit", L"Kelvin"};
    const UINT unitIds[] = {IDC_UNIT_CELSIUS, IDC_UNIT_FAHRENHEIT, IDC_UNIT_KELVIN};
    for (int i = 0; i < 3; i++)
    {
        CRect r(group.left + 10 + i * 95, group.top + 20, group.left + 100 + i * 95, group.top + 44);
        auto* radio = page.Button(units[i], r, unitIds[i], nullptr, BS_AUTORADIOBUTTON | (i == 0 ? WS_GROUP : 0));
        if (i == 0) radio->SetCheck(BST_CHECKED);
        CString unit = units[i];
        page.OnClick(unitIds[i], [radio, unit] { if (radio->GetCheck() == BST_CHECKED) ChangedOnce(L"unit", unit); });
    }
    StartValue(L"unit", L"Celsius");

    auto* editable = page.Combo(rows.Next(L"Editable combo", 200, 23), IDC_EDITABLE_COMBO, CBS_DROPDOWN | CBS_AUTOHSCROLL | WS_GROUP,
                                {L"Model A", L"Model B", L"Model C"});
    editable->SetWindowText(L"Model A");
    Name(editable, L"Editable combo");
    page.commands[IDC_EDITABLE_COMBO] = [editable](UINT code) {
        if (code == CBN_EDITCHANGE) ChangedOnce(L"editableCombo", Fx::WindowText(editable));
        else if (code == CBN_SELCHANGE) ChangedOnce(L"editableCombo", ComboItem(editable));
    };
    StartValue(L"editableCombo", L"Model A");

    auto* list = page.Combo(rows.Next(L"List combo", 200, 23), IDC_LIST_COMBO, CBS_DROPDOWNLIST, {L"Low", L"Medium", L"High"});
    list->SetCurSel(1);
    Name(list, L"List combo");
    page.commands[IDC_LIST_COMBO] = [list](UINT code) { if (code == CBN_SELCHANGE) ChangedOnce(L"listCombo", ComboItem(list)); };
    StartValue(L"listCombo", L"Medium");

    CRect simpleRect = rows.Next(L"Simple combo", 200, 80);
    auto* simple = page.Combo(simpleRect, IDC_SIMPLE_COMBO, CBS_SIMPLE, {L"Alpha", L"Beta", L"Gamma"}, 0);
    Name(simple, L"Simple combo");
    page.commands[IDC_SIMPLE_COMBO] = [simple](UINT code) { if (code == CBN_SELCHANGE) ChangedOnce(L"simpleCombo", ComboItem(simple)); };

    auto* multi = page.Add(new CListBox, L"LISTBOX", L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | LBS_NOTIFY | LBS_EXTENDEDSEL | LBS_NOINTEGRALHEIGHT,
                           rows.Next(L"Multi-select list", 200, 90), IDC_MULTI_LIST, WS_EX_CLIENTEDGE);
    for (int i = 1; i <= 8; i++) multi->AddString(L"Channel " + Fx::Int(i));
    Name(multi, L"Multi-select list");
    page.commands[IDC_MULTI_LIST] = [multi](UINT code) {
        if (code != LBN_SELCHANGE) return;
        CString joined;
        for (int i = 0; i < multi->GetCount(); i++)
            if (multi->GetSel(i) > 0)
            {
                if (!joined.IsEmpty()) joined += L"|";
                joined += ListText(multi, i);
            }
        ChangedOnce(L"multiList", joined);
    };

    // CCheckListBox: MFC's list of check boxes (an owner-drawn list box).
    auto* checks = page.Own(new CCheckListBox);
    checks->Create(WS_CHILD | WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | WS_BORDER | LBS_OWNERDRAWFIXED | LBS_HASSTRINGS | LBS_NOTIFY | LBS_NOINTEGRALHEIGHT,
                   rows.Next(L"Checked list", 200, 90), &page, IDC_CHECKED_LIST);
    checks->SetFont(CFont::FromHandle(Fx::Font()));
    for (int i = 1; i <= 5; i++) checks->AddString(L"Alarm " + Fx::Int(i));
    Name(checks, L"Checked list");
    page.commands[IDC_CHECKED_LIST] = [checks](UINT code) {
        if (code != CLBN_CHKCHANGE) return;
        CString joined;
        for (int i = 0; i < checks->GetCount(); i++)
            if (checks->GetCheck(i) == BST_CHECKED)
            {
                if (!joined.IsEmpty()) joined += L"|";
                joined += ListText(checks, i);
            }
        Fx::Changed(L"checkedList", joined);
    };

    // A spin box of words: an edit box and feature-pack up-down arrows that step through the items.
    static const wchar_t* const domainItems[] = {L"High", L"Medium", L"Low"};
    auto* domain = page.Edit(L"Low", rows.Next(L"Domain up-down", 120, 23), IDC_DOMAIN_UPDOWN);
    AddSpin(page, domain, IDC_DOMAIN_SPIN, 0, 2, 0, false);
    Name(domain, L"Domain up-down");
    page.notifies[IDC_DOMAIN_SPIN] = [domain](NMHDR* h, LRESULT* result) {
        if (h->code != UDN_DELTAPOS) return false;
        auto* ud = reinterpret_cast<NMUPDOWN*>(h);
        CString current = Fx::WindowText(domain);
        int index = 2;
        for (int i = 0; i < 3; i++)
            if (current == domainItems[i]) index = i;
        index = max(0, min(2, index + (ud->iDelta > 0 ? -1 : 1))); // the up arrow goes toward High
        domain->SetWindowText(domainItems[index]);
        ChangedOnce(L"domainUpDown", domainItems[index]);
        *result = 1; // the arrows keep no position of their own
        return true;
    };
    StartValue(L"domainUpDown", L"Low");

    // A decimal spin box: two decimals in the user's format, 0 to 1000, steps of 1.
    auto value = std::make_shared<double>(12.5);
    auto* dec = page.Edit(Fx::LocalNumber(12.5, 2), rows.Next(L"Decimal up-down", 120, 23), IDC_DECIMAL_UPDOWN);
    AddSpin(page, dec, IDC_DECIMAL_SPIN, 0, 1000, 0, false);
    Name(dec, L"Decimal up-down");
    auto commit = [dec, value](double v) {
        v = max(0.0, min(1000.0, v));
        dec->SetWindowText(Fx::LocalNumber(v, 2));
        if (v != *value)
        {
            *value = v;
            Fx::Changed(L"decimalUpDown", Fx::Num(v));
        }
    };
    page.notifies[IDC_DECIMAL_SPIN] = [dec, value, commit](NMHDR* h, LRESULT* result) {
        if (h->code != UDN_DELTAPOS) return false;
        auto* ud = reinterpret_cast<NMUPDOWN*>(h);
        double typed = *value;
        Fx::ParseNumber(Fx::WindowText(dec), typed);
        commit(typed + (ud->iDelta > 0 ? 1 : -1));
        *result = 1;
        return true;
    };

    auto* track = page.Add(new CSliderCtrl, TRACKBAR_CLASS, L"", WS_VISIBLE | WS_TABSTOP | TBS_HORZ | TBS_AUTOTICKS,
                           rows.Next(L"Track bar", 260, 45), IDC_TRACK_BAR);
    track->SetRange(0, 100);
    track->SetTicFreq(10);
    track->SetPos(30);
    Name(track, L"Track bar");
    StartValue(L"trackBar", L"30");
    page.scrolls[track->GetSafeHwnd()] = [track] { ChangedOnce(L"trackBar", Fx::Int(track->GetPos())); };

    auto* progress = page.Add(new CProgressCtrl, PROGRESS_CLASS, L"", WS_VISIBLE, rows.Next(L"Progress", 260, 23), IDC_PROGRESS_BAR);
    progress->SetRange(0, 100);
    progress->SetPos(65);
    Name(progress, L"Progress");

    // What the app reads when it next looks: typed text in a spin box counts from then on.
    page.Button(L"Log values", rows.Next(L"Check", 120, 25), IDC_LOG_VALUES, [dec, value, domain, commit] {
        double typed = *value;
        if (Fx::ParseNumber(Fx::WindowText(dec), typed)) commit(typed);
        else commit(*value);
        Fx::Log(L"values decimalUpDown=" + Fx::Num(*value) + L" domainUpDown=" + Fx::WindowText(domain));
    });
}

// ==================================================================== 3. Dates

void BuildDatesPage(CPanel& page)
{
    Rows rows{page};
    auto picker = [&](const CString& label, const CString& id, UINT cid, DWORD style, int width, const wchar_t* format) {
        auto* p = page.Add(new CDateTimeCtrl, DATETIMEPICK_CLASS, L"", WS_VISIBLE | WS_TABSTOP | style, rows.Next(label, width, 23), cid);
        if (format != nullptr) p->SetFormat(format);
        SYSTEMTIME t = Fx::Start();
        p->SetTime(&t);
        Name(p, label);
        StartValue(id, Fx::Iso(t));
        page.notifies[cid] = [id](NMHDR* h, LRESULT*) {
            if (h->code != DTN_DATETIMECHANGE) return false;
            auto* c = reinterpret_cast<NMDATETIMECHANGE*>(h);
            ChangedOnce(id, c->dwFlags == GDT_NONE ? CString(L"unchecked") : Fx::Iso(c->st));
            return true;
        };
        return p;
    };
    picker(L"Short date", L"shortDate", IDC_SHORT_DATE, DTS_SHORTDATEFORMAT, 160, nullptr);
    picker(L"Long date", L"longDate", IDC_LONG_DATE, DTS_LONGDATEFORMAT, 260, nullptr);
    picker(L"Time only", L"timeOnly", IDC_TIME_ONLY, DTS_TIMEFORMAT, 120, nullptr);
    picker(L"Custom", L"customDate", IDC_CUSTOM_DATE, DTS_SHORTDATEFORMAT, 160, L"dd.MM.yyyy HH:mm");
    auto* optional = picker(L"Optional date", L"optionalDate", IDC_OPTIONAL_DATE, DTS_SHORTDATEFORMAT | DTS_SHOWNONE, 160, nullptr);
    optional->SetTime((SYSTEMTIME*)nullptr);
    StartValue(L"optionalDate", L"unchecked");

    page.Label(L"Calendar", CRect(12, rows.top + 4, 162, rows.top + 24));
    auto* calendar = page.Add(new CMonthCalCtrl, MONTHCAL_CLASS, L"", WS_VISIBLE | WS_TABSTOP, CRect(170, rows.top, 420, rows.top + 200), IDC_CALENDAR);
    CRect need;
    calendar->GetMinReqRect(&need);
    calendar->SetWindowPos(NULL, 0, 0, need.Width(), need.Height(), SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
    SYSTEMTIME start = Fx::Start();
    calendar->SetCurSel(&start);
    Name(calendar, L"Calendar");
    StartValue(L"calendar", Fx::IsoDate(start));
    page.notifies[IDC_CALENDAR] = [](NMHDR* h, LRESULT*) {
        if (h->code != MCN_SELCHANGE && h->code != MCN_SELECT) return false;
        auto* s = reinterpret_cast<NMSELCHANGE*>(h);
        ChangedOnce(L"calendar", Fx::IsoDate(s->stSelStart));
        return true;
    };
}

// ==================================================================== 4. Lists

void BuildListsPage(CPanel& page)
{
    auto ready = std::make_shared<bool>(false);

    // CMFCListCtrl: the feature pack's list view (its header is a self-drawn CMFCHeaderCtrl).
    auto* details = page.Add(new CMFCListCtrl, WC_LISTVIEW, L"", WS_VISIBLE | WS_TABSTOP | LVS_REPORT | LVS_SHOWSELALWAYS,
                             CRect(12, 12, 532, 272), IDC_DETAILS_VIEW, WS_EX_CLIENTEDGE);
    Name(details, L"Cameras");
    details->SetExtendedStyle(LVS_EX_FULLROWSELECT | LVS_EX_CHECKBOXES | LVS_EX_DOUBLEBUFFER);
    details->InsertColumn(0, L"Serial", LVCFMT_LEFT, 120);
    details->InsertColumn(1, L"Model", LVCFMT_LEFT, 120);
    details->InsertColumn(2, L"Status", LVCFMT_LEFT, 120);
    details->EnableGroupView(TRUE);
    const wchar_t* groupNames[] = {L"USB", L"Ethernet"};
    for (int g = 0; g < 2; g++)
    {
        LVGROUP group = {sizeof(group)};
        group.mask = LVGF_HEADER | LVGF_GROUPID;
        group.pszHeader = const_cast<LPWSTR>(groupNames[g]);
        group.iGroupId = g + 1;
        details->InsertGroup(g, &group);
    }
    for (int i = 1; i <= 200; i++)
    {
        CString serial = L"Camera " + Fx::Pad(i, 3);
        LVITEM item = {};
        item.mask = LVIF_TEXT | LVIF_GROUPID;
        item.iItem = i - 1;
        item.pszText = serial.GetBuffer();
        item.iGroupId = i % 4 == 0 ? 2 : 1;
        int index = details->InsertItem(&item);
        serial.ReleaseBuffer();
        details->SetItemText(index, 1, i % 3 == 0 ? L"Model B" : L"Model A");
        details->SetItemText(index, 2, i % 2 == 0 ? L"connected" : L"offline");
    }
    page.notifies[IDC_DETAILS_VIEW] = [details, ready](NMHDR* h, LRESULT*) {
        if (h->code != LVN_ITEMCHANGED || !*ready) return false;
        auto* nm = reinterpret_cast<NMLISTVIEW*>(h);
        if (nm->iItem < 0 || !(nm->uChanged & LVIF_STATE)) return false;
        CString text = details->GetItemText(nm->iItem, 0);
        if ((nm->uNewState & LVIS_SELECTED) && !(nm->uOldState & LVIS_SELECTED)) Fx::Changed(L"detailsView", text);
        UINT now = nm->uNewState & LVIS_STATEIMAGEMASK, before = nm->uOldState & LVIS_STATEIMAGEMASK;
        if (now != before && now != 0 && before != 0)
            Fx::Changed(L"detailsView.checked", text + L"=" + (now == INDEXTOSTATEIMAGEMASK(2) ? L"True" : L"False"));
        return false;
    };

    auto* icons = page.Add(new CListCtrl, WC_LISTVIEW, L"", WS_VISIBLE | WS_TABSTOP | LVS_ICON | LVS_AUTOARRANGE | LVS_SHOWSELALWAYS,
                           CRect(545, 12, 1065, 272), IDC_ICON_VIEW, WS_EX_CLIENTEDGE);
    Name(icons, L"Icons");
    for (int i = 1; i <= 30; i++) icons->InsertItem(i - 1, L"Icon " + Fx::Pad(i, 2));
    page.notifies[IDC_ICON_VIEW] = [icons, ready](NMHDR* h, LRESULT*) {
        if (h->code != LVN_ITEMCHANGED || !*ready) return false;
        auto* nm = reinterpret_cast<NMLISTVIEW*>(h);
        if (nm->iItem >= 0 && (nm->uChanged & LVIF_STATE) && (nm->uNewState & LVIS_SELECTED) && !(nm->uOldState & LVIS_SELECTED))
            Fx::Changed(L"iconView", icons->GetItemText(nm->iItem, 0));
        return false;
    };

    // A virtual list: 100,000 rows made on demand (LVS_OWNERDATA), found by text (LVN_ODFINDITEM).
    auto* virt = page.Add(new CListCtrl, WC_LISTVIEW, L"", WS_VISIBLE | WS_TABSTOP | LVS_REPORT | LVS_OWNERDATA | LVS_SHOWSELALWAYS,
                          CRect(12, 285, 532, 585), IDC_VIRTUAL_VIEW, WS_EX_CLIENTEDGE);
    Name(virt, L"Virtual rows");
    virt->SetExtendedStyle(LVS_EX_FULLROWSELECT | LVS_EX_DOUBLEBUFFER);
    virt->InsertColumn(0, L"Row", LVCFMT_LEFT, 160);
    virt->InsertColumn(1, L"Value", LVCFMT_LEFT, 120);
    virt->SetItemCountEx(100000, LVSICF_NOINVALIDATEALL);
    page.notifies[IDC_VIRTUAL_VIEW] = [virt, ready](NMHDR* h, LRESULT* result) {
        switch (h->code)
        {
        case LVN_GETDISPINFO:
        {
            auto* di = reinterpret_cast<NMLVDISPINFO*>(h);
            if (di->item.mask & LVIF_TEXT)
            {
                int i = di->item.iItem;
                CString text = di->item.iSubItem == 0 ? L"Row " + Fx::Pad(i + 1, 6) : Fx::Int((i * 7) % 1000);
                wcsncpy_s(di->item.pszText, di->item.cchTextMax, text, _TRUNCATE);
            }
            return true;
        }
        case LVN_ODFINDITEM:
        {
            auto* f = reinterpret_cast<NMLVFINDITEM*>(h);
            *result = -1;
            if ((f->lvfi.flags & (LVFI_STRING | LVFI_PARTIAL)) && f->lvfi.psz != nullptr)
            {
                CString wanted = f->lvfi.psz;
                if (wanted.Left(4).CompareNoCase(L"Row ") == 0 && wanted.GetLength() == 10)
                {
                    int n = _wtoi(wanted.Mid(4));
                    if (n >= 1 && n <= 100000 && wanted.CompareNoCase(L"Row " + Fx::Pad(n, 6)) == 0) *result = n - 1;
                }
            }
            return true;
        }
        case LVN_ITEMCHANGED:
        case LVN_ODSTATECHANGED:
        {
            if (!*ready) return false;
            int sel = virt->GetNextItem(-1, LVNI_SELECTED);
            if (sel >= 0) ChangedOnce(L"virtualView", L"Row " + Fx::Pad(sel + 1, 6));
            return false;
        }
        }
        return false;
    };

    auto* tree = page.Add(new CTreeCtrl, WC_TREEVIEW, L"", WS_VISIBLE | WS_TABSTOP | TVS_HASBUTTONS | TVS_HASLINES | TVS_LINESATROOT | TVS_SHOWSELALWAYS,
                          CRect(545, 285, 1065, 585), IDC_CHECK_TREE, WS_EX_CLIENTEDGE);
    tree->ModifyStyle(0, TVS_CHECKBOXES); // set after creation, before the items, as the docs ask
    Name(tree, L"Channels");
    HTREEITEM sensors = tree->InsertItem(L"Sensors");
    tree->InsertItem(L"Sensor A", sensors);
    tree->InsertItem(L"Sensor B", sensors);
    HTREEITEM lazy = tree->InsertItem(L"Lazy group");
    tree->InsertItem(L"(loading)", lazy);
    HTREEITEM chain = tree->InsertItem(L"Level 1");
    for (int d = 2; d <= 5; d++) chain = tree->InsertItem(L"Level " + Fx::Int(d), chain);
    page.notifies[IDC_CHECK_TREE] = [tree, lazy, ready](NMHDR* h, LRESULT* result) {
        switch (h->code)
        {
        case TVN_ITEMEXPANDING:
        {
            auto* nm = reinterpret_cast<NMTREEVIEW*>(h);
            HTREEITEM first = tree->GetChildItem(lazy);
            if (nm->itemNew.hItem == lazy && (nm->action & TVE_EXPAND) && first != NULL && tree->GetItemText(first) == L"(loading)"
                && tree->GetNextSiblingItem(first) == NULL)
            {
                tree->DeleteItem(first);
                for (int i = 1; i <= 3; i++) tree->InsertItem(L"Lazy item " + Fx::Int(i), lazy);
                Fx::Log(L"tree loaded lazy");
            }
            *result = 0;
            return true;
        }
        case TVN_SELCHANGED:
        {
            if (!*ready) return false;
            auto* nm = reinterpret_cast<NMTREEVIEW*>(h);
            CString path;
            for (HTREEITEM i = nm->itemNew.hItem; i != NULL; i = tree->GetParentItem(i))
                path = path.IsEmpty() ? tree->GetItemText(i) : tree->GetItemText(i) + L"\\" + path;
            Fx::Changed(L"checkTree", path);
            return false;
        }
        case TVN_ITEMCHANGED:
        {
            if (!*ready) return false;
            auto* c = reinterpret_cast<NMTVITEMCHANGE*>(h);
            if (((c->uStateNew ^ c->uStateOld) & TVIS_STATEIMAGEMASK) == 0) return false;
            UINT image = (c->uStateNew & TVIS_STATEIMAGEMASK) >> 12;
            UINT before = (c->uStateOld & TVIS_STATEIMAGEMASK) >> 12;
            if (image == 0 || before == 0) return false;
            Fx::Changed(L"checkTree.checked", tree->GetItemText(c->hItem) + L"=" + (image == 2 ? L"True" : L"False"));
            return false;
        }
        }
        return false;
    };
    *ready = true;
}

// ==================================================================== 7. Scrolling

void BuildScrollPage(CPanel& page)
{
    auto* panel = page.Own(new CPanel);
    panel->CreatePanel(&page, CRect(12, 12, 432, 232), IDC_SCROLL_PANEL, WS_VSCROLL | WS_BORDER);
    Name(panel, L"Scrolling panel");
    for (int i = 1; i <= 59; i++)
        panel->Button(L"Button " + Fx::Pad(i, 2), CRect(8, 8 + (i - 1) * 32, 168, 8 + (i - 1) * 32 + 25), IDC_SCROLL_BUTTON_FIRST + i,
                      [i] { Fx::Log(L"scroll button " + Fx::Int(i)); });
    panel->Button(L"Far button", CRect(8, 8 + 59 * 32, 168, 8 + 59 * 32 + 25), IDC_FAR_BUTTON, [] { Fx::Log(L"far button"); });
    panel->SetExtent(8 + 60 * 32 + 8);
    panel->onScrolled = [](int pos) { Fx::Changed(L"scrollPanel", Fx::Int(pos)); };
}

// ==================================================================== 8. Odd

void BuildOddPage(CPanel& page)
{
    Rows rows{page};
    auto* owner = page.Add(new COwnerDrawnList, L"LISTBOX", L"",
                           WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | LBS_NOTIFY | LBS_OWNERDRAWFIXED | LBS_HASSTRINGS | LBS_NOINTEGRALHEIGHT,
                           rows.Next(L"Owner-drawn list", 160, 70), IDC_OWNER_DRAWN_LIST, WS_EX_CLIENTEDGE);
    owner->SetItemHeight(0, 20);
    for (auto* c : {L"Red", L"Green", L"Blue"}) owner->AddString(c);
    Name(owner, L"Owner-drawn list");
    page.commands[IDC_OWNER_DRAWN_LIST] = [owner](UINT code) { if (code == LBN_SELCHANGE) ChangedOnce(L"ownerDrawnList", ListText(owner, owner->GetCurSel())); };

    auto* painted = page.Add(new CPaintedButtons, PanelClass(), L"", WS_VISIBLE, rows.Next(L"Painted buttons", 300, 32), IDC_PAINTED_BUTTONS);
    Name(painted, L"Painted buttons");
    page.Add(new CVirtualButtons, PanelClass(), L"", WS_VISIBLE, rows.Next(L"Virtual buttons", 300, 32), IDC_VIRTUAL_BUTTONS);

    // CMFCButton: the feature pack's button, here with an image and no text or name.
    page.Label(L"Icon-only button", CRect(12, rows.top + 4, 162, rows.top + 24));
    auto* icon = page.Own(new CMFCButton);
    icon->Create(L"", WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, CRect(170, rows.top, 210, rows.top + 32), &page, IDC_ICON_BUTTON);
    icon->SetImage(CircleIcon(), TRUE);
    page.OnClick(IDC_ICON_BUTTON, [] { Fx::Log(L"icon button"); });
    rows.top += 40;

    page.Button(L"Apply", rows.Next(L"Duplicate (left)", 100, 25), IDC_APPLY_LEFT, [] { Fx::Log(L"apply left"); });
    page.Button(L"Apply", rows.Next(L"Duplicate (right)", 100, 25), IDC_APPLY_RIGHT, [] { Fx::Log(L"apply right"); });
    page.Button(L"Disabled action", rows.Next(L"Disabled", 160, 25), IDC_DISABLED_BUTTON, [] { Fx::Log(L"disabled clicked"); })->EnableWindow(FALSE);
    page.Button(L"Hidden action", rows.Next(L"Hidden", 160, 25), IDC_HIDDEN_BUTTON, nullptr)->ShowWindow(SW_HIDE);
    page.Button(L"&Save settings", rows.Next(L"Mnemonic", 160, 25), IDC_MNEMONIC_BUTTON, [] { Fx::Log(L"save settings"); });
}
