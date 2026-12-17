#include "stdafx.h"
#include "Fixture.h"
#include "target_state.h"

namespace Fx
{
FixtureOptions O;

namespace
{
// PROPID_ACC_NAME and CLSID_AccPropServices from oleacc.h (defined here: no initguid.h dance).
const GUID kPropIdAccName = {0x608d3df8, 0x8128, 0x4aa7, {0xa4, 0x28, 0xf5, 0x5e, 0x49, 0x26, 0x72, 0x91}};
const CLSID kAccPropServices = {0xb5f8350b, 0x0548, 0x48b1, {0xa6, 0xee, 0x88, 0xbd, 0x00, 0xb4, 0xa5, 0xe7}};

ULONGLONG g_start = GetTickCount64();
CRITICAL_SECTION* LogGate()
{
    static CRITICAL_SECTION cs;
    static bool init = [] { InitializeCriticalSection(&cs); return true; }();
    (void)init;
    return &cs;
}

struct TimerEntry
{
    std::function<bool()> action;
    bool once;
};
std::map<UINT_PTR, TimerEntry>& Timers()
{
    static std::map<UINT_PTR, TimerEntry> timers;
    return timers;
}

void CALLBACK TimerProc(HWND, UINT, UINT_PTR id, DWORD)
{
    auto& timers = Timers();
    auto it = timers.find(id);
    if (it == timers.end())
    {
        KillTimer(NULL, id);
        return;
    }
    auto entry = it->second; // a copy: the action may add timers
    if (entry.once)
    {
        KillTimer(NULL, id);
        timers.erase(id);
        entry.action();
        return;
    }
    if (!entry.action())
    {
        KillTimer(NULL, id);
        Timers().erase(id);
    }
}

HHOOK g_cbt = NULL;

bool ForegroundIsAnotherProgram()
{
    HWND fg = GetForegroundWindow();
    if (fg == NULL) return true;
    DWORD pid = 0;
    GetWindowThreadProcessId(fg, &pid);
    return pid != GetCurrentProcessId();
}

LRESULT CALLBACK CbtProc(int code, WPARAM wParam, LPARAM lParam)
{
    // An activation takes the foreground only when this process may set it (Windows' foreground
    // lock: a program started by the foreground one, or after the person left the desktop idle).
    // AllowSetForegroundWindow succeeds exactly then; a local activation that cannot is harmless.
    if (code == HCBT_ACTIVATE && O.noActivate && ForegroundIsAnotherProgram()
        && AllowSetForegroundWindow(GetCurrentProcessId()))
    {
        HWND hwnd = (HWND)wParam;
        TCHAR cls[64] = {};
        GetClassName(hwnd, cls, 64);
        CString text;
        if (CString(cls) == L"#32770") // a dialog: what it says (a message box's text)
            for (HWND c = GetWindow(hwnd, GW_CHILD); c != NULL; c = GetWindow(c, GW_HWNDNEXT))
            {
                TCHAR ccls[16] = {};
                GetClassName(c, ccls, 16);
                if (CString(ccls) == L"Static" && GetWindowTextLength(c) > 0) text += L" | " + WindowText(c);
            }
        Log(L"guard refused an activation of " + CString(cls) + L" " + WindowText(hwnd) + text);
        return 1;
    }
    return CallNextHookEx(g_cbt, code, wParam, lParam);
}
}

const wchar_t* Key() { return L"mfc"; }

bool Parse(int argc, wchar_t** argv, CString& error)
{
    int i = 1;
    if (argc > 1 && wcsncmp(argv[1], L"--", 2) != 0) O.scenario = argv[i++];
    for (; i < argc; i++)
    {
        CString a = argv[i];
        auto next = [&](CString& v) -> bool
        {
            if (i + 1 >= argc) { error = L"missing value after " + a; return false; }
            v = argv[++i];
            return true;
        };
        auto nextInt = [&](int& v) -> bool
        {
            CString s;
            if (!next(s)) return false;
            v = _wtoi(s);
            return true;
        };
        int taken = 0;
        if (TargetState_Take(std::wstring(argv[i]), i + 1 < argc ? argv[i + 1] : nullptr, taken)) i += taken;
        else if (a == L"--out") { if (!next(O.out)) return false; }
        else if (a == L"--tabs") { if (!nextInt(O.tabs)) return false; }
        else if (a == L"--per-tab") { if (!nextInt(O.perTab)) return false; }
        else if (a == L"--auto-open") { if (!nextInt(O.autoOpenMs)) return false; }
        else if (a == L"--slow-ms") { if (!nextInt(O.slowMs)) return false; }
        else if (a == L"--hang-ms") { if (!nextInt(O.hangMs)) return false; }
        else if (a == L"--churn-ms") { if (!nextInt(O.churnMs)) return false; }
        else if (a == L"--items") { if (!nextInt(O.items)) return false; }
        else if (a == L"--throw") O.throwFault = true;
        else if (a == L"--cycle") O.cycle = true;
        else if (a == L"--no-activate") O.noActivate = true;
        else if (a == L"--busy")
        {
            CString v;
            if (!next(v)) return false;
            int slash = v.Find(L'/');
            if (slash < 0) { error = L"--busy wants W/P"; return false; }
            O.busyWorkMs = _wtoi(v.Left(slash));
            O.busyPeriodMs = _wtoi(v.Mid(slash + 1));
        }
        else
        {
            error = L"unknown option " + a;
            return false;
        }
    }
    return true;
}

void Log(const CString& evt)
{
    if (O.out.IsEmpty()) return;
    CString line;
    line.Format(L"%llu %s\r\n", GetTickCount64() - g_start, (LPCWSTR)evt);
    CStringA utf8 = CW2A(line, CP_UTF8);
    EnterCriticalSection(LogGate());
    for (int attempt = 0; attempt < 50; attempt++)
    {
        HANDLE h = CreateFileW(O.out, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL,
                               OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
        if (h != INVALID_HANDLE_VALUE)
        {
            DWORD written = 0;
            WriteFile(h, (LPCSTR)utf8, (DWORD)utf8.GetLength(), &written, NULL);
            CloseHandle(h);
            break;
        }
        Sleep(10);
    }
    LeaveCriticalSection(LogGate());
}

void Changed(const CString& id, const CString& value) { Log(L"changed " + id + L"=" + value); }

CString Title(const CString& scenario) { return L"UIA Fixture: " + scenario + L" (" + Key() + L")"; }

void After(UINT ms, std::function<void()> action)
{
    UINT_PTR id = SetTimer(NULL, 0, ms, TimerProc);
    Timers()[id] = TimerEntry{[action] { action(); return false; }, true};
}

void Every(UINT ms, std::function<bool()> action)
{
    UINT_PTR id = SetTimer(NULL, 0, ms, TimerProc);
    Timers()[id] = TimerEntry{action, false};
}

void SetName(HWND hwnd, const CString& name)
{
    static CComPtr<IAccPropServices> services;
    if (!services && FAILED(services.CoCreateInstance(kAccPropServices, NULL, CLSCTX_INPROC_SERVER))) return;
    services->SetHwndPropStr(hwnd, (DWORD)OBJID_CLIENT, CHILDID_SELF, kPropIdAccName, name);
}

HFONT Font()
{
    static HFONT font = []
    {
        NONCLIENTMETRICS m = {sizeof(m)};
        SystemParametersInfo(SPI_GETNONCLIENTMETRICS, sizeof(m), &m, 0);
        return CreateFontIndirect(&m.lfMessageFont);
    }();
    return font;
}

void Show(CWnd* wnd)
{
    wnd->ShowWindow(O.noActivate ? SW_SHOWNOACTIVATE : SW_SHOW);
    wnd->UpdateWindow();
}

void InstallActivationGuard()
{
    if (O.noActivate && g_cbt == NULL) g_cbt = SetWindowsHookEx(WH_CBT, CbtProc, NULL, GetCurrentThreadId());
}

void Delay()
{
    if (O.slowMs > 0) Sleep(O.slowMs);
}

CString Pad(int n, int width)
{
    CString s;
    s.Format(L"%0*d", width, n);
    return s;
}

CString Int(long long n)
{
    CString s;
    s.Format(L"%lld", n);
    return s;
}

CString Num(double v)
{
    CString s;
    s.Format(L"%.10f", v);
    s.TrimRight(L'0');
    s.TrimRight(L'.');
    if (s == L"-0") s = L"0";
    return s;
}

CString Iso(const SYSTEMTIME& t)
{
    CString s;
    s.Format(L"%04d-%02d-%02d %02d:%02d:%02d", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    return s;
}

CString IsoDate(const SYSTEMTIME& t)
{
    CString s;
    s.Format(L"%04d-%02d-%02d", t.wYear, t.wMonth, t.wDay);
    return s;
}

SYSTEMTIME Start()
{
    SYSTEMTIME t = {};
    t.wYear = 2026;
    t.wMonth = 6;
    t.wDay = 15;
    t.wDayOfWeek = 1; // Monday
    t.wHour = 8;
    t.wMinute = 30;
    return t;
}

SYSTEMTIME Now()
{
    SYSTEMTIME t;
    GetLocalTime(&t);
    return t;
}

CString DecimalSeparator()
{
    wchar_t sep[8] = L".";
    GetLocaleInfoEx(LOCALE_NAME_USER_DEFAULT, LOCALE_SDECIMAL, sep, 8);
    return sep;
}

CString LocalNumber(double v, int decimals)
{
    CString s;
    s.Format(L"%.*f", decimals, v);
    s.Replace(L".", DecimalSeparator());
    return s;
}

bool ParseNumber(CString text, double& v)
{
    text.Trim();
    if (text.IsEmpty()) return false;
    text.Replace(DecimalSeparator(), L".");
    text.Replace(L",", L".");
    wchar_t* end = nullptr;
    double d = wcstod(text, &end);
    if (end == (LPCWSTR)text || *end != 0) return false;
    v = d;
    return true;
}

CString WindowText(HWND hwnd)
{
    if (hwnd == NULL) return CString();
    int n = GetWindowTextLength(hwnd);
    CString s;
    GetWindowText(hwnd, s.GetBuffer(n + 1), n + 1);
    s.ReleaseBuffer();
    return s;
}
}
