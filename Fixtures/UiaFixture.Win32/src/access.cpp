// The controls whose accessibility is the app's own: an IAccessible answering WM_GETOBJECT for
// one window (the fault options, and "Virtual buttons" with three windowless children). Every
// other control is served by Windows' own UI Automation proxies.
#include "fixture.h"

namespace
{
bool IsSelf(const VARIANT& v) { return v.vt == VT_I4 && v.lVal == CHILDID_SELF; }

/// An IAccessible that answers like Windows' own object for the window (CreateStdAccessibleObject)
/// unless a subclass says otherwise.
class AccBase : public IAccessible, public IOleWindow
{
public:
    explicit AccBase(HWND hwnd, bool delegateToStd = true) : _hwnd(hwnd)
    {
        if (delegateToStd) CreateStdAccessibleObject(hwnd, OBJID_CLIENT, IID_IAccessible, reinterpret_cast<void**>(&_std));
    }
    virtual ~AccBase()
    {
        if (_std) _std->Release();
    }

    // IUnknown
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override
    {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IDispatch || riid == IID_IAccessible) *ppv = static_cast<IAccessible*>(this);
        else if (riid == IID_IOleWindow) *ppv = static_cast<IOleWindow*>(this);
        else
        {
            *ppv = nullptr;
            return E_NOINTERFACE;
        }
        AddRef();
        return S_OK;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return static_cast<ULONG>(InterlockedIncrement(&_ref)); }
    STDMETHODIMP_(ULONG) Release() override
    {
        const LONG r = InterlockedDecrement(&_ref);
        if (r == 0) delete this;
        return static_cast<ULONG>(r);
    }

    // IOleWindow
    STDMETHODIMP GetWindow(HWND* phwnd) override
    {
        *phwnd = _hwnd;
        return S_OK;
    }
    STDMETHODIMP ContextSensitiveHelp(BOOL) override { return E_NOTIMPL; }

    // IDispatch: not needed by accessibility clients.
    STDMETHODIMP GetTypeInfoCount(UINT* n) override
    {
        *n = 0;
        return S_OK;
    }
    STDMETHODIMP GetTypeInfo(UINT, LCID, ITypeInfo**) override { return E_NOTIMPL; }
    STDMETHODIMP GetIDsOfNames(REFIID, LPOLESTR*, UINT, LCID, DISPID*) override { return E_NOTIMPL; }
    STDMETHODIMP Invoke(DISPID, REFIID, LCID, WORD, DISPPARAMS*, VARIANT*, EXCEPINFO*, UINT*) override { return E_NOTIMPL; }

    // IAccessible: Windows' own answers, after Delay().
    STDMETHODIMP get_accParent(IDispatch** p) override { return Delay(), _std ? _std->get_accParent(p) : E_NOTIMPL; }
    STDMETHODIMP get_accChildCount(long* n) override { return Delay(), _std ? _std->get_accChildCount(n) : E_NOTIMPL; }
    STDMETHODIMP get_accChild(VARIANT c, IDispatch** p) override { return Delay(), _std ? _std->get_accChild(c, p) : E_NOTIMPL; }
    STDMETHODIMP get_accName(VARIANT c, BSTR* s) override { return Delay(), _std ? _std->get_accName(c, s) : E_NOTIMPL; }
    STDMETHODIMP get_accValue(VARIANT c, BSTR* s) override { return Delay(), _std ? _std->get_accValue(c, s) : E_NOTIMPL; }
    STDMETHODIMP get_accDescription(VARIANT c, BSTR* s) override { return Delay(), _std ? _std->get_accDescription(c, s) : E_NOTIMPL; }
    STDMETHODIMP get_accRole(VARIANT c, VARIANT* r) override { return Delay(), _std ? _std->get_accRole(c, r) : E_NOTIMPL; }
    STDMETHODIMP get_accState(VARIANT c, VARIANT* r) override { return Delay(), _std ? _std->get_accState(c, r) : E_NOTIMPL; }
    STDMETHODIMP get_accHelp(VARIANT c, BSTR* s) override { return Delay(), _std ? _std->get_accHelp(c, s) : E_NOTIMPL; }
    STDMETHODIMP get_accHelpTopic(BSTR* f, VARIANT c, long* t) override { return Delay(), _std ? _std->get_accHelpTopic(f, c, t) : E_NOTIMPL; }
    STDMETHODIMP get_accKeyboardShortcut(VARIANT c, BSTR* s) override { return Delay(), _std ? _std->get_accKeyboardShortcut(c, s) : E_NOTIMPL; }
    STDMETHODIMP get_accFocus(VARIANT* r) override { return Delay(), _std ? _std->get_accFocus(r) : E_NOTIMPL; }
    STDMETHODIMP get_accSelection(VARIANT* r) override { return Delay(), _std ? _std->get_accSelection(r) : E_NOTIMPL; }
    STDMETHODIMP get_accDefaultAction(VARIANT c, BSTR* s) override { return Delay(), _std ? _std->get_accDefaultAction(c, s) : E_NOTIMPL; }
    STDMETHODIMP accSelect(long f, VARIANT c) override { return Delay(), _std ? _std->accSelect(f, c) : E_NOTIMPL; }
    STDMETHODIMP accLocation(long* x, long* y, long* w, long* h, VARIANT c) override
    {
        return Delay(), _std ? _std->accLocation(x, y, w, h, c) : WindowLocation(x, y, w, h);
    }
    STDMETHODIMP accNavigate(long d, VARIANT s, VARIANT* r) override { return Delay(), _std ? _std->accNavigate(d, s, r) : E_NOTIMPL; }
    STDMETHODIMP accHitTest(long x, long y, VARIANT* r) override { return Delay(), _std ? _std->accHitTest(x, y, r) : E_NOTIMPL; }
    STDMETHODIMP accDoDefaultAction(VARIANT c) override { return Delay(), _std ? _std->accDoDefaultAction(c) : E_NOTIMPL; }
    STDMETHODIMP put_accName(VARIANT, BSTR) override { return E_NOTIMPL; }
    STDMETHODIMP put_accValue(VARIANT c, BSTR v) override { return Delay(), _std ? _std->put_accValue(c, v) : E_NOTIMPL; }

protected:
    virtual void Delay() {}

    HRESULT WindowLocation(long* x, long* y, long* w, long* h) const
    {
        RECT r;
        if (!GetWindowRect(_hwnd, &r)) return E_FAIL;
        *x = r.left;
        *y = r.top;
        *w = r.right - r.left;
        *h = r.bottom - r.top;
        return S_OK;
    }

    static HRESULT Str(BSTR* out, const wchar_t* s)
    {
        *out = SysAllocString(s);
        return *out ? S_OK : E_OUTOFMEMORY;
    }

    static HRESULT I4(VARIANT* out, long v)
    {
        VariantInit(out);
        out->vt = VT_I4;
        out->lVal = v;
        return S_OK;
    }

    HWND _hwnd;
    IAccessible* _std = nullptr;

private:
    LONG _ref = 1;
};

/// --slow-ms: every call answers late.
class SlowAcc final : public AccBase
{
public:
    using AccBase::AccBase;

protected:
    void Delay() override { Sleep(static_cast<DWORD>(g_opt.slowMs)); }
};

/// --hang-ms: reading the name blocks the UI thread.
class FrozenAcc final : public AccBase
{
public:
    using AccBase::AccBase;
    STDMETHODIMP get_accName(VARIANT c, BSTR* s) override
    {
        if (!IsSelf(c)) return AccBase::get_accName(c, s);
        Log(L"frozen-name-read");
        Sleep(static_cast<DWORD>(g_opt.hangMs));
        return Str(s, L"Frozen label");
    }
};

/// --throw: the name, the description and the children fail.
class BrokenAcc final : public AccBase
{
public:
    using AccBase::AccBase;
    STDMETHODIMP get_accName(VARIANT, BSTR*) override { return E_FAIL; }
    STDMETHODIMP get_accDescription(VARIANT, BSTR*) override { return E_FAIL; }
    STDMETHODIMP get_accChildCount(long*) override { return E_FAIL; }
    STDMETHODIMP get_accChild(VARIANT, IDispatch**) override { return E_FAIL; }
};

class LoopAcc;

/// --cycle: a pane whose one child has the pane as its child.
class CyclicAcc final : public AccBase
{
public:
    using AccBase::AccBase;
    STDMETHODIMP get_accName(VARIANT c, BSTR* s) override { return IsSelf(c) ? Str(s, L"Cyclic pane") : E_INVALIDARG; }
    STDMETHODIMP get_accRole(VARIANT c, VARIANT* r) override { return IsSelf(c) ? I4(r, ROLE_SYSTEM_PANE) : E_INVALIDARG; }
    STDMETHODIMP get_accChildCount(long* n) override
    {
        *n = 1;
        return S_OK;
    }
    STDMETHODIMP get_accChild(VARIANT c, IDispatch** p) override;
    STDMETHODIMP accNavigate(long d, VARIANT s, VARIANT* r) override;
};

class LoopAcc final : public AccBase
{
public:
    explicit LoopAcc(HWND pane) : AccBase(pane, false) {}
    STDMETHODIMP get_accParent(IDispatch** p) override
    {
        *p = new CyclicAcc(_hwnd);
        return S_OK;
    }
    STDMETHODIMP get_accName(VARIANT c, BSTR* s) override { return IsSelf(c) ? Str(s, L"Loop item") : E_INVALIDARG; }
    STDMETHODIMP get_accRole(VARIANT c, VARIANT* r) override { return IsSelf(c) ? I4(r, ROLE_SYSTEM_GROUPING) : E_INVALIDARG; }
    STDMETHODIMP get_accState(VARIANT c, VARIANT* r) override { return IsSelf(c) ? I4(r, 0) : E_INVALIDARG; }
    STDMETHODIMP get_accChildCount(long* n) override
    {
        *n = 1;
        return S_OK;
    }
    STDMETHODIMP get_accChild(VARIANT c, IDispatch** p) override
    {
        if (c.vt != VT_I4 || c.lVal != 1) return E_INVALIDARG;
        *p = new CyclicAcc(_hwnd);
        return S_OK;
    }
    STDMETHODIMP accLocation(long* x, long* y, long* w, long* h, VARIANT) override { return WindowLocation(x, y, w, h); }
    STDMETHODIMP accNavigate(long d, VARIANT s, VARIANT* r) override
    {
        if (!IsSelf(s)) return E_INVALIDARG;
        if (d == NAVDIR_FIRSTCHILD || d == NAVDIR_LASTCHILD)
        {
            VariantInit(r);
            r->vt = VT_DISPATCH;
            r->pdispVal = new CyclicAcc(_hwnd);
            return S_OK;
        }
        VariantInit(r);
        return S_FALSE;
    }
    STDMETHODIMP accHitTest(long, long, VARIANT* r) override { return I4(r, CHILDID_SELF); }
};

STDMETHODIMP CyclicAcc::get_accChild(VARIANT c, IDispatch** p)
{
    if (c.vt != VT_I4 || c.lVal != 1) return E_INVALIDARG;
    *p = new LoopAcc(_hwnd);
    return S_OK;
}

STDMETHODIMP CyclicAcc::accNavigate(long d, VARIANT s, VARIANT* r)
{
    if (IsSelf(s) && (d == NAVDIR_FIRSTCHILD || d == NAVDIR_LASTCHILD))
    {
        VariantInit(r);
        r->vt = VT_DISPATCH;
        r->pdispVal = new LoopAcc(_hwnd);
        return S_OK;
    }
    return AccBase::accNavigate(d, s, r);
}

/// "Virtual buttons": three pressable children without windows of their own (simple elements 1..3).
class VirtualAcc final : public AccBase
{
public:
    VirtualAcc(HWND hwnd, std::wstring name) : AccBase(hwnd), _name(std::move(name)) {}

    STDMETHODIMP get_accChildCount(long* n) override
    {
        *n = 3;
        return S_OK;
    }
    STDMETHODIMP get_accChild(VARIANT c, IDispatch** p) override
    {
        *p = nullptr;
        return Child(c) ? S_FALSE : E_INVALIDARG;
    }
    STDMETHODIMP get_accName(VARIANT c, BSTR* s) override
    {
        if (IsSelf(c)) return Str(s, _name.c_str());
        const int n = Child(c);
        return n ? Str(s, (L"Virtual " + Num(n)).c_str()) : E_INVALIDARG;
    }
    STDMETHODIMP get_accValue(VARIANT c, BSTR* s) override
    {
        *s = nullptr;
        return IsSelf(c) || Child(c) ? S_FALSE : E_INVALIDARG;
    }
    STDMETHODIMP get_accRole(VARIANT c, VARIANT* r) override
    {
        if (IsSelf(c)) return I4(r, ROLE_SYSTEM_GROUPING);
        return Child(c) ? I4(r, ROLE_SYSTEM_PUSHBUTTON) : E_INVALIDARG;
    }
    STDMETHODIMP get_accState(VARIANT c, VARIANT* r) override
    {
        if (IsSelf(c)) return AccBase::get_accState(c, r);
        return Child(c) ? I4(r, STATE_SYSTEM_FOCUSABLE) : E_INVALIDARG;
    }
    STDMETHODIMP get_accDefaultAction(VARIANT c, BSTR* s) override
    {
        if (IsSelf(c))
        {
            *s = nullptr;
            return S_FALSE;
        }
        return Child(c) ? Str(s, L"Press") : E_INVALIDARG;
    }
    STDMETHODIMP accDoDefaultAction(VARIANT c) override
    {
        const int n = Child(c);
        if (!n) return IsSelf(c) ? DISP_E_MEMBERNOTFOUND : E_INVALIDARG;
        Log(L"virtual " + Num(n));
        return S_OK;
    }
    STDMETHODIMP accLocation(long* x, long* y, long* w, long* h, VARIANT c) override
    {
        if (IsSelf(c)) return AccBase::accLocation(x, y, w, h, c);
        const int n = Child(c);
        if (!n) return E_INVALIDARG;
        RECT r;
        GetWindowRect(_hwnd, &r);
        const long third = (r.right - r.left) / 3;
        *x = r.left + (n - 1) * third;
        *y = r.top;
        *w = third;
        *h = r.bottom - r.top;
        return S_OK;
    }
    STDMETHODIMP accNavigate(long d, VARIANT s, VARIANT* r) override
    {
        VariantInit(r);
        if (IsSelf(s))
        {
            if (d == NAVDIR_FIRSTCHILD) return I4(r, 1);
            if (d == NAVDIR_LASTCHILD) return I4(r, 3);
            return AccBase::accNavigate(d, s, r);
        }
        const int n = Child(s);
        if (!n) return E_INVALIDARG;
        if ((d == NAVDIR_NEXT || d == NAVDIR_RIGHT) && n < 3) return I4(r, n + 1);
        if ((d == NAVDIR_PREVIOUS || d == NAVDIR_LEFT) && n > 1) return I4(r, n - 1);
        return S_FALSE;
    }
    STDMETHODIMP accHitTest(long x, long y, VARIANT* r) override
    {
        RECT rc;
        GetWindowRect(_hwnd, &rc);
        if (x < rc.left || x >= rc.right || y < rc.top || y >= rc.bottom)
        {
            VariantInit(r);
            return S_FALSE;
        }
        const long third = std::max<long>(1, (rc.right - rc.left) / 3);
        return I4(r, std::min<long>(3, (x - rc.left) / third + 1));
    }

private:
    static int Child(const VARIANT& v) { return v.vt == VT_I4 && v.lVal >= 1 && v.lVal <= 3 ? v.lVal : 0; }
    std::wstring _name;
};

enum class Kind : UINT_PTR
{
    Slow = 1,
    Frozen,
    Broken,
};

LRESULT CALLBACK AccSubclass(HWND h, UINT m, WPARAM w, LPARAM l, UINT_PTR id, DWORD_PTR)
{
    if (m == WM_GETOBJECT && static_cast<long>(l) == OBJID_CLIENT)
    {
        AccBase* acc = nullptr;
        switch (static_cast<Kind>(id))
        {
        case Kind::Slow: acc = new SlowAcc(h); break;
        case Kind::Frozen: acc = new FrozenAcc(h); break;
        case Kind::Broken: acc = new BrokenAcc(h); break;
        }
        const LRESULT r = LresultFromObject(IID_IAccessible, w, static_cast<IAccessible*>(acc));
        acc->Release();
        return r;
    }
    if (m == WM_NCDESTROY) RemoveWindowSubclass(h, AccSubclass, id);
    return DefSubclassProc(h, m, w, l);
}

}  // namespace

void PaintThirds(HWND h, const wchar_t* const labels[3])
{
    PAINTSTRUCT ps;
    HDC dc = BeginPaint(h, &ps);
    RECT rc;
    GetClientRect(h, &rc);
    FillRect(dc, &rc, GetSysColorBrush(COLOR_BTNFACE));
    HGDIOBJ old = SelectObject(dc, g_font);
    SetBkMode(dc, TRANSPARENT);
    const int third = (rc.right - rc.left) / 3;
    for (int i = 0; i < 3; i++)
    {
        RECT b{rc.left + i * third + 2, rc.top + 2, rc.left + (i + 1) * third - 2, rc.bottom - 2};
        DrawEdge(dc, &b, EDGE_RAISED, BF_RECT | BF_MIDDLE);
        DrawTextW(dc, labels[i], -1, &b, DT_CENTER | DT_VCENTER | DT_SINGLELINE);
    }
    SelectObject(dc, old);
    EndPaint(h, &ps);
}

void MakeSlow(HWND h)
{
    if (h && g_opt.slowMs > 0) SetWindowSubclass(h, AccSubclass, static_cast<UINT_PTR>(Kind::Slow), 0);
}

HWND MakeFrozenLabel(HWND parent, int x, int y, int w, int h, int id)
{
    HWND c = Make(parent, WC_STATICW, L"Frozen label", WS_VISIBLE | SS_LEFT, x, y, w, h, id);
    SetWindowSubclass(c, AccSubclass, static_cast<UINT_PTR>(Kind::Frozen), 0);
    return c;
}

HWND MakeBrokenLabel(HWND parent, int x, int y, int w, int h, int id)
{
    HWND c = Make(parent, WC_STATICW, L"Broken label", WS_VISIBLE | SS_LEFT, x, y, w, h, id);
    SetWindowSubclass(c, AccSubclass, static_cast<UINT_PTR>(Kind::Broken), 0);
    return c;
}

HWND MakeCyclicPane(HWND parent, int x, int y, int w, int h, int id)
{
    return CreateHandled(kPaneClass, WS_EX_STATICEDGE, L"Cyclic pane", WS_CHILD | WS_VISIBLE, S(x), S(y), S(w), S(h), parent,
                         reinterpret_cast<HMENU>(static_cast<INT_PTR>(id)), [](HWND hw, UINT m, WPARAM wp, LPARAM lp, bool& handled) -> LRESULT {
                             if (m == WM_GETOBJECT && static_cast<long>(lp) == OBJID_CLIENT)
                             {
                                 handled = true;
                                 auto* acc = new CyclicAcc(hw);
                                 const LRESULT r = LresultFromObject(IID_IAccessible, wp, static_cast<IAccessible*>(acc));
                                 acc->Release();
                                 return r;
                             }
                             return 0;
                         });
}

HWND MakeVirtualButtons(HWND parent, int x, int y, int w, int h, int id, const std::wstring& name)
{
    return CreateHandled(kPaneClass, 0, L"", WS_CHILD | WS_VISIBLE, S(x), S(y), S(w), S(h), parent, reinterpret_cast<HMENU>(static_cast<INT_PTR>(id)),
                         [name](HWND hw, UINT m, WPARAM wp, LPARAM lp, bool& handled) -> LRESULT {
                             if (m == WM_GETOBJECT && static_cast<long>(lp) == OBJID_CLIENT)
                             {
                                 handled = true;
                                 auto* acc = new VirtualAcc(hw, name);
                                 const LRESULT r = LresultFromObject(IID_IAccessible, wp, static_cast<IAccessible*>(acc));
                                 acc->Release();
                                 return r;
                             }
                             if (m == WM_PAINT)
                             {
                                 handled = true;
                                 const wchar_t* const labels[3] = {L"Virtual 1", L"Virtual 2", L"Virtual 3"};
                                 PaintThirds(hw, labels);
                             }
                             return 0;
                         });
}
