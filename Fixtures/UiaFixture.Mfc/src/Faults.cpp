#include "stdafx.h"
#include "Ids.h"
#include "Faults.h"

namespace
{
bool IsSelf(const VARIANT& v) { return v.vt == VT_I4 && v.lVal == CHILDID_SELF; }

/// The cyclic pane's one child: a full accessible object (not a simple child id) whose child is the
/// pane again.
class CLoopItem : public IAccessible
{
public:
    explicit CLoopItem(CCyclicPane* pane) : m_pane(pane) {}

    void Detach() { m_pane = nullptr; }

    // IUnknown
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid, void** ppv) override
    {
        if (riid == IID_IUnknown || riid == IID_IDispatch || riid == IID_IAccessible)
        {
            *ppv = static_cast<IAccessible*>(this);
            AddRef();
            return S_OK;
        }
        *ppv = nullptr;
        return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return InterlockedIncrement(&m_refs); }
    ULONG STDMETHODCALLTYPE Release() override
    {
        ULONG n = InterlockedDecrement(&m_refs);
        if (n == 0) delete this;
        return n;
    }

    // IDispatch: not offered
    HRESULT STDMETHODCALLTYPE GetTypeInfoCount(UINT* n) override { *n = 0; return S_OK; }
    HRESULT STDMETHODCALLTYPE GetTypeInfo(UINT, LCID, ITypeInfo**) override { return E_NOTIMPL; }
    HRESULT STDMETHODCALLTYPE GetIDsOfNames(REFIID, LPOLESTR*, UINT, LCID, DISPID*) override { return E_NOTIMPL; }
    HRESULT STDMETHODCALLTYPE Invoke(DISPID, REFIID, LCID, WORD, DISPPARAMS*, VARIANT*, EXCEPINFO*, UINT*) override { return E_NOTIMPL; }

    // IAccessible
    HRESULT STDMETHODCALLTYPE get_accParent(IDispatch** p) override { return Pane(p); }
    HRESULT STDMETHODCALLTYPE get_accChildCount(long* p) override { *p = 1; return S_OK; }
    HRESULT STDMETHODCALLTYPE get_accChild(VARIANT, IDispatch** p) override { return Pane(p); }
    HRESULT STDMETHODCALLTYPE get_accName(VARIANT v, BSTR* p) override
    {
        if (!IsSelf(v)) return E_INVALIDARG;
        *p = SysAllocString(L"Loop item");
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE get_accValue(VARIANT, BSTR* p) override { *p = nullptr; return S_FALSE; }
    HRESULT STDMETHODCALLTYPE get_accDescription(VARIANT, BSTR* p) override { *p = nullptr; return S_FALSE; }
    HRESULT STDMETHODCALLTYPE get_accRole(VARIANT, VARIANT* p) override
    {
        p->vt = VT_I4;
        p->lVal = ROLE_SYSTEM_GROUPING;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE get_accState(VARIANT, VARIANT* p) override
    {
        p->vt = VT_I4;
        p->lVal = 0;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE get_accHelp(VARIANT, BSTR* p) override { *p = nullptr; return S_FALSE; }
    HRESULT STDMETHODCALLTYPE get_accHelpTopic(BSTR* f, VARIANT, long* t) override { *f = nullptr; *t = 0; return S_FALSE; }
    HRESULT STDMETHODCALLTYPE get_accKeyboardShortcut(VARIANT, BSTR* p) override { *p = nullptr; return S_FALSE; }
    HRESULT STDMETHODCALLTYPE get_accFocus(VARIANT* p) override { p->vt = VT_EMPTY; return S_FALSE; }
    HRESULT STDMETHODCALLTYPE get_accSelection(VARIANT* p) override { p->vt = VT_EMPTY; return S_FALSE; }
    HRESULT STDMETHODCALLTYPE get_accDefaultAction(VARIANT, BSTR* p) override { *p = nullptr; return S_FALSE; }
    HRESULT STDMETHODCALLTYPE accSelect(long, VARIANT) override { return E_NOTIMPL; }
    HRESULT STDMETHODCALLTYPE accLocation(long* x, long* y, long* w, long* h, VARIANT) override
    {
        if (m_pane == nullptr || !::IsWindow(m_pane->GetSafeHwnd())) return E_FAIL;
        CRect r;
        m_pane->GetWindowRect(&r);
        *x = r.left;
        *y = r.top;
        *w = r.Width();
        *h = r.Height();
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE accNavigate(long, VARIANT, VARIANT* p) override { p->vt = VT_EMPTY; return S_FALSE; }
    HRESULT STDMETHODCALLTYPE accHitTest(long, long, VARIANT* p) override
    {
        p->vt = VT_I4;
        p->lVal = CHILDID_SELF;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE accDoDefaultAction(VARIANT) override { return DISP_E_MEMBERNOTFOUND; }
    HRESULT STDMETHODCALLTYPE put_accName(VARIANT, BSTR) override { return E_NOTIMPL; }
    HRESULT STDMETHODCALLTYPE put_accValue(VARIANT, BSTR) override { return E_NOTIMPL; }

private:
    HRESULT Pane(IDispatch** p)
    {
        *p = nullptr;
        if (m_pane == nullptr) return E_FAIL;
        IAccessible* self = m_pane->Self();
        if (self == nullptr) return E_FAIL;
        *p = self; // Self() returned it with a reference
        return S_OK;
    }

    CCyclicPane* m_pane;
    LONG m_refs = 1;
};
}

HRESULT CFrozenLabel::get_accName(VARIANT v, BSTR* p)
{
    if (!IsSelf(v)) return CStatic::get_accName(v, p);
    Fx::Log(L"frozen-name-read");
    Sleep(Fx::O.hangMs);
    *p = SysAllocString(L"Frozen label");
    return S_OK;
}

HRESULT CBrokenLabel::get_accName(VARIANT, BSTR*) { return E_FAIL; }
HRESULT CBrokenLabel::get_accDescription(VARIANT, BSTR*) { return E_FAIL; }
HRESULT CBrokenLabel::get_accChildCount(long*) { return E_FAIL; }
HRESULT CBrokenLabel::get_accChild(VARIANT, IDispatch**) { return E_FAIL; }

CCyclicPane::~CCyclicPane()
{
    if (m_loop != nullptr)
    {
        static_cast<CLoopItem*>(m_loop)->Detach();
        m_loop->Release();
    }
}

IAccessible* CCyclicPane::Self()
{
    IAccessible* self = nullptr;
    if (FAILED(AccessibleObjectFromWindow(m_hWnd, (DWORD)OBJID_CLIENT, IID_IAccessible, (void**)&self))) return nullptr;
    return self;
}

HRESULT CCyclicPane::get_accName(VARIANT v, BSTR* p)
{
    if (!IsSelf(v)) return CWnd::get_accName(v, p);
    *p = SysAllocString(L"Cyclic pane");
    return S_OK;
}

HRESULT CCyclicPane::get_accRole(VARIANT v, VARIANT* p)
{
    if (!IsSelf(v)) return CWnd::get_accRole(v, p);
    p->vt = VT_I4;
    p->lVal = ROLE_SYSTEM_PANE;
    return S_OK;
}

HRESULT CCyclicPane::get_accChildCount(long* p)
{
    *p = 1;
    return S_OK;
}

HRESULT CCyclicPane::get_accChild(VARIANT, IDispatch** p)
{
    if (m_loop == nullptr) m_loop = new CLoopItem(this);
    m_loop->AddRef();
    *p = m_loop;
    return S_OK;
}

CPanel* MakeChurnPanel(CWnd* parent, const CRect& r)
{
    auto* panel = new CPanel;
    panel->CreatePanel(parent, r, IDC_CHURN_PANEL);
    Name(panel, L"Churn panel");
    HWND hwnd = panel->GetSafeHwnd();
    auto labels = std::make_shared<std::vector<HWND>>();
    auto n = std::make_shared<int>(0);
    Fx::Every(Fx::O.churnMs, [hwnd, labels, n]() {
        if (!::IsWindow(hwnd)) return false;
        ++*n;
        CString text = L"Churn " + Fx::Int(*n);
        HWND label = ::CreateWindowEx(0, L"STATIC", text, WS_CHILD | WS_VISIBLE, 0, 0, 70, 20, hwnd,
                                      (HMENU)(INT_PTR)(IDC_CHURN_FIRST + *n % 300), AfxGetInstanceHandle(), NULL);
        ::SendMessage(label, WM_SETFONT, (WPARAM)Fx::Font(), FALSE);
        labels->push_back(label);
        while (labels->size() > 30)
        {
            ::DestroyWindow(labels->front());
            labels->erase(labels->begin());
        }
        for (size_t i = 0; i < labels->size(); i++)
            ::SetWindowPos((*labels)[i], NULL, (int)(i % 4) * 72, (int)(i / 4) * 22, 70, 20, SWP_NOZORDER | SWP_NOACTIVATE);
        return true;
    });
    return panel;
}
