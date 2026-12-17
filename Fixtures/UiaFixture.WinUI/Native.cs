using System;
using System.Runtime.InteropServices;

namespace UiaFixture
{
    /// <summary>The few Win32 calls the fixture needs: window ownership, the system message box, color and
    /// font dialogs. No input injection and no foreground calls.</summary>
    internal static class Native
    {
        public const int GWLP_HWNDPARENT = -8;
        public const uint MB_YESNO = 0x4, MB_OK = 0x0, MB_ICONQUESTION = 0x20, MB_ICONWARNING = 0x30;
        public const int IDYES = 6, IDNO = 7;

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        public static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);

        public const int GWL_EXSTYLE = -20;
        public const long WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        public static extern nint GetWindowLongPtr(nint hwnd, int index);

        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(nint hwnd);
        [DllImport("user32.dll")] public static extern bool EnableWindow(nint hwnd, bool enable);
        [DllImport("user32.dll")] public static extern bool IsWindowEnabled(nint hwnd);

        private const int WH_CBT = 5, HCBT_ACTIVATE = 5;
        private delegate nint HookProc(int code, nint wParam, nint lParam);
        private static HookProc? _cbt;
        private static nint _hook;

        [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW")]
        private static extern nint SetWindowsHookEx(int idHook, HookProc proc, nint hMod, uint threadId);

        [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

        /// <summary>
        /// --no-activate: a CBT hook on the UI thread (this thread only, nothing injected) that refuses every
        /// activation of the app's windows. WinUI moves keyboard focus into a ContentDialog or flyout when it
        /// opens, and focus in a window that is not active activates it; native dialogs (message box, color,
        /// font) activate themselves when they open. A process that may take the foreground (one started while
        /// the person is idle may) would then take it. Measured: a ContentDialog opened by a timer did.
        /// </summary>
        public static void BlockActivation()
        {
            if (_hook != 0) return;
            _cbt = (code, w, l) => code == HCBT_ACTIVATE ? 1 : CallNextHookEx(_hook, code, w, l);
            _hook = SetWindowsHookEx(WH_CBT, _cbt, 0, GetCurrentThreadId());
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
        public static extern int MessageBox(nint owner, string text, string caption, uint type);

        [StructLayout(LayoutKind.Sequential)]
        public struct CHOOSECOLOR
        {
            public int lStructSize;
            public nint hwndOwner;
            public nint hInstance;
            public int rgbResult;
            public nint lpCustColors;
            public int Flags;
            public nint lCustData;
            public nint lpfnHook;
            public nint lpTemplateName;
        }

        public const int CC_RGBINIT = 0x1, CC_FULLOPEN = 0x2;

        [DllImport("comdlg32.dll", EntryPoint = "ChooseColorW")]
        public static extern bool ChooseColor(ref CHOOSECOLOR cc);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct LOGFONT
        {
            public int lfHeight, lfWidth, lfEscapement, lfOrientation, lfWeight;
            public byte lfItalic, lfUnderline, lfStrikeOut, lfCharSet, lfOutPrecision, lfClipPrecision, lfQuality, lfPitchAndFamily;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string lfFaceName;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct CHOOSEFONT
        {
            public int lStructSize;
            public nint hwndOwner;
            public nint hDC;
            public nint lpLogFont;
            public int iPointSize;
            public int Flags;
            public int rgbColors;
            public nint lCustData;
            public nint lpfnHook;
            public nint lpTemplateName;
            public nint hInstance;
            public nint lpszStyle;
            public short nFontType;
            public short alignment;
            public int nSizeMin;
            public int nSizeMax;
        }

        public const int CF_SCREENFONTS = 0x1, CF_INITTOLOGFONTSTRUCT = 0x40;

        [DllImport("comdlg32.dll", EntryPoint = "ChooseFontW")]
        public static extern bool ChooseFont(ref CHOOSEFONT cf);

        /// <summary>The system color dialog, full, starting at <paramref name="rgb"/> (0x00BBGGRR). Null when canceled.</summary>
        public static int? PickColor(nint owner, int rgb)
        {
            var custom = Marshal.AllocHGlobal(16 * 4);
            try
            {
                for (var i = 0; i < 16; i++) Marshal.WriteInt32(custom, i * 4, 0xFFFFFF);
                var cc = new CHOOSECOLOR
                {
                    lStructSize = Marshal.SizeOf<CHOOSECOLOR>(),
                    hwndOwner = owner,
                    rgbResult = rgb,
                    lpCustColors = custom,
                    Flags = CC_RGBINIT | CC_FULLOPEN,
                };
                return ChooseColor(ref cc) ? cc.rgbResult : null;
            }
            finally { Marshal.FreeHGlobal(custom); }
        }

        /// <summary>The system font dialog starting at Segoe UI 10 pt: (face, points) or null when canceled.</summary>
        public static (string Face, double Points)? PickFont(nint owner, uint dpi)
        {
            var lf = new LOGFONT { lfHeight = -(int)Math.Round(10.0 * dpi / 72.0), lfWeight = 400, lfFaceName = "Segoe UI" };
            var plf = Marshal.AllocHGlobal(Marshal.SizeOf<LOGFONT>());
            try
            {
                Marshal.StructureToPtr(lf, plf, false);
                var cf = new CHOOSEFONT
                {
                    lStructSize = Marshal.SizeOf<CHOOSEFONT>(),
                    hwndOwner = owner,
                    lpLogFont = plf,
                    Flags = CF_SCREENFONTS | CF_INITTOLOGFONTSTRUCT,
                };
                if (!ChooseFont(ref cf)) return null;
                var chosen = Marshal.PtrToStructure<LOGFONT>(plf);
                return (chosen.lfFaceName, cf.iPointSize / 10.0);
            }
            finally { Marshal.FreeHGlobal(plf); }
        }
    }
}
