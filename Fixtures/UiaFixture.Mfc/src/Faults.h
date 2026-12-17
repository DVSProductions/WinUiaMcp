// The controls of the fault options: --hang-ms, --throw, --cycle and --churn-ms. Each answers
// accessibility through MFC's IAccessible support (CWnd::EnableActiveAccessibility).
#pragma once
#include "Ids.h"
#include "Ui.h"

/// Adds the fault controls the options ask for in a row at the given top.
template <class Host>
void AddFaultControls(Host& host, int top);

/// A label whose accessible name blocks the UI thread --hang-ms every time it is read.
class CFrozenLabel : public CStatic
{
public:
    CFrozenLabel() { EnableActiveAccessibility(); }
    HRESULT get_accName(VARIANT v, BSTR* p) override;
};

/// A label whose accessible name, description and children fail (E_FAIL).
class CBrokenLabel : public CStatic
{
public:
    CBrokenLabel() { EnableActiveAccessibility(); }
    HRESULT get_accName(VARIANT v, BSTR* p) override;
    HRESULT get_accDescription(VARIANT v, BSTR* p) override;
    HRESULT get_accChildCount(long* p) override;
    HRESULT get_accChild(VARIANT v, IDispatch** p) override;
};

/// A pane whose one accessible child has the pane as its own child: an endless tree.
class CCyclicPane : public CWnd
{
public:
    CCyclicPane() { EnableActiveAccessibility(); }
    ~CCyclicPane() override;
    HRESULT get_accName(VARIANT v, BSTR* p) override;
    HRESULT get_accRole(VARIANT v, VARIANT* p) override;
    HRESULT get_accChildCount(long* p) override;
    HRESULT get_accChild(VARIANT v, IDispatch** p) override;
    /// The pane's own accessible object (MFC's proxy, as a client gets it).
    IAccessible* Self();

private:
    IAccessible* m_loop = nullptr;
};

/// Makes the churn panel: a label added and the oldest removed every --churn-ms, keeping 30.
CPanel* MakeChurnPanel(CWnd* parent, const CRect& r);

template <class Host>
void AddFaultControls(Host& host, int top)
{
    int left = 12;
    auto place = [&](int width) {
        CRect r(left, top, left + width, top + 24);
        left += width + 8;
        return r;
    };
    if (Fx::O.hangMs > 0) host.Add(new CFrozenLabel, L"STATIC", L"Frozen label", WS_VISIBLE, place(100), IDC_FROZEN_LABEL);
    if (Fx::O.throwFault) host.Add(new CBrokenLabel, L"STATIC", L"Broken label", WS_VISIBLE, place(100), IDC_BROKEN_LABEL);
    if (Fx::O.cycle) host.Add(new CCyclicPane, PanelClass(), L"", WS_VISIBLE | WS_BORDER, place(100), IDC_CYCLIC_PANE);
    if (Fx::O.churnMs > 0) host.Own(MakeChurnPanel(&host, place(300)));
}
