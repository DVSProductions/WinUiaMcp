// Targets out of sight: puts every window the fixture shows into the state the suite asks for.
// The native twin of Shared/TargetState.cs, header-only (C++17).
//
//   --minimized        each window with a caption is shown minimized, without activation.
//   --cloaked          each top-level window is cloaked by DWM from its creation on.
//   --desktop <guid>   each window with a caption is moved to that virtual desktop when it shows.
//
// A WinEvent hook on the UI thread sees the process's own windows as they are created and shown, dialogs and the
// system's message boxes included. Use: call TargetState_Take for every argument in the fixture's parser (it
// recognizes the three options and tells how many extra arguments it used), then TargetState_Install on the UI
// thread before the first window is created.
#pragma once

#include <windows.h>
#include <dwmapi.h>
#include <shobjidl.h>
#include <objbase.h>

#include <condition_variable>
#include <deque>
#include <mutex>
#include <string>
#include <thread>

#pragma comment(lib, "dwmapi.lib")
#pragma comment(lib, "ole32.lib")
#pragma comment(lib, "user32.lib")

namespace target_state_detail
{
enum class Kind { None, Minimized, Cloaked, Desktop };

struct State
{
    Kind kind = Kind::None;
    GUID desktop{};
    // Windows to move to the other desktop, taken by a thread of its own: the move is a call into Explorer, and made
    // on the UI thread from the hook it held the app up while Explorer was slow (a dialog came after more than 10 s,
    // measured 2026-12-16).
    std::mutex lock;
    std::condition_variable wake;
    std::deque<HWND> toMove;
};

inline State& Get()
{
    static State s;
    return s;
}

// Moves each window handed over to the other desktop and checks that it got there: Explorer knows a window only a
// moment after it shows, and until then the move answers S_OK and does nothing.
inline void MoveWindows()
{
    State& s = Get();
    CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    IVirtualDesktopManager* desktops = nullptr;
    if (FAILED(CoCreateInstance(CLSID_VirtualDesktopManager, nullptr, CLSCTX_ALL, IID_PPV_ARGS(&desktops)))) return;
    for (;;)
    {
        HWND hwnd;
        {
            std::unique_lock<std::mutex> guard(s.lock);
            s.wake.wait(guard, [&] { return !s.toMove.empty(); });
            hwnd = s.toMove.front();
            s.toMove.pop_front();
        }
        for (int attempt = 0; attempt < 30; attempt++)
        {
            GUID now{};
            if (SUCCEEDED(desktops->MoveWindowToDesktop(hwnd, s.desktop)) && SUCCEEDED(desktops->GetWindowDesktopId(hwnd, &now))
                && IsEqualGUID(now, s.desktop))
                break;
            Sleep(100);
        }
    }
}

inline bool ParseGuid(const std::wstring& text, GUID& out)
{
    std::wstring braced = text;
    if (braced.empty()) return false;
    if (braced.front() != L'{') braced = L"{" + braced + L"}";
    return SUCCEEDED(CLSIDFromString(braced.c_str(), &out));
}

inline void CALLBACK OnEvent(HWINEVENTHOOK, DWORD ev, HWND hwnd, LONG idObject, LONG, DWORD, DWORD)
{
    if (idObject != OBJID_WINDOW || hwnd == nullptr || GetAncestor(hwnd, GA_ROOT) != hwnd) return;  // top-level only
    State& s = Get();
    const bool captioned = (GetWindowLongW(hwnd, GWL_STYLE) & WS_CAPTION) == WS_CAPTION;
    if (s.kind == Kind::Cloaked && ev == EVENT_OBJECT_CREATE)
    {
        const BOOL on = TRUE;
        DwmSetWindowAttribute(hwnd, 13 /* DWMWA_CLOAK */, &on, sizeof on);
    }
    else if (s.kind == Kind::Minimized && ev == EVENT_OBJECT_SHOW && captioned)
    {
        ShowWindow(hwnd, SW_SHOWMINNOACTIVE);
    }
    else if (s.kind == Kind::Desktop && ev == EVENT_OBJECT_SHOW && captioned)
    {
        {
            std::lock_guard<std::mutex> guard(s.lock);
            s.toMove.push_back(hwnd);
        }
        s.wake.notify_one();
    }
}
}  // namespace target_state_detail

// Recognizes one state option. `arg` is the current argument, `next` the one after it (nullptr when there is none).
// Returns true when `arg` is a state option; `consumed` is then the number of extra arguments used (0 or 1).
inline bool TargetState_Take(const std::wstring& arg, const wchar_t* next, int& consumed)
{
    using namespace target_state_detail;
    State& s = Get();
    consumed = 0;
    if (arg == L"--minimized") { s.kind = Kind::Minimized; return true; }
    if (arg == L"--cloaked") { s.kind = Kind::Cloaked; return true; }
    if (arg == L"--desktop" && next != nullptr && ParseGuid(next, s.desktop))
    {
        s.kind = Kind::Desktop;
        consumed = 1;
        return true;
    }
    return false;
}

// Narrow-string overload (wxWidgets and other narrow parsers): the option names and the GUID are ASCII.
inline bool TargetState_Take(const std::string& arg, const char* next, int& consumed)
{
    const std::wstring wideArg(arg.begin(), arg.end());
    const std::wstring wideNext = next != nullptr ? std::wstring(next, next + std::char_traits<char>::length(next)) : std::wstring();
    return TargetState_Take(wideArg, next != nullptr ? wideNext.c_str() : nullptr, consumed);
}

// Installs the hook on the calling (UI) thread. Does nothing when no state option was given.
inline void TargetState_Install()
{
    using namespace target_state_detail;
    State& s = Get();
    if (s.kind == Kind::None) return;
    if (s.kind == Kind::Desktop) std::thread(MoveWindows).detach();
    SetWinEventHook(EVENT_OBJECT_CREATE, EVENT_OBJECT_SHOW, nullptr, OnEvent, GetCurrentProcessId(), 0, WINEVENT_OUTOFCONTEXT);
}
