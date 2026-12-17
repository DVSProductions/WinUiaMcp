#include "stdafx.h"
#include "Ui.h"

LPCTSTR PanelClass()
{
    static CString cls = AfxRegisterWndClass(CS_DBLCLKS, ::LoadCursor(NULL, IDC_ARROW), (HBRUSH)(COLOR_BTNFACE + 1));
    return cls;
}

BOOL CPanel::CreatePanel(CWnd* parent, const CRect& r, UINT id, DWORD style, DWORD ex, const CString& text)
{
    return CWnd::CreateEx(ex, PanelClass(), text, WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN | style, r, parent, id);
}

void CPanel::SetExtent(int height)
{
    m_extent = height;
    CRect client;
    GetClientRect(&client);
    SCROLLINFO si = {sizeof(si), SIF_RANGE | SIF_PAGE | SIF_POS};
    si.nMin = 0;
    si.nMax = height > 0 ? height - 1 : 0;
    si.nPage = client.Height();
    si.nPos = m_pos;
    SetScrollInfo(SB_VERT, &si, TRUE);
}

void CPanel::ScrollTo(int pos)
{
    CRect client;
    GetClientRect(&client);
    int maxPos = max(0, m_extent - client.Height());
    pos = max(0, min(pos, maxPos));
    if (pos == m_pos) return;
    int dy = m_pos - pos;
    m_pos = pos;
    SetScrollPos(SB_VERT, m_pos, TRUE);
    ScrollWindowEx(0, dy, NULL, NULL, NULL, NULL, SW_SCROLLCHILDREN | SW_INVALIDATE | SW_ERASE);
    if (onScrolled) onScrolled(m_pos);
}

LRESULT CPanel::WindowProc(UINT msg, WPARAM wParam, LPARAM lParam)
{
    switch (msg)
    {
    case WM_VSCROLL:
        if (lParam == 0 && m_extent > 0)
        {
            SCROLLINFO si = {sizeof(si), SIF_ALL};
            GetScrollInfo(SB_VERT, &si);
            int pos = m_pos;
            switch (LOWORD(wParam))
            {
            case SB_LINEUP: pos -= 32; break;
            case SB_LINEDOWN: pos += 32; break;
            case SB_PAGEUP: pos -= (int)si.nPage; break;
            case SB_PAGEDOWN: pos += (int)si.nPage; break;
            case SB_THUMBTRACK:
            case SB_THUMBPOSITION: pos = si.nTrackPos; break;
            case SB_TOP: pos = 0; break;
            case SB_BOTTOM: pos = m_extent; break;
            }
            ScrollTo(pos);
            return 0;
        }
        break;
    case WM_MOUSEWHEEL:
        if (m_extent > 0)
        {
            ScrollTo(m_pos - GET_WHEEL_DELTA_WPARAM(wParam) * 64 / WHEEL_DELTA);
            return 0;
        }
        break;
    case WM_SIZE:
        if (m_extent > 0) SetExtent(m_extent);
        break;
    }
    return THandlers<CWnd>::WindowProc(msg, wParam, lParam);
}
