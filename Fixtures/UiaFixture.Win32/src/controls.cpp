// The "controls" scenario: every kind of native Win32 element, one tab page per family, with a
// menu bar, a tool bar and a status bar. Every change of a value logs "changed <id>=<value>".
#include "fixture.h"

#include <cwchar>

namespace
{
enum : int
{
    IdKinds = 600,
    IdMainTools = 601,
    IdStatusBar = 602,
    IdStatusProgress = 603,
    IdTextPage = 610,
    IdChoicesPage,
    IdDatesPage,
    IdListsPage,
    IdGridPage,
    IdPropertiesPage,
    IdScrollPage,
    IdOddPage,
    IdWindowsPage,

    IdMenuNew = 701,
    IdMenuOpen = 702,
    IdRecentA = 703,
    IdRecentB = 704,
    IdMenuExit = 705,
    IdMenuGrid = 706,
    IdZoom50 = 707,
    IdZoom100 = 708,
    IdZoom200 = 709,
    IdContextCopy = 710,
    IdContextReset = 711,
    IdExportCsv = 712,
    IdExportTiff = 713,
    IdRecord10 = 714,
    IdRecord60 = 715,
    IdToolRefresh = 720,
    IdToolPin = 721,
    IdToolExport = 722,
    IdToolRecord = 723,
    IdToolPalette = 724,
    IdToolSearch = 725,
    IdFileMenu = 730,
    IdViewMenu = 731,
    IdMenuRecent = 732,
    IdMenuZoom = 733,

    IdSingleLine = 1001,
    IdMultiLine = 1002,
    IdRichText = 1004,
    IdPassword = 1005,
    IdReadOnly = 1006,
    IdManualLink = 1007,
    IdSerialNumber = 1008,

    IdThreeState = 1101,
    IdUnitGroup = 1102,
    IdUnitCelsius = 1103,
    IdUnitFahrenheit = 1104,
    IdUnitKelvin = 1105,
    IdEditableCombo = 1106,
    IdListCombo = 1107,
    IdSimpleCombo = 1108,
    IdMultiList = 1109,
    IdCheckedList = 1110,
    IdDomainUpDown = 1111,
    IdDecimalUpDown = 1112,
    IdTrackBar = 1113,
    IdProgressBar = 1114,
    IdLogValues = 1115,
    IdDomainSpin = 1121,
    IdDecimalSpin = 1122,

    IdShortDate = 1201,
    IdLongDate = 1202,
    IdTimeOnly = 1203,
    IdCustomDate = 1204,
    IdOptionalDate = 1205,
    IdCalendar = 1206,

    IdDetailsView = 1301,
    IdIconView = 1302,
    IdVirtualView = 1303,
    IdCheckTree = 1304,

    IdGrid = 1401,
    IdGridEditor = 1402,

    IdScrollPanel = 1601,
    IdScrollButtonFirst = 1610,  // scrollButton01 = 1611, ...
    IdFarButton = 1670,

    IdOwnerDrawnList = 1701,
    IdPaintedButtons = 1702,
    IdVirtualButtons = 1703,
    IdIconButton = 1704,
    IdApplyLeft = 1705,
    IdApplyRight = 1706,
    IdDisabledButton = 1707,
    IdHiddenButton = 1708,
    IdMnemonicButton = 1709,

    IdOpenModeless = 1801,
    IdOpenMdi = 1802,
    IdOpenMessageBox = 1803,
    IdOpenColor = 1804,
    IdOpenFont = 1805,
    IdContextTarget = 1806,

    IdToolNote = 1901,
    IdToolClose = 1902,
    IdDocumentText1 = 1911,
    IdDocumentText2 = 1912,
    IdProjectName = 1921,
};

const SYSTEMTIME kStart{2026, 6, 1, 15, 8, 30, 0, 0};

const wchar_t* const kGridColumns[] = {L"Name", L"Enabled", L"Mode", L"Value", L"Action"};

std::wstring ItemText(HWND list, int index, int sub = 0)
{
    wchar_t buf[256]{};
    LVITEMW it{};
    it.iSubItem = sub;
    it.pszText = buf;
    it.cchTextMax = 256;
    SendMessageW(list, LVM_GETITEMTEXTW, static_cast<WPARAM>(index), reinterpret_cast<LPARAM>(&it));
    return buf;
}

std::wstring ListBoxText(HWND list, int index)
{
    const LRESULT len = SendMessageW(list, LB_GETTEXTLEN, static_cast<WPARAM>(index), 0);
    if (len < 0) return L"";
    std::wstring s(static_cast<size_t>(len) + 1, L'\0');
    SendMessageW(list, LB_GETTEXT, static_cast<WPARAM>(index), reinterpret_cast<LPARAM>(s.data()));
    s.resize(wcslen(s.c_str()));
    return s;
}

std::wstring ComboItem(HWND c, LRESULT i)
{
    if (i < 0) return L"";
    const LRESULT n = SendMessageW(c, CB_GETLBTEXTLEN, static_cast<WPARAM>(i), 0);
    std::wstring s(static_cast<size_t>(n > 0 ? n : 0) + 1, L'\0');
    SendMessageW(c, CB_GETLBTEXT, static_cast<WPARAM>(i), reinterpret_cast<LPARAM>(s.data()));
    s.resize(wcslen(s.c_str()));
    return s;
}

std::wstring TreeText(HWND tree, HTREEITEM item)
{
    wchar_t buf[256]{};
    TVITEMW it{TVIF_TEXT};
    it.hItem = item;
    it.pszText = buf;
    it.cchTextMax = 256;
    SendMessageW(tree, TVM_GETITEMW, 0, reinterpret_cast<LPARAM>(&it));
    return buf;
}

HTREEITEM AddNode(HWND tree, HTREEITEM parent, const wchar_t* text)
{
    TVINSERTSTRUCTW ins{};
    ins.hParent = parent;
    ins.hInsertAfter = TVI_LAST;
    ins.item.mask = TVIF_TEXT;
    ins.item.pszText = const_cast<wchar_t*>(text);
    return reinterpret_cast<HTREEITEM>(SendMessageW(tree, TVM_INSERTITEMW, 0, reinterpret_cast<LPARAM>(&ins)));
}

void AddColumn(HWND list, int index, const wchar_t* text, int width)
{
    LVCOLUMNW col{LVCF_TEXT | LVCF_WIDTH | LVCF_SUBITEM};
    col.pszText = const_cast<wchar_t*>(text);
    col.cx = S(width);
    col.iSubItem = index;
    SendMessageW(list, LVM_INSERTCOLUMNW, static_cast<WPARAM>(index), reinterpret_cast<LPARAM>(&col));
}

int AddItem(HWND list, int index, const std::wstring& text, LPARAM param = 0, int group = -1)
{
    LVITEMW it{LVIF_TEXT | LVIF_PARAM};
    it.iItem = index;
    it.pszText = const_cast<wchar_t*>(text.c_str());
    it.lParam = param;
    if (group >= 0)
    {
        it.mask |= LVIF_GROUPID;
        it.iGroupId = group;
    }
    return static_cast<int>(SendMessageW(list, LVM_INSERTITEMW, 0, reinterpret_cast<LPARAM>(&it)));
}

void SetSubItem(HWND list, int item, int sub, const std::wstring& text)
{
    LVITEMW it{};
    it.iSubItem = sub;
    it.pszText = const_cast<wchar_t*>(text.c_str());
    SendMessageW(list, LVM_SETITEMTEXTW, static_cast<WPARAM>(item), reinterpret_cast<LPARAM>(&it));
}

std::wstring DecimalSeparator()
{
    wchar_t b[8]{};
    return GetLocaleInfoEx(LOCALE_NAME_USER_DEFAULT, LOCALE_SDECIMAL, b, 8) > 0 ? std::wstring(b) : std::wstring(L".");
}

/// A value in hundredths, culture-invariant and as short as WinForms prints a decimal: 45, 12.5, 12.34.
std::wstring Invariant(long long hundredths)
{
    const long long whole = hundredths / 100, frac = hundredths % 100;
    if (frac == 0) return Num(whole);
    if (frac % 10 == 0) return Num(whole) + L"." + Num(frac / 10);
    return Num(whole) + L"." + Pad(static_cast<int>(frac), 2);
}

/// What the spin box shows: two decimals with the user's separator (on a German PC: "12,50").
std::wstring Shown(long long hundredths) { return Num(hundredths / 100) + DecimalSeparator() + Pad(static_cast<int>(hundredths % 100), 2); }

/// Parses typed text ("45", "45,5", "45.50") into hundredths; false when it is no number.
bool ParseHundredths(const std::wstring& text, long long& out)
{
    long long whole = 0, frac = 0;
    int fracDigits = 0;
    bool any = false, inFrac = false;
    for (wchar_t c : text)
    {
        if (c == L' ') continue;
        if (c == L',' || c == L'.')
        {
            if (inFrac) return false;
            inFrac = true;
            continue;
        }
        if (c < L'0' || c > L'9') return false;
        any = true;
        if (inFrac)
        {
            if (fracDigits < 2)
            {
                frac = frac * 10 + (c - L'0');
                fracDigits++;
            }
        }
        else whole = whole * 10 + (c - L'0');
    }
    if (!any) return false;
    if (fracDigits == 1) frac *= 10;
    out = whole * 100 + frac;
    return true;
}

struct Controls;
Controls* g_controls;

struct Controls
{
    HWND hwnd = nullptr, tools = nullptr, status = nullptr, progress = nullptr, tabs = nullptr;
    HWND palette = nullptr, search = nullptr;
    HMENU menu = nullptr;
    std::vector<HWND> pages;
    std::vector<std::wstring> titles;
    bool building = true;

    // Text
    HWND single = nullptr, multi = nullptr, rich = nullptr, password = nullptr, serial = nullptr;
    // Choices
    HWND three = nullptr, editable = nullptr, listCombo = nullptr, simple = nullptr, multiList = nullptr, checks = nullptr;
    HWND domain = nullptr, domainSpin = nullptr, dec = nullptr, decSpin = nullptr, track = nullptr;
    int domainIndex = 2;
    long long decValue = 1250;
    int trackValue = 30;
    // Dates
    std::wstring calendarLogged;
    // Lists
    HWND details = nullptr, icons = nullptr, virt = nullptr, tree = nullptr;
    HTREEITEM lazy = nullptr;
    int virtLogged = -1;
    // Grid
    struct GridRow
    {
        std::wstring name;
        bool enabled;
        std::wstring mode;
        std::wstring value;
    };
    HWND grid = nullptr, gridEditor = nullptr;
    std::vector<GridRow> rows;
    int sortColumn = -1;
    bool sortAscending = true;
    int editRow = -1, editColumn = -1;
    // Odd
    HWND owner = nullptr;
    // Windows
    HWND toolWindow = nullptr;

    static constexpr const wchar_t* kDomainItems[3] = {L"High", L"Medium", L"Low"};

    // ------------------------------------------------------------ status, menus, tool bar

    void Status(const std::wstring& text)
    {
        SendMessageW(status, SB_SETTEXTW, 0, reinterpret_cast<LPARAM>(text.c_str()));
        Changed(L"statusText", text);
    }

    void BuildMenu()
    {
        HMENU file = CreatePopupMenu();
        AppendMenuW(file, MF_STRING, IdMenuNew, L"&New");
        AppendMenuW(file, MF_STRING, IdMenuOpen, L"&Open project...");
        HMENU recent = CreatePopupMenu();
        AppendMenuW(recent, MF_STRING, IdRecentA, L"project-a.cfg");
        AppendMenuW(recent, MF_STRING, IdRecentB, L"project-b.cfg");
        AppendMenuW(file, MF_POPUP, reinterpret_cast<UINT_PTR>(recent), L"&Recent");
        AppendMenuW(file, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(file, MF_STRING, IdMenuExit, L"E&xit");
        HMENU view = CreatePopupMenu();
        AppendMenuW(view, MF_STRING, IdMenuGrid, L"Show &grid");
        HMENU zoom = CreatePopupMenu();
        AppendMenuW(zoom, MF_STRING, IdZoom50, L"50 %");
        AppendMenuW(zoom, MF_STRING, IdZoom100, L"100 %");
        AppendMenuW(zoom, MF_STRING, IdZoom200, L"200 %");
        AppendMenuW(view, MF_POPUP, reinterpret_cast<UINT_PTR>(zoom), L"&Zoom");
        menu = CreateMenu();
        AppendMenuW(menu, MF_POPUP, reinterpret_cast<UINT_PTR>(file), L"&File");
        AppendMenuW(menu, MF_POPUP, reinterpret_cast<UINT_PTR>(view), L"&View");
        // The items that open a submenu carry an id as well (wID), so they have one for UIA.
        auto setId = [](HMENU m, UINT pos, UINT id) {
            MENUITEMINFOW mi{sizeof mi, MIIM_ID};
            mi.wID = id;
            SetMenuItemInfoW(m, pos, TRUE, &mi);
        };
        setId(menu, 0, IdFileMenu);
        setId(menu, 1, IdViewMenu);
        setId(file, 2, IdMenuRecent);
        setId(view, 1, IdMenuZoom);
        SetMenu(hwnd, menu);
    }

    static LRESULT CALLBACK ToolbarSubclass(HWND h, UINT m, WPARAM w, LPARAM l, UINT_PTR, DWORD_PTR)
    {
        // The palette and the search box are children of the tool bar: their notifications go to the window.
        if (m == WM_COMMAND && l != 0) return SendMessageW(GetParent(h), m, w, l);
        if (m == WM_NCDESTROY) RemoveWindowSubclass(h, ToolbarSubclass, 1);
        return DefSubclassProc(h, m, w, l);
    }

    void BuildTools()
    {
        tools = CreateWindowExW(0, TOOLBARCLASSNAMEW, L"", WS_CHILD | WS_VISIBLE | TBSTYLE_FLAT | TBSTYLE_LIST | CCS_TOP, 0, 0, 0, 0, hwnd,
                                reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdMainTools)), g_inst, nullptr);
        SendMessageW(tools, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
        SendMessageW(tools, TB_BUTTONSTRUCTSIZE, sizeof(TBBUTTON), 0);
        SendMessageW(tools, TB_SETEXTENDEDSTYLE, 0, TBSTYLE_EX_DRAWDDARROWS | TBSTYLE_EX_MIXEDBUTTONS);
        // Every button has an image beside its text: UIA shows a text-only tool bar button (I_IMAGENONE)
        // as a MenuItem, not a Button (measured).
        SendMessageW(tools, TB_LOADIMAGES, IDB_STD_SMALL_COLOR, reinterpret_cast<LPARAM>(HINST_COMMCTRL));
        const BYTE text = BTNS_AUTOSIZE | BTNS_SHOWTEXT;
        TBBUTTON b[] = {
            {STD_REDOW, IdToolRefresh, TBSTATE_ENABLED, static_cast<BYTE>(BTNS_BUTTON | text), {}, 0, reinterpret_cast<INT_PTR>(L"Refresh")},
            {STD_PROPERTIES, IdToolPin, TBSTATE_ENABLED, static_cast<BYTE>(BTNS_CHECK | text), {}, 0, reinterpret_cast<INT_PTR>(L"Pin")},
            {0, 0, 0, BTNS_SEP, {}, 0, 0},
            {STD_FILESAVE, IdToolExport, TBSTATE_ENABLED, static_cast<BYTE>(BTNS_WHOLEDROPDOWN | text), {}, 0, reinterpret_cast<INT_PTR>(L"Export")},
            {STD_PRINTPRE, IdToolRecord, TBSTATE_ENABLED, static_cast<BYTE>(BTNS_DROPDOWN | text), {}, 0, reinterpret_cast<INT_PTR>(L"Record")},
            {0, 0, 0, BTNS_SEP, {}, 0, 0},
            {S(130), IdToolPalette, 0, BTNS_SEP, {}, 0, 0},  // room for the palette list
            {S(8), 0, 0, BTNS_SEP, {}, 0, 0},
            {S(160), IdToolSearch, 0, BTNS_SEP, {}, 0, 0},  // room for the search box
        };
        SendMessageW(tools, TB_ADDBUTTONSW, ARRAYSIZE(b), reinterpret_cast<LPARAM>(b));
        SendMessageW(tools, TB_AUTOSIZE, 0, 0);
        SetWindowSubclass(tools, ToolbarSubclass, 1, 0);

        RECT r{};
        SendMessageW(tools, TB_GETRECT, IdToolPalette, reinterpret_cast<LPARAM>(&r));
        palette = CreateWindowExW(0, WC_COMBOBOXW, L"", WS_CHILD | WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | CBS_DROPDOWNLIST, r.left, r.top + 1,
                                  r.right - r.left, S(200), tools, reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdToolPalette)), g_inst, nullptr);
        SendMessageW(palette, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
        for (auto* p : {L"Iron", L"Rainbow", L"Gray"}) SendMessageW(palette, CB_ADDSTRING, 0, reinterpret_cast<LPARAM>(p));
        SendMessageW(palette, CB_SETCURSEL, 0, 0);
        SetAccName(palette, L"Palette");
        SendMessageW(tools, TB_GETRECT, IdToolSearch, reinterpret_cast<LPARAM>(&r));
        search = CreateWindowExW(WS_EX_CLIENTEDGE, WC_EDITW, L"", WS_CHILD | WS_VISIBLE | WS_TABSTOP | ES_AUTOHSCROLL, r.left, r.top + 1,
                                 r.right - r.left, S(23), tools, reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdToolSearch)), g_inst, nullptr);
        SendMessageW(search, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
        SetAccName(search, L"Search");
    }

    void DropDown(int command)
    {
        HMENU m = CreatePopupMenu();
        if (command == IdToolExport)
        {
            AppendMenuW(m, MF_STRING, IdExportCsv, L"CSV");
            AppendMenuW(m, MF_STRING, IdExportTiff, L"TIFF");
        }
        else
        {
            AppendMenuW(m, MF_STRING, IdRecord10, L"Record 10 s");
            AppendMenuW(m, MF_STRING, IdRecord60, L"Record 60 s");
        }
        RECT r{};
        SendMessageW(tools, TB_GETRECT, static_cast<WPARAM>(command), reinterpret_cast<LPARAM>(&r));
        MapWindowPoints(tools, nullptr, reinterpret_cast<POINT*>(&r), 2);
        TPMPARAMS tpm{sizeof tpm, r};
        TrackPopupMenuEx(m, TPM_LEFTALIGN | TPM_TOPALIGN | TPM_VERTICAL, r.left, r.bottom, hwnd, &tpm);
        DestroyMenu(m);
    }

    void BuildStatus()
    {
        status = CreateWindowExW(0, STATUSCLASSNAMEW, L"", WS_CHILD | WS_VISIBLE | SBARS_SIZEGRIP, 0, 0, 0, 0, hwnd,
                                 reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdStatusBar)), g_inst, nullptr);
        SendMessageW(status, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
        progress = CreateWindowExW(0, PROGRESS_CLASSW, L"", WS_CHILD | WS_VISIBLE, 0, 0, 0, 0, status,
                                   reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdStatusProgress)), g_inst, nullptr);
        SendMessageW(progress, PBM_SETRANGE32, 0, 100);
        SendMessageW(progress, PBM_SETPOS, 40, 0);
        SendMessageW(status, SB_SETTEXTW, 0, reinterpret_cast<LPARAM>(L"Ready"));
    }

    void Layout()
    {
        RECT rc;
        GetClientRect(hwnd, &rc);
        SendMessageW(tools, TB_AUTOSIZE, 0, 0);
        SendMessageW(status, WM_SIZE, 0, 0);
        RECT rt, rs;
        GetWindowRect(tools, &rt);
        GetWindowRect(status, &rs);
        const int top = rt.bottom - rt.top, bottom = rs.bottom - rs.top;
        const int parts[2] = {std::max(1, static_cast<int>(rc.right) - S(140)), -1};
        SendMessageW(status, SB_SETPARTS, 2, reinterpret_cast<LPARAM>(parts));
        RECT part{};
        SendMessageW(status, SB_GETRECT, 1, reinterpret_cast<LPARAM>(&part));
        SetWindowPos(progress, nullptr, part.left + 2, part.top + 2, std::max(10L, part.right - part.left - S(20)), part.bottom - part.top - 4,
                     SWP_NOZORDER | SWP_NOACTIVATE);
        SetWindowPos(tabs, nullptr, 0, top, rc.right, std::max(10, static_cast<int>(rc.bottom) - top - bottom), SWP_NOZORDER | SWP_NOACTIVATE);
        RECT display;
        GetClientRect(tabs, &display);
        TabCtrl_AdjustRect(tabs, FALSE, &display);
        for (HWND p : pages)
            SetWindowPos(p, nullptr, display.left, display.top, display.right - display.left, display.bottom - display.top,
                         SWP_NOZORDER | SWP_NOACTIVATE);
        if (grid) SetWindowPos(grid, nullptr, S(4), S(4), display.right - display.left - S(8), display.bottom - display.top - S(8), SWP_NOZORDER | SWP_NOACTIVATE);
    }

    // ------------------------------------------------------------ dialogs and windows

    static INT_PTR CALLBACK ProjectProc(HWND h, UINT m, WPARAM w, LPARAM l)
    {
        switch (m)
        {
        case WM_INITDIALOG:
            SetWindowLongPtrW(h, DWLP_USER, l);  // where the name goes on OK
            return FALSE;
        case WM_COMMAND:
            if (LOWORD(w) == IDOK || LOWORD(w) == IDCANCEL)
            {
                if (LOWORD(w) == IDOK)
                    *reinterpret_cast<std::wstring*>(GetWindowLongPtrW(h, DWLP_USER)) = TextOf(GetDlgItem(h, IdProjectName));
                EndModal(h, LOWORD(w));
                return TRUE;
            }
            break;
        case WM_CLOSE:
            EndModal(h, IDCANCEL);
            return TRUE;
        default: break;
        }
        return FALSE;
    }

    void OpenProject()
    {
        std::wstring name;
        HWND d = CreateEmptyDialog(hwnd, WS_POPUP | WS_CAPTION | WS_SYSMENU | DS_MODALFRAME, WS_EX_DLGMODALFRAME, L"Open project", ProjectProc,
                                   reinterpret_cast<LPARAM>(&name));
        PlaceClient(d, 0, 0, 320, 120);
        CenterOver(d, hwnd);
        SetAccName(Make(d, WC_EDITW, L"default.cfg", WS_VISIBLE | WS_TABSTOP | ES_AUTOHSCROLL, 12, 12, 290, 23, IdProjectName, WS_EX_CLIENTEDGE),
                   L"Project name");
        Make(d, WC_BUTTONW, L"OK", WS_VISIBLE | WS_TABSTOP | BS_DEFPUSHBUTTON, 130, 70, 80, 25, IDOK);
        Make(d, WC_BUTTONW, L"Cancel", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 220, 70, 80, 25, IDCANCEL);
        const INT_PTR r = RunModal(hwnd, d);
        Changed(L"openProject", r == IDOK ? name : L"canceled");
    }

    static INT_PTR CALLBACK ToolProc(HWND h, UINT m, WPARAM w, LPARAM)
    {
        switch (m)
        {
        case WM_COMMAND:
            if (LOWORD(w) == IdToolNote && HIWORD(w) == EN_CHANGE)
            {
                Changed(L"toolNote", TextOf(GetDlgItem(h, IdToolNote)));
                return TRUE;
            }
            if ((LOWORD(w) == IdToolClose && HIWORD(w) == BN_CLICKED) || LOWORD(w) == IDCANCEL)
            {
                DestroyWindow(h);
                return TRUE;
            }
            break;
        case WM_CLOSE:
            DestroyWindow(h);
            return TRUE;
        case WM_DESTROY:
            Log(L"tool window closed");
            if (g_controls && g_controls->toolWindow == h) g_controls->toolWindow = nullptr;
            break;
        default: break;
        }
        return FALSE;
    }

    void OpenModeless()
    {
        HWND w = CreateEmptyDialog(hwnd, WS_POPUP | WS_CAPTION | WS_SYSMENU, 0, L"Tool window", ToolProc, 0);
        RECT r;
        GetWindowRect(hwnd, &r);
        PlaceClient(w, 0, 0, 300, 120);
        SetWindowPos(w, nullptr, r.left + S(120), r.top + S(120), 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        // No label (a label "Note" would be a second element named "Note"): the name is set.
        SetAccName(Make(w, WC_EDITW, L"", WS_VISIBLE | WS_TABSTOP | ES_AUTOHSCROLL, 12, 12, 270, 23, IdToolNote, WS_EX_CLIENTEDGE), L"Note");
        Make(w, WC_BUTTONW, L"Close", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 200, 70, 80, 25, IdToolClose);
        toolWindow = w;
        ShowTop(w);
        Log(L"tool window open");
    }

    static LRESULT CALLBACK MdiChildProc(HWND h, UINT m, WPARAM w, LPARAM l)
    {
        switch (m)
        {
        case WM_CREATE:
        {
            const int n = static_cast<int>(reinterpret_cast<MDICREATESTRUCTW*>(reinterpret_cast<CREATESTRUCTW*>(l)->lpCreateParams)->lParam);
            SetWindowLongPtrW(h, GWLP_USERDATA, n);
            const std::wstring text = L"Document " + Num(n);
            HWND box = CreateWindowExW(0, WC_EDITW, text.c_str(), WS_CHILD | WS_VISIBLE | WS_VSCROLL | ES_MULTILINE | ES_AUTOVSCROLL | ES_WANTRETURN,
                                       0, 0, 0, 0, h, reinterpret_cast<HMENU>(static_cast<INT_PTR>(n == 1 ? IdDocumentText1 : IdDocumentText2)),
                                       g_inst, nullptr);
            SendMessageW(box, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
            SetAccName(box, L"Document text");
            break;
        }
        case WM_SIZE:
            if (HWND box = GetWindow(h, GW_CHILD)) MoveWindow(box, 0, 0, LOWORD(l), HIWORD(l), TRUE);
            break;
        case WM_COMMAND:
            if (HIWORD(w) == EN_CHANGE)
            {
                Changed(L"document" + Num(GetWindowLongPtrW(h, GWLP_USERDATA)), TextOf(reinterpret_cast<HWND>(l)));
                return 0;
            }
            break;
        case WM_MDIACTIVATE:
            if (reinterpret_cast<HWND>(l) == h) Changed(L"mdiActive", TextOf(h));
            break;
        default: break;
        }
        return DefMDIChildProcW(h, m, w, l);
    }

    static LRESULT CALLBACK MdiFrameProc(HWND h, UINT m, WPARAM w, LPARAM l)
    {
        HWND client = reinterpret_cast<HWND>(GetWindowLongPtrW(h, GWLP_USERDATA));
        if (m == WM_CREATE)
        {
            CLIENTCREATESTRUCT ccs{nullptr, 0xFF00};
            client = CreateWindowExW(WS_EX_CLIENTEDGE, L"MDICLIENT", nullptr, WS_CHILD | WS_CLIPCHILDREN | WS_VISIBLE | WS_VSCROLL | WS_HSCROLL, 0, 0, 0,
                                     0, h, nullptr, g_inst, &ccs);
            SetWindowLongPtrW(h, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(client));
            return 0;
        }
        return DefFrameProcW(h, client, m, w, l);
    }

    void OpenMdi()
    {
        static bool registered = false;
        if (!registered)
        {
            WNDCLASSEXW wc{sizeof wc};
            wc.lpfnWndProc = MdiFrameProc;
            wc.hInstance = g_inst;
            wc.hCursor = LoadCursorW(nullptr, IDC_ARROW);
            wc.hbrBackground = reinterpret_cast<HBRUSH>(COLOR_APPWORKSPACE + 1);
            wc.lpszClassName = L"UiaFixtureMdiFrame";
            RegisterClassExW(&wc);
            wc.lpfnWndProc = MdiChildProc;
            wc.hbrBackground = reinterpret_cast<HBRUSH>(COLOR_WINDOW + 1);
            wc.lpszClassName = L"UiaFixtureMdiChild";
            RegisterClassExW(&wc);
            registered = true;
        }
        HWND frame = CreateWindowExW(0, L"UiaFixtureMdiFrame", L"Documents", WS_OVERLAPPEDWINDOW | WS_CLIPCHILDREN, 0, 0, 100, 100, hwnd, nullptr,
                                     g_inst, nullptr);
        RECT r;
        GetWindowRect(hwnd, &r);
        PlaceClient(frame, 0, 0, 600, 400);
        SetWindowPos(frame, nullptr, r.left + S(80), r.top + S(80), 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        HWND client = reinterpret_cast<HWND>(GetWindowLongPtrW(frame, GWLP_USERDATA));
        for (int i = 1; i <= 2; i++)
        {
            const std::wstring title = L"Document " + Num(i);
            MDICREATESTRUCTW mcs{L"UiaFixtureMdiChild", title.c_str(), g_inst, S(10 + (i - 1) * 280), S(10), S(270), S(150), WS_VISIBLE, i};
            SendMessageW(client, WM_MDICREATE, 0, reinterpret_cast<LPARAM>(&mcs));
        }
        ShowTop(frame);
        Log(L"mdi open");
    }

    void AskQuestion()
    {
        const int r = MessageBoxW(hwnd, L"Discard the changes?", L"UIA Fixture", MB_YESNO | MB_ICONQUESTION);
        Changed(L"messageBox", r == IDYES ? L"Yes" : L"No");
    }

    void ChooseColorDialog()
    {
        static COLORREF custom[16];
        CHOOSECOLORW cc{sizeof cc};
        cc.hwndOwner = hwnd;
        cc.rgbResult = RGB(255, 0, 0);
        cc.lpCustColors = custom;
        cc.Flags = CC_FULLOPEN | CC_RGBINIT;
        if (ChooseColorW(&cc))
        {
            wchar_t b[16];
            swprintf_s(b, L"#%02X%02X%02X", GetRValue(cc.rgbResult), GetGValue(cc.rgbResult), GetBValue(cc.rgbResult));
            Changed(L"color", b);
        }
        else Changed(L"color", L"canceled");
    }

    void ChooseFontDialog()
    {
        LOGFONTW lf{};
        HDC dc = GetDC(hwnd);
        lf.lfHeight = -MulDiv(10, GetDeviceCaps(dc, LOGPIXELSY), 72);
        ReleaseDC(hwnd, dc);
        lf.lfWeight = FW_NORMAL;
        wcscpy_s(lf.lfFaceName, L"Segoe UI");
        CHOOSEFONTW cf{sizeof cf};
        cf.hwndOwner = hwnd;
        cf.lpLogFont = &lf;
        cf.Flags = CF_INITTOLOGFONTSTRUCT | CF_SCREENFONTS;
        if (ChooseFontW(&cf))
        {
            const int tenths = cf.iPointSize;
            const std::wstring size = tenths % 10 == 0 ? Num(tenths / 10) : Num(tenths / 10) + L"." + Num(tenths % 10);
            Changed(L"font", std::wstring(lf.lfFaceName) + L" " + size);
        }
        else Changed(L"font", L"canceled");
    }

    // ------------------------------------------------------------ pages

    HWND Page(const wchar_t* title, int id)
    {
        HWND p = CreateEmptyDialog(tabs, WS_CHILD | DS_CONTROL, WS_EX_CONTROLPARENT, title, PageProc, reinterpret_cast<LPARAM>(this), kPageClass);
        SetAccName(p, title);
        SetWindowLongPtrW(p, GWLP_ID, id);
        TCITEMW item{TCIF_TEXT};
        item.pszText = const_cast<wchar_t*>(title);
        SendMessageW(tabs, TCM_INSERTITEMW, pages.size(), reinterpret_cast<LPARAM>(&item));
        pages.push_back(p);
        titles.emplace_back(title);
        return p;
    }

    /// A label and a control in one row (the label first, so Win32 names the control after it).
    static void Row(HWND page, int& top, const wchar_t* label, HWND c, int width, int height = 0)
    {
        MakeLabel(page, label, 12, top + 4, 150);
        // The control was made before its label; put it right after the label in z-order (= tab order).
        HWND labelWnd = GetWindow(page, GW_CHILD);
        while (labelWnd && GetWindow(labelWnd, GW_HWNDNEXT)) labelWnd = GetWindow(labelWnd, GW_HWNDNEXT);
        SetWindowPos(c, labelWnd, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        RECT r;
        GetWindowRect(c, &r);
        const int h = height > 0 ? S(height) : r.bottom - r.top;
        SetWindowPos(c, nullptr, S(170), S(top), S(width), h, SWP_NOZORDER | SWP_NOACTIVATE);
        top += std::max(MulDiv(h, 96, static_cast<int>(GetDpiForWindow(page))), 24) + 8;
    }

    void TextPage()
    {
        HWND p = Page(L"Text", IdTextPage);
        int top = 12;
        single = Make(p, WC_EDITW, L"Model A", WS_VISIBLE | WS_TABSTOP | ES_AUTOHSCROLL, 0, 0, 10, 23, IdSingleLine, WS_EX_CLIENTEDGE);
        Row(p, top, L"Single line", single, 260);
        multi = Make(p, WC_EDITW, L"line 1\r\nline 2\r\nline 3", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | ES_MULTILINE | ES_AUTOVSCROLL | ES_WANTRETURN, 0,
                     0, 10, 60, IdMultiLine, WS_EX_CLIENTEDGE);
        Row(p, top, L"Multi line", multi, 260, 60);
        // No masked text box in Win32 (gaps.json): the row is left out.
        rich = Make(p, MSFTEDIT_CLASS, L"Plain and bold text.", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | ES_MULTILINE | ES_AUTOVSCROLL | ES_WANTRETURN, 0, 0,
                    10, 60, IdRichText, WS_EX_CLIENTEDGE);
        CHARFORMAT2W cf{};
        cf.cbSize = sizeof cf;
        cf.dwMask = CFM_BOLD;
        cf.dwEffects = CFE_BOLD;
        SendMessageW(rich, EM_SETSEL, 10, 14);
        SendMessageW(rich, EM_SETCHARFORMAT, SCF_SELECTION, reinterpret_cast<LPARAM>(&cf));
        SendMessageW(rich, EM_SETSEL, 0, 0);
        SendMessageW(rich, EM_SETEVENTMASK, 0, ENM_CHANGE);
        Row(p, top, L"Rich text", rich, 260, 60);
        password = Make(p, WC_EDITW, L"secret", WS_VISIBLE | WS_TABSTOP | ES_PASSWORD | ES_AUTOHSCROLL, 0, 0, 10, 23, IdPassword, WS_EX_CLIENTEDGE);
        Row(p, top, L"Password", password, 160);
        HWND ro = Make(p, WC_EDITW, L"fixed value", WS_VISIBLE | WS_TABSTOP | ES_READONLY | ES_AUTOHSCROLL, 0, 0, 10, 23, IdReadOnly, WS_EX_CLIENTEDGE);
        Row(p, top, L"Read only", ro, 160);
        HWND link = Make(p, WC_LINK, L"<a>Open the manual</a>", WS_VISIBLE | WS_TABSTOP, 0, 0, 10, 20, IdManualLink);
        Row(p, top, L"Link", link, 160);
        SetAccName(link, L"Link");  // UIA names a SysLink after its text, like the link inside it: the row names it
        // No name of its own: UIA takes it from the label before it, the Win32 way.
        MakeLabel(p, L"&Serial number:", 12, top + 4, 150);
        serial = Make(p, WC_EDITW, L"", WS_VISIBLE | WS_TABSTOP | ES_AUTOHSCROLL, 170, top, 160, 23, IdSerialNumber, WS_EX_CLIENTEDGE);
    }

    void ChoicesPage()
    {
        HWND p = Page(L"Choices", IdChoicesPage);
        int top = 12;
        three = Make(p, WC_BUTTONW, L"Use reference", WS_VISIBLE | WS_TABSTOP | BS_AUTO3STATE, 0, 0, 10, 24, IdThreeState);
        Row(p, top, L"Three-state", three, 260);
        SetAccName(three, L"Three-state");

        MakeLabel(p, L"Unit", 12, top + 4, 150);
        Make(p, WC_BUTTONW, L"Unit", WS_VISIBLE | BS_GROUPBOX, 170, top, 300, 52, IdUnitGroup);
        const wchar_t* const units[] = {L"Celsius", L"Fahrenheit", L"Kelvin"};
        for (int i = 0; i < 3; i++)
        {
            HWND rb = Make(p, WC_BUTTONW, units[i], WS_VISIBLE | BS_AUTORADIOBUTTON | (i == 0 ? WS_GROUP | WS_TABSTOP : 0), 180 + i * 95, top + 20, 90, 24,
                           IdUnitCelsius + i);
            if (i == 0) Button_SetCheck(rb, BST_CHECKED);
        }
        top += 52 + 8;

        editable = Make(p, WC_COMBOBOXW, L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | CBS_DROPDOWN | CBS_AUTOHSCROLL, 0, 0, 10, 200, IdEditableCombo);
        for (auto* s : {L"Model A", L"Model B", L"Model C"}) SendMessageW(editable, CB_ADDSTRING, 0, reinterpret_cast<LPARAM>(s));
        SetWindowTextW(editable, L"Model A");
        Row(p, top, L"Editable combo", editable, 200, 200);
        top -= 200 - 24;

        listCombo = Make(p, WC_COMBOBOXW, L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | CBS_DROPDOWNLIST, 0, 0, 10, 200, IdListCombo);
        for (auto* s : {L"Low", L"Medium", L"High"}) SendMessageW(listCombo, CB_ADDSTRING, 0, reinterpret_cast<LPARAM>(s));
        SendMessageW(listCombo, CB_SETCURSEL, 1, 0);
        Row(p, top, L"List combo", listCombo, 200, 200);
        top -= 200 - 24;

        simple = Make(p, WC_COMBOBOXW, L"", WS_VISIBLE | WS_TABSTOP | CBS_SIMPLE | CBS_NOINTEGRALHEIGHT, 0, 0, 10, 80, IdSimpleCombo);
        for (auto* s : {L"Alpha", L"Beta", L"Gamma"}) SendMessageW(simple, CB_ADDSTRING, 0, reinterpret_cast<LPARAM>(s));
        Row(p, top, L"Simple combo", simple, 200, 80);

        multiList = Make(p, WC_LISTBOXW, L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | LBS_NOTIFY | LBS_EXTENDEDSEL | LBS_NOINTEGRALHEIGHT, 0, 0, 10, 90,
                         IdMultiList, WS_EX_CLIENTEDGE);
        for (int i = 1; i <= 8; i++)
        {
            const std::wstring t = L"Channel " + Num(i);
            SendMessageW(multiList, LB_ADDSTRING, 0, reinterpret_cast<LPARAM>(t.c_str()));
        }
        Row(p, top, L"Multi-select list", multiList, 200, 90);

        // Win32 has no checked list box: a list view with check boxes is the native one. List mode, not
        // report: in report mode UIA shows each row's first cell as a child named like the row.
        checks = Make(p, WC_LISTVIEWW, L"", WS_VISIBLE | WS_TABSTOP | LVS_LIST | LVS_SINGLESEL | LVS_SHOWSELALWAYS, 0, 0, 10, 90, IdCheckedList,
                      WS_EX_CLIENTEDGE);
        ListView_SetExtendedListViewStyle(checks, LVS_EX_CHECKBOXES);
        for (int i = 1; i <= 5; i++) AddItem(checks, i - 1, L"Alarm " + Num(i));
        Row(p, top, L"Checked list", checks, 200, 90);

        // Win32 has no domain up-down: an edit with an up-down whose positions are the words.
        domain = Make(p, WC_EDITW, L"Low", WS_VISIBLE | WS_TABSTOP | ES_AUTOHSCROLL, 0, 0, 10, 23, IdDomainUpDown, WS_EX_CLIENTEDGE);
        Row(p, top, L"Domain up-down", domain, 120);
        domainSpin = Make(p, UPDOWN_CLASSW, L"", WS_VISIBLE | UDS_ALIGNRIGHT | UDS_ARROWKEYS | UDS_HOTTRACK, 0, 0, 0, 0, IdDomainSpin);
        SendMessageW(domainSpin, UDM_SETBUDDY, reinterpret_cast<WPARAM>(domain), 0);
        SendMessageW(domainSpin, UDM_SETRANGE32, static_cast<WPARAM>(-1000), 1000);  // room both ways: the words are the app's
        SendMessageW(domainSpin, UDM_SETPOS32, 0, 0);

        // Nor a decimal one: an edit with an up-down that steps by 1, two decimals shown.
        dec = Make(p, WC_EDITW, Shown(decValue).c_str(), WS_VISIBLE | WS_TABSTOP | ES_AUTOHSCROLL, 0, 0, 10, 23, IdDecimalUpDown, WS_EX_CLIENTEDGE);
        Row(p, top, L"Decimal up-down", dec, 120);
        decSpin = Make(p, UPDOWN_CLASSW, L"", WS_VISIBLE | UDS_ALIGNRIGHT | UDS_ARROWKEYS | UDS_HOTTRACK, 0, 0, 0, 0, IdDecimalSpin);
        SendMessageW(decSpin, UDM_SETBUDDY, reinterpret_cast<WPARAM>(dec), 0);
        SendMessageW(decSpin, UDM_SETRANGE32, static_cast<WPARAM>(-1000), 1000);
        SendMessageW(decSpin, UDM_SETPOS32, 0, 0);

        track = Make(p, TRACKBAR_CLASSW, L"", WS_VISIBLE | WS_TABSTOP | TBS_AUTOTICKS | TBS_HORZ, 0, 0, 10, 32, IdTrackBar);
        SendMessageW(track, TBM_SETRANGEMIN, FALSE, 0);
        SendMessageW(track, TBM_SETRANGEMAX, FALSE, 100);
        SendMessageW(track, TBM_SETTICFREQ, 10, 0);
        SendMessageW(track, TBM_SETPOS, TRUE, 30);
        Row(p, top, L"Track bar", track, 260, 32);

        HWND prog = Make(p, PROGRESS_CLASSW, L"", WS_VISIBLE, 0, 0, 10, 20, IdProgressBar);
        SendMessageW(prog, PBM_SETRANGE32, 0, 100);
        SendMessageW(prog, PBM_SETPOS, 65, 0);
        Row(p, top, L"Progress", prog, 260, 20);

        HWND log = Make(p, WC_BUTTONW, L"Log values", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 0, 0, 10, 25, IdLogValues);
        Row(p, top, L"Check", log, 120);
    }

    HWND Picker(HWND p, int id, DWORD style, const wchar_t* format = nullptr)
    {
        HWND d = Make(p, DATETIMEPICK_CLASSW, L"", WS_VISIBLE | WS_TABSTOP | style, 0, 0, 10, 23, id);
        if (format) SendMessageW(d, DTM_SETFORMATW, 0, reinterpret_cast<LPARAM>(format));
        SendMessageW(d, DTM_SETSYSTEMTIME, GDT_VALID, reinterpret_cast<LPARAM>(&kStart));
        return d;
    }

    void DatesPage()
    {
        HWND p = Page(L"Dates", IdDatesPage);
        int top = 12;
        Row(p, top, L"Short date", Picker(p, IdShortDate, DTS_SHORTDATEFORMAT), 160);
        Row(p, top, L"Long date", Picker(p, IdLongDate, DTS_LONGDATEFORMAT), 260);
        Row(p, top, L"Time only", Picker(p, IdTimeOnly, DTS_TIMEFORMAT), 120);
        Row(p, top, L"Custom", Picker(p, IdCustomDate, DTS_SHORTDATEFORMAT, L"dd'.'MM'.'yyyy HH':'mm"), 160);
        HWND optional = Picker(p, IdOptionalDate, DTS_SHORTDATEFORMAT | DTS_SHOWNONE);
        SendMessageW(optional, DTM_SETSYSTEMTIME, GDT_NONE, 0);
        Row(p, top, L"Optional date", optional, 160);
        MakeLabel(p, L"Calendar", 12, top + 4, 150);
        HWND cal = Make(p, MONTHCAL_CLASSW, L"", WS_VISIBLE | WS_TABSTOP, 170, top, 250, 200, IdCalendar);
        SetAccName(cal, L"Calendar");  // UIA names a month calendar "Calendar control" (localized), not after its label
        RECT need{};
        SendMessageW(cal, MCM_GETMINREQRECT, 0, reinterpret_cast<LPARAM>(&need));
        SetWindowPos(cal, nullptr, 0, 0, need.right - need.left, need.bottom - need.top, SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
        SendMessageW(cal, MCM_SETCURSEL, 0, reinterpret_cast<LPARAM>(&kStart));
        calendarLogged = FormatDate(kStart);
    }

    void ListsPage()
    {
        HWND p = Page(L"Lists", IdListsPage);
        details = Make(p, WC_LISTVIEWW, L"", WS_VISIBLE | WS_TABSTOP | LVS_REPORT | LVS_SHOWSELALWAYS, 12, 12, 520, 260, IdDetailsView, WS_EX_CLIENTEDGE);
        SetAccName(details, L"Cameras");
        ListView_SetExtendedListViewStyle(details, LVS_EX_CHECKBOXES | LVS_EX_FULLROWSELECT | LVS_EX_DOUBLEBUFFER);
        AddColumn(details, 0, L"Serial", 120);
        AddColumn(details, 1, L"Model", 120);
        AddColumn(details, 2, L"Status", 120);
        SendMessageW(details, LVM_ENABLEGROUPVIEW, TRUE, 0);
        const wchar_t* const groups[] = {L"USB", L"Ethernet"};
        for (int g = 0; g < 2; g++)
        {
            LVGROUP grp{sizeof grp, LVGF_HEADER | LVGF_GROUPID};
            grp.pszHeader = const_cast<wchar_t*>(groups[g]);
            grp.iGroupId = g + 1;
            SendMessageW(details, LVM_INSERTGROUP, static_cast<WPARAM>(-1), reinterpret_cast<LPARAM>(&grp));
        }
        for (int i = 1; i <= 200; i++)
        {
            const int at = AddItem(details, i - 1, L"Camera " + Pad(i, 3), i, i % 4 == 0 ? 2 : 1);
            SetSubItem(details, at, 1, i % 3 == 0 ? L"Model B" : L"Model A");
            SetSubItem(details, at, 2, i % 2 == 0 ? L"connected" : L"offline");
        }

        icons = Make(p, WC_LISTVIEWW, L"", WS_VISIBLE | WS_TABSTOP | LVS_ICON | LVS_SINGLESEL | LVS_SHOWSELALWAYS | LVS_AUTOARRANGE, 545, 12, 520, 260,
                     IdIconView, WS_EX_CLIENTEDGE);
        SetAccName(icons, L"Icons");
        HIMAGELIST il = ImageList_Create(GetSystemMetrics(SM_CXICON), GetSystemMetrics(SM_CYICON), ILC_COLOR32 | ILC_MASK, 1, 1);
        ImageList_AddIcon(il, LoadIconW(nullptr, IDI_INFORMATION));
        SendMessageW(icons, LVM_SETIMAGELIST, LVSIL_NORMAL, reinterpret_cast<LPARAM>(il));
        for (int i = 1; i <= 30; i++)
        {
            LVITEMW it{LVIF_TEXT | LVIF_IMAGE};
            it.iItem = i - 1;
            const std::wstring t = L"Icon " + Pad(i, 2);
            it.pszText = const_cast<wchar_t*>(t.c_str());
            it.iImage = 0;
            SendMessageW(icons, LVM_INSERTITEMW, 0, reinterpret_cast<LPARAM>(&it));
        }

        virt = Make(p, WC_LISTVIEWW, L"", WS_VISIBLE | WS_TABSTOP | LVS_REPORT | LVS_OWNERDATA | LVS_SINGLESEL | LVS_SHOWSELALWAYS, 12, 285, 520, 300,
                    IdVirtualView, WS_EX_CLIENTEDGE);
        SetAccName(virt, L"Virtual rows");
        ListView_SetExtendedListViewStyle(virt, LVS_EX_FULLROWSELECT | LVS_EX_DOUBLEBUFFER);
        AddColumn(virt, 0, L"Row", 160);
        AddColumn(virt, 1, L"Value", 120);
        SendMessageW(virt, LVM_SETITEMCOUNT, 100000, LVSICF_NOINVALIDATEALL);

        tree = Make(p, WC_TREEVIEWW, L"", WS_VISIBLE | WS_TABSTOP | TVS_HASBUTTONS | TVS_HASLINES | TVS_LINESATROOT | TVS_SHOWSELALWAYS, 545, 285, 520, 300,
                    IdCheckTree, WS_EX_CLIENTEDGE);
        // TVS_CHECKBOXES after creation, as the documentation asks.
        SetWindowLongPtrW(tree, GWL_STYLE, GetWindowLongPtrW(tree, GWL_STYLE) | TVS_CHECKBOXES);
        SetAccName(tree, L"Channels");
        HTREEITEM sensors = AddNode(tree, TVI_ROOT, L"Sensors");
        AddNode(tree, sensors, L"Sensor A");
        AddNode(tree, sensors, L"Sensor B");
        lazy = AddNode(tree, TVI_ROOT, L"Lazy group");
        AddNode(tree, lazy, L"(loading)");
        HTREEITEM chain = AddNode(tree, TVI_ROOT, L"Level 1");
        for (int d = 2; d <= 5; d++) chain = AddNode(tree, chain, (L"Level " + Num(d)).c_str());
    }

    void FillGrid()
    {
        SendMessageW(grid, WM_SETREDRAW, FALSE, 0);
        SendMessageW(grid, LVM_DELETEALLITEMS, 0, 0);
        for (size_t i = 0; i < rows.size(); i++)
        {
            const auto& r = rows[i];
            const int at = AddItem(grid, static_cast<int>(i), r.name, static_cast<LPARAM>(i));
            SetSubItem(grid, at, 1, r.enabled ? L"True" : L"False");
            SetSubItem(grid, at, 2, r.mode);
            SetSubItem(grid, at, 3, r.value);
            SetSubItem(grid, at, 4, L"Run");
        }
        SendMessageW(grid, WM_SETREDRAW, TRUE, 0);
    }

    void GridPage()
    {
        HWND p = Page(L"Grid", IdGridPage);
        // Win32 has no data grid: a report list view is the native table. Its cells are edited in place:
        // a click toggles Enabled and runs Action, a double click edits Name and Value or picks a Mode.
        grid = Make(p, WC_LISTVIEWW, L"", WS_VISIBLE | WS_TABSTOP | LVS_REPORT | LVS_SINGLESEL | LVS_SHOWSELALWAYS, 0, 0, 100, 100, IdGrid, WS_EX_CLIENTEDGE);
        SetAccName(grid, L"Items");
        ListView_SetExtendedListViewStyle(grid, LVS_EX_FULLROWSELECT | LVS_EX_GRIDLINES | LVS_EX_DOUBLEBUFFER);
        const int widths[] = {120, 80, 100, 100, 80};
        for (int c = 0; c < 5; c++) AddColumn(grid, c, kGridColumns[c], widths[c]);
        for (int i = 1; i <= 500; i++) rows.push_back({L"Item " + Pad(i, 3), i % 2 == 0, L"Auto", Num(i * 10)});
        FillGrid();
    }

    int GridIndexOf(int item)
    {
        LVITEMW it{LVIF_PARAM};
        it.iItem = item;
        SendMessageW(grid, LVM_GETITEMW, 0, reinterpret_cast<LPARAM>(&it));
        return static_cast<int>(it.lParam);
    }

    void GridSet(int item, int column, const std::wstring& value)
    {
        auto& r = rows[static_cast<size_t>(GridIndexOf(item))];
        switch (column)
        {
        case 0: r.name = value; break;
        case 1: r.enabled = value == L"True"; break;
        case 2: r.mode = value; break;
        case 3: r.value = value; break;
        default: return;
        }
        SetSubItem(grid, item, column, value);
        Changed(L"grid[" + r.name + L"," + kGridColumns[column] + L"]", value);
    }

    void CloseGridEditor(bool commit)
    {
        if (!gridEditor) return;
        HWND e = gridEditor;
        gridEditor = nullptr;
        if (commit && editRow >= 0)
        {
            wchar_t cls[16]{};
            GetClassNameW(e, cls, 16);
            const std::wstring v = _wcsicmp(cls, WC_COMBOBOXW) == 0 ? ComboItem(e, SendMessageW(e, CB_GETCURSEL, 0, 0)) : TextOf(e);
            if (!v.empty() && v != ItemText(grid, editRow, editColumn)) GridSet(editRow, editColumn, v);
        }
        DestroyWindow(e);
        editRow = editColumn = -1;
    }

    static LRESULT CALLBACK EditorSubclass(HWND h, UINT m, WPARAM w, LPARAM l, UINT_PTR, DWORD_PTR)
    {
        if (m == WM_GETDLGCODE) return DLGC_WANTALLKEYS;
        if (m == WM_KEYDOWN && (w == VK_RETURN || w == VK_ESCAPE))
        {
            g_controls->CloseGridEditor(w == VK_RETURN);
            return 0;
        }
        if (m == WM_KILLFOCUS)
        {
            HWND to = reinterpret_cast<HWND>(w);
            if (!to || GetParent(to) != h) PostMessageW(GetParent(h), WM_APP + 7, 0, 0);  // commit once focus has gone
        }
        if (m == WM_NCDESTROY) RemoveWindowSubclass(h, EditorSubclass, 1);
        return DefSubclassProc(h, m, w, l);
    }

    void OpenGridEditor(int item, int column)
    {
        CloseGridEditor(true);
        RECT r{};
        r.top = column;
        r.left = LVIR_LABEL;
        if (!SendMessageW(grid, LVM_GETSUBITEMRECT, static_cast<WPARAM>(item), reinterpret_cast<LPARAM>(&r))) return;
        if (column == 0) r.right = r.left + S(120);
        MapWindowPoints(grid, GetParent(grid), reinterpret_cast<POINT*>(&r), 2);
        HWND page = GetParent(grid);
        if (column == 2)
        {
            gridEditor = CreateWindowExW(0, WC_COMBOBOXW, L"", WS_CHILD | WS_VISIBLE | WS_VSCROLL | CBS_DROPDOWNLIST, r.left, r.top - 2, r.right - r.left,
                                         S(120), page, reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdGridEditor)), g_inst, nullptr);
            for (auto* s : {L"Auto", L"Manual", L"Off"}) SendMessageW(gridEditor, CB_ADDSTRING, 0, reinterpret_cast<LPARAM>(s));
            SendMessageW(gridEditor, CB_SELECTSTRING, static_cast<WPARAM>(-1), reinterpret_cast<LPARAM>(ItemText(grid, item, 2).c_str()));
        }
        else
        {
            gridEditor = CreateWindowExW(0, WC_EDITW, ItemText(grid, item, column).c_str(), WS_CHILD | WS_VISIBLE | WS_BORDER | ES_AUTOHSCROLL, r.left,
                                         r.top, r.right - r.left, r.bottom - r.top, page, reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdGridEditor)),
                                         g_inst, nullptr);
            SendMessageW(gridEditor, EM_SETSEL, 0, -1);
        }
        SendMessageW(gridEditor, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
        SetAccName(gridEditor, std::wstring(kGridColumns[column]) + L" editor");
        SetWindowPos(gridEditor, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        SetWindowSubclass(gridEditor, EditorSubclass, 1, 0);
        editRow = item;
        editColumn = column;
        SetFocus(gridEditor);
    }

    void SortGrid(int column)
    {
        CloseGridEditor(true);
        sortAscending = column == sortColumn ? !sortAscending : true;
        sortColumn = column;
        SendMessageW(grid, LVM_SORTITEMS, reinterpret_cast<WPARAM>(this), reinterpret_cast<LPARAM>(&Compare));
        Changed(L"grid.sort", std::wstring(kGridColumns[column]) + (sortAscending ? L" Ascending" : L" Descending"));
    }

    static int CALLBACK Compare(LPARAM a, LPARAM b, LPARAM self)
    {
        auto* c = reinterpret_cast<Controls*>(self);
        const auto& x = c->rows[static_cast<size_t>(a)];
        const auto& y = c->rows[static_cast<size_t>(b)];
        auto key = [c](const GridRow& r) -> std::wstring {
            switch (c->sortColumn)
            {
            case 0: return r.name;
            case 1: return r.enabled ? L"True" : L"False";
            case 2: return r.mode;
            case 3: return r.value;
            default: return L"Run";
            }
        };
        const int cmp = CompareStringEx(LOCALE_NAME_USER_DEFAULT, 0, key(x).c_str(), -1, key(y).c_str(), -1, nullptr, nullptr, 0) - CSTR_EQUAL;
        return c->sortAscending ? cmp : -cmp;
    }

    void PropertiesPage()
    {
        HWND p = Page(L"Properties", IdPropertiesPage);
        MakeLabel(p, L"Win32 has no property grid.", 12, 16, 400);
    }

    void ScrollPage()
    {
        HWND p = Page(L"Scrolling", IdScrollPage);
        HWND panel = MakeScrollPanel(p, 12, 12, 420, 220, IdScrollPanel);
        SetAccName(panel, L"Scrolling panel");
        for (int i = 1; i <= 59; i++)
        {
            const std::wstring t = L"Button " + Pad(i, 2);
            Make(panel, WC_BUTTONW, t.c_str(), WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 8, 8 + (i - 1) * 32, 160, 25, IdScrollButtonFirst + i);
        }
        Make(panel, WC_BUTTONW, L"Far button", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 8, 8 + 59 * 32, 160, 25, IdFarButton);
        SetScrollContent(panel, 8 + 59 * 32 + 25 + 8);
        OnPanelScroll(panel, [](int pos) { Changed(L"scrollPanel", Num(pos)); });
    }

    void OddPage()
    {
        HWND p = Page(L"Odd", IdOddPage);
        int top = 12;
        owner = Make(p, WC_LISTBOXW, L"", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL | LBS_NOTIFY | LBS_OWNERDRAWFIXED | LBS_HASSTRINGS | LBS_NOINTEGRALHEIGHT, 0,
                     0, 10, 70, IdOwnerDrawnList, WS_EX_CLIENTEDGE);
        for (auto* s : {L"Red", L"Green", L"Blue"}) SendMessageW(owner, LB_ADDSTRING, 0, reinterpret_cast<LPARAM>(s));
        Row(p, top, L"Owner-drawn list", owner, 160, 70);

        HWND painted = CreateHandled(kPaneClass, 0, L"", WS_CHILD | WS_VISIBLE, 0, 0, 10, 10, p, reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdPaintedButtons)),
                                     [](HWND h, UINT m, WPARAM, LPARAM l, bool& handled) -> LRESULT {
                                         static const wchar_t* const labels[3] = {L"One", L"Two", L"Three"};
                                         if (m == WM_PAINT)
                                         {
                                             handled = true;
                                             PaintThirds(h, labels);
                                         }
                                         else if (m == WM_LBUTTONUP)
                                         {
                                             RECT rc;
                                             GetClientRect(h, &rc);
                                             const int third = std::max(1L, rc.right / 3);
                                             const int i = std::min(2, GET_X_LPARAM(l) / third);
                                             Log(std::wstring(L"painted ") + labels[i]);
                                             handled = true;
                                         }
                                         return 0;
                                     });
        Row(p, top, L"Painted buttons", painted, 300, 32);

        HWND virtualButtons = MakeVirtualButtons(p, 0, 0, 10, 10, IdVirtualButtons, L"Virtual buttons");
        Row(p, top, L"Virtual buttons", virtualButtons, 300, 32);

        MakeLabel(p, L"Icon-only button", 12, top + 4, 150);
        HWND icon = Make(p, WC_BUTTONW, L"", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON | BS_ICON, 170, top, 40, 32, IdIconButton);
        SendMessageW(icon, BM_SETIMAGE, IMAGE_ICON,
                     reinterpret_cast<LPARAM>(LoadImageW(nullptr, IDI_INFORMATION, IMAGE_ICON, S(16), S(16), LR_SHARED)));
        top += 40;

        Row(p, top, L"Duplicate (left)", Make(p, WC_BUTTONW, L"Apply", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 0, 0, 10, 25, IdApplyLeft), 100);
        Row(p, top, L"Duplicate (right)", Make(p, WC_BUTTONW, L"Apply", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 0, 0, 10, 25, IdApplyRight), 100);
        Row(p, top, L"Disabled", Make(p, WC_BUTTONW, L"Disabled action", WS_VISIBLE | WS_DISABLED | BS_PUSHBUTTON, 0, 0, 10, 25, IdDisabledButton), 160);
        Row(p, top, L"Hidden", Make(p, WC_BUTTONW, L"Hidden action", BS_PUSHBUTTON, 0, 0, 10, 25, IdHiddenButton), 160);
        Row(p, top, L"Mnemonic", Make(p, WC_BUTTONW, L"&Save settings", WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 0, 0, 10, 25, IdMnemonicButton), 160);
    }

    void WindowsPage()
    {
        HWND p = Page(L"Windows", IdWindowsPage);
        int top = 12;
        struct Opener
        {
            const wchar_t* label;
            const wchar_t* text;
            int id;
        };
        const Opener openers[] = {
            {L"Modeless", L"Open tool window", IdOpenModeless}, {L"MDI", L"Open documents", IdOpenMdi},
            {L"Message box", L"Ask a question", IdOpenMessageBox}, {L"Color dialog", L"Choose color", IdOpenColor},
            {L"Font dialog", L"Choose font", IdOpenFont},
        };
        for (const auto& o : openers)
        {
            HWND b = Make(p, WC_BUTTONW, o.text, WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON, 0, 0, 10, 25, o.id);
            Row(p, top, o.label, b, 200);
            SetAccName(b, o.label);  // the contract names these buttons after their rows
        }
        HWND target = CreateHandled(kPaneClass, WS_EX_STATICEDGE, L"", WS_CHILD | WS_VISIBLE, 0, 0, 10, 10, p,
                                    reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdContextTarget)),
                                    [](HWND h, UINT m, WPARAM w, LPARAM l, bool& handled) -> LRESULT {
                                        if (m == WM_CONTEXTMENU)
                                        {
                                            handled = true;
                                            POINT pt{GET_X_LPARAM(l), GET_Y_LPARAM(l)};
                                            if (GET_X_LPARAM(l) == -1 && GET_Y_LPARAM(l) == -1)  // from the keyboard
                                            {
                                                RECT r;
                                                GetWindowRect(h, &r);
                                                pt = {(r.left + r.right) / 2, (r.top + r.bottom) / 2};
                                            }
                                            HMENU m2 = CreatePopupMenu();
                                            AppendMenuW(m2, MF_STRING, IdContextCopy, L"Copy value");
                                            AppendMenuW(m2, MF_STRING, IdContextReset, L"Reset");
                                            TrackPopupMenu(m2, TPM_LEFTALIGN | TPM_TOPALIGN | TPM_RIGHTBUTTON, pt.x, pt.y, 0, h, nullptr);
                                            DestroyMenu(m2);
                                        }
                                        else if (m == WM_COMMAND && HIWORD(w) == 0 && l == 0)
                                        {
                                            handled = true;
                                            if (LOWORD(w) == IdContextCopy) Log(L"menu contextCopy");
                                            else if (LOWORD(w) == IdContextReset) Log(L"menu contextReset");
                                        }
                                        return 0;
                                    });
        Row(p, top, L"Context menu", target, 200, 60);
        SetAccName(target, L"Context menu target");
    }

    // ------------------------------------------------------------ notifications

    void ShowPage(int index)
    {
        for (size_t i = 0; i < pages.size(); i++) ShowWindow(pages[i], static_cast<int>(i) == index ? SW_SHOWNA : SW_HIDE);
    }

    void LogChecked()
    {
        std::wstring s;
        const int n = static_cast<int>(SendMessageW(checks, LVM_GETITEMCOUNT, 0, 0));
        for (int i = 0; i < n; i++)
            if (ListView_GetCheckState(checks, i))
            {
                if (!s.empty()) s += L"|";
                s += ItemText(checks, i);
            }
        Changed(L"checkedList", s);
    }

    void LogMultiList()
    {
        std::wstring s;
        const int n = static_cast<int>(SendMessageW(multiList, LB_GETCOUNT, 0, 0));
        for (int i = 0; i < n; i++)
            if (SendMessageW(multiList, LB_GETSEL, static_cast<WPARAM>(i), 0) > 0)
            {
                if (!s.empty()) s += L"|";
                s += ListBoxText(multiList, i);
            }
        Changed(L"multiList", s);
    }

    void SetDomain(int index)
    {
        index = std::clamp(index, 0, 2);
        domainIndex = index;
        SetWindowTextW(domain, kDomainItems[index]);  // EN_CHANGE logs the change
    }

    void SetDecimal(long long hundredths, bool show)
    {
        hundredths = std::clamp(hundredths, 0LL, 100000LL);
        const bool changed = hundredths != decValue;
        decValue = hundredths;
        if (show) SetWindowTextW(dec, Shown(decValue).c_str());
        if (changed) Changed(L"decimalUpDown", Invariant(decValue));
    }

    bool OnCommand(HWND, WPARAM w, LPARAM l)
    {
        const int id = LOWORD(w), code = HIWORD(w);
        HWND from = reinterpret_cast<HWND>(l);
        if (building) return false;
        switch (id)
        {
        case IdSingleLine:
            if (code == EN_CHANGE) Changed(L"singleLine", TextOf(from));
            return true;
        case IdMultiLine:
            if (code == EN_CHANGE)
            {
                std::wstring t = TextOf(from);
                for (size_t at; (at = t.find(L"\r\n")) != std::wstring::npos;) t.replace(at, 2, L"|");
                Changed(L"multiLine", t);
            }
            return true;
        case IdRichText:
            if (code == EN_CHANGE)
            {
                std::wstring t = TextOf(from);
                for (size_t at; (at = t.find(L'\r')) != std::wstring::npos;) t.replace(at, t.compare(at, 2, L"\r\n") == 0 ? 2 : 1, L"|");
                Changed(L"richText", t);
            }
            return true;
        case IdPassword:
            if (code == EN_CHANGE) Changed(L"password", L"length " + Num(GetWindowTextLengthW(from)));
            return true;
        case IdSerialNumber:
            if (code == EN_CHANGE) Changed(L"serialNumber", TextOf(from));
            return true;
        case IdThreeState:
            if (code == BN_CLICKED)
            {
                const LRESULT s = Button_GetCheck(from);
                Changed(L"threeState", s == BST_CHECKED ? L"Checked" : s == BST_INDETERMINATE ? L"Indeterminate" : L"Unchecked");
            }
            return true;
        case IdUnitCelsius:
        case IdUnitFahrenheit:
        case IdUnitKelvin:
            if (code == BN_CLICKED && Button_GetCheck(from) == BST_CHECKED) Changed(L"unit", TextOf(from));
            return true;
        case IdEditableCombo:
            if (code == CBN_EDITCHANGE) Changed(L"editableCombo", TextOf(from));
            else if (code == CBN_SELCHANGE) Changed(L"editableCombo", ComboItem(from, SendMessageW(from, CB_GETCURSEL, 0, 0)));
            return true;
        case IdListCombo:
            if (code == CBN_SELCHANGE) Changed(L"listCombo", ComboItem(from, SendMessageW(from, CB_GETCURSEL, 0, 0)));
            return true;
        case IdSimpleCombo:
            if (code == CBN_SELCHANGE) Changed(L"simpleCombo", ComboItem(from, SendMessageW(from, CB_GETCURSEL, 0, 0)));
            return true;
        case IdToolPalette:
            if (code == CBN_SELCHANGE) Changed(L"toolPalette", ComboItem(from, SendMessageW(from, CB_GETCURSEL, 0, 0)));
            return true;
        case IdToolSearch:
            if (code == EN_CHANGE) Changed(L"toolSearch", TextOf(from));
            return true;
        case IdMultiList:
            if (code == LBN_SELCHANGE) LogMultiList();
            return true;
        case IdOwnerDrawnList:
            if (code == LBN_SELCHANGE) Changed(L"ownerDrawnList", ListBoxText(from, static_cast<int>(SendMessageW(from, LB_GETCURSEL, 0, 0))));
            return true;
        case IdDomainUpDown:
            if (code == EN_CHANGE)
            {
                const std::wstring t = TextOf(from);
                for (int i = 0; i < 3; i++)
                    if (_wcsicmp(t.c_str(), kDomainItems[i]) == 0)
                    {
                        domainIndex = i;
                        Changed(L"domainUpDown", kDomainItems[i]);
                    }
            }
            return true;
        case IdLogValues:
            if (code == BN_CLICKED)
            {
                // What the app reads when it looks: the typed text of the decimal box is taken now.
                long long v;
                if (ParseHundredths(TextOf(dec), v)) SetDecimal(v, true);
                else SetWindowTextW(dec, Shown(decValue).c_str());
                Log(L"values decimalUpDown=" + Invariant(decValue) + L" domainUpDown=" + TextOf(domain));
            }
            return true;
        case IdGridEditor:
            if (code == CBN_SELENDOK) PostMessageW(GetParent(from), WM_APP + 7, 0, 0);
            return true;
        default: break;
        }
        if (code == BN_CLICKED)
        {
            if (id > IdScrollButtonFirst && id < IdScrollButtonFirst + 60)
            {
                Log(L"scroll button " + Num(id - IdScrollButtonFirst));
                return true;
            }
            switch (id)
            {
            case IdFarButton: Log(L"far button"); return true;
            case IdIconButton: Log(L"icon button"); return true;
            case IdApplyLeft: Log(L"apply left"); return true;
            case IdApplyRight: Log(L"apply right"); return true;
            case IdDisabledButton: Log(L"disabled clicked"); return true;
            case IdMnemonicButton: Log(L"save settings"); return true;
            case IdOpenModeless: OpenModeless(); return true;
            case IdOpenMdi: OpenMdi(); return true;
            case IdOpenMessageBox: AskQuestion(); return true;
            case IdOpenColor: ChooseColorDialog(); return true;
            case IdOpenFont: ChooseFontDialog(); return true;
            default: break;
            }
        }
        return false;
    }

    bool OnNotify(NMHDR* n, LRESULT& result)
    {
        result = 0;
        if (building) return false;
        switch (n->idFrom)
        {
        case IdManualLink:
            if (n->code == NM_CLICK || n->code == NM_RETURN) Log(L"link manual");
            return true;
        case IdCheckedList:
            if (n->code == LVN_ITEMCHANGED)
            {
                const auto* v = reinterpret_cast<NMLISTVIEW*>(n);
                if ((v->uChanged & LVIF_STATE) && ((v->uNewState ^ v->uOldState) & LVIS_STATEIMAGEMASK) && (v->uOldState & LVIS_STATEIMAGEMASK))
                    LogChecked();
            }
            return true;
        case IdDomainSpin:
            if (n->code == UDN_DELTAPOS)
            {
                const auto* u = reinterpret_cast<NMUPDOWN*>(n);
                SetDomain(domainIndex - (u->iDelta > 0 ? 1 : -1));  // up goes toward the top of the list
                result = 1;                                          // the up-down keeps no position of its own
            }
            return true;
        case IdDecimalSpin:
            if (n->code == UDN_DELTAPOS)
            {
                const auto* u = reinterpret_cast<NMUPDOWN*>(n);
                long long v = decValue;
                ParseHundredths(TextOf(dec), v);
                SetDecimal(v + (u->iDelta > 0 ? 100 : -100), true);
                result = 1;
            }
            return true;
        case IdShortDate:
        case IdLongDate:
        case IdTimeOnly:
        case IdCustomDate:
        case IdOptionalDate:
            if (n->code == DTN_DATETIMECHANGE)
            {
                static const std::map<UINT_PTR, const wchar_t*> names = {{IdShortDate, L"shortDate"},     {IdLongDate, L"longDate"},
                                                                         {IdTimeOnly, L"timeOnly"},       {IdCustomDate, L"customDate"},
                                                                         {IdOptionalDate, L"optionalDate"}};
                const auto* d = reinterpret_cast<NMDATETIMECHANGE*>(n);
                Changed(names.at(n->idFrom), d->dwFlags == GDT_VALID ? FormatDateTime(d->st) : L"unchecked");
            }
            return true;
        case IdCalendar:
            if (n->code == MCN_SELCHANGE)
            {
                const auto* s = reinterpret_cast<NMSELCHANGE*>(n);
                const std::wstring d = FormatDate(s->stSelStart);
                if (d != calendarLogged)
                {
                    calendarLogged = d;
                    Changed(L"calendar", d);
                }
            }
            return true;
        case IdDetailsView:
        case IdIconView:
            if (n->code == LVN_ITEMCHANGED)
            {
                const auto* v = reinterpret_cast<NMLISTVIEW*>(n);
                if (!(v->uChanged & LVIF_STATE) || v->iItem < 0) return true;
                const std::wstring id = n->idFrom == IdDetailsView ? L"detailsView" : L"iconView";
                if ((v->uNewState & LVIS_SELECTED) && !(v->uOldState & LVIS_SELECTED)) Changed(id, ItemText(n->hwndFrom, v->iItem));
                if (n->idFrom == IdDetailsView && ((v->uNewState ^ v->uOldState) & LVIS_STATEIMAGEMASK) && (v->uOldState & LVIS_STATEIMAGEMASK))
                    Changed(L"detailsView.checked",
                            ItemText(n->hwndFrom, v->iItem) + L"=" + (((v->uNewState & LVIS_STATEIMAGEMASK) >> 12) == 2 ? L"True" : L"False"));
            }
            return true;
        case IdVirtualView:
            if (n->code == LVN_GETDISPINFOW)
            {
                auto* d = reinterpret_cast<NMLVDISPINFOW*>(n);
                if (d->item.mask & LVIF_TEXT)
                {
                    const std::wstring t = d->item.iSubItem == 0 ? L"Row " + Pad(d->item.iItem + 1, 6) : Num((static_cast<long long>(d->item.iItem) * 7) % 1000);
                    wcsncpy_s(d->item.pszText, static_cast<size_t>(d->item.cchTextMax), t.c_str(), _TRUNCATE);
                }
            }
            else if (n->code == LVN_ITEMCHANGED || n->code == LVN_ODSTATECHANGED)
            {
                const int sel = static_cast<int>(SendMessageW(n->hwndFrom, LVM_GETNEXTITEM, static_cast<WPARAM>(-1), LVNI_SELECTED));
                if (sel >= 0 && sel != virtLogged)
                {
                    virtLogged = sel;
                    Changed(L"virtualView", L"Row " + Pad(sel + 1, 6));
                }
            }
            return true;
        case IdCheckTree:
            if (n->code == TVN_ITEMEXPANDINGW)
            {
                const auto* t = reinterpret_cast<NMTREEVIEWW*>(n);
                if (t->action & TVE_EXPAND && t->itemNew.hItem == lazy)
                {
                    HTREEITEM child = TreeView_GetChild(tree, lazy);
                    if (child && !TreeView_GetNextSibling(tree, child) && TreeText(tree, child) == L"(loading)")
                    {
                        TreeView_DeleteItem(tree, child);
                        for (int i = 1; i <= 3; i++) AddNode(tree, lazy, (L"Lazy item " + Num(i)).c_str());
                        Log(L"tree loaded lazy");
                    }
                }
            }
            else if (n->code == TVN_SELCHANGEDW)
            {
                const auto* t = reinterpret_cast<NMTREEVIEWW*>(n);
                std::wstring path;
                for (HTREEITEM i = t->itemNew.hItem; i; i = TreeView_GetParent(tree, i))
                    path = TreeText(tree, i) + (path.empty() ? L"" : L"\\" + path);
                Changed(L"checkTree", path);
            }
            else if (n->code == TVN_ITEMCHANGEDW)
            {
                const auto* t = reinterpret_cast<NMTVITEMCHANGE*>(n);
                if ((t->uChanged & TVIF_STATE) && ((t->uStateNew ^ t->uStateOld) & TVIS_STATEIMAGEMASK) && (t->uStateOld & TVIS_STATEIMAGEMASK))
                    Changed(L"checkTree.checked",
                            TreeText(tree, t->hItem) + L"=" + (((t->uStateNew & TVIS_STATEIMAGEMASK) >> 12) == 2 ? L"True" : L"False"));
            }
            return true;
        case IdGrid:
            if (n->code == LVN_COLUMNCLICK)
            {
                SortGrid(reinterpret_cast<NMLISTVIEW*>(n)->iSubItem);
                return true;
            }
            if (n->code == NM_CLICK || n->code == NM_DBLCLK)
            {
                const auto* a = reinterpret_cast<NMITEMACTIVATE*>(n);
                LVHITTESTINFO hit{};
                hit.pt = a->ptAction;
                if (SendMessageW(grid, LVM_SUBITEMHITTEST, 0, reinterpret_cast<LPARAM>(&hit)) < 0 || hit.iItem < 0) return true;
                const std::wstring name = rows[static_cast<size_t>(GridIndexOf(hit.iItem))].name;
                if (n->code == NM_CLICK && hit.iSubItem == 1) GridSet(hit.iItem, 1, ItemText(grid, hit.iItem, 1) == L"True" ? L"False" : L"True");
                else if (n->code == NM_CLICK && hit.iSubItem == 4) Log(L"grid run " + name);
                else if (n->code == NM_DBLCLK && (hit.iSubItem == 0 || hit.iSubItem == 2 || hit.iSubItem == 3)) OpenGridEditor(hit.iItem, hit.iSubItem);
            }
            else if (n->code == LVN_BEGINSCROLL) CloseGridEditor(true);
            return true;
        default: break;
        }
        return false;
    }

    static INT_PTR CALLBACK PageProc(HWND h, UINT m, WPARAM w, LPARAM l)
    {
        auto* self = reinterpret_cast<Controls*>(GetWindowLongPtrW(h, DWLP_USER));
        switch (m)
        {
        case WM_INITDIALOG:
            SetWindowLongPtrW(h, DWLP_USER, l);
            EnableThemeDialogTexture(h, ETDT_ENABLETAB);
            return FALSE;
        case WM_COMMAND:
            return self && self->OnCommand(h, w, l) ? TRUE : FALSE;
        case WM_NOTIFY:
        {
            LRESULT result = 0;
            if (self && self->OnNotify(reinterpret_cast<NMHDR*>(l), result))
            {
                SetWindowLongPtrW(h, DWLP_MSGRESULT, result);
                return TRUE;
            }
            return FALSE;
        }
        case WM_HSCROLL:
            if (self && reinterpret_cast<HWND>(l) == self->track && !self->building)
            {
                const int pos = static_cast<int>(SendMessageW(self->track, TBM_GETPOS, 0, 0));
                if (pos != self->trackValue)
                {
                    self->trackValue = pos;
                    Changed(L"trackBar", Num(pos));
                }
                return TRUE;
            }
            break;
        case WM_MEASUREITEM:
        {
            auto* mi = reinterpret_cast<MEASUREITEMSTRUCT*>(l);
            if (mi->CtlID == IdOwnerDrawnList)
            {
                mi->itemHeight = static_cast<UINT>(S(20));
                return TRUE;
            }
            break;
        }
        case WM_DRAWITEM:
        {
            auto* di = reinterpret_cast<DRAWITEMSTRUCT*>(l);
            if (di->CtlID == IdOwnerDrawnList)
            {
                const bool selected = di->itemState & ODS_SELECTED;
                FillRect(di->hDC, &di->rcItem, GetSysColorBrush(selected ? COLOR_HIGHLIGHT : COLOR_WINDOW));
                if (di->itemID != static_cast<UINT>(-1))
                {
                    const std::wstring t = ListBoxText(di->hwndItem, static_cast<int>(di->itemID));
                    SetBkMode(di->hDC, TRANSPARENT);
                    SetTextColor(di->hDC, GetSysColor(selected ? COLOR_HIGHLIGHTTEXT : COLOR_WINDOWTEXT));
                    RECT r = di->rcItem;
                    r.left += S(4);
                    DrawTextW(di->hDC, t.c_str(), -1, &r, DT_LEFT | DT_VCENTER | DT_SINGLELINE);
                }
                if (di->itemState & ODS_FOCUS) DrawFocusRect(di->hDC, &di->rcItem);
                return TRUE;
            }
            break;
        }
        case WM_APP + 7:
            if (self) self->CloseGridEditor(true);
            return TRUE;
        default: break;
        }
        return FALSE;
    }

    // ------------------------------------------------------------ the window

    LRESULT Handle(HWND h, UINT m, WPARAM w, LPARAM l, bool& handled)
    {
        switch (m)
        {
        case WM_SIZE:
            if (tabs) Layout();
            handled = true;
            return 0;
        case WM_NOTIFY:
        {
            auto* n = reinterpret_cast<NMHDR*>(l);
            if (n->hwndFrom == tabs && n->code == TCN_SELCHANGE)
            {
                const int i = TabCtrl_GetCurSel(tabs);
                ShowPage(i);
                if (i >= 0) Changed(L"kinds", titles[static_cast<size_t>(i)]);
                handled = true;
                return 0;
            }
            if (n->hwndFrom == tools && n->code == TBN_DROPDOWN)
            {
                DropDown(reinterpret_cast<NMTOOLBARW*>(l)->iItem);
                handled = true;
                return TBDDRET_DEFAULT;
            }
            break;
        }
        case WM_COMMAND:
        {
            if (l != 0 && reinterpret_cast<HWND>(l) != tools)
            {
                handled = OnCommand(h, w, l);  // the palette and the search box
                return 0;
            }
            handled = true;
            const int id = LOWORD(w);
            static const std::map<int, const wchar_t*> logged = {
                {IdMenuNew, L"menuNew"},     {IdMenuOpen, L"menuOpen"},     {IdRecentA, L"recentA"},   {IdRecentB, L"recentB"},
                {IdMenuExit, L"menuExit"},   {IdExportCsv, L"exportCsv"},   {IdExportTiff, L"exportTiff"}, {IdRecord10, L"record10"},
                {IdRecord60, L"record60"},
            };
            if (auto it = logged.find(id); it != logged.end()) Log(std::wstring(L"menu ") + it->second);
            switch (id)
            {
            case IdMenuNew: Status(L"New project"); break;
            case IdMenuOpen: OpenProject(); break;
            case IdMenuGrid:
            {
                const bool on = !(GetMenuState(menu, IdMenuGrid, MF_BYCOMMAND) & MF_CHECKED);
                CheckMenuItem(menu, IdMenuGrid, MF_BYCOMMAND | (on ? MF_CHECKED : MF_UNCHECKED));
                Changed(L"menuGrid", on ? L"True" : L"False");
                break;
            }
            case IdZoom50: Changed(L"zoom", L"50 %"); break;
            case IdZoom100: Changed(L"zoom", L"100 %"); break;
            case IdZoom200: Changed(L"zoom", L"200 %"); break;
            case IdToolRefresh: Status(L"Refreshed"); break;
            case IdToolPin:
                Changed(L"toolPin", SendMessageW(tools, TB_ISBUTTONCHECKED, IdToolPin, 0) ? L"True" : L"False");
                break;
            case IdToolRecord: Log(L"tool record"); break;
            default: break;
            }
            return 0;
        }
        case WM_DESTROY:
            PostQuitMessage(0);
            break;
        default: break;
        }
        return 0;
    }

    void Build()
    {
        BuildMenu();
        BuildTools();
        BuildStatus();
        tabs = CreateWindowExW(WS_EX_CONTROLPARENT, WC_TABCONTROLW, L"", WS_CHILD | WS_VISIBLE | WS_TABSTOP | WS_CLIPCHILDREN | WS_CLIPSIBLINGS, 0, 0, 100,
                               100, hwnd, reinterpret_cast<HMENU>(static_cast<INT_PTR>(IdKinds)), g_inst, nullptr);
        SendMessageW(tabs, WM_SETFONT, reinterpret_cast<WPARAM>(g_font), FALSE);
        TextPage();
        ChoicesPage();
        DatesPage();
        ListsPage();
        GridPage();
        PropertiesPage();
        ScrollPage();
        OddPage();
        WindowsPage();
        Layout();
        ShowPage(0);
        building = false;
    }
};
}  // namespace

HWND CreateControlsWindow()
{
    auto* self = new Controls();
    g_controls = self;
    const std::wstring title = L"UIA Fixture: controls (" + std::wstring(kKey) + L")";
    self->hwnd = CreateHandled(kMainClass, 0, title.c_str(), WS_OVERLAPPEDWINDOW | WS_CLIPCHILDREN, 0, 0, 100, 100, nullptr, nullptr,
                               [self](HWND h, UINT m, WPARAM w, LPARAM l, bool& handled) {
                                   const LRESULT r = self->Handle(h, m, w, l, handled);
                                   if (m == WM_NCDESTROY)
                                   {
                                       g_controls = nullptr;
                                       delete self;
                                   }
                                   return r;
                               });
    if (!self->hwnd) return nullptr;
    self->Build();
    PlaceClient(self->hwnd, 40, 40, 1100, 760);
    self->Layout();
    return self->hwnd;
}
