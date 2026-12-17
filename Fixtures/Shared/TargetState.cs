using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace UiaFixtureShared
{
    /// <summary>
    /// Targets out of sight: puts every window the fixture shows into the state the
    /// suite asks for, so the suite can measure what the server does with targets that are out of sight.
    /// <list type="bullet">
    /// <item><c>--minimized</c>: each window with a caption is shown minimized, without activation.</item>
    /// <item><c>--cloaked</c>: each top-level window is cloaked by DWM from its creation on (laid out, never visible).</item>
    /// <item><c>--desktop &lt;guid&gt;</c>: each window with a caption is moved to that virtual desktop when it shows.</item>
    /// </list>
    /// A WinEvent hook on the UI thread sees the process's own windows as they are created and shown, dialogs and the
    /// system's message boxes included. Shared by the C# fixtures, .NET Framework 4.5 to .NET 10.
    /// </summary>
    public static class TargetState
    {
        public static string? Kind { get; private set; }

        private static Guid _desktop;
        private static WinEventProc? _proc;

        /// <summary>Windows to move to the other desktop, taken by a thread of their own: the move is a call into
        /// Explorer, and made on the UI thread from the hook it held WinUI 3 up for 10 s alone and 6 minutes under
        /// load (its window's Loaded came that late, measured 2026-12-15).</summary>
        private static readonly System.Collections.Concurrent.BlockingCollection<IntPtr> _toMove = new System.Collections.Concurrent.BlockingCollection<IntPtr>();

        /// <summary>Reads and removes the state options, installs the hook on the calling (UI) thread, and returns the
        /// remaining arguments for the fixture's own parser.</summary>
        public static string[] Install(string[] args)
        {
            ActivationTrace.InstallFromEnvironment(); // who activates a window, when asked for
            var rest = new List<string>();
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "--minimized") Kind = "minimized";
                else if (args[i] == "--cloaked") Kind = "cloaked";
                else if (args[i] == "--desktop" && i + 1 < args.Length && Guid.TryParse(args[i + 1], out _desktop)) { Kind = "desktop"; i++; }
                else rest.Add(args[i]);
            }
            if (Kind == null) return rest.ToArray();
            if (Kind == "desktop")
            {
                var mover = new System.Threading.Thread(MoveWindows) { IsBackground = true, Name = "TargetState desktop" };
                mover.SetApartmentState(System.Threading.ApartmentState.MTA);
                mover.Start();
            }
            _proc = OnEvent;
            SetWinEventHook(EVENT_OBJECT_CREATE, EVENT_OBJECT_SHOW, IntPtr.Zero, _proc, (uint)Process.GetCurrentProcess().Id, 0, WINEVENT_OUTOFCONTEXT);
            return rest.ToArray();
        }

        private static void OnEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (idObject != 0 || hwnd == IntPtr.Zero || GetAncestor(hwnd, 2) != hwnd) return; // OBJID_WINDOW, GA_ROOT: top-level only
            var captioned = (GetWindowLong(hwnd, -16) & WS_CAPTION) == WS_CAPTION;
            if (Kind == "cloaked" && ev == EVENT_OBJECT_CREATE)
            {
                var on = 1;
                DwmSetWindowAttribute(hwnd, 13, ref on, 4); // DWMWA_CLOAK
            }
            else if (Kind == "minimized" && ev == EVENT_OBJECT_SHOW && captioned)
            {
                ShowWindow(hwnd, 7); // SW_SHOWMINNOACTIVE
            }
            else if (Kind == "desktop" && ev == EVENT_OBJECT_SHOW && captioned)
            {
                _toMove.Add(hwnd);
            }
        }

        /// <summary>Moves each window handed over to the other desktop (a window of this process may be moved from any of
        /// its threads), and checks that it got there: Explorer knows a window only a moment after it shows, and until
        /// then the move answers S_OK and does nothing. A window Explorer never lists (no taskbar button) stays where it is.</summary>
        private static void MoveWindows()
        {
            var desktops = (IVirtualDesktopManager)new VirtualDesktopManager();
            foreach (var hwnd in _toMove.GetConsumingEnumerable())
            {
                for (var attempt = 0; attempt < 30; attempt++)
                {
                    var desktop = _desktop;
                    if (desktops.MoveWindowToDesktop(hwnd, ref desktop) == 0 && desktops.GetWindowDesktopId(hwnd, out var now) == 0 && now == _desktop) break;
                    System.Threading.Thread.Sleep(100);
                }
            }
        }

        private const uint EVENT_OBJECT_CREATE = 0x8000, EVENT_OBJECT_SHOW = 0x8002, WINEVENT_OUTOFCONTEXT = 0;
        private const int WS_CAPTION = 0x00C00000;

        private delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [ComImport, Guid("a5cd92ff-29be-454c-8d04-d82879fb3f1b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IVirtualDesktopManager
        {
            [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr topLevelWindow, out int onCurrentDesktop);
            [PreserveSig] int GetWindowDesktopId(IntPtr topLevelWindow, out Guid desktopId);
            [PreserveSig] int MoveWindowToDesktop(IntPtr topLevelWindow, ref Guid desktopId);
        }

        /// <summary>CLSID_VirtualDesktopManager: <c>new</c> creates the shell's object through COM interop.</summary>
        [ComImport, Guid("aa509086-5ca9-4c25-8f95-589d3c07b48a")]
        private class VirtualDesktopManager { }
    }
}
