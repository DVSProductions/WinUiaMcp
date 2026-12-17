// Start-up, the event log, the message loops and the small helpers every window uses.
#include <initguid.h>  // defines CLSID_AccPropServices and PROPID_ACC_NAME here

#include "fixture.h"
#include "target_state.h"

#include <shellapi.h>

#include <cstdio>
#include <cwchar>

Options g_opt;
HINSTANCE g_inst;
HFONT g_font;
HFONT g_boldFont;

namespace
{
LARGE_INTEGER g_clockStart;
LARGE_INTEGER g_clockFreq;
UINT g_dpi = 96;
IAccPropServices* g_props;
HHOOK g_cbtHook;
int g_modalDepth;
std::map<UINT_PTR, std::function<void()>> g_after;

std::string ToUtf8(const std::wstring& s)
{
    if (s.empty()) return {};
    const int n = WideCharToMultiByte(CP_UTF8, 0, s.data(), static_cast<int>(s.size()), nullptr, 0, nullptr, nullptr);
    std::string r(static_cast<size_t>(n), '\0');
    WideCharToMultiByte(CP_UTF8, 0, s.data(), static_cast<int>(s.size()), r.data(), n, nullptr, nullptr);
    return r;
}
}  // namespace

// ---------------------------------------------------------------- log

void Log(const std::wstring& evt)
{
    if (g_opt.out.empty()) return;
    LARGE_INTEGER now;
    QueryPerformanceCounter(&now);
    const long long ms = (now.QuadPart - g_clockStart.QuadPart) * 1000 / g_clockFreq.QuadPart;
    const std::string line = ToUtf8(Num(ms) + L" " + evt + L"\r\n");
    for (int attempt = 0; attempt < 20; attempt++)
    {
        HANDLE f = CreateFileW(g_opt.out.c_str(), FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
                               nullptr, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
        if (f != INVALID_HANDLE_VALUE)
        {
            DWORD written = 0;
            WriteFile(f, line.data(), static_cast<DWORD>(line.size()), &written, nullptr);
            CloseHandle(f);
            return;
        }
        Sleep(10);
    }
}

void Changed(const std::wstring& id, const std::wstring& value) { Log(L"changed " + id + L"=" + value); }

std::wstring Num(long long n) { return std::to_wstring(n); }

std::wstring Pad(int n, int width)
{
    std::wstring s = std::to_wstring(n);
    while (static_cast<int>(s.size()) < width) s.insert(s.begin(), L'0');
    return s;
}

std::wstring FormatDateTime(const SYSTEMTIME& st)
{
    wchar_t b[32];
    swprintf_s(b, L"%04u-%02u-%02u %02u:%02u:%02u", st.wYear, st.wMonth, st.wDay, st.wHour, st.wMinute, st.wSecond);
    return b;
}

std::wstring FormatDate(const SYSTEMTIME& st)
{
    wchar_t b[16];
    swprintf_s(b, L"%04u-%02u-%02u", st.wYear, st.wMonth, st.wDay);
    return b;
}

// ---------------------------------------------------------------- controls

int S(int px) { return MulDiv(px, static_cast<int>(g_dpi), 96); }

HWND Make(HWND parent, const wchar_t* cls, const wchar_t* text, DWORD style, int x, int y, int w, int h, int id, DWORD exStyle)
{
    HWND c = CreateWindowExW(exStyle, cls, text, style | WS_CHILD, S(x), S(y), S(w), S(h), parent,
                             reinterpret_cast<HMENU>(static_cast<INT_PTR>(id)), g_inst, nullptr);
    if (c) SendMessageW(c, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
    return c;
}

HWND MakeLabel(HWND parent, const wchar_t* text, int x, int y, int w, int h)
{
    return Make(parent, WC_STATICW, text, WS_VISIBLE | SS_LEFT, x, y, w, h, -1);
}

std::wstring TextOf(HWND h)
{
    const int n = GetWindowTextLengthW(h);
    std::wstring s(static_cast<size_t>(n) + 1, L'\0');
    GetWindowTextW(h, s.data(), n + 1);
    s.resize(wcslen(s.c_str()));
    return s;
}

void SetAccName(HWND h, const std::wstring& name)
{
    if (!h) return;
    if (!g_props && FAILED(CoCreateInstance(CLSID_AccPropServices, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&g_props))))
        return;
    g_props->SetHwndPropStr(h, static_cast<DWORD>(OBJID_CLIENT), CHILDID_SELF, PROPID_ACC_NAME, name.c_str());
}

void SetFontAll(HWND parent)
{
    EnumChildWindows(
        parent,
        [](HWND c, LPARAM) -> BOOL {
            SendMessageW(c, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
            return TRUE;
        },
        0);
}

// ---------------------------------------------------------------- dialogs

HWND CreateEmptyDialog(HWND parent, DWORD style, DWORD exStyle, const wchar_t* title, DLGPROC proc, LPARAM param, const wchar_t* windowClass)
{
    // DLGTEMPLATE, then menu, class, title and (DS_SETFONT) point size and face name: WORD-aligned,
    // the template itself DWORD-aligned.
    std::vector<WORD> t(sizeof(DLGTEMPLATE) / sizeof(WORD), 0);
    auto* d = reinterpret_cast<DLGTEMPLATE*>(t.data());
    d->style = style | DS_SETFONT;
    d->dwExtendedStyle = exStyle;
    d->cdit = 0;
    d->x = d->y = 0;
    d->cx = 100;
    d->cy = 50;
    t.push_back(0);  // no menu
    if (windowClass)
        for (const wchar_t* p = windowClass; *p; ++p) t.push_back(*p);
    t.push_back(0);  // end of the class name (alone: the predefined dialog class)
    for (const wchar_t* p = title; *p; ++p) t.push_back(*p);
    t.push_back(0);
    t.push_back(9);  // point size
    for (const wchar_t* p = L"Segoe UI"; *p; ++p) t.push_back(*p);
    t.push_back(0);
    return CreateDialogIndirectParamW(g_inst, reinterpret_cast<DLGTEMPLATE*>(t.data()), parent, proc, param);
}

void PlaceClient(HWND h, int x, int y, int w, int h2)
{
    RECT r{0, 0, S(w), S(h2)};
    const DWORD style = static_cast<DWORD>(GetWindowLongPtrW(h, GWL_STYLE));
    const DWORD ex = static_cast<DWORD>(GetWindowLongPtrW(h, GWL_EXSTYLE));
    AdjustWindowRectExForDpi(&r, style, GetMenu(h) != nullptr && !(style & WS_CHILD), ex, g_dpi);
    SetWindowPos(h, nullptr, S(x), S(y), r.right - r.left, r.bottom - r.top, SWP_NOZORDER | SWP_NOACTIVATE);
}

void CenterOver(HWND h, HWND owner)
{
    RECT ro{}, rw{};
    if (!owner || !GetWindowRect(owner, &ro)) return;
    GetWindowRect(h, &rw);
    const int w = rw.right - rw.left, ht = rw.bottom - rw.top;
    const int x = ro.left + ((ro.right - ro.left) - w) / 2;
    const int y = ro.top + ((ro.bottom - ro.top) - ht) / 2;
    SetWindowPos(h, nullptr, x > 0 ? x : 0, y > 0 ? y : 0, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
}

void ShowTop(HWND h)
{
    ShowWindow(h, g_opt.noActivate ? SW_SHOWNOACTIVATE : SW_SHOW);
    UpdateWindow(h);
}

namespace
{
constexpr const wchar_t* kModalProp = L"UiaFixtureModal";

struct ModalState
{
    bool done = false;
    INT_PTR result = IDCANCEL;
};
}  // namespace

bool IsModalRunning() { return g_modalDepth > 0; }

INT_PTR RunModal(HWND owner, HWND dlg)
{
    if (!dlg) return IDCANCEL;
    ModalState state;
    SetPropW(dlg, kModalProp, &state);
    const bool ownerWasEnabled = owner && IsWindowEnabled(owner);
    if (owner) EnableWindow(owner, FALSE);
    ShowTop(dlg);
    g_modalDepth++;
    bool quit = false;
    WPARAM quitCode = 0;
    MSG msg;
    while (!state.done && IsWindow(dlg))
    {
        const BOOL r = GetMessageW(&msg, nullptr, 0, 0);
        if (r == 0)
        {
            quit = true;
            quitCode = msg.wParam;
            break;
        }
        if (r == -1) break;
        DispatchOne(msg);
    }
    g_modalDepth--;
    // The owner first, then the dialog: activation (if the dialog had it) goes back to the owner.
    if (owner && ownerWasEnabled && IsWindow(owner)) EnableWindow(owner, TRUE);
    if (IsWindow(dlg))
    {
        RemovePropW(dlg, kModalProp);
        DestroyWindow(dlg);
    }
    if (quit) PostQuitMessage(static_cast<int>(quitCode));
    return state.done ? state.result : IDCANCEL;
}

void EndModal(HWND dlg, INT_PTR result)
{
    if (auto* s = static_cast<ModalState*>(GetPropW(dlg, kModalProp)))
    {
        s->result = result;
        s->done = true;
    }
    PostMessageW(dlg, WM_NULL, 0, 0);  // wakes the loop
}

void DispatchOne(MSG& msg)
{
    if (msg.hwnd)
    {
        HWND root = GetAncestor(msg.hwnd, GA_ROOT);
        wchar_t cls[16]{};
        if (root && GetClassNameW(root, cls, 16) && wcscmp(cls, L"#32770") == 0 && IsDialogMessageW(root, &msg)) return;
    }
    TranslateMessage(&msg);
    DispatchMessageW(&msg);
}

// ---------------------------------------------------------------- timers

namespace
{
void CALLBACK AfterProc(HWND, UINT, UINT_PTR id, DWORD)
{
    KillTimer(nullptr, id);
    auto it = g_after.find(id);
    if (it == g_after.end()) return;
    auto fn = std::move(it->second);
    g_after.erase(it);
    fn();
}

void CALLBACK BusyProc(HWND, UINT, UINT_PTR, DWORD) { Sleep(static_cast<DWORD>(g_opt.busyWorkMs)); }
}  // namespace

void After(int ms, std::function<void()> fn)
{
    const UINT_PTR id = SetTimer(nullptr, 0, static_cast<UINT>(ms > 0 ? ms : 1), AfterProc);
    if (id) g_after[id] = std::move(fn);
}

// ---------------------------------------------------------------- window classes

namespace
{
LRESULT CALLBACK HandledProc(HWND h, UINT m, WPARAM w, LPARAM l)
{
    if (m == WM_NCCREATE)
    {
        auto* cs = reinterpret_cast<CREATESTRUCTW*>(l);
        SetWindowLongPtrW(h, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(cs->lpCreateParams));
    }
    auto* handler = reinterpret_cast<Handler*>(GetWindowLongPtrW(h, GWLP_USERDATA));
    if (handler && *handler)
    {
        bool handled = false;
        const LRESULT r = (*handler)(h, m, w, l, handled);
        if (m == WM_NCDESTROY)
        {
            SetWindowLongPtrW(h, GWLP_USERDATA, 0);
            delete handler;
        }
        if (handled) return r;
    }
    else if (m == WM_NCDESTROY && handler)
    {
        SetWindowLongPtrW(h, GWLP_USERDATA, 0);
        delete handler;
    }
    return DefWindowProcW(h, m, w, l);
}

struct ScrollData
{
    int content = 0;
    int pos = 0;
    std::function<void(int)> onScroll;
};

void ScrollTo(HWND h, ScrollData* d, int pos)
{
    RECT rc;
    GetClientRect(h, &rc);
    const int page = rc.bottom - rc.top;
    const int maxPos = d->content > page ? d->content - page : 0;
    if (pos < 0) pos = 0;
    if (pos > maxPos) pos = maxPos;
    if (pos == d->pos) return;
    const int dy = d->pos - pos;
    d->pos = pos;
    ScrollWindowEx(h, 0, dy, nullptr, nullptr, nullptr, nullptr, SW_SCROLLCHILDREN | SW_INVALIDATE | SW_ERASE);
    SCROLLINFO si{sizeof si, SIF_POS};
    si.nPos = pos;
    SetScrollInfo(h, SB_VERT, &si, TRUE);
    if (d->onScroll) d->onScroll(pos);
}

void UpdateScrollBar(HWND h, ScrollData* d)
{
    RECT rc;
    GetClientRect(h, &rc);
    SCROLLINFO si{sizeof si, SIF_RANGE | SIF_PAGE | SIF_POS};
    si.nMin = 0;
    si.nMax = d->content > 0 ? d->content - 1 : 0;
    si.nPage = static_cast<UINT>(rc.bottom - rc.top);
    si.nPos = d->pos;
    SetScrollInfo(h, SB_VERT, &si, TRUE);
}

LRESULT CALLBACK ScrollProc(HWND h, UINT m, WPARAM w, LPARAM l)
{
    auto* d = reinterpret_cast<ScrollData*>(GetWindowLongPtrW(h, GWLP_USERDATA));
    switch (m)
    {
    case WM_NCCREATE:
        SetWindowLongPtrW(h, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(new ScrollData()));
        break;
    case WM_NCDESTROY:
        delete d;
        SetWindowLongPtrW(h, GWLP_USERDATA, 0);
        break;
    case WM_SIZE:
        if (d) UpdateScrollBar(h, d);
        break;
    case WM_VSCROLL:
        if (d)
        {
            RECT rc;
            GetClientRect(h, &rc);
            const int page = rc.bottom - rc.top;
            int pos = d->pos;
            switch (LOWORD(w))
            {
            case SB_LINEUP: pos -= S(32); break;
            case SB_LINEDOWN: pos += S(32); break;
            case SB_PAGEUP: pos -= page; break;
            case SB_PAGEDOWN: pos += page; break;
            case SB_TOP: pos = 0; break;
            case SB_BOTTOM: pos = d->content; break;
            case SB_THUMBTRACK:
            case SB_THUMBPOSITION:
            {
                SCROLLINFO si{sizeof si, SIF_TRACKPOS};
                GetScrollInfo(h, SB_VERT, &si);
                pos = si.nTrackPos;
                break;
            }
            default: break;
            }
            ScrollTo(h, d, pos);
        }
        return 0;
    case WM_MOUSEWHEEL:
        if (d) ScrollTo(h, d, d->pos - GET_WHEEL_DELTA_WPARAM(w) * S(32) / WHEEL_DELTA * 3);
        return 0;
    case WM_COMMAND:
    case WM_NOTIFY:
    case WM_DRAWITEM:
    case WM_CTLCOLORSTATIC:
    case WM_CTLCOLORBTN:
        return SendMessageW(GetParent(h), m, w, l);
    default: break;
    }
    return DefWindowProcW(h, m, w, l);
}
}  // namespace

void RegisterClasses()
{
    WNDCLASSEXW wc{sizeof wc};
    wc.style = CS_HREDRAW | CS_VREDRAW | CS_DBLCLKS;
    wc.lpfnWndProc = HandledProc;
    wc.hInstance = g_inst;
    wc.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    wc.hIcon = LoadIconW(nullptr, IDI_APPLICATION);
    wc.hbrBackground = reinterpret_cast<HBRUSH>(COLOR_BTNFACE + 1);
    wc.lpszClassName = kMainClass;
    RegisterClassExW(&wc);

    wc.hIcon = nullptr;
    wc.lpszClassName = kPaneClass;
    RegisterClassExW(&wc);

    wc.lpfnWndProc = ScrollProc;
    wc.lpszClassName = kScrollClass;
    RegisterClassExW(&wc);

    wc.style = CS_DBLCLKS;
    wc.lpfnWndProc = DefDlgProcW;
    wc.cbWndExtra = DLGWINDOWEXTRA;
    wc.lpszClassName = kPageClass;
    RegisterClassExW(&wc);
}

HWND CreateHandled(const wchar_t* cls, DWORD exStyle, const wchar_t* title, DWORD style, int x, int y, int w, int h,
                   HWND parent, HMENU menuOrId, Handler handler)
{
    auto* hp = new Handler(std::move(handler));
    HWND r = CreateWindowExW(exStyle, cls, title, style, x, y, w, h, parent, menuOrId, g_inst, hp);
    if (!r) delete hp;
    return r;
}

HWND MakeScrollPanel(HWND parent, int x, int y, int w, int h, int id)
{
    return Make(parent, kScrollClass, L"", WS_VISIBLE | WS_VSCROLL | WS_CLIPCHILDREN | WS_TABSTOP, x, y, w, h, id,
                WS_EX_CLIENTEDGE | WS_EX_CONTROLPARENT);
}

void SetScrollContent(HWND panel, int contentHeight)
{
    if (auto* d = reinterpret_cast<ScrollData*>(GetWindowLongPtrW(panel, GWLP_USERDATA)))
    {
        d->content = S(contentHeight);
        UpdateScrollBar(panel, d);
    }
}

void OnPanelScroll(HWND panel, std::function<void(int)> fn)
{
    if (auto* d = reinterpret_cast<ScrollData*>(GetWindowLongPtrW(panel, GWLP_USERDATA))) d->onScroll = std::move(fn);
}

// ---------------------------------------------------------------- no activation

namespace
{
bool ForegroundIsOurs()
{
    HWND fg = GetForegroundWindow();
    DWORD pid = 0;
    if (fg) GetWindowThreadProcessId(fg, &pid);
    return pid == GetCurrentProcessId();
}

// Under --no-activate no window of the app takes the activation by itself: the system dialogs
// (message box, color and font dialogs, the dialog manager's own ShowWindow) would. A person's
// click (fMouse) still activates, and so does anything while the app already has the foreground.
LRESULT CALLBACK CbtProc(int code, WPARAM w, LPARAM l)
{
    if (code == HCBT_ACTIVATE && g_opt.noActivate)
    {
        const auto* a = reinterpret_cast<CBTACTIVATESTRUCT*>(l);
        if (!a->fMouse && !ForegroundIsOurs())
        {
            static std::vector<HWND> reported;
            HWND h = reinterpret_cast<HWND>(w);
            if (std::find(reported.begin(), reported.end(), h) == reported.end())
            {
                reported.push_back(h);
                wchar_t cls[64]{};
                GetClassNameW(h, cls, 64);
                Log(L"activation-blocked " + std::wstring(cls) + L" \"" + TextOf(h) + L"\"");
            }
            return 1;  // prevents the activation
        }
    }
    return CallNextHookEx(g_cbtHook, code, w, l);
}

bool ParseOptions(int argc, wchar_t** argv)
{
    int i = 1;
    if (argc > 1 && wcsncmp(argv[1], L"--", 2) != 0) g_opt.scenario = argv[i++];
    for (; i < argc; i++)
    {
        const std::wstring a = argv[i];
        auto next = [&]() -> std::wstring { return i + 1 < argc ? std::wstring(argv[++i]) : std::wstring(); };
        auto nextInt = [&]() { return _wtoi(next().c_str()); };
        int taken = 0;
        if (TargetState_Take(a, i + 1 < argc ? argv[i + 1] : nullptr, taken)) { i += taken; continue; }
        if (a == L"--out") g_opt.out = next();
        else if (a == L"--tabs") g_opt.tabs = nextInt();
        else if (a == L"--per-tab") g_opt.perTab = nextInt();
        else if (a == L"--auto-open") g_opt.autoOpenMs = nextInt();
        else if (a == L"--slow-ms") g_opt.slowMs = nextInt();
        else if (a == L"--hang-ms") g_opt.hangMs = nextInt();
        else if (a == L"--throw") g_opt.throwing = true;
        else if (a == L"--cycle") g_opt.cycle = true;
        else if (a == L"--churn-ms") g_opt.churnMs = nextInt();
        else if (a == L"--items") g_opt.items = nextInt();
        else if (a == L"--no-activate") g_opt.noActivate = true;
        else if (a == L"--busy")
        {
            const std::wstring v = next();
            const size_t slash = v.find(L'/');
            if (slash == std::wstring::npos) return false;
            g_opt.busyWorkMs = _wtoi(v.substr(0, slash).c_str());
            g_opt.busyPeriodMs = _wtoi(v.substr(slash + 1).c_str());
        }
        else return false;
    }
    return true;
}
}  // namespace

int WINAPI wWinMain(HINSTANCE inst, HINSTANCE, PWSTR, int)
{
    QueryPerformanceFrequency(&g_clockFreq);
    QueryPerformanceCounter(&g_clockStart);
    g_inst = inst;
    int argc = 0;
    wchar_t** argv = CommandLineToArgvW(GetCommandLineW(), &argc);
    if (!ParseOptions(argc, argv)) return 2;
    LocalFree(argv);
    TargetState_Install();

    CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    INITCOMMONCONTROLSEX icc{sizeof icc, ICC_WIN95_CLASSES | ICC_DATE_CLASSES | ICC_LINK_CLASS | ICC_TAB_CLASSES |
                                             ICC_BAR_CLASSES | ICC_PROGRESS_CLASS | ICC_UPDOWN_CLASS | ICC_LISTVIEW_CLASSES |
                                             ICC_TREEVIEW_CLASSES | ICC_STANDARD_CLASSES};
    InitCommonControlsEx(&icc);
    LoadLibraryW(L"Msftedit.dll");
    g_dpi = GetDpiForSystem();

    NONCLIENTMETRICSW ncm{sizeof ncm};
    SystemParametersInfoForDpi(SPI_GETNONCLIENTMETRICS, sizeof ncm, &ncm, 0, g_dpi);
    LOGFONTW lf = ncm.lfMessageFont;
    g_font = CreateFontIndirectW(&lf);
    lf.lfWeight = FW_BOLD;
    g_boldFont = CreateFontIndirectW(&lf);

    RegisterClasses();
    g_cbtHook = SetWindowsHookExW(WH_CBT, CbtProc, nullptr, GetCurrentThreadId());

    HWND main = nullptr;
    if (g_opt.scenario == L"settings") main = CreateSettingsMain();
    else if (g_opt.scenario == L"big") main = CreateBigWindow();
    else if (g_opt.scenario == L"huge") main = CreateHugeWindow();
    else if (g_opt.scenario == L"controls") main = CreateControlsWindow();
    else return 2;
    if (!main) return 3;

    if (g_opt.busyPeriodMs > 0 && g_opt.busyWorkMs > 0) SetTimer(nullptr, 0, static_cast<UINT>(g_opt.busyPeriodMs), BusyProc);

    Log(L"started " + g_opt.scenario + L" " + kKey + L" pid=" + Num(GetCurrentProcessId()));
    ShowTop(main);
    Log(L"shown " + TextOf(main));
    if (g_opt.autoOpenMs >= 0) PostMessageW(main, WM_APP + 1, 0, 0);  // the settings window opens its dialog itself

    MSG msg;
    int code = 0;
    for (;;)
    {
        const BOOL r = GetMessageW(&msg, nullptr, 0, 0);
        if (r == 0)
        {
            code = static_cast<int>(msg.wParam);
            break;
        }
        if (r == -1) break;
        DispatchOne(msg);
    }
    Log(L"exited");
    if (g_cbtHook) UnhookWindowsHookEx(g_cbtHook);
    CoUninitialize();
    return code;
}
