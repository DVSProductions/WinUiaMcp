"""
Targets out of sight: keeps every window of the fixture in the state the suite asks for,
the same as Fixtures/Shared/TargetState.cs does for the C# fixtures.

    --minimized       each window with a caption is shown minimized, without activation
    --cloaked         each top-level window is cloaked by DWM from its creation on (laid out, never visible)
    --desktop <guid>  each window with a caption is moved to that virtual desktop when it shows

A WinEvent hook for this process's own windows (out of context: Qt's message loop delivers it on the
UI thread) sees the windows as they are created and shown, dialogs and message boxes included.
"""
import ctypes
import queue
import threading
import time
import uuid
from ctypes import wintypes

kind = None
_desktop = None
_hook = None
_proc = None

_user32 = ctypes.WinDLL("user32", use_last_error=True)
_dwmapi = ctypes.WinDLL("dwmapi")
_ole32 = ctypes.WinDLL("ole32")

EVENT_OBJECT_CREATE = 0x8000
EVENT_OBJECT_SHOW = 0x8002
WINEVENT_OUTOFCONTEXT = 0
OBJID_WINDOW = 0
GA_ROOT = 2
GWL_STYLE = -16
WS_CAPTION = 0x00C00000
SW_SHOWMINNOACTIVE = 7
DWMWA_CLOAK = 13

WINEVENTPROC = ctypes.WINFUNCTYPE(None, wintypes.HANDLE, wintypes.DWORD, wintypes.HWND,
                                  wintypes.LONG, wintypes.LONG, wintypes.DWORD, wintypes.DWORD)

_user32.SetWinEventHook.argtypes = [wintypes.DWORD, wintypes.DWORD, wintypes.HMODULE, WINEVENTPROC,
                                    wintypes.DWORD, wintypes.DWORD, wintypes.DWORD]
_user32.SetWinEventHook.restype = wintypes.HANDLE
_user32.GetAncestor.argtypes = [wintypes.HWND, wintypes.UINT]
_user32.GetAncestor.restype = wintypes.HWND
_user32.GetWindowLongW.argtypes = [wintypes.HWND, ctypes.c_int]
_user32.GetWindowLongW.restype = wintypes.LONG
_user32.ShowWindow.argtypes = [wintypes.HWND, ctypes.c_int]
_user32.ShowWindow.restype = wintypes.BOOL
_dwmapi.DwmSetWindowAttribute.argtypes = [wintypes.HWND, wintypes.DWORD, ctypes.c_void_p, wintypes.DWORD]
_dwmapi.DwmSetWindowAttribute.restype = ctypes.c_long


class GUID(ctypes.Structure):
    _fields_ = [("Data1", wintypes.DWORD), ("Data2", wintypes.WORD), ("Data3", wintypes.WORD),
                ("Data4", ctypes.c_ubyte * 8)]

    @staticmethod
    def parse(text):
        return GUID.from_buffer_copy(uuid.UUID(text).bytes_le)


_ole32.CoInitializeEx.argtypes = [ctypes.c_void_p, wintypes.DWORD]
_ole32.CoInitializeEx.restype = ctypes.c_long
_ole32.CoCreateInstance.argtypes = [ctypes.POINTER(GUID), ctypes.c_void_p, wintypes.DWORD,
                                    ctypes.POINTER(GUID), ctypes.POINTER(ctypes.c_void_p)]
_ole32.CoCreateInstance.restype = ctypes.c_long

# IVirtualDesktopManager: IUnknown's three methods, then IsWindowOnCurrentVirtualDesktop (3),
# GetWindowDesktopId (4), MoveWindowToDesktop (5).
_desktop_of = ctypes.WINFUNCTYPE(ctypes.c_long, wintypes.HWND, ctypes.POINTER(GUID))(4, "GetWindowDesktopId")
_move_to_desktop = ctypes.WINFUNCTYPE(ctypes.c_long, wintypes.HWND, ctypes.POINTER(GUID))(5, "MoveWindowToDesktop")

# Windows to move to the other desktop, taken by a thread of its own: the move is a call into Explorer, and made on
# the UI thread from the hook it held the app up while Explorer was slow (measured 2026-12-16 on the native fixtures).
_to_move = queue.Queue()


def take(argv):
    """Reads and removes the state options; returns the remaining arguments for Options.parse."""
    global kind, _desktop
    rest = []
    i = 0
    while i < len(argv):
        a = argv[i]
        if a == "--minimized":
            kind = "minimized"
        elif a == "--cloaked":
            kind = "cloaked"
        elif a == "--desktop" and i + 1 < len(argv):
            kind = "desktop"
            _desktop = GUID.parse(argv[i + 1])
            i += 1
        else:
            rest.append(a)
        i += 1
    return rest


def install():
    """Installs the hook on the calling (UI) thread; call it after QApplication exists, before any window."""
    global _hook, _proc
    if kind is None:
        return
    if kind == "desktop":
        threading.Thread(target=_move_windows, name="target_state desktop", daemon=True).start()
    _proc = WINEVENTPROC(_on_event)
    _hook = _user32.SetWinEventHook(EVENT_OBJECT_CREATE, EVENT_OBJECT_SHOW, None, _proc,
                                    ctypes.windll.kernel32.GetCurrentProcessId(), 0, WINEVENT_OUTOFCONTEXT)


def _on_event(hook, event, hwnd, id_object, id_child, thread, time):
    if id_object != OBJID_WINDOW or not hwnd or _user32.GetAncestor(hwnd, GA_ROOT) != hwnd:
        return  # top-level windows only
    captioned = (_user32.GetWindowLongW(hwnd, GWL_STYLE) & WS_CAPTION) == WS_CAPTION
    if kind == "cloaked" and event == EVENT_OBJECT_CREATE:
        on = wintypes.BOOL(1)
        _dwmapi.DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ctypes.byref(on), ctypes.sizeof(on))
    elif kind == "minimized" and event == EVENT_OBJECT_SHOW and captioned:
        _user32.ShowWindow(hwnd, SW_SHOWMINNOACTIVE)
    elif kind == "desktop" and event == EVENT_OBJECT_SHOW and captioned:
        _to_move.put(hwnd)


def _move_windows():
    """Moves each window handed over to the other desktop and checks that it got there: Explorer knows a window only a
    moment after it shows, and until then the move answers S_OK and does nothing."""
    _ole32.CoInitializeEx(None, 0)  # COINIT_MULTITHREADED
    manager = ctypes.c_void_p()
    hr = _ole32.CoCreateInstance(ctypes.byref(GUID.parse("aa509086-5ca9-4c25-8f95-589d3c07b48a")), None,
                                 0x1 | 0x4, ctypes.byref(GUID.parse("a5cd92ff-29be-454c-8d04-d82879fb3f1b")),
                                 ctypes.byref(manager))
    if hr < 0:
        return  # no virtual desktops here: the windows stay where they are
    while True:
        hwnd = _to_move.get()
        for _ in range(30):
            now = GUID()
            if (_move_to_desktop(manager, hwnd, ctypes.byref(_desktop)) >= 0
                    and _desktop_of(manager, hwnd, ctypes.byref(now)) >= 0
                    and bytes(now) == bytes(_desktop)):
                break
            time.sleep(0.1)
