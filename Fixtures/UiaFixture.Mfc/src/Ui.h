// Building windows in code: a host mixin that owns its child controls and routes their notifications
// to lambdas, a scrolling panel, and the accessibility wrappers of the fault options.
#pragma once
#include "stdafx.h"
#include "Fixture.h"

/// A control whose accessible object answers every call --slow-ms late (the slow accessibility
/// fault). Without --slow-ms it is the plain MFC control, served by Windows' own UIA proxy.
class IAccNamed
{
public:
    virtual ~IAccNamed() = default;
    CString accName;
};

template <class Base>
class CSlowAcc : public Base, public IAccNamed
{
public:
    CSlowAcc()
    {
        if (Fx::O.slowMs > 0) this->EnableActiveAccessibility();
    }

    HRESULT get_accName(VARIANT v, BSTR* p) override
    {
        Fx::Delay();
        if (!accName.IsEmpty() && v.vt == VT_I4 && v.lVal == CHILDID_SELF)
        {
            *p = accName.AllocSysString();
            return S_OK;
        }
        return Base::get_accName(v, p);
    }
    HRESULT get_accValue(VARIANT v, BSTR* p) override { Fx::Delay(); return Base::get_accValue(v, p); }
    HRESULT get_accRole(VARIANT v, VARIANT* p) override { Fx::Delay(); return Base::get_accRole(v, p); }
    HRESULT get_accState(VARIANT v, VARIANT* p) override { Fx::Delay(); return Base::get_accState(v, p); }
    HRESULT get_accDescription(VARIANT v, BSTR* p) override { Fx::Delay(); return Base::get_accDescription(v, p); }
    HRESULT get_accDefaultAction(VARIANT v, BSTR* p) override { Fx::Delay(); return Base::get_accDefaultAction(v, p); }
    HRESULT accLocation(long* l, long* t, long* w, long* h, VARIANT v) override { Fx::Delay(); return Base::accLocation(l, t, w, h, v); }
    HRESULT accDoDefaultAction(VARIANT v) override { Fx::Delay(); return Base::accDoDefaultAction(v); }
    HRESULT get_accChildCount(long* p) override { Fx::Delay(); return Base::get_accChildCount(p); }
    HRESULT get_accChild(VARIANT v, IDispatch** p) override { Fx::Delay(); return Base::get_accChild(v, p); }
};

using CFxLabel = CSlowAcc<CStatic>;
using CFxButton = CSlowAcc<CButton>;

/// Names a control for UI Automation (Dynamic Annotation), and tells a slow wrapper the same name.
inline void Name(CWnd* w, const CString& name)
{
    Fx::SetName(w->GetSafeHwnd(), name);
    if (auto* named = dynamic_cast<IAccNamed*>(w)) named->accName = name;
}

/// The host of child controls: owns them, and routes WM_COMMAND, WM_NOTIFY, scroll messages from
/// controls and any other message to lambdas registered per control id (or per message).
template <class Base>
class THandlers : public Base
{
public:
    using Base::Base;

    std::vector<std::unique_ptr<CWnd>> owned;
    std::map<UINT, std::function<void(UINT)>> commands;              // control id -> f(notification code)
    std::map<UINT, std::function<bool(NMHDR*, LRESULT*)>> notifies;  // control id -> handled?
    std::map<HWND, std::function<void()>> scrolls;                   // WM_HSCROLL/WM_VSCROLL from a control
    std::map<UINT, std::function<LRESULT(WPARAM, LPARAM)>> messages; // any other message

    template <class T>
    T* Own(T* w)
    {
        owned.emplace_back(w);
        return w;
    }

    /// Creates a control through its MFC object (which then subclasses it) and gives it the UI font.
    template <class T>
    T* Add(T* w, LPCTSTR cls, const CString& text, DWORD style, const CRect& r, UINT id, DWORD ex = 0)
    {
        Own(w);
        w->CWnd::CreateEx(ex, cls, text, style | WS_CHILD, r, this, id);
        w->SendMessage(WM_SETFONT, (WPARAM)Fx::Font(), FALSE);
        return w;
    }

    CStatic* Label(const CString& text, const CRect& r, UINT id = 0xFFFF)
    {
        return Add(new CFxLabel, L"STATIC", text, WS_VISIBLE | SS_LEFT, r, id);
    }

    CButton* Button(const CString& text, const CRect& r, UINT id, std::function<void()> click, DWORD style = BS_PUSHBUTTON)
    {
        auto* b = Add(new CFxButton, L"BUTTON", text, WS_VISIBLE | WS_TABSTOP | style, r, id);
        if (click) OnClick(id, click);
        return b;
    }

    CButton* Check(const CString& text, const CRect& r, UINT id, std::function<void()> click = nullptr, DWORD style = BS_AUTOCHECKBOX)
    {
        return Button(text, r, id, click, style);
    }

    CEdit* Edit(const CString& text, const CRect& r, UINT id, DWORD style = ES_AUTOHSCROLL)
    {
        return Add(new CEdit, L"EDIT", text, WS_VISIBLE | WS_TABSTOP | style, r, id, WS_EX_CLIENTEDGE);
    }

    /// A combo box; r is its closed size, the list drops dropHeight below it.
    CComboBox* Combo(const CRect& r, UINT id, DWORD style, std::initializer_list<const wchar_t*> items, int dropHeight = 160)
    {
        CRect dropped = r;
        dropped.bottom += dropHeight;
        auto* c = Add(new CComboBox, L"COMBOBOX", L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | style, dropped, id);
        for (auto* item : items) c->AddString(item);
        return c;
    }

    void OnClick(UINT id, std::function<void()> click)
    {
        commands[id] = [click](UINT code) { if (code == BN_CLICKED) click(); };
    }

protected:
    BOOL OnCommand(WPARAM wParam, LPARAM lParam) override
    {
        if (lParam != 0)
        {
            auto it = commands.find(LOWORD(wParam));
            if (it != commands.end())
            {
                auto f = it->second; // a copy: the handler may change the map
                f(HIWORD(wParam));
                return TRUE;
            }
        }
        return Base::OnCommand(wParam, lParam);
    }

    BOOL OnNotify(WPARAM wParam, LPARAM lParam, LRESULT* result) override
    {
        auto* h = reinterpret_cast<NMHDR*>(lParam);
        if (h != nullptr && h->idFrom != 0)
        {
            auto it = notifies.find((UINT)h->idFrom);
            if (it != notifies.end())
            {
                auto f = it->second;
                if (f(h, result)) return TRUE;
            }
        }
        return Base::OnNotify(wParam, lParam, result);
    }

    LRESULT WindowProc(UINT msg, WPARAM wParam, LPARAM lParam) override
    {
        if ((msg == WM_HSCROLL || msg == WM_VSCROLL) && lParam != 0)
        {
            auto it = scrolls.find((HWND)lParam);
            if (it != scrolls.end())
            {
                auto f = it->second;
                f();
                return 0;
            }
        }
        auto it = messages.find(msg);
        if (it != messages.end())
        {
            auto f = it->second;
            return f(wParam, lParam);
        }
        return Base::WindowProc(msg, wParam, lParam);
    }
};

/// Makes an edit box a spin box: feature-pack up-down arrows (CMFCSpinButtonCtrl) at its right.
/// With buddyInt the arrows keep an integer in the edit box; without, the host handles UDN_DELTAPOS.
template <class Host>
CSpinButtonCtrl* AddSpin(Host& host, CEdit* edit, UINT spinId, int lower, int upper, int value, bool buddyInt = true)
{
    auto* spin = host.Add(new CMFCSpinButtonCtrl, UPDOWN_CLASS, L"",
                          WS_VISIBLE | UDS_ALIGNRIGHT | UDS_ARROWKEYS | UDS_NOTHOUSANDS | (buddyInt ? UDS_SETBUDDYINT : 0),
                          CRect(0, 0, 0, 0), spinId);
    spin->SetBuddy(edit);
    spin->SetRange32(lower, upper);
    spin->SetPos32(value);
    return spin;
}

/// A plain child window that hosts controls and scrolls vertically when its content is taller.
class CPanel : public THandlers<CWnd>
{
public:
    BOOL CreatePanel(CWnd* parent, const CRect& r, UINT id, DWORD style = 0, DWORD ex = 0, const CString& text = CString());
    /// The height of the content: shows a vertical scroll bar when it is taller than the panel.
    void SetExtent(int height);
    int ScrollPos() const { return m_pos; }
    std::function<void(int)> onScrolled;

protected:
    LRESULT WindowProc(UINT msg, WPARAM wParam, LPARAM lParam) override;

private:
    void ScrollTo(int pos);
    int m_extent = 0;
    int m_pos = 0;
};

/// The window class of panels and self-made controls (a dialog-colored background).
LPCTSTR PanelClass();
