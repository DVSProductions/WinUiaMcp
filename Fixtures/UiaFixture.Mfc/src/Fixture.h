// Options, the event log and small helpers shared by every window of the fixture.
#pragma once
#include "stdafx.h"

struct FixtureOptions
{
    CString scenario = L"settings";
    CString out;
    int tabs = 20;
    int perTab = 12;
    int autoOpenMs = -1;
    int busyWorkMs = 0;
    int busyPeriodMs = 0;
    int slowMs = 0;
    int hangMs = 0;
    int churnMs = 0;
    int items = 10000;
    bool throwFault = false;
    bool cycle = false;
    bool noActivate = false;
};

namespace Fx
{
extern FixtureOptions O;

/// The framework key: the matrix column and the end of every main window's title.
const wchar_t* Key();

/// Parses the command line (scenario first, then options); false with a message on an error.
bool Parse(int argc, wchar_t** argv, CString& error);

/// Appends "<ms since start> <event>" to the --out file (UTF-8, open-append-close, retried).
void Log(const CString& evt);

/// Logs "changed <id>=<value>".
void Changed(const CString& id, const CString& value);

/// "UIA Fixture: <scenario> (mfc)".
CString Title(const CString& scenario);

/// Runs an action once after ms, from the message loop (a thread timer: it fires in modal loops too).
void After(UINT ms, std::function<void()> action);

/// Runs an action every ms until it returns false.
void Every(UINT ms, std::function<bool()> action);

/// Sets the accessible name of a window through Dynamic Annotation (IAccPropServices), the Win32
/// way to name a control whose label text is not its name.
void SetName(HWND hwnd, const CString& name);

/// The UI font (the system's message font).
HFONT Font();

/// Shows a window without activating it under --no-activate, else normally.
void Show(CWnd* wnd);

/// Under --no-activate, a thread CBT hook that refuses any activation of the app's windows that
/// could take the foreground from another program (a local activation that cannot is let through).
void InstallActivationGuard();

/// Sleeps --slow-ms (the delay of the slow accessibility fault).
void Delay();

CString Pad(int n, int width);
CString Int(long long n);
/// A number, culture-invariant, without trailing zeros ("12.5", "45", "0.9").
CString Num(double v);
/// yyyy-MM-dd HH:mm:ss
CString Iso(const SYSTEMTIME& t);
/// yyyy-MM-dd
CString IsoDate(const SYSTEMTIME& t);
SYSTEMTIME Start(); // 2026-06-15 08:30:00
SYSTEMTIME Now();
/// The user's decimal separator (on a German PC: ",").
CString DecimalSeparator();
/// A number in the user's format with the given decimals ("12,50").
CString LocalNumber(double v, int decimals);
/// Parses a number typed in the user's format or the invariant one; false if it is none.
bool ParseNumber(CString text, double& v);
CString WindowText(HWND hwnd);
inline CString WindowText(CWnd* w) { return WindowText(w->GetSafeHwnd()); }
}
