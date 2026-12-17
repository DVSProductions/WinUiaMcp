using System.Runtime.InteropServices;
using Interop.UIAutomationClient;
using WinUiaMcp.Core;

namespace WinUiaMcp.Uia;

/// <summary>A user-facing failure: the message goes back to the agent as the tool error.</summary>
public sealed class ToolException(string message) : Exception(message);

/// <summary>
/// The tool operations. Every operation resolves its target scope first and only touches windows
/// in it. Actions go through UI Automation control patterns only: no synthetic mouse or keyboard
/// input, no cursor moves, no foreground or focus changes (AutoSetFocus is off).
/// </summary>
internal sealed class Automator
{
    private readonly UiaClient _uia = UiaClient.Instance;
    private readonly RefRegistry _refs = RefRegistry.Instance;

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan ActionWait = TimeSpan.FromSeconds(4);

    // ======================= windows =======================

    public object ListWindows(TargetSpec target, bool includeHidden, bool recognize)
    {
        var scope = Desktop.Resolve(target);
        var fg = Desktop.Foreground();
        var rows = new List<object>();
        foreach (var sw in scope.Windows)
        {
            var w = sw.Window;
            if (!includeHidden && !w.Visible) continue;
            string? kind = null;
            if (recognize && w.Visible && w.IsDialogClass) kind = TryRecognize(w.Hwnd)?.Kind.ToWire();
            rows.Add(new
            {
                hwnd = Hwnd.Format(w.Hwnd),
                pid = w.ProcessId,
                process = w.ProcessName,
                @class = w.ClassName,
                title = w.Title,
                owner = w.Owner == 0 ? null : Hwnd.Format(w.Owner),
                visible = w.Visible,
                enabled = w.Enabled,
                minimized = w.Minimized,
                modal = sw.Modal,
                dialog = w.IsDialogClass,
                kind,
                foreground = w.Hwnd == fg,
                foreign_process = sw.ForeignProcess ? true : (bool?)null,
            });
        }
        return new { target = target.ToString(), count = rows.Count, windows = rows };
    }

    private DialogInfo? TryRecognize(nint hwnd)
    {
        try { return Recognize(hwnd).Info; }
        catch (COMException) { return null; }
    }

    /// <summary>
    /// A modal dialog drawn inside a window, or null: a Window element with IsModal under the window's root.
    /// Looked for only in windows that host XAML content (WinUI 3, UWP islands): a search in other windows could
    /// make an app produce every row of a long list.
    /// </summary>
    private UiNode? InWindowModal(nint hwnd)
    {
        if (!HostsXaml(hwnd)) return null;
        var a = _uia.Automation;
        var condition = a.CreateAndCondition(
            a.CreatePropertyCondition(UiaIds.ControlType, UiaIds.WindowControlType),
            a.CreatePropertyCondition(UiaIds.WindowIsModal, true));
        var search = Task.Run(() => _uia.FromHandle(hwnd).FindFirstBuildCache(TreeScope.TreeScope_Descendants, condition, _uia.Cache));
        try
        {
            if (!search.Wait(TimeSpan.FromSeconds(2))) { UiaClient.Abandon(search); return null; }
            return search.Result is { } el ? _uia.ToNode(el) : null;
        }
        catch (AggregateException) { return null; }
    }

    /// <summary>Whether a window hosts XAML content (a WinUI 3 or UWP island) in a child window.</summary>
    private static bool HostsXaml(nint hwnd)
        => Native.User32.ChildClassNames(hwnd).Any(c => c.StartsWith("Microsoft.UI.Content.", StringComparison.Ordinal)
                                                       || c.StartsWith("Windows.UI.", StringComparison.Ordinal)
                                                       || c == "DesktopWindowXamlSource");

    /// <summary>A modal window that is not a Win32 dialog, read as a message box: its text and its buttons.</summary>
    private DialogInfo? TryRecognizeDrawn(nint hwnd)
    {
        try
        {
            var capture = CaptureWhole(hwnd, new CaptureOptions(MaxDepth: 25, MaxNodes: 400, MaxListChildren: 0));
            return DialogRecognizer.RecognizeDrawn(capture.Root);
        }
        catch (COMException) { return null; }
    }

    private (DialogInfo Info, Capture Capture) Recognize(nint hwnd)
    {
        // Lists and trees (the folder view, the navigation pane) are skipped: the recognizer only
        // needs the dialog's own controls.
        var capture = CaptureWhole(hwnd, new CaptureOptions(MaxDepth: 25, MaxNodes: 400, MaxListChildren: 0));
        return (DialogRecognizer.Recognize(capture.Root), capture);
    }

    /// <summary>
    /// A window's tree, to be read as a whole (a dialog's buttons, its text). A window out of sight (minimized,
    /// cloaked, on another virtual desktop) calls everything in it offscreen, so nothing in it is more offscreen than
    /// the rest: no subtree is skipped and the flag is cleared, or its buttons and text would not count.
    /// </summary>
    private Capture CaptureWhole(nint hwnd, CaptureOptions options)
    {
        var outOfSight = Native.User32.OutOfSight(hwnd);
        var capture = _uia.CaptureTree(_uia.FromHandle(hwnd), outOfSight ? options with { SkipOffscreenSubtrees = false, SiblingsFirst = true } : options);
        if (outOfSight)
            foreach (var n in capture.Root.SelfAndDescendants()) n.IsOffscreen = false;
        return capture;
    }

    /// <summary>The window an operation addresses when the caller named a process: the topmost visible enabled one.</summary>
    private static ScopedWindow DefaultWindow(Scope scope)
    {
        if (scope.Target.Hwnd is { } h) return scope.Find(h) ?? throw new ToolException($"Window {Hwnd.Format(h)} is not in scope.");
        return scope.Visible.FirstOrDefault(w => w.Window.Enabled)
               ?? scope.Visible.FirstOrDefault()
               ?? throw new ToolException($"The target ({scope.Target}) has no visible window.");
    }

    // ======================= describe / find =======================

    public string Describe(TargetSpec target, CaptureOptions capture, FormatOptions format, bool json)
    {
        var scope = Desktop.Resolve(target);
        var sw = DefaultWindow(scope);
        var w = sw.Window;
        // A window out of sight (minimized, cloaked, on another virtual desktop) calls everything in it offscreen: its whole
        // tree, captured once (a second capture read a frozen element twice and timed out, measured 2026-12-15).
        var hidden = Native.User32.OutOfSight(w.Hwnd);
        var outOfSight = hidden && !format.IncludeOffscreen;
        if (outOfSight)
        {
            capture = capture with { SkipOffscreenSubtrees = false, SiblingsFirst = true };
            format = format with { IncludeOffscreen = true };
        }
        var cap = _uia.CaptureTree(_uia.FromHandle(w.Hwnd), capture);
        // A browser (WebView2, Teams) wakes its accessibility at the first request and shows only its host frame until
        // then: the first describe of such a window came back empty (measured on Teams). Captured again, once per window;
        // in a window out of sight every time, because Chromium loads a hidden window's page later (a WebView2 dialog
        // still showed about:blank after a wait_for had woken it, measured 2026-12-15).
        if (cap.Root.Descendants().Count() <= 3 && (hidden || !_chromiumAwake.Contains(w.Hwnd)) && HostsChromium(w.Hwnd))
        {
            _chromiumAwake.Add(w.Hwnd);
            for (var attempt = 0; attempt < 4 && cap.Root.Descendants().Count() <= 3; attempt++)
            {
                Thread.Sleep(500);
                cap = _uia.CaptureTree(_uia.FromHandle(w.Hwnd), capture);
            }
        }
        // A window whose own element says it is offscreen while Windows does not (measured on Teams, minimized: its root
        // and everything in it offscreen, and the default view left nothing) gets its whole tree the same way.
        var wholeWindowOffscreen = outOfSight;
        if (!outOfSight && cap.Root.IsOffscreen && !format.IncludeOffscreen)
        {
            wholeWindowOffscreen = true;
            if (capture.SkipOffscreenSubtrees) cap = _uia.CaptureTree(_uia.FromHandle(w.Hwnd), capture with { SkipOffscreenSubtrees = false });
            format = format with { IncludeOffscreen = true };
        }
        var refs = new Dictionary<UiNode, string>();
        foreach (var n in TreeFormatter.PrintedNodes(cap.Root, format))
            refs[n] = _refs.Add(cap.ElementOf(n), w.Hwnd, TreeFormatter.Line(n, format, null));

        if (json) return cap.Root.ToJson();

        var header = $"window {Hwnd.Format(w.Hwnd)} \"{w.Title}\" class={w.ClassName} pid={w.ProcessId} ({w.ProcessName})"
                     + (sw.Modal ? " modal" : "") + (w.Enabled ? "" : " disabled (a modal dialog is probably open; see list_windows)")
                     + (wholeWindowOffscreen ? "\nnote: the window is not on screen (minimized, cloaked or on another virtual desktop); its whole tree is shown" : "");
        var kind = w.IsDialogClass ? DialogRecognizer.Recognize(cap.Root).Kind : DialogKind.None;
        if (kind != DialogKind.None) header += $" kind={kind.ToWire()}";
        if (cap.OutOfTime) header += $"\nnote: the capture stopped after {capture.BudgetMs / 1000} s (the target answers slowly); elements not reached are counted as not captured";
        return header + "\n" + TreeFormatter.Format(cap.Root, format, n => refs.GetValueOrDefault(n));
    }

    public object Find(TargetSpec target, Selector selector, int max)
    {
        var scope = Desktop.Resolve(target);
        var unanswered = new List<string>();
        var tabs = new List<string>();
        var big = new List<string>();
        var found = Search(scope, selector, max, enabledWindowsOnly: false, unanswered, tabs, big);
        if (found.Count == 0 && unanswered.Count > 0 && unanswered.Count == SearchWindows(scope, false).Count())
            throw new ToolException("No window of the target answered the search: " + string.Join("; ", unanswered) + ". " + NoAnswerAdvice);
        return new
        {
            count = found.Count,
            elements = found.Select(f => ElementDto(f.Ref, f.Node, f.Window)).ToList(),
            incomplete = unanswered.Count > 0 ? true : (bool?)null,
            unanswered = unanswered.Count > 0 ? unanswered : null,
            hint = found.Count == 0 ? UnselectedTabsHint(tabs) : null,
            lists_not_searched = big.Count > 0 ? $"{string.Join(", ", big)}: too long to search through; look an item up with select(item=...) on the list" : null,
        };
    }

    private const string NoAnswerAdvice =
        "The app's UI thread is busy, hung, or still running a click that opened a modal dialog from inside an earlier invoke " +
        "(WinForms runs a button's click inside the UI Automation call, and answers no further calls until that dialog closes).";

    private sealed record Found(IUIAutomationElement Element, UiNode Node, nint Window, string Ref);

    /// <summary>The windows a search covers: with an hwnd target that window and its owned windows, else every visible window of the scope.</summary>
    private static IEnumerable<ScopedWindow> SearchWindows(Scope scope, bool enabledWindowsOnly)
    {
        var windows = scope.Target.Hwnd is { } h
            ? scope.Visible.Where(w => w.Window.Hwnd == h || !w.IsRoot)
            : scope.Visible;
        return enabledWindowsOnly ? windows.Where(w => w.Window.Enabled) : windows;
    }

    /// <summary>
    /// When a search found nothing: names the tab pages that are not selected in the searched windows
    /// (collected during the search). Their controls are hidden windows, and UI Automation leaves hidden
    /// windows out of its tree until the tab is selected (measured on WinForms, .NET Framework and .NET 10,
    /// control and raw view).
    /// </summary>
    private static string? UnselectedTabsHint(List<string> names)
    {
        if (names.Count == 0) return null;
        var listed = string.Join(", ", names.Take(12).Select(n => $"'{n}'")) + (names.Count > 12 ? $" and {names.Count - 12} more" : "");
        return $"Controls on tab pages that are not selected are not in the UI Automation tree. Not selected here: {listed}. " +
               "Select the tab first: select(control_type='TabItem', name=...).";
    }

    /// <summary>Searches the scope's visible windows, topmost first, de-duplicating elements that
    /// appear under both a dialog and its owner (UIA nests owned windows under their owner).</summary>
    private List<Found> Search(Scope scope, Selector selector, int max, bool enabledWindowsOnly, List<string>? unanswered = null, List<string>? unselectedTabs = null, List<string>? skippedLists = null)
    {
        Action<UiNode>? visit = unselectedTabs is null ? null : n =>
        {
            if (n.Is("TabItem") && n.IsSelected == false && n.Name is { } name && !unselectedTabs.Contains(name)) unselectedTabs.Add(name);
        };
        var allowedPids = AllowedProcesses(scope);
        var seen = new HashSet<string>();
        var result = new List<Found>();
        var windows = SearchWindows(scope, enabledWindowsOnly).ToList();
        // A browser (WebView2's) turns its accessibility on at the first UIA request and shows only its host frame
        // until then (measured: a new window's first search found none of the page). Searched again once per window.
        var waking = windows.Where(sw => !_chromiumAwake.Contains(sw.Window.Hwnd) && HostsChromium(sw.Window.Hwnd)).ToList();
        foreach (var sw in waking) _chromiumAwake.Add(sw.Window.Hwnd);
        for (var attempt = 0; attempt < (waking.Count > 0 ? 4 : 1); attempt++)
        {
            if (attempt > 0)
            {
                if (result.Count > 0) break;
                Thread.Sleep(500);
                unselectedTabs?.Clear();
                skippedLists?.Clear();
            }
        foreach (var sw in attempt == 0 ? windows : waking)
        {
            List<IUIAutomationElement> els;
            try { els = _uia.FindAll(_uia.FromHandle(sw.Window.Hwnd), selector, max * 4, visit, skippedLists is null ? null : skippedLists.Add); }
            catch (COMException e)
            {
                // Not "no match": the window did not answer. Say so instead of reporting an empty result.
                unanswered?.Add($"window {Hwnd.Format(sw.Window.Hwnd)} \"{sw.Window.Title}\": {DescribeHResult(e)}");
                continue;
            }
            foreach (var el in els)
            {
                if (!allowedPids.Contains(_uia.CachedProcessId(el))) continue;
                var key = RuntimeKey(el);
                if (key is not null && !seen.Add(key)) continue;
                var node = _uia.ToNode(el);
                var r = _refs.Add(el, sw.Window.Hwnd, TreeFormatter.Line(node, new FormatOptions(), null));
                result.Add(new Found(el, node, sw.Window.Hwnd, r));
                if (result.Count >= max) return result;
            }
        }
        }
        return result;
    }

    /// <summary>Windows hosting a browser whose accessibility a search has already woken.</summary>
    private readonly HashSet<nint> _chromiumAwake = [];

    /// <summary>Whether a window hosts a Chromium browser (WebView2, CEF) in a child window.</summary>
    private static bool HostsChromium(nint hwnd)
        => Native.User32.ChildClassNames(hwnd).Any(c => c.StartsWith("Chrome_", StringComparison.Ordinal));

    /// <summary>
    /// The processes a call may act on: the scope's windows' own, and every process that owns a child window
    /// inside one of them. WebView2's browser draws the page in a child window
    /// of the app's window. Elements are still found only by searching from the scope's own windows.
    /// </summary>
    private static HashSet<int> AllowedProcesses(Scope scope)
    {
        var pids = scope.Windows.Select(w => w.Window.ProcessId).ToHashSet();
        foreach (var w in scope.Visible) pids.UnionWith(Native.User32.EmbeddedProcesses(w.Window.Hwnd));
        return pids;
    }

    /// <summary>The element's runtime id as a key, or null when it has none. Windows' proxies give some
    /// elements (the tabs of a .NET Framework WinForms tab control) an empty runtime id: as a key, every
    /// such element looked like the first one, so a search kept only one tab.</summary>
    private static string? RuntimeKey(IUIAutomationElement el)
    {
        try { return el.GetRuntimeId() is int[] { Length: > 0 } ids ? string.Join('.', ids) : null; }
        catch (COMException) { return null; }
    }

    private static object ElementDto(string reference, UiNode n, nint window) => new
    {
        @ref = reference,
        window = Hwnd.Format(window),
        control_type = n.ControlType,
        name = n.Name,
        automation_id = n.AutomationId,
        @class = n.ClassName,
        native_hwnd = n.NativeWindowHandle != 0 ? Hwnd.Format((nint)n.NativeWindowHandle) : null,
        enabled = n.IsEnabled,
        offscreen = n.IsOffscreen ? true : (bool?)null,
        patterns = n.Patterns.Where(p => p != "LegacyIAccessible").ToList(),
        value = n.ShownValue,
        toggle = n.ToggleState,
        expand = n.ExpandCollapseState,
        selected = n.IsSelected,
    };

    /// <summary>The element as it is after an action (its value or state changed); the old snapshot if it is gone.</summary>
    private object FreshDto(Found f)
    {
        try { return ElementDto(f.Ref, _uia.ToNode(_uia.Refresh(f.Element)), f.Window); }
        catch (COMException) { return ElementDto(f.Ref, f.Node, f.Window); }
    }

    /// <summary>Resolves exactly one element for an action, from a ref or a selector, inside the scope.
    /// <paramref name="wants"/> names the patterns the action uses: when several elements match, the one that
    /// has them is meant.</summary>
    private Found ResolveOne(Scope scope, string? reference, Selector? selector, int? index, params string[] wants)
    {
        if (!string.IsNullOrWhiteSpace(reference))
        {
            var entry = _refs.Get(reference) ?? throw new ToolException($"Unknown ref '{reference}'. Refs come from describe_window or find_elements in this server session.");
            if (!scope.Contains(entry.Window))
                throw new ToolException($"Ref '{reference}' belongs to window {Hwnd.Format(entry.Window)}, which is not in the target scope ({scope.Target}).");
            IUIAutomationElement fresh;
            try { fresh = _uia.Refresh(entry.Element); }
            catch (COMException) { throw new ToolException($"Ref '{reference}' is stale (the element is gone). Describe the window again."); }
            if (!AllowedProcesses(scope).Contains(_uia.CachedProcessId(fresh)))
                throw new ToolException($"Ref '{reference}' resolves to an element of a process that is neither the target's nor shown inside one of its windows; refusing.");
            return new Found(fresh, _uia.ToNode(fresh), entry.Window, reference);
        }
        if (selector is null)
            throw new ToolException("Name the element: pass ref (from describe_window/find_elements) or a selector (automation_id, name, name_contains, control_type, class_name).");

        var unanswered = new List<string>();
        var tabs = new List<string>();
        var big = new List<string>();
        var found = Search(scope, selector, 50, enabledWindowsOnly: true, unanswered, tabs, big);
        // A modal dialog that just closed leaves its owner disabled for a moment (measured after a
        // posted OK in a nested dialog): look again while a window of the target is still disabled.
        for (var retry = 0; found.Count == 0 && unanswered.Count == 0 && retry < 4 && scope.Visible.Any(w => !w.Window.Enabled); retry++)
        {
            Thread.Sleep(250);
            scope = Desktop.Resolve(scope.Target);
            tabs.Clear();
            found = Search(scope, selector, 50, enabledWindowsOnly: true, unanswered, tabs, big);
        }
        // UI that is still appearing: a menu or drop-down opened by a posted click, a page after a tab change, a
        // browser's page updating its tree (measured under load: TIFF missing 1 s after its drop-down was opened).
        // An action names an element it expects to be there: one more look after a moment.
        if (found.Count == 0 && unanswered.Count == 0)
        {
            Thread.Sleep(400);
            scope = Desktop.Resolve(scope.Target);
            tabs.Clear();
            big.Clear();
            found = Search(scope, selector, 50, enabledWindowsOnly: true, unanswered, tabs, big);
        }
        if (found.Count == 0 && unanswered.Count == 0 && UnnamedItems(scope, selector) is { Count: > 0 } items) found = items;
        if (found.Count == 0)
        {
            var why = unanswered.Count > 0
                ? $" Not searched, because it did not answer: {string.Join("; ", unanswered)}. {NoAnswerAdvice}"
                : UnselectedTabsHint(tabs) is { } hint ? " " + hint : "";
            if (big.Count > 0) why += $" Not searched, too long: {string.Join(", ", big)}; look an item up with select(item=...) on the list.";
            throw new ToolException($"No element matches {selector} in the enabled windows of the target ({scope.Target}).{why}");
        }
        if (index is { } i)
        {
            if (i < 0 || i >= found.Count) throw new ToolException($"index {i} is out of range: {found.Count} match(es) for {selector}.");
            return found[i];
        }
        // The same menu item twice, once in an open menu and once elsewhere (WinForms built for .NET Framework 4.5
        // also shows a context menu's items under the control that owns it): the open menu's is the one meant.
        if (found.Count > 1 && found.All(x => x.Node.Is("MenuItem") && string.Equals(x.Node.Name, found[0].Node.Name, StringComparison.Ordinal)))
        {
            var inMenus = found.Where(x => IsMenuWindow(x.Window)).ToList();
            if (inMenus.Count == 1) return inMenus[0];
            // MFC's popup menus (CMFCPopupMenu) are owned popup windows that UIA also lists under the frame: the
            // ones found from the popup itself are meant.
            var inPopups = found.Where(x => IsOwnedPopup(x.Window)).ToList();
            if (inPopups.Count > 0 && inPopups.Count < found.Count) found = inPopups;
            if (found.Count == 1) return found[0];
        }
        if (found.Count > 1 && Preferred(found, wants) is { } meant) return meant;
        if (found.Count > 1)
        {
            var list = string.Join("\n", found.Take(10).Select(f => $"  [{f.Ref}] in {Hwnd.Format(f.Window)}: {TreeFormatter.Line(f.Node, new FormatOptions(), null)}"));
            throw new ToolException($"{found.Count} elements match {selector}; pass ref, index, or a narrower selector:\n{list}");
        }
        return found[0];
    }

    /// <summary>
    /// The one match that is meant, when the others plainly are not: WPF and WinUI repeat an element's name on
    /// the Text inside it ("TIFF" twice) and on the check box in a list item ("Alarm 3" three times); Avalonia
    /// names a split button and the button inside it alike. The matches that can do the action decide; among
    /// matches nested in each other, the outermost. Null when that leaves more than one.
    /// </summary>
    private Found? Preferred(List<Found> found, string[] wants)
    {
        if (found.Count > 12) return null;
        var able = wants.Length == 0 ? found : found.Where(f => wants.Any(f.Node.Has)).ToList();
        if (able.Count == 1) return able[0];
        if (able.Count == 0) able = found;
        var outer = able;
        var keys = able.Select(f => RuntimeKey(f.Element)).ToList();
        if (keys.All(k => k is not null))
        {
            var notNested = able.Where((f, i) => !AncestorKeys(f.Element, 6).Overlaps(keys.Where((_, j) => j != i)!)).ToList();
            if (notNested.Count == 1) return notNested[0];
            if (notNested.Count > 0) outer = notNested;
        }
        // A real control beside a stand-in a bar draws for it (MFC's tool bar edit box): the one with its own window.
        var windowed = outer.Where(f => f.Node.NativeWindowHandle != 0).ToList();
        if (windowed.Count == 1) return windowed[0];
        // The same item listed twice in one place on screen (MFC lists a popup menu's items under the menu and under
        // its bar): either is the one meant.
        var rects = outer.Select(f => SafeGetStruct(() => f.Element.CurrentBoundingRectangle)).ToList();
        var first = rects[0];
        if (first.right > first.left && first.bottom > first.top
            && rects.All(r => r.left == first.left && r.top == first.top && r.right == first.right && r.bottom == first.bottom))
            return outer[0];
        return null;
    }

    /// <summary>A popup window owned by another window (a drop-down menu that is not a native one).</summary>
    private static bool IsOwnedPopup(nint hwnd)
        => (Native.User32.GetStyle(hwnd) & unchecked((int)0x80000000)) != 0 && Native.User32.GetWindow(hwnd, Native.User32.GW_OWNER) != 0;

    /// <summary>The runtime keys of the element's parents, up to <paramref name="levels"/> up.</summary>
    private HashSet<string> AncestorKeys(IUIAutomationElement el, int levels)
    {
        var keys = new HashSet<string>();
        try
        {
            for (var i = 0; i < levels && _uia.Parent(el) is { } p; i++, el = p)
                if (RuntimeKey(p) is { } k) keys.Add(k);
        }
        catch (COMException) { }
        return keys;
    }

    /// <summary>
    /// Items found by the text inside them, for a selector that names an item type: an Avalonia tree item has
    /// no name of its own and shows it on a Text or CheckBox inside (measured on Avalonia 12). Searched only
    /// when the selector found nothing.
    /// </summary>
    private List<Found> UnnamedItems(Scope scope, Selector? selector)
    {
        if (selector is not { Name: not null, ControlType: { } type } || type.ToLowerInvariant() is not ("treeitem" or "listitem" or "dataitem" or "tabitem" or "menuitem"))
            return [];
        var inner = selector with { ControlType = null };
        var result = new List<Found>();
        var seen = new HashSet<string>();
        foreach (var hit in Search(scope, inner, 10, enabledWindowsOnly: true))
        {
            var el = hit.Element;
            try
            {
                for (var i = 0; i < 2 && _uia.Parent(el) is { } p; i++, el = p)
                {
                    var n = _uia.ToNode(p);
                    if (!n.Is(type)) continue;
                    if (string.IsNullOrEmpty(n.Name) && RuntimeKey(p) is { } k && seen.Add(k))
                        result.Add(new Found(p, n, hit.Window, _refs.Add(p, hit.Window, TreeFormatter.Line(n, new FormatOptions(), null))));
                    break;
                }
            }
            catch (COMException) { }
        }
        return result;
    }

    /// <summary>
    /// The element that can do the action, when the one named cannot: the one control inside a data grid cell
    /// (WPF, Avalonia and WinUI put the real check box, button or combo box there, and a WPF cell's own Invoke
    /// throws), or the item around a header that carries the name (an Avalonia tree item's check box).
    /// </summary>
    private Found Retarget(Found f, string pattern)
    {
        var cell = IsGridCell(f.Node);
        if (f.Node.Has(pattern) && !cell) return f;
        try
        {
            var cap = _uia.CaptureTree(f.Element, new CaptureOptions(MaxDepth: 3, MaxNodes: 30, MaxListChildren: 10, SkipOffscreenSubtrees: false, BudgetMs: 3000));
            var inside = cap.Root.Descendants().Where(n => n.Has(pattern) && n.IsEnabled).ToList();
            if (inside.Count == 1)
            {
                var el = cap.ElementOf(inside[0]);
                return new Found(el, inside[0], f.Window, _refs.Add(el, f.Window, TreeFormatter.Line(inside[0], new FormatOptions(), null)));
            }
            if (f.Node.Has(pattern)) return f;
            var cur = f.Element;
            for (var i = 0; i < 2 && _uia.Parent(cur) is { } p; i++, cur = p)
            {
                var n = _uia.ToNode(p);
                if (n.Has(pattern) && (string.IsNullOrEmpty(n.Name) || string.Equals(n.Name, f.Node.Name, StringComparison.Ordinal)))
                    return new Found(p, n, f.Window, _refs.Add(p, f.Window, TreeFormatter.Line(n, new FormatOptions(), null)));
            }
        }
        catch (COMException) { }
        return f;
    }

    /// <summary>A data grid cell of WPF, Avalonia or the Windows Community Toolkit (WinUI).</summary>
    private static bool IsGridCell(UiNode n) => string.Equals(n.ClassName, "DataGridCell", StringComparison.Ordinal);

    /// <summary>"On" or "Off" in the words a caller may use for a check box's value; null for anything else.</summary>
    internal static bool? ParseOnOff(string? s) => s?.Trim().ToLowerInvariant() switch
    {
        "on" or "true" or "1" or "yes" or "checked" => true,
        "off" or "false" or "0" or "no" or "unchecked" => false,
        _ => null,
    };

    /// <summary>A number written the invariant way ("1.5") or the user's way ("1,5"); null for anything else.</summary>
    internal static double? TryParseNumber(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = s.Trim();
        if (double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)) return d;
        if (double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out d)) return d;
        return null;
    }

    /// <summary>
    /// The value read back is the one written: the same text, the same lines with other line ends (Qt keeps
    /// "\n", WinUI "\r"), or the same number written another way (a Qt spin box reads "45,00" after "45").
    /// </summary>
    internal static bool SameValue(string? readBack, string value)
    {
        if (readBack is null) return false;
        if (readBack == value) return true;
        static string Lines(string s) => s.Replace("\r\n", "\n").Replace('\r', '\n');
        if (Lines(readBack) == Lines(value)) return true;
        return TryParseNumber(readBack) is { } a && TryParseNumber(value) is { } b && Math.Abs(a - b) < 1e-9;
    }

    /// <summary>Whether an item's container lets several items be selected (where a check is the selection).</summary>
    private bool SelectsMany(IUIAutomationSelectionItemPattern si)
    {
        try
        {
            return si.CurrentSelectionContainer is { } container
                   && _uia.Pattern<IUIAutomationSelectionPattern>(container, UiaIds.SelectionPattern) is { } sp
                   && sp.CurrentCanSelectMultiple != 0;
        }
        catch (COMException) { return false; }
    }

    /// <summary>
    /// A native menu item's place among its menu's items (separators left out: the menu's keys skip them), the
    /// item highlighted now (-1 for none: a menu opened by a click has none, one opened by the keyboard has the
    /// first) and how many items there are. The menu ignores Home (measured: Home, Down chose the first item).
    /// </summary>
    private (int Position, int Highlighted, int Count)? MenuPlace(Found f)
    {
        try
        {
            if (_uia.Parent(f.Element) is not { } menu) return null;
            var key = RuntimeKey(f.Element);
            int position = -1, highlighted = -1, count = 0;
            foreach (var child in _uia.Children(menu))
            {
                var c = _uia.ToNode(child);
                if (!c.Is("MenuItem")) continue;
                var same = key is not null ? RuntimeKey(child) == key : string.Equals(c.Name, f.Node.Name, StringComparison.Ordinal);
                if (same) position = count;
                var state = _uia.Pattern<IUIAutomationLegacyIAccessiblePattern>(child, UiaIds.LegacyIAccessiblePattern) is { } lp ? SafeGetStruct(() => lp.CurrentState) : 0u;
                if ((state & (0x0004 | 0x0080)) != 0) highlighted = count; // STATE_SYSTEM_FOCUSED, STATE_SYSTEM_HOTTRACKED
                count++;
            }
            return position < 0 ? null : (position, highlighted, count);
        }
        catch (COMException) { return null; }
    }

    /// <summary>The Down presses that move a menu's highlight to <paramref name="position"/>: from no highlight the
    /// first press highlights the first item; the highlight wraps from the last item to the first.</summary>
    internal static int MenuDowns(int position, int highlighted, int count)
        => highlighted < 0 ? position + 1
           : position >= highlighted ? position - highlighted
           : count - highlighted + position;

    /// <summary>An action done by another (set_value on a check box toggles it), reported as a set.</summary>
    private static object Routed(string method, object inner)
    {
        var status = inner.GetType().GetProperty("status")?.GetValue(inner) as string;
        return new
        {
            status = status is "toggled" or "selected" ? "set" : "set_unconfirmed",
            method,
            result = inner,
        };
    }

    // ======================= actions =======================

    public object Invoke(TargetSpec target, string? reference, Selector? selector, int? index, bool contextMenu = false)
    {
        var scope = Desktop.Resolve(target);
        var f = ResolveOne(scope, reference, selector, index, "Invoke", "Toggle", "SelectionItem", "ExpandCollapse");
        if (!f.Node.IsEnabled) throw new ToolException($"[{f.Ref}] is disabled.");
        if (contextMenu)
        {
            var window = WindowOf(f) ?? throw new ToolException($"[{f.Ref}] has no window of its own or of a parent to ask for a context menu.");
            var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
            var (x, y) = ((r.left + r.right) / 2, (r.top + r.bottom) / 2);
            string how;
            bool posted;
            if (f.Node.NativeWindowHandle == 0 && !IsServedByWindowsProxy(f.Node) && r.right > r.left)
            {
                // Drawn by a window it shares (Avalonia, Qt, WPF): with -1 an app opens the menu of whatever has
                // keyboard focus, and at a position Avalonia, Qt and WPF ignore WM_CONTEXTMENU (measured); their
                // menus open on the right button's release.
                how = "WM_RBUTTONDOWN/UP (posted at the element)";
                posted = Native.ControlMessages.PostRightClick(window, x, y);
            }
            else if (f.Node.NativeWindowHandle == 0 && r.right > r.left)
            {
                // A windowless item of a native control (a list view's row): the menu of what is at that point.
                how = "WM_CONTEXTMENU (posted at the element)";
                posted = Native.ControlMessages.PostContextMenuAt(window, x, y);
            }
            else
            {
                how = "WM_CONTEXTMENU (posted)";
                posted = Native.ControlMessages.PostContextMenu(window);
            }
            if (!posted) throw new ToolException($"[{f.Ref}]'s window did not take the posted messages.");
            return new
            {
                status = "context_menu_requested",
                method = how,
                element = ElementDto(f.Ref, f.Node, f.Window),
                note = "The menu opens as a window of its own: find its items with find_elements(control_type='MenuItem') and invoke one.",
            };
        }

        // An item of an open native popup menu: Windows' menu proxy carries out Invoke as a REAL mouse click
        // (measured on a TrackPopupMenu menu: two cursor moves and a button press). The menu's keys choose it.
        if (IsServedByWindowsProxy(f.Node) && f.Node.Is("MenuItem") && WindowOf(f) is { } menuWindow
            && Native.User32.GetClassName(menuWindow) == "#32768")
        {
            var place = MenuPlace(f) ?? throw new ToolException($"[{f.Ref}]'s place in its menu could not be read.");
            var downs = MenuDowns(place.Position, place.Highlighted, place.Count);
            var keys = Enumerable.Repeat(Native.ControlMessages.MenuKey.Down, downs).Append(Native.ControlMessages.MenuKey.Return);
            if (!Native.ControlMessages.PostMenuKeys(menuWindow, keys)) throw new ToolException($"The menu of [{f.Ref}] did not take the posted keys.");
            return Posted(f, $"Down x{downs}, Enter (posted to the menu window)");
        }
        // A native link (SysLink): Windows' proxy carries out Invoke as a real mouse click; a posted click is a message.
        if (IsServedByWindowsProxy(f.Node) && WindowOf(f) is { } linkWindow
            && Native.User32.GetClassName(linkWindow).Equals("SysLink", StringComparison.OrdinalIgnoreCase))
        {
            var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
            if (r.right <= r.left || !Native.ControlMessages.PostLeftClick(linkWindow, (r.left + r.right) / 2, (r.top + r.bottom) / 2))
                throw new ToolException($"[{f.Ref}] has no position on screen to click the link at.");
            return Posted(f, "WM_LBUTTONDOWN/UP (posted to the link window)");
        }
        // A native tool bar button (ToolbarWindow32): the proxy's Invoke sends WM_COMMAND, which neither toggles a
        // check button nor opens a drop-down. An MFC feature-pack bar (CMFCToolBar, its menus' bars) runs the
        // command inside the UIA call, so a dialog it opens blocks every later call. A click on the button does
        // what a person's click does, from the app's own message loop.
        if (IsServedByWindowsProxy(f.Node) && f.Node.NativeWindowHandle == 0 && (f.Node.Is("Button") || f.Node.Is("SplitButton") || f.Node.Is("MenuItem"))
            && WindowOf(f) is { } toolbar && IsToolBarItem(f, toolbar))
        {
            var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
            if (r.right > r.left && Native.ControlMessages.PostLeftClick(toolbar, (r.left + r.right) / 2, (r.top + r.bottom) / 2))
                return Posted(f, "WM_LBUTTONDOWN/UP (posted to its tool bar window)");
        }
        // A column header that Windows' proxy serves (a native list view's, an MFC list control's): the proxy carries
        // out Invoke as a REAL mouse click (measured 2026-12-15: four cursor moves per invoke). A posted click on the
        // header window at the column is what a person's click sends, to that window only.
        if (IsServedByWindowsProxy(f.Node) && f.Node.NativeWindowHandle == 0 && f.Node.Is("HeaderItem") && WindowOf(f) is { } header)
        {
            var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
            if (r.right <= r.left || !Native.ControlMessages.PostLeftClick(header, (r.left + r.right) / 2, (r.top + r.bottom) / 2))
                throw new ToolException($"[{f.Ref}] has no position on screen to click the column header at.");
            return Posted(f, "WM_LBUTTONDOWN/UP (posted to the header window)");
        }
        // A Qt tool button: Qt runs its click inside the UIA call (a QPushButton's runs later), so a dialog it opens
        // blocks every later call (measured). Qt draws every widget in its top-level window and takes a posted
        // click there.
        if (string.Equals(f.Node.FrameworkId, "Qt", StringComparison.Ordinal) && string.Equals(f.Node.ClassName, "QToolButton", StringComparison.Ordinal)
            && WindowOf(f) is { } qtWindow)
        {
            var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
            if (r.right > r.left && Native.ControlMessages.PostLeftClick(qtWindow, (r.left + r.right) / 2, (r.top + r.bottom) / 2))
                return Posted(f, "WM_LBUTTONDOWN/UP (posted to its Qt window)");
        }

        // WinForms runs a click inside the UIA call: a click that opens a modal dialog would hold the
        // call, and every later UIA call into the app, until the dialog closes. A posted message lets
        // the app run the click from its own message loop (see Native.ControlMessages).
        if (IsWinFormsButtonWindow(f.Node))
        {
            if (!Native.ControlMessages.PostButtonClick((nint)f.Node.NativeWindowHandle))
                throw new ToolException($"[{f.Ref}] did not take the posted BM_CLICK (its window is gone?).");
            return Posted(f, "BM_CLICK (posted)");
        }
        // A native button (Win32, MFC, wxWidgets): the proxy's Invoke blocks while the click's dialog is open (1 s
        // to 6 s measured on Win32), and a click focuses the button first, which activates a window in the
        // background: wxWidgets then moves focus and the button drops the click (measured). A push button's click
        // reaches the app as WM_COMMAND BN_CLICKED to its parent: posted, without the focus change. A check box or
        // radio button changes its own state, so it gets the click itself (BM_CLICK, posted).
        if (NativeButtonKind(f.Node) is { } kind)
        {
            var hwnd = (nint)f.Node.NativeWindowHandle;
            var ok = kind == NativeButton.Push ? Native.ControlMessages.PostButtonCommand(hwnd) : Native.ControlMessages.PostButtonClick(hwnd);
            if (!ok) throw new ToolException($"[{f.Ref}] or its parent did not take the posted message (its window is gone?).");
            return Posted(f, kind == NativeButton.Push ? "WM_COMMAND BN_CLICKED (posted to its parent)" : "BM_CLICK (posted)");
        }
        if (ToolStripHost(f) is { } host)
        {
            var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
            if (r.right > r.left && r.bottom > r.top)
            {
                if (!Native.ControlMessages.PostLeftClick(host, (r.left + r.right) / 2, (r.top + r.bottom) / 2))
                    throw new ToolException($"The toolbar window of [{f.Ref}] did not take the posted mouse-button messages.");
                return Posted(f, "WM_LBUTTONDOWN/UP (posted to its toolbar window)");
            }
        }
        // A menu item that opens a submenu and offers nothing else to press: expanding opens it. Not where it has a
        // default action: WPF's opens the submenu the way a click does, while WPF's expand opens a popup that closes
        // again at once in a window that is not active (measured 2026-12-15).
        if (f.Node.Is("MenuItem") && f.Node.Has("ExpandCollapse") && f.Node.ExpandCollapseState is "Collapsed" or "PartiallyExpanded"
            && !IsServedByWindowsProxy(f.Node) && !f.Node.Has("Invoke")
            && string.IsNullOrEmpty(_uia.Pattern<IUIAutomationLegacyIAccessiblePattern>(f.Element, UiaIds.LegacyIAccessiblePattern) is { } legacy ? SafeGet(() => legacy.CurrentDefaultAction) : null)
            && _uia.Pattern<IUIAutomationExpandCollapsePattern>(f.Element, UiaIds.ExpandCollapsePattern) is { } submenu)
        {
            var done = RunBounded(submenu.Expand, ActionWait, "ExpandCollapsePattern.Expand");
            return new
            {
                status = done ? "expanded" : "expand_pending",
                method = "ExpandCollapsePattern.Expand (a menu item with a submenu)",
                element = done ? FreshDto(f) : ElementDto(f.Ref, f.Node, f.Window),
                note = "Its submenu's items are found with find_elements(control_type='MenuItem').",
            };
        }
        // A data grid cell holds the real button; an element without an invoke-like pattern may hold one.
        if (IsGridCell(f.Node) || !(f.Node.Has("Invoke") || f.Node.Has("Toggle") || f.Node.Has("SelectionItem")))
            f = Retarget(f, "Invoke");

        string method;
        Action act;
        if (_uia.Pattern<IUIAutomationInvokePattern>(f.Element, UiaIds.InvokePattern) is { } ip)
        {
            method = "InvokePattern.Invoke";
            act = ip.Invoke;
        }
        else if (_uia.Pattern<IUIAutomationTogglePattern>(f.Element, UiaIds.TogglePattern) is { } tp)
        {
            method = "TogglePattern.Toggle";
            act = tp.Toggle;
        }
        else if (_uia.Pattern<IUIAutomationSelectionItemPattern>(f.Element, UiaIds.SelectionItemPattern) is { } sp)
        {
            method = "SelectionItemPattern.Select";
            act = sp.Select;
        }
        else if (_uia.Pattern<IUIAutomationLegacyIAccessiblePattern>(f.Element, UiaIds.LegacyIAccessiblePattern) is { } lp
                 && !string.IsNullOrEmpty(SafeGet(() => lp.CurrentDefaultAction)))
        {
            if (IsServedByWindowsProxy(f.Node))
                throw new ToolException($"[{f.Ref}] offers only its MSAA default action, and Windows' own proxy serves it: those proxies may carry out a default action as a real mouse click (measured on the tab control), which this server never does.");
            method = "LegacyIAccessiblePattern.DoDefaultAction";
            act = lp.DoDefaultAction;
        }
        else throw new ToolException($"[{f.Ref}] supports no invoke-like pattern (patterns: {string.Join(", ", f.Node.Patterns)}).");

        var completed = RunBounded(act, ActionWait, method);
        return new
        {
            status = completed ? "invoked" : "invoked_pending",
            method,
            element = completed ? FreshDto(f) : ElementDto(f.Ref, f.Node, f.Window),
            note = completed ? null : "The call has not returned yet; the target is probably showing a modal window. Use list_windows or wait_for.",
        };
    }

    /// <summary>A windowless item of a tool bar window: a native tool bar's (ToolbarWindow32), or any item whose
    /// parent is a ToolBar drawn by that window (MFC's feature-pack bars).</summary>
    private bool IsToolBarItem(Found f, nint window)
    {
        if (Native.User32.GetClassName(window).Equals("ToolbarWindow32", StringComparison.OrdinalIgnoreCase)) return true;
        try
        {
            // MFC's feature-pack bars show as a Pane of class "Afx:ToolBar:...".
            return _uia.Parent(f.Element) is { } parent && _uia.ToNode(parent) is { } p && p.NativeWindowHandle == window
                   && (p.Is("ToolBar") || p.ClassName?.Contains("ToolBar", StringComparison.OrdinalIgnoreCase) == true);
        }
        catch (COMException) { return false; }
    }

    /// <summary>An open menu's window: a native menu (#32768) or a WinForms drop-down (its class style 0x20808).</summary>
    private static bool IsMenuWindow(nint hwnd)
    {
        var cls = Native.User32.GetClassName(hwnd);
        return cls == "#32768" || (cls.StartsWith("WindowsForms10.Window.20808.", StringComparison.Ordinal));
    }

    /// <summary>
    /// Whether a list comes from one of Windows' own proxies (".NET Framework" WinForms lists: "Microsoft:
    /// ListView Proxy"), read from UIA's provider description of the list alone: asking for its rows would
    /// make the app produce them.
    /// </summary>
    internal bool ServedByWindowsListProxy(IUIAutomationElement list)
    {
        string? description;
        try { description = list.GetCurrentPropertyValue(UiaIds.ProviderDescription) as string; }
        catch (COMException) { return true; }
        return IsWindowsProxyDescription(description);
    }

    /// <summary>The main provider part of a provider description names one of Windows' proxies
    /// (every window also has an "HWND Proxy" and a "Non-Client Proxy" around it; those do not count).</summary>
    internal static bool IsWindowsProxyDescription(string? description)
    {
        if (string.IsNullOrEmpty(description)) return true;
        var main = description.Split("; Nonclient", 2)[0].Split("; Hwnd", 2)[0];
        return main.Contains(" Proxy (unmanaged", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The element's own window, else its nearest parent's, or null.</summary>
    private nint? WindowOf(Found f)
    {
        if (f.Node.NativeWindowHandle != 0) return (nint)f.Node.NativeWindowHandle;
        var el = f.Element;
        for (var i = 0; i < 10; i++)
        {
            IUIAutomationElement? parent;
            try { parent = _uia.Parent(el); }
            catch (COMException) { return null; }
            if (parent is null) return null;
            var n = _uia.ToNode(parent);
            if (n.NativeWindowHandle != 0) return (nint)n.NativeWindowHandle;
            el = parent;
        }
        return null;
    }

    private object Posted(Found f, string method) => new
    {
        status = "invoked",
        method,
        element = ElementDto(f.Ref, f.Node, f.Window),
        note = "Posted: the app runs the click from its own message loop. If it opens a dialog, wait_for(kind=modal) finds it.",
    };

    /// <summary>A WinForms button, check box or radio button with its own BUTTON window.</summary>
    internal static bool IsWinFormsButtonWindow(UiNode n)
        => n.NativeWindowHandle != 0
           && string.Equals(n.FrameworkId, "WinForm", StringComparison.Ordinal)
           && (n.Is("Button") || n.Is("CheckBox") || n.Is("RadioButton"))
           && n.ClassName is { } c && c.StartsWith("WindowsForms10.", StringComparison.Ordinal)
           && c.Contains(".BUTTON.", StringComparison.OrdinalIgnoreCase);

    internal enum NativeButton { Push, Check }

    /// <summary>
    /// A native Win32 button window ("Button" class, served by Windows' proxy): a push button (push, split or
    /// command link) or one that keeps a state (check box, radio button). Null for anything else, a group box too.
    /// </summary>
    internal static NativeButton? NativeButtonKind(UiNode n)
    {
        if (n.NativeWindowHandle == 0 || !IsServedByWindowsProxy(n) || !string.Equals(n.ClassName, "Button", StringComparison.OrdinalIgnoreCase)) return null;
        return NativeButtonKindOfStyle(Native.User32.GetStyle((nint)n.NativeWindowHandle));
    }

    /// <summary>The kind of a native button from its style's BS_TYPEMASK bits.</summary>
    internal static NativeButton? NativeButtonKindOfStyle(int style) => (style & 0xF) switch
    {
        0 or 1 or 0xC or 0xD or 0xE or 0xF => NativeButton.Push, // BS_(DEF)PUSHBUTTON, BS_(DEF)SPLITBUTTON, BS_(DEF)COMMANDLINK
        2 or 3 or 4 or 5 or 6 or 9 => NativeButton.Check,        // check boxes, three-state boxes, radio buttons
        _ => null,                                               // group box, owner-drawn, user button
    };

    /// <summary>Served by Windows' own UIA/MSAA proxies rather than by the app: no framework id, or Win32.</summary>
    internal static bool IsServedByWindowsProxy(UiNode n) => n.FrameworkId is null || string.Equals(n.FrameworkId, "Win32", StringComparison.Ordinal);

    /// <summary>The window of the WinForms toolbar or menu that holds a windowless item, or null.</summary>
    private nint? ToolStripHost(Found f)
    {
        if (f.Node.NativeWindowHandle != 0 || !(f.Node.Is("Button") || f.Node.Is("MenuItem") || f.Node.Is("SplitButton") || f.Node.Is("CheckBox"))) return null;
        IUIAutomationElement? parent;
        try { parent = _uia.Parent(f.Element); }
        catch (COMException) { return null; }
        if (parent is null) return null;
        var p = _uia.ToNode(parent);
        var isStrip = p.Is("ToolBar") || p.Is("MenuBar") || p.Is("Menu");
        return isStrip && p.NativeWindowHandle != 0 && string.Equals(p.FrameworkId, "WinForm", StringComparison.Ordinal)
               && p.ClassName is { } c && c.StartsWith("WindowsForms10.", StringComparison.Ordinal)
            ? (nint)p.NativeWindowHandle
            : null;
    }

    /// <summary>
    /// An item of a Win32 list box that Windows' proxy serves: its UIA selection tells the app nothing
    /// (measured: WinForms on .NET Framework). Returns the list box's window, the item's index and whether
    /// the list box selects several items, or null.
    /// </summary>
    private (nint List, int Index, bool Multi)? Win32ListItem(IUIAutomationElement item, UiNode node)
    {
        if (!node.Is("ListItem") || !IsServedByWindowsProxy(node)) return null;
        try
        {
            if (_uia.Parent(item) is not { } parent) return null;
            var p = _uia.ToNode(parent);
            if (!p.Is("List") || p.NativeWindowHandle == 0 || p.ClassName?.Contains("LISTBOX", StringComparison.OrdinalIgnoreCase) != true) return null;
            var key = RuntimeKey(item);
            var index = 0;
            foreach (var child in _uia.Children(parent))
            {
                var c = _uia.ToNode(child);
                if (!c.Is("ListItem")) continue;
                var same = key is not null ? RuntimeKey(child) == key : string.Equals(c.Name, node.Name, StringComparison.Ordinal);
                if (same)
                {
                    var style = Native.User32.GetStyle((nint)p.NativeWindowHandle);
                    return ((nint)p.NativeWindowHandle, index, (style & (0x0008 | 0x0800)) != 0); // LBS_MULTIPLESEL, LBS_EXTENDEDSEL
                }
                index++;
            }
        }
        catch (COMException) { }
        return null;
    }

    /// <summary>
    /// A tab of a Win32 tab control served by Windows' proxy: its UIA selection changes the highlight
    /// without telling the app. Returns the tab control's window and the tab's index, or null.
    /// </summary>
    private (nint Tab, int Index)? Win32Tab(IUIAutomationElement item, UiNode node)
    {
        if (!node.Is("TabItem") || !IsServedByWindowsProxy(node)) return null;
        try
        {
            if (_uia.Parent(item) is not { } parent) return null;
            var p = _uia.ToNode(parent);
            // wxWidgets registers its tab control as "_wx_SysTabCtl32", a superclass of SysTabControl32.
            if (!p.Is("Tab") || p.NativeWindowHandle == 0 || p.ClassName is not { } tabClass
                || !(tabClass.Contains("SysTabControl32", StringComparison.OrdinalIgnoreCase) || tabClass.Contains("SysTabCtl32", StringComparison.OrdinalIgnoreCase))) return null;
            // Tabs that Windows' proxy serves may have no readable runtime id: then the name decides.
            var key = RuntimeKey(item);
            var index = 0;
            foreach (var child in _uia.Children(parent))
            {
                var c = _uia.ToNode(child);
                if (!c.Is("TabItem")) continue;
                var same = key is not null
                    ? RuntimeKey(child) == key
                    : string.Equals(c.Name, node.Name, StringComparison.Ordinal);
                if (same) return ((nint)p.NativeWindowHandle, index);
                index++;
            }
        }
        catch (COMException) { }
        return null;
    }

    // ======================= tables =======================

    /// <summary>
    /// One cell of a table, list view or data grid, by a value in its row and its column's header. Cell
    /// names are of no use here (a WinForms data grid names them "Value Zeile 249, Nicht sortiert." in
    /// German). The column is the header's position in its header row; the row is the element that reads
    /// <paramref name="row"/> (a list view's row) or the row around the cell that does (a data grid's).
    /// </summary>
    public object FindCell(TargetSpec target, string? reference, Selector? tableSelector, int? index, string row, string column)
    {
        var scope = Desktop.Resolve(target);
        var table = ResolveOne(scope, reference, tableSelector, index);
        var a = _uia.Automation;
        var isHeader = a.CreateOrCondition(
            a.CreatePropertyCondition(UiaIds.ControlType, UiaIds.ControlTypeId("HeaderItem")!.Value),
            a.CreatePropertyCondition(UiaIds.ControlType, UiaIds.ControlTypeId("Header")!.Value));
        var named = a.CreateAndCondition(isHeader, a.CreatePropertyConditionEx(UiaIds.Name, column, PropertyConditionFlags.PropertyConditionFlags_IgnoreCase));
        var header = Bounded(() => table.Element.FindFirstBuildCache(TreeScope.TreeScope_Descendants, named, _uia.Cache), "the column header search");
        // A table in a window out of sight: UIA's own search leaves its child windows out, a list view's header among them.
        var leftOut = header is null ? _uia.LeftOutChildWindows(table.Element) : [];
        foreach (var w in leftOut)
        {
            header = Bounded(() => w.FindFirstBuildCache(TreeScope.TreeScope_Subtree, named, _uia.Cache), "the column header search");
            if (header is not null) break;
        }
        if (header is null)
        {
            var found = new List<IUIAutomationElement>();
            foreach (var root in leftOut.Prepend(table.Element))
                if (Bounded(() => root.FindAllBuildCache(root == table.Element ? TreeScope.TreeScope_Descendants : TreeScope.TreeScope_Subtree, isHeader, _uia.Cache), "the header list") is { } all)
                    for (var i = 0; i < Math.Min(all.Length, 30); i++) found.Add(all.GetElement(i));
            var names = found.Select(e => _uia.ToNode(e).Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(20);
            throw new ToolException($"No column named '{column}' in [{table.Ref}]. Headers: {string.Join(", ", names.Select(n => $"'{n}'"))}.");
        }
        var col = IndexAmongSiblings(header) ?? throw new ToolException("The column header's position in its row could not be read.");

        var reads = a.CreateOrCondition(
            a.CreatePropertyConditionEx(UiaIds.Name, row, PropertyConditionFlags.PropertyConditionFlags_IgnoreCase),
            a.CreatePropertyConditionEx(UiaIds.ValueValue, row, PropertyConditionFlags.PropertyConditionFlags_IgnoreCase));
        var hit = Bounded(() => table.Element.FindFirstBuildCache(TreeScope.TreeScope_Descendants, a.CreateAndCondition(reads, a.CreateNotCondition(isHeader)), _uia.Cache), "the row search")
                  ?? throw new ToolException($"No row in [{table.Ref}] has a cell reading '{row}'.");
        var hitNode = _uia.ToNode(hit);
        var rowElement = (hitNode.Is("ListItem") || hitNode.Is("DataItem") || hitNode.Is("TreeItem")) && _uia.Children(hit).Count > col
            ? hit
            : _uia.Parent(hit) ?? throw new ToolException("The row around the cell could not be read.");
        // A WPF data grid row starts with its row header (a HeaderItem); the columns' headers do not count it.
        var cells = _uia.Children(rowElement).Where(c => !_uia.ToNode(c).Is("HeaderItem")).ToList();
        if (col >= cells.Count) throw new ToolException($"The row of '{row}' has {cells.Count} cells; column '{column}' is number {col + 1}.");
        var cell = cells[col];
        var node = _uia.ToNode(cell);
        var r = _refs.Add(cell, table.Window, TreeFormatter.Line(node, new FormatOptions(), null));
        return new { status = "found", row, column, cell = ElementDto(r, node, table.Window) };
    }

    /// <summary>The element's position among its parent's children in the control view, or null.</summary>
    private int? IndexAmongSiblings(IUIAutomationElement el)
    {
        if (_uia.Parent(el) is not { } parent) return null;
        var key = RuntimeKey(el);
        var name = _uia.ToNode(el).Name;
        var siblings = _uia.Children(parent);
        for (var i = 0; i < siblings.Count; i++)
        {
            var same = key is not null ? RuntimeKey(siblings[i]) == key : string.Equals(_uia.ToNode(siblings[i]).Name, name, StringComparison.Ordinal);
            if (same) return i;
        }
        return null;
    }

    /// <summary>A UIA call that may take long, bounded: null when it did not finish in time (it is left to finish).</summary>
    private static T? Bounded<T>(Func<T> call, string what) where T : class
    {
        var task = Task.Run(call);
        try
        {
            if (task.Wait(TimeSpan.FromSeconds(8))) return task.Result;
        }
        catch (AggregateException ae) when (ae.InnerException is COMException ce)
        {
            throw new ToolException($"{what} failed: {DescribeHResult(ce)}");
        }
        UiaClient.Abandon(task);
        throw new ToolException($"{what} did not finish within 8 s (the app answers slowly).");
    }

    public object SetValue(TargetSpec target, string? reference, Selector? selector, int? index, string value, string method)
    {
        var scope = Desktop.Resolve(target);
        var f = ResolveOne(scope, reference, selector, index, "Value", "RangeValue", "Toggle");
        if (IsDateTimePicker(f.Node)) return SetDateTimePicker(f, value);
        // A native up-down control (msctls_updown32): wxWidgets names it, not the edit box beside it. The number
        // goes into the edit box it steps (its buddy), the way a paste does.
        if (method == "auto" && f.Node.NativeWindowHandle != 0 && string.Equals(f.Node.ClassName, "msctls_updown32", StringComparison.OrdinalIgnoreCase)
            && Native.ControlMessages.UpDownBuddy((nint)f.Node.NativeWindowHandle) is var buddy && buddy != 0)
        {
            var buddyEl = _uia.FromHandle(buddy);
            var buddyNode = _uia.ToNode(buddyEl);
            if (IsWin32Edit(buddyNode))
            {
                var how1 = "";
                var back1 = ReplaceInEdit(buddyEl, buddyNode, value, ref how1);
                return new { status = SameValue(back1, value) ? "set" : "set_unconfirmed", method = how1 + " (the up-down control's edit box)", value = back1, element = FreshDto(f) };
            }
        }
        if (method == "auto")
        {
            // A check box or toggle switch set by its value ("True", "On"): WPF, Avalonia and WinUI give it no value.
            if (!f.Node.Has("Value") && f.Node.Has("Toggle") && ParseOnOff(value) is { } on)
                return Routed("TogglePattern (a check box set by its value)", Toggle(target, f.Ref, null, null, on ? "On" : "Off"));
            // A number box or slider without a text value (WinUI's NumberBox): its range value, which the app takes
            // at once; text typed into its edit part waits for a commit that never comes (measured on WinUI 3).
            if (!f.Node.Has("Value") && f.Node.Has("RangeValue") && !IsServedByWindowsProxy(f.Node) && TryParseNumber(value) is { } number
                && _uia.Pattern<IUIAutomationRangeValuePattern>(f.Element, UiaIds.RangeValuePattern) is { } range)
            {
                RunBounded(() => range.SetValue(number), ActionWait, "RangeValuePattern.SetValue", throwOnTimeout: true);
                var now = SafeGetStruct(() => range.CurrentValue);
                return new
                {
                    status = Math.Abs(now - number) < 1e-9 ? "set" : "set_unconfirmed",
                    method = "RangeValuePattern.SetValue",
                    value = now.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    element = FreshDto(f),
                };
            }
            // A combo box that takes no text: choosing the item is what sets it.
            if (f.Node.Is("ComboBox") && !IsWin32Combo(f.Node) && !(f.Node.Has("Value") && f.Node.IsReadOnly != true))
                return Routed("select (a combo box that takes no text)", Select(target, f.Ref, null, null, value, "select"));
            // An Excel cell: its ValuePattern answers and reads back the new value, but the workbook never gets it
            // (the saved file kept the old one). Selected through UIA, then typed into the sheet window and committed.
            if (string.Equals(f.Node.ClassName, "XLSpreadsheetCell", StringComparison.Ordinal))
                return SetExcelCell(f, value);
            // A document that offers UIA only its text but has a window of its own (Word's page, _WwG): its whole text
            // selected through the TextPattern, then the value typed over it as WM_CHAR to that window.
            if (!f.Node.Has("Value") && f.Node.Has("Text") && f.Node.NativeWindowHandle != 0 && !IsWin32Edit(f.Node)
                && _uia.Pattern<IUIAutomationTextPattern>(f.Element, UiaIds.TextPattern) is { } text)
            {
                // Only in Word itself: typing into Outlook's mail editor crashed it (Office 16.0.20625, measured 2026-12-15).
                var process = scope.Find(f.Window)?.Window.ProcessName ?? "";
                if (!string.Equals(process, "WINWORD", StringComparison.OrdinalIgnoreCase))
                    throw new ToolException($"[{f.Ref}] offers only its text (no value to set). Typing into it is done only in Word: the same route crashed Outlook's mail editor.");
                return TypeIntoDocument(f, text, value);
            }
        }
        // An editable Win32 combo box: WM_SETTEXT (UIA's ValuePattern) changes its text without telling the app;
        // its edit part takes the text the way a paste does, and the combo box tells the app (CBN_EDITCHANGE).
        if (method == "auto" && IsWin32Combo(f.Node) && InnerEdit(f.Element) is { } comboEdit && IsWin32Edit(comboEdit.Node))
        {
            var how0 = "";
            var back = ReplaceInEdit(comboEdit.El, comboEdit.Node, value, ref how0);
            return new { status = SameValue(back, value) ? "set" : "set_unconfirmed", method = how0 + " (the combo box's edit)", value = back, element = FreshDto(f) };
        }
        var (el, node, how) = WritableValueTarget(f.Element, f.Node);
        // A Win32 edit box gets its text the way a paste does: the app hears of it (EN_CHANGE). Windows
        // sends no change notification for WM_SETTEXT (UIA's ValuePattern) to a multi-line edit box, and a
        // WinForms masked box ignores it (measured on .NET Framework).
        string? Write(IUIAutomationElement e, UiNode n, ref string how)
            => method == "edit_message" || (method == "auto" && IsWin32Edit(n)) ? ReplaceInEdit(e, n, value, ref how) : WriteValue(e, n, value, how);
        string? readBack;
        try { readBack = Write(el, node, ref how); }
        catch (ToolException) when (method == "auto" && f.Node.Is("ComboBox") && ReferenceEquals(el, f.Element) && InnerEdit(f.Element) is not null)
        {
            // An editable WinUI combo box refuses a value on itself ("not valid in the current state"); its edit takes it.
            readBack = null;
        }
        // A spin box of a WinForms app built for .NET Framework 4.5 takes a value on its outer
        // element without effect (it reads back empty); the number lives in the edit inside.
        if (!SameValue(readBack, value) && method != "edit_message" && ReferenceEquals(el, f.Element) && InnerEdit(f.Element) is { } inner)
        {
            how = "ValuePattern.SetValue (inner Edit)";
            readBack = Write(inner.El, inner.Node, ref how);
        }
        return new
        {
            status = SameValue(readBack, value) ? "set" : "set_unconfirmed",
            method = how,
            value = readBack,
            element = FreshDto(f),
        };
    }

    /// <summary>
    /// Replaces a document's text where UIA offers only its TextPattern: the whole document range is selected through
    /// the pattern (no keyboard, no focus), then the value goes to the document's own window as WM_CHAR. Read back
    /// through the pattern; Word ends a document with a paragraph mark, which is not counted.
    /// </summary>
    private object TypeIntoDocument(Found f, IUIAutomationTextPattern text, string value)
    {
        RunBounded(() => text.DocumentRange.Select(), ActionWait, "TextPattern selection", throwOnTimeout: true);
        if (!Native.ControlMessages.PostChars((nint)f.Node.NativeWindowHandle, value))
            throw new ToolException($"[{f.Ref}]'s window did not take the posted characters.");
        string? Read() => SafeGet(() => text.DocumentRange.GetText(-1))?.TrimEnd('\r', '\n');
        var read = Read();
        for (var i = 0; i < 30 && !SameValue(read, value); i++)
        {
            Thread.Sleep(100);
            read = Read();
        }
        return new
        {
            status = SameValue(read, value) ? "set" : "set_unconfirmed",
            method = "TextPattern selection + WM_CHAR (posted to the document window)",
            value = read,
            element = FreshDto(f),
        };
    }

    /// <summary>
    /// Sets an Excel cell the way a person types into it: the cell selected through UIA, the value posted as WM_CHAR to
    /// the sheet window (EXCEL7) that shows it, then Enter. A formula ("=40+2") reads back as its result.
    /// </summary>
    private object SetExcelCell(Found f, string value)
    {
        var select = _uia.Pattern<IUIAutomationSelectionItemPattern>(f.Element, UiaIds.SelectionItemPattern)
                     ?? throw new ToolException($"[{f.Ref}] cannot be selected (no SelectionItemPattern).");
        var vp = _uia.Pattern<IUIAutomationValuePattern>(f.Element, UiaIds.ValuePattern);
        var before = vp is null ? null : SafeGet(() => vp.CurrentValue);
        RunBounded(select.Select, ActionWait, "SelectionItemPattern.Select", throwOnTimeout: true);
        // Typing at once lost every other value (measured: half of six cells stayed empty, nothing landed elsewhere):
        // wait until Excel reports the cell selected (a fresh lookup), then a moment more.
        var a = _uia.Automation;
        var byAddress = a.CreatePropertyCondition(UiaIds.AutomationId, f.Node.AutomationId ?? "");
        bool Selected()
        {
            try
            {
                return _uia.FromHandle(f.Window).FindFirstBuildCache(TreeScope.TreeScope_Descendants, byAddress, _uia.Cache) is { } now
                       && _uia.ToNode(now).IsSelected == true;
            }
            catch (COMException) { return false; }
        }
        for (var i = 0; i < 20 && !Selected(); i++) Thread.Sleep(50);
        Thread.Sleep(150);
        var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
        var sheet = r.right > r.left ? Native.User32.ChildOfClassAt(f.Window, "EXCEL7", (r.left + r.right) / 2, (r.top + r.bottom) / 2) : 0;
        if (sheet == 0) throw new ToolException($"No Excel sheet window shows [{f.Ref}] (scrolled out of view?).");
        if (!Native.ControlMessages.PostChars(sheet, value) || !Native.ControlMessages.PostEnter(sheet))
            throw new ToolException("Excel's sheet window did not take the posted characters.");
        // Read back through a fresh lookup by the cell's address: Excel's cell elements are snapshots, and the element
        // found before keeps its old value (measured).
        string? read = before;
        var deadline = DateTime.UtcNow.AddSeconds(3);
        do
        {
            Thread.Sleep(150);
            try
            {
                if (_uia.FromHandle(f.Window).FindFirstBuildCache(TreeScope.TreeScope_Descendants, byAddress, _uia.Cache) is { } fresh
                    && _uia.Pattern<IUIAutomationValuePattern>(fresh, UiaIds.ValuePattern) is { } now)
                    read = SafeGet(() => now.CurrentValue);
            }
            catch (COMException) { }
        } while (!(SameValue(read, value) || (value.StartsWith('=') && read != before)) && DateTime.UtcNow < deadline);
        var done = SameValue(read, value) || (value.StartsWith('=') && read != before);
        return new
        {
            status = done ? "set" : "set_unconfirmed",
            method = "SelectionItemPattern.Select + WM_CHAR + Enter (posted to Excel's sheet window)",
            value = read,
            element = FreshDto(f),
        };
    }

    /// <summary>A Win32 combo box with its own window (WinForms' ComboBox is one).</summary>
    internal static bool IsWin32Combo(UiNode n)
        => n.NativeWindowHandle != 0 && n.ClassName?.Contains("COMBOBOX", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// Picks a combo box item that UIA does not show, by window messages to the combo box (see
    /// Native.ControlMessages): WinForms apps built for .NET Framework 4.5 expose a
    /// drop-down list's value but neither its items nor ExpandCollapse.
    /// </summary>
    private object SelectComboByMessage(Found f, string item)
    {
        var hwnd = (nint)f.Node.NativeWindowHandle;
        var items = Native.ControlMessages.ComboItems(hwnd)
                    ?? throw new ToolException($"[{f.Ref}] shows no items to UI Automation and did not answer CB_GETCOUNT/CB_GETLBTEXT (busy, or it does not keep its strings).");
        var index = items.FindIndex(t => string.Equals(Selector.Normalize(t), Selector.Normalize(item), StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            throw new ToolException($"No item named '{item}' in [{f.Ref}]. Its items: {string.Join(", ", items.Select(t => $"'{t}'"))}.");
        if (!Native.ControlMessages.SelectComboItem(hwnd, index))
            throw new ToolException($"[{f.Ref}] did not take CB_SETCURSEL, or its parent did not answer the change notification in time.");
        string? value = null;
        if (_uia.Pattern<IUIAutomationValuePattern>(f.Element, UiaIds.ValuePattern) is { } vp) value = SafeGet(() => vp.CurrentValue);
        return new
        {
            status = value is null || string.Equals(Selector.Normalize(value), Selector.Normalize(item), StringComparison.OrdinalIgnoreCase) ? "selected" : "selected_unconfirmed",
            mode = "select",
            item = items[index],
            method = "CB_SETCURSEL + CBN_SELCHANGE",
            container_value = value,
            element = FreshDto(f),
        };
    }

    /// <summary>A Win32 date/time picker (SysDateTimePick32; WinForms' DateTimePicker is one).</summary>
    internal static bool IsDateTimePicker(UiNode n)
        => n.NativeWindowHandle != 0 && n.ClassName?.Contains("SysDateTimePick32", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>The numeric fields of a picker's text ("24.12.2026 18:30:00" -> 24, 12, 2026, 18, 30, 0);
    /// null when it has fields that are not numbers (month names, AM/PM).</summary>
    internal static List<int>? DateFields(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Any(char.IsLetter)) return null;
        var fields = new List<int>();
        var digits = 0;
        var any = false;
        foreach (var c in text)
        {
            if (char.IsAsciiDigit(c)) { digits = digits * 10 + (c - '0'); any = true; }
            else if (any) { fields.Add(digits); digits = 0; any = false; }
        }
        if (any) fields.Add(digits);
        return fields.Count > 0 ? fields : null;
    }

    /// <summary>The keys that step a picker from <paramref name="from"/> to <paramref name="to"/>, starting on
    /// its first field: Up or Down per unit of difference, Right to the next field. A picker field wraps
    /// without carrying, so the difference of each field is all that counts.</summary>
    internal static List<Native.ControlMessages.Arrow> PickerKeys(IReadOnlyList<int> from, IReadOnlyList<int> to)
    {
        var keys = new List<Native.ControlMessages.Arrow>();
        for (var i = 0; i < from.Count; i++)
        {
            var delta = to[i] - from[i];
            keys.AddRange(Enumerable.Repeat(delta > 0 ? Native.ControlMessages.Arrow.Up : Native.ControlMessages.Arrow.Down, Math.Abs(delta)));
            if (i < from.Count - 1) keys.Add(Native.ControlMessages.Arrow.Right);
        }
        return keys;
    }

    /// <summary>
    /// Sets a date/time picker the way a person does, with messages to that one window: a posted click on its first field, then posted arrow keys field by field. UIA's
    /// ValuePattern does not set a WinForms picker (the value reads back unchanged and the app keeps
    /// its date), and DTM_SETSYSTEMTIME changes only the display. A second pass mends a field the
    /// picker clamped on the way (e.g. 29 February before the year was right).
    /// </summary>
    private object SetDateTimePicker(Found f, string value)
    {
        var hwnd = (nint)f.Node.NativeWindowHandle;
        // The shown text: ValuePattern where the picker has one, else its MSAA value (a picker with an
        // accessible name of its own), else its name (the pickers of such apps have no ValuePattern, and UIA
        // names them with their text, "09:58:22").
        string? Read() => _uia.Pattern<IUIAutomationValuePattern>(f.Element, UiaIds.ValuePattern) is { } vp
            ? SafeGet(() => vp.CurrentValue)
            : _uia.Pattern<IUIAutomationLegacyIAccessiblePattern>(f.Element, UiaIds.LegacyIAccessiblePattern) is { } lp
              && SafeGet(() => lp.CurrentValue) is { Length: > 0 } shown
                ? shown
                : SafeGet(() => f.Element.CurrentName);
        var current = Read();
        var to = DateFields(value);
        var from = DateFields(current);
        if (to is null || from is null || to.Count != from.Count)
            throw new ToolException($"Give the date and time in the picker's own format, as it reads now: '{current}'. " +
                                    "(Pickers that show month names or AM/PM cannot be set.)");
        var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
        if (r.right <= r.left || r.bottom <= r.top) throw new ToolException($"[{f.Ref}] has no position on screen (hidden?); it cannot be set.");
        for (var pass = 0; pass < 2 && !from.SequenceEqual(to); pass++)
        {
            var firstField = (Native.User32.GetStyle(hwnd) & 0x0002) != 0 ? r.left + 26 : r.left + 6; // after the DTS_SHOWNONE check box
            if (!Native.ControlMessages.PostLeftClick(hwnd, firstField, (r.top + r.bottom) / 2)
                || !Native.ControlMessages.PostArrows(hwnd, PickerKeys(from, to)))
                throw new ToolException($"[{f.Ref}] did not take the posted messages (its window is gone?).");
            var expected = to;
            var deadline = DateTime.UtcNow.AddSeconds(2);
            do
            {
                Thread.Sleep(100);
                current = Read();
                from = DateFields(current) ?? from;
            } while (!from.SequenceEqual(expected) && DateTime.UtcNow < deadline);
        }
        return new
        {
            status = from.SequenceEqual(to) ? "set" : "set_unconfirmed",
            method = "posted click and arrow keys (date/time picker)",
            value = current,
            element = FreshDto(f),
        };
    }

    /// <summary>The first writable Edit inside an element (a spin box's or combo box's edit part), or null.</summary>
    private (IUIAutomationElement El, UiNode Node)? InnerEdit(IUIAutomationElement el)
    {
        var cap = _uia.CaptureTree(el, new CaptureOptions(MaxDepth: 4, MaxNodes: 40, MaxListChildren: 0));
        var edit = cap.Root.Descendants().FirstOrDefault(n => n.Is("Edit") && n.Has("Value") && n.IsReadOnly != true);
        return edit is null ? null : (cap.ElementOf(edit), edit);
    }

    /// <summary>The element itself when it has a writable ValuePattern, else its first writable Edit
    /// descendant (a combo box's edit part), else LegacyIAccessible.</summary>
    private (IUIAutomationElement El, UiNode Node, string How) WritableValueTarget(IUIAutomationElement el, UiNode node)
    {
        // A read-only field stays read-only: MSAA's value setter would write it anyway (measured: a WinForms
        // read-only TextBox took a value through LegacyIAccessiblePattern.SetValue).
        if (node.Has("Value") && node.IsReadOnly == true && (node.Is("Edit") || node.Is("Document")))
            throw new ToolException("The field is read-only.");
        if (node.Has("Value") && node.IsReadOnly != true) return (el, node, "ValuePattern.SetValue");
        var cap = _uia.CaptureTree(el, new CaptureOptions(MaxDepth: 4, MaxNodes: 40, MaxListChildren: 0));
        var edit = cap.Root.Descendants().FirstOrDefault(n => n.Is("Edit") && n.Has("Value") && n.IsReadOnly != true);
        if (edit is not null) return (cap.ElementOf(edit), edit, "ValuePattern.SetValue (inner Edit)");
        if (node.Has("LegacyIAccessible")) return (el, node, "LegacyIAccessiblePattern.SetValue");
        throw new ToolException($"The element has no writable value (patterns: {string.Join(", ", node.Patterns)}).");
    }

    /// <summary>
    /// Replaces a Win32 Edit's text with EM_SETSEL + EM_REPLACESEL (see Native.EditControl for why),
    /// then reads it back through ValuePattern.
    /// </summary>
    /// <summary>A Win32 edit box with its own window (class Edit, or a WinForms superclass of it). Windows' proxy
    /// shows a native multi-line edit box as a Document.</summary>
    internal static bool IsWin32Edit(UiNode n)
        => (n.Is("Edit") || n.Is("Document")) && n.NativeWindowHandle != 0 && n.ClassName is { } c
           && (string.Equals(c, "Edit", StringComparison.OrdinalIgnoreCase)
               || (c.StartsWith("WindowsForms10.", StringComparison.Ordinal) && c.Contains(".EDIT.", StringComparison.OrdinalIgnoreCase)));

    private string? ReplaceInEdit(IUIAutomationElement el, UiNode node, string value, ref string how)
    {
        if (!IsWin32Edit(node))
            throw new ToolException($"method=edit_message needs a Win32 Edit control (class Edit with its own window); this is {node.ControlType} class={node.ClassName}.");
        if ((Native.User32.GetStyle((nint)node.NativeWindowHandle) & 0x0800) != 0) throw new ToolException("The field is read-only."); // ES_READONLY
        if (!Native.EditControl.ReplaceAll((nint)node.NativeWindowHandle, value))
            throw new ToolException("The edit control did not answer EM_REPLACESEL (target busy or hung).");
        how = "EM_SETSEL+EM_REPLACESEL";
        var vp = _uia.Pattern<IUIAutomationValuePattern>(el, UiaIds.ValuePattern);
        return vp is null ? null : SafeGet(() => vp.CurrentValue);
    }

    private string? WriteValue(IUIAutomationElement el, UiNode node, string value, string how)
    {
        if (how.StartsWith("ValuePattern", StringComparison.Ordinal))
        {
            var vp = _uia.Pattern<IUIAutomationValuePattern>(el, UiaIds.ValuePattern) ?? throw new ToolException("ValuePattern disappeared.");
            RunBounded(() => vp.SetValue(value), ActionWait, how, throwOnTimeout: true);
            // Some providers show the new value a moment later (a browser's page answers from another process).
            var read = SafeGet(() => vp.CurrentValue);
            for (var i = 0; i < 5 && !SameValue(read, value); i++)
            {
                Thread.Sleep(100);
                read = SafeGet(() => vp.CurrentValue);
            }
            return read;
        }
        var lp = _uia.Pattern<IUIAutomationLegacyIAccessiblePattern>(el, UiaIds.LegacyIAccessiblePattern) ?? throw new ToolException("LegacyIAccessiblePattern disappeared.");
        RunBounded(() => lp.SetValue(value), ActionWait, how, throwOnTimeout: true);
        return SafeGet(() => lp.CurrentValue);
    }

    public object Select(TargetSpec target, string? reference, Selector? selector, int? index, string? item, string mode)
    {
        var scope = Desktop.Resolve(target);
        var f = string.IsNullOrEmpty(item)
            ? ResolveOne(scope, reference, selector, index, "SelectionItem")
            : ResolveOne(scope, reference, selector, index, "Selection", "ExpandCollapse", "Value");
        // A data grid cell holds the real combo box; an item's name may sit on a text inside it.
        if (!string.IsNullOrEmpty(item) && IsGridCell(f.Node)) f = Retarget(f, "ExpandCollapse");
        if (string.IsNullOrEmpty(item) && !f.Node.Has("SelectionItem")) f = Retarget(f, "SelectionItem");
        IUIAutomationElement itemEl = f.Element;
        UiNode itemNode = f.Node;
        var expanded = false;
        if (!string.IsNullOrEmpty(item))
        {
            var pick = FindItem(f.Element, item);
            if (pick is null && _uia.Pattern<IUIAutomationExpandCollapsePattern>(f.Element, UiaIds.ExpandCollapsePattern) is { } ec)
            {
                // A browser's drop-down may refuse to expand while its window is inactive (measured on WebView2:
                // "not valid in the current state"): the routes below still apply.
                try
                {
                    RunBounded(ec.Expand, ActionWait, "ExpandCollapsePattern.Expand", throwOnTimeout: true);
                    expanded = true;
                    pick = FindItem(f.Element, item);
                }
                catch (ToolException) { }
            }
            if (pick is null)
            {
                if (expanded) CollapseQuietly(f.Element);
                if (mode == "select" && IsWin32Combo(f.Node)) return SelectComboByMessage(f, item);
                // A cell or editor that shows no items but takes a value (a data grid's combo box cell).
                if (mode == "select" && f.Node.Has("Value") && f.Node.IsReadOnly != true)
                {
                    var cellValue = _uia.Pattern<IUIAutomationValuePattern>(f.Element, UiaIds.ValuePattern)!;
                    RunBounded(() => cellValue.SetValue(item), ActionWait, "ValuePattern.SetValue", throwOnTimeout: true);
                    var now = SafeGet(() => cellValue.CurrentValue);
                    return new { status = now == item ? "selected" : "selected_unconfirmed", mode, item, method = "ValuePattern.SetValue (no items shown)", container_value = now, element = FreshDto(f) };
                }
                throw new ToolException($"No selectable item named '{item}' under [{f.Ref}].");
            }
            (itemEl, itemNode) = pick.Value;
            // An item that Windows' proxy serves inside a Win32 combo box (WinForms built for .NET Framework 4.5):
            // its UIA selection tells the app nothing; the combo box messages do.
            if (mode == "select" && IsWin32Combo(f.Node) && IsServedByWindowsProxy(itemNode))
            {
                if (expanded) CollapseQuietly(f.Element);
                return SelectComboByMessage(f, item);
            }
        }
        // A WinForms radio button: UIA's selection leaves the app's Checked unchanged (measured on .NET
        // Framework and .NET 10); a click is what the app hears.
        if (mode == "select" && itemNode.Is("RadioButton") && IsWinFormsButtonWindow(itemNode))
        {
            if (!Native.ControlMessages.PostButtonClick((nint)itemNode.NativeWindowHandle)) throw new ToolException("The radio button did not take the posted BM_CLICK.");
            return new { status = "selected", mode, item = itemNode.Name, method = "BM_CLICK (posted)", element = FreshDto(f) };
        }
        if (Win32ListItem(itemEl, itemNode) is { } li)
        {
            if (!Native.ControlMessages.SelectListItem(li.List, li.Index, li.Multi, mode))
                throw new ToolException(mode == "remove" && !li.Multi ? "A single-select list box has no selection to remove an item from." : "The list box did not take the selection, or its parent did not answer the notification.");
            return new { status = mode == "remove" ? "removed" : "selected", mode, item = itemNode.Name, method = li.Multi ? "LB_SETSEL + LBN_SELCHANGE" : "LB_SETCURSEL + LBN_SELCHANGE", element = FreshDto(f) };
        }
        if (mode == "select" && Win32Tab(itemEl, itemNode) is { } tab)
        {
            var after = Native.ControlMessages.SelectTab(tab.Tab, tab.Index);
            if (after < 0) throw new ToolException("The tab control did not answer TCM_SETCURFOCUS in time (the app is busy or showing a dialog).");
            if (after != tab.Index) throw new ToolException($"The app kept tab {after} selected instead of tab {tab.Index} ('{itemNode.Name}'); it may refuse the change.");
            return new
            {
                status = "selected",
                mode,
                item = itemNode.Name,
                method = "TCM_SETCURFOCUS",
                tab_index = tab.Index,
                tab_control = Hwnd.Format(tab.Tab),
                element = FreshDto(f),
            };
        }
        var sp = _uia.Pattern<IUIAutomationSelectionItemPattern>(itemEl, UiaIds.SelectionItemPattern);
        // A tab the framework draws itself and cannot select through UIA (MFC's CMFCTabCtrl answers "Value does not
        // fall within the expected range", and its default action picks the next tab): a click on the tab.
        if (mode == "select" && itemNode.Is("TabItem") && itemNode.NativeWindowHandle == 0)
        {
            string? failed = null;
            if (sp is not null)
            {
                try { RunBounded(sp.Select, ActionWait, "SelectionItemPattern", throwOnTimeout: true); }
                catch (ToolException e) { failed = e.Message; }
            }
            if (sp is null || failed is not null)
            {
                var tabFound = new Found(itemEl, itemNode, f.Window, f.Ref);
                var r = SafeGetStruct(() => itemEl.CurrentBoundingRectangle);
                if (WindowOf(tabFound) is not { } tabWindow || r.right <= r.left || !Native.ControlMessages.PostLeftClick(tabWindow, (r.left + r.right) / 2, (r.top + r.bottom) / 2))
                    throw new ToolException(failed ?? "The tab cannot be selected: no SelectionItemPattern and no position on screen.");
                Thread.Sleep(150);
                return new { status = "selected", mode, item = itemNode.Name, method = "WM_LBUTTONDOWN/UP (posted at the tab)", element = FreshDto(f) };
            }
            return new { status = "selected", mode, item = itemNode.Name, element = FreshDto(f) };
        }
        if (sp is null) throw new ToolException("The element does not support SelectionItemPattern; pass item= to pick a child of a list or combo box.");
        Action act = mode switch
        {
            "add" => sp.AddToSelection,
            "remove" => sp.RemoveFromSelection,
            _ => sp.Select,
        };
        RunBounded(act, ActionWait, "SelectionItemPattern", throwOnTimeout: true);
        if (expanded) CollapseQuietly(f.Element);
        string? containerValue = null;
        if (_uia.Pattern<IUIAutomationValuePattern>(f.Element, UiaIds.ValuePattern) is { } vp) containerValue = SafeGet(() => vp.CurrentValue);
        return new
        {
            status = "selected",
            mode,
            item = itemNode.Name,
            container_value = containerValue,
            element = FreshDto(f),
        };
    }

    private (IUIAutomationElement, UiNode)? FindItem(IUIAutomationElement container, string item)
    {
        // A list that can look an item up itself (ItemContainerPattern) does it without producing every
        // item first; a virtual list holds only the items on screen and finds the others this way.
        if (_uia.Pattern<IUIAutomationItemContainerPattern>(container, UiaIds.ItemContainerPattern) is { } ic)
        {
            var lookup = Task.Run(() => ic.FindItemByProperty(null, UiaIds.Name, item));
            try
            {
                if (!lookup.Wait(TimeSpan.FromSeconds(8))) UiaClient.Abandon(lookup);
                else if (lookup.Result is { } found)
                {
                    _uia.Pattern<IUIAutomationVirtualizedItemPattern>(found, UiaIds.VirtualizedItemPattern)?.Realize();
                    // Looked up again once realized: the element found before may now stand for a recycled
                    // container showing another item (WinUI answered "Item 00038" for "Item 09999").
                    var realized = ic.FindItemByProperty(null, UiaIds.Name, item) ?? found;
                    var fresh = _uia.Refresh(realized);
                    var node = _uia.ToNode(fresh);
                    if (node.Has("SelectionItem")) return (fresh, node);
                }
            }
            catch (Exception e) when (e is COMException or AggregateException) { /* fall through */ }
        }
        // A long list that Windows' proxy serves is not searched through: the app would have to produce
        // every row, and a search cannot be stopped once started (a .NET Framework virtual list of 100,000 rows
        // hung its app). A list that serves its own rows (.NET 10) finds one at once.
        if (_uia.RowCount(container) is > UiaClient.SearchMaxListRows and var rows
            && ServedByWindowsListProxy(container))
            throw new ToolException($"The list has {rows} rows and could not look '{item}' up itself (no ItemContainerPattern answer); searching through it would keep the app busy for minutes.");
        // Else a search by name in the target: finds an item anywhere in a long list (the walk below stops at 2,000).
        try
        {
            var a = _uia.Automation;
            var condition = a.CreateAndCondition(
                a.CreatePropertyConditionEx(UiaIds.Name, item, PropertyConditionFlags.PropertyConditionFlags_IgnoreCase),
                a.CreatePropertyCondition(UiaIds.IsSelectionItemPatternAvailable, true));
            var search = Task.Run(() => container.FindFirstBuildCache(TreeScope.TreeScope_Descendants, condition, _uia.Cache));
            if (!search.Wait(TimeSpan.FromSeconds(8))) UiaClient.Abandon(search);
            else if (search.Result is { } hit) return (hit, _uia.ToNode(hit));
        }
        catch (Exception e) when (e is COMException or AggregateException) { /* fall through */ }
        // Names with a mnemonic ("&Open") and providers that ignore the case flag.
        var cap = _uia.CaptureTree(container, new CaptureOptions(MaxDepth: 4, MaxNodes: 2000, MaxListChildren: 2000, SkipOffscreenSubtrees: false));
        var n = cap.Root.Descendants().FirstOrDefault(d => d.Has("SelectionItem") && Selector.NameEquals(d.Name, item));
        return n is null ? null : (cap.ElementOf(n), n);
    }

    private void CollapseQuietly(IUIAutomationElement el)
    {
        try { _uia.Pattern<IUIAutomationExpandCollapsePattern>(el, UiaIds.ExpandCollapsePattern)?.Collapse(); }
        catch (COMException) { }
    }

    public object Toggle(TargetSpec target, string? reference, Selector? selector, int? index, string? state)
    {
        var scope = Desktop.Resolve(target);
        var f = ResolveOne(scope, reference, selector, index, "Toggle");
        // A date/time picker's check box: UIA's toggle (where offered) tells a WinForms app nothing; a click on
        // the box, at the picker's left edge, is what the app hears.
        if (IsDateTimePicker(f.Node) && (Native.User32.GetStyle((nint)f.Node.NativeWindowHandle) & 0x0002) != 0) // DTS_SHOWNONE
        {
            var on = SafeGetStruct(() => _uia.Pattern<IUIAutomationTogglePattern>(f.Element, UiaIds.TogglePattern)?.CurrentToggleState ?? ToggleState.ToggleState_Indeterminate);
            var wantOn = state?.Trim() is { Length: > 0 } w ? string.Equals(w, "On", StringComparison.OrdinalIgnoreCase) : (bool?)null;
            var known = on != ToggleState.ToggleState_Indeterminate;
            if (wantOn is null || !known || (on == ToggleState.ToggleState_On) != wantOn)
            {
                var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
                if (!Native.ControlMessages.PostLeftClick((nint)f.Node.NativeWindowHandle, r.left + 8, (r.top + r.bottom) / 2))
                    throw new ToolException($"[{f.Ref}] did not take the posted click on its check box.");
            }
            return new { status = "toggled", method = "posted click on the picker's check box", state = wantOn is null ? null : wantOn.Value ? "On" : "Off", element = FreshDto(f) };
        }
        // The check box inside a data grid cell or list item, or the item around a check box's text.
        if (IsGridCell(f.Node) || !f.Node.Has("Toggle")) f = Retarget(f, "Toggle");
        var tp = _uia.Pattern<IUIAutomationTogglePattern>(f.Element, UiaIds.TogglePattern);
        // A node's check box in a Win32 tree view (WinForms on .NET Framework): its TogglePattern presses Space
        // on the REAL keyboard (measured: six injected key events per call, and the keys went to whichever
        // window had focus). A click on the check box, left of the node's text, is a message to the tree only.
        if (tp is not null && f.Node.NativeWindowHandle == 0
            && WindowOf(f) is { } tree && Native.User32.GetClassName(tree).Contains("SysTreeView32", StringComparison.OrdinalIgnoreCase))
        {
            var wantedTree = state?.Trim();
            var isOnNow = tp.CurrentToggleState == ToggleState.ToggleState_On;
            if (string.IsNullOrEmpty(wantedTree) || string.Equals(wantedTree, "On", StringComparison.OrdinalIgnoreCase) != isOnNow)
            {
                var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
                if (r.right <= r.left || !Native.ControlMessages.PostLeftClick(tree, r.left - 10, (r.top + r.bottom) / 2))
                    throw new ToolException($"[{f.Ref}] has no position on screen to click its check box at.");
                Thread.Sleep(150);
            }
            var after = _uia.Pattern<IUIAutomationTogglePattern>(_uia.Refresh(f.Element), UiaIds.TogglePattern);
            return new { status = "toggled", method = "posted click on the node's check box", state = after is null ? null : UiaIds.ToggleStateName((int)after.CurrentToggleState), element = FreshDto(f) };
        }
        // A check box cell without TogglePattern (a data grid in an app built for .NET Framework 4.5): its value
        // reads True or False, and its Invoke switches it.
        if (tp is null && _uia.Pattern<IUIAutomationValuePattern>(f.Element, UiaIds.ValuePattern) is { } cell
            && SafeGet(() => cell.CurrentValue) is { } v && bool.TryParse(v, out var isOn)
            && _uia.Pattern<IUIAutomationInvokePattern>(f.Element, UiaIds.InvokePattern) is { } press)
        {
            var wanted0 = state?.Trim();
            if (string.IsNullOrEmpty(wanted0) || string.Equals(wanted0, "On", StringComparison.OrdinalIgnoreCase) != isOn)
                RunBounded(press.Invoke, ActionWait, "InvokePattern.Invoke", throwOnTimeout: true);
            var now = SafeGet(() => cell.CurrentValue);
            return new { status = "toggled", method = "InvokePattern.Invoke (a True/False cell)", state = bool.TryParse(now, out var b) ? (b ? "On" : "Off") : now, element = FreshDto(f) };
        }
        // An item whose check is its selection (a WinUI list or tree in multiple selection mode).
        if (tp is null && _uia.Pattern<IUIAutomationSelectionItemPattern>(f.Element, UiaIds.SelectionItemPattern) is { } si && SelectsMany(si))
        {
            var isSelected = SafeGetStruct(() => si.CurrentIsSelected) != 0;
            var want = ParseOnOff(state);
            if (want is null || want != isSelected)
                RunBounded(isSelected ? si.RemoveFromSelection : si.AddToSelection, ActionWait, "SelectionItemPattern", throwOnTimeout: true);
            var nowSelected = SafeGetStruct(() => si.CurrentIsSelected) != 0;
            return new { status = "toggled", method = "SelectionItemPattern (the item's check is its selection)", state = nowSelected ? "On" : "Off", element = FreshDto(f) };
        }
        if (tp is null) throw new ToolException($"[{f.Ref}] does not support TogglePattern.");
        string Current() => UiaIds.ToggleStateName((int)tp.CurrentToggleState);
        var wanted = state?.Trim();
        if (string.IsNullOrEmpty(wanted)) RunBounded(tp.Toggle, ActionWait, "TogglePattern.Toggle", throwOnTimeout: true);
        else
        {
            for (var i = 0; i < 3 && !string.Equals(Current(), wanted, StringComparison.OrdinalIgnoreCase); i++)
                RunBounded(tp.Toggle, ActionWait, "TogglePattern.Toggle", throwOnTimeout: true);
        }
        return new { status = "toggled", state = Current(), element = FreshDto(f) };
    }

    public object ExpandCollapse(TargetSpec target, string? reference, Selector? selector, int? index, bool expand)
    {
        var scope = Desktop.Resolve(target);
        var f = ResolveOne(scope, reference, selector, index, "ExpandCollapse");
        // A WinForms tool bar's drop-down or split button: UIA's expand opened nothing that stayed open (measured),
        // and apps built for .NET Framework 4.5 offer no expand at all. A click on its arrow opens the drop-down.
        if (expand && ToolStripHost(f) is { } host)
        {
            var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
            if (r.right > r.left && Native.ControlMessages.PostLeftClick(host, r.right - 5, (r.top + r.bottom) / 2))
                return new
                {
                    status = "expanded",
                    method = "WM_LBUTTONDOWN/UP on its arrow (posted to its tool bar window)",
                    element = ElementDto(f.Ref, f.Node, f.Window),
                    note = "The drop-down opens as a window of its own: find its items with find_elements(control_type='MenuItem').",
                };
        }
        // A native tool bar's drop-down or split button: the proxy offers no expand; a click on its arrow sends the
        // app the drop-down notification (TBN_DROPDOWN) a person's click does.
        if (expand && IsServedByWindowsProxy(f.Node) && f.Node.NativeWindowHandle == 0 && !f.Node.Has("ExpandCollapse")
            && WindowOf(f) is { } toolbar && Native.User32.GetClassName(toolbar).Equals("ToolbarWindow32", StringComparison.OrdinalIgnoreCase))
        {
            var r = SafeGetStruct(() => f.Element.CurrentBoundingRectangle);
            if (r.right > r.left && Native.ControlMessages.PostLeftClick(toolbar, r.right - 5, (r.top + r.bottom) / 2))
                return new
                {
                    status = "expanded",
                    method = "WM_LBUTTONDOWN/UP on its arrow (posted to its tool bar window)",
                    element = ElementDto(f.Ref, f.Node, f.Window),
                    note = "The drop-down opens as a window of its own: find its items with find_elements(control_type='MenuItem').",
                };
        }
        if (!f.Node.Has("ExpandCollapse")) f = Retarget(f, "ExpandCollapse");
        var ec = _uia.Pattern<IUIAutomationExpandCollapsePattern>(f.Element, UiaIds.ExpandCollapsePattern)
                 ?? throw new ToolException($"[{f.Ref}] does not support ExpandCollapsePattern.");
        RunBounded(expand ? ec.Expand : ec.Collapse, ActionWait, expand ? "Expand" : "Collapse", throwOnTimeout: true);
        return new
        {
            status = expand ? "expanded" : "collapsed",
            state = UiaIds.ExpandStateName((int)SafeGetStruct(() => ec.CurrentExpandCollapseState)),
            element = FreshDto(f),
        };
    }

    // ======================= reading =======================

    public object ReadText(TargetSpec target, string? reference, Selector? selector, int? index, int maxLength)
    {
        var scope = Desktop.Resolve(target);
        if (string.IsNullOrWhiteSpace(reference) && selector is null)
        {
            var sw = DefaultWindow(scope);
            var cap = CaptureWhole(sw.Window.Hwnd, new CaptureOptions(MaxDepth: 30, MaxNodes: 800, MaxListChildren: 100));
            var nodes = cap.Root.Descendants().Where(n => !n.IsOffscreen).ToList();
            var fields = nodes
                .Where(n => (n.Is("Edit") || n.Is("Document") || n.Is("ComboBox")) && n.Has("Value"))
                .Select(n => new { name = n.Name, automation_id = n.AutomationId, value = Truncate(n.Value, maxLength) })
                .ToList();
            return new
            {
                window = Hwnd.Format(sw.Window.Hwnd),
                title = sw.Window.Title,
                text = Truncate(DialogRecognizer.TextOf(nodes), maxLength),
                fields,
                buttons = nodes.Where(n => n.Is("Button") || n.Is("SplitButton")).Select(n => n.Name).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList(),
            };
        }

        var f = ResolveOne(scope, reference, selector, index);
        string? text = null;
        if (_uia.Pattern<IUIAutomationTextPattern>(f.Element, UiaIds.TextPattern) is { } tp)
            text = SafeGet(() => tp.DocumentRange.GetText(maxLength));
        string? legacyValue = null, description = null;
        if (_uia.Pattern<IUIAutomationLegacyIAccessiblePattern>(f.Element, UiaIds.LegacyIAccessiblePattern) is { } lp)
        {
            legacyValue = SafeGet(() => lp.CurrentValue);
            description = SafeGet(() => lp.CurrentDescription);
        }
        string? value = null;
        if (_uia.Pattern<IUIAutomationValuePattern>(f.Element, UiaIds.ValuePattern) is { } vp) value = SafeGet(() => vp.CurrentValue);
        return new
        {
            element = ElementDto(f.Ref, f.Node, f.Window),
            name = f.Node.Name,
            value = Truncate(value, maxLength),
            text = Truncate(text, maxLength),
            legacy_value = string.IsNullOrEmpty(legacyValue) || legacyValue == value ? null : Truncate(legacyValue, maxLength),
            description = string.IsNullOrEmpty(description) ? null : Truncate(description, maxLength),
            help_text = NullIfEmpty(SafeGet(() => f.Element.CurrentHelpText)),
        };
    }

    // ======================= windows: close / wait =======================

    public object CloseWindow(TargetSpec target, nint hwnd)
    {
        var scope = Desktop.Resolve(target);
        var sw = scope.Find(hwnd) ?? throw new ToolException($"Window {Hwnd.Format(hwnd)} is not in the target scope ({scope.Target}).");
        var el = _uia.FromHandle(hwnd);
        var wp = _uia.Pattern<IUIAutomationWindowPattern>(el, UiaIds.WindowPattern)
                 ?? throw new ToolException($"Window {Hwnd.Format(hwnd)} does not support WindowPattern.");
        RunBounded(wp.Close, ActionWait, "WindowPattern.Close");
        var gone = Poll(() => Desktop.IsGone(hwnd) ? true : (bool?)null, TimeSpan.FromSeconds(3), CancellationToken.None) == true;
        var owner = sw.Window.Owner;
        bool? ownerEnabled = owner != 0 && Native.User32.IsWindow(owner) ? Native.User32.IsWindowEnabled(owner) : null;
        return new
        {
            status = gone ? "closed" : "close_requested",
            hwnd = Hwnd.Format(hwnd),
            owner = owner == 0 ? null : Hwnd.Format(owner),
            owner_enabled = ownerEnabled,
            warning = gone && ownerEnabled == false
                ? "The owner window is still disabled. A native modal closed this way can leave its owner disabled; prefer the dialog's Cancel button (file_dialog action=cancel, or message_box)."
                : null,
        };
    }

    public object WaitFor(TargetSpec target, WindowFilter filter, Selector? element, bool gone, int timeoutMs, CancellationToken ct)
    {
        var started = DateTime.UtcNow;
        object? lastMatch = null;
        var result = Poll<object>(() =>
        {
            Scope scope;
            try { scope = Desktop.Resolve(target); }
            catch (ScopeException) when (gone) { return new { status = "gone" }; }
            catch (ScopeException e) when (e.Message.Contains("has no top-level windows")) { return null; }

            var matches = new List<(ScopedWindow W, DialogKind Kind)>();
            foreach (var sw in scope.Visible)
            {
                if (!filter.MatchesWindow(sw.Window) || !filter.MatchesModality(sw)) continue;
                var kind = DialogKind.None;
                if (filter.NeedsKind)
                {
                    kind = sw.Window.IsDialogClass ? TryRecognize(sw.Window.Hwnd)?.Kind ?? DialogKind.None : DialogKind.None;
                    if (!filter.MatchesKind(kind, sw)) continue;
                }
                matches.Add((sw, kind));
            }

            if (element is null)
            {
                // A dialog drawn inside its window (WinUI's ContentDialog): UIA shows it as a modal Window element
                // in the main window's tree, and the main window stays enabled.
                if (matches.Count == 0 && filter.Kind == "modal" && filter.Title is null && filter.TitleContains is null && filter.ClassName is null)
                {
                    foreach (var sw in scope.Visible)
                    {
                        if (InWindowModal(sw.Window.Hwnd) is not { } inner) continue;
                        if (gone) return null;
                        return lastMatch = new
                        {
                            status = "found",
                            hwnd = Hwnd.Format(sw.Window.Hwnd),
                            title = inner.Name,
                            @class = inner.ClassName,
                            pid = sw.Window.ProcessId,
                            modal = true,
                            in_window = true,
                            note = "A dialog drawn inside the window: its controls are found in this window (hwnd).",
                        };
                    }
                }
                if (gone) return matches.Count == 0 ? new { status = "gone" } : null;
                if (matches.Count == 0) return null;
                var (w, k) = matches[0];
                return lastMatch = new
                {
                    status = "found",
                    hwnd = Hwnd.Format(w.Window.Hwnd),
                    title = w.Window.Title,
                    @class = w.Window.ClassName,
                    pid = w.Window.ProcessId,
                    modal = w.Modal,
                    kind = k == DialogKind.None ? null : k.ToWire(),
                };
            }

            foreach (var (w, _) in matches)
            {
                List<IUIAutomationElement> els;
                try { els = _uia.FindAll(_uia.FromHandle(w.Window.Hwnd), element, 1); }
                catch (COMException) { continue; }
                if (els.Count == 0) continue;
                if (gone) return null;
                var node = _uia.ToNode(els[0]);
                var r = _refs.Add(els[0], w.Window.Hwnd, TreeFormatter.Line(node, new FormatOptions(), null));
                return new { status = "found", element = ElementDto(r, node, w.Window.Hwnd) };
            }
            return gone ? new { status = "gone" } : null;
        }, TimeSpan.FromMilliseconds(timeoutMs), ct);

        if (result is not null) return result;
        var waited = (int)(DateTime.UtcNow - started).TotalMilliseconds;
        throw new ToolException(gone
            ? $"Still present after {waited} ms."
            : $"Nothing matching appeared within {waited} ms in the target ({target}). Call list_windows to see what is open.");
    }

    // ======================= dialogs =======================

    public object FileDialog(TargetSpec target, string action, string? path, string? expect, bool overwrite, bool uiaOnly, int timeoutMs, CancellationToken ct)
    {
        action = (action ?? "confirm").Trim().ToLowerInvariant();
        if (action is not ("confirm" or "cancel" or "inspect"))
            throw new ToolException("action must be confirm, cancel or inspect.");
        expect = string.IsNullOrWhiteSpace(expect) ? "any" : expect.Trim().ToLowerInvariant();
        if (expect is not ("any" or "open" or "save" or "folder"))
            throw new ToolException("expect must be any, open, save or folder.");
        if (action == "confirm")
        {
            if (string.IsNullOrWhiteSpace(path) && expect != "folder")
                throw new ToolException("confirm needs path: the full path of the file (or folder) to pick.");
            if (!string.IsNullOrWhiteSpace(path) && !Path.IsPathFullyQualified(path))
                throw new ToolException($"path must be a full path (e.g. C:\\data\\file.txt), got '{path}'.");
        }

        var (hwnd, info) = FindDialog(target, d => d.IsFileDialog, TimeSpan.FromMilliseconds(timeoutMs), ct, "file dialog");
        var kind = info.Kind;
        if (expect == "folder" && kind == DialogKind.FileOpen) kind = DialogKind.FolderPicker;
        if (expect == "open" && kind != DialogKind.FileOpen || expect == "save" && kind != DialogKind.FileSave)
            throw new ToolException($"Expected a {expect} dialog but found {kind.ToWire()} ({Hwnd.Format(hwnd)} \"{info.Title}\").");

        if (action == "inspect") return DialogDto("inspected", hwnd, info, kind);

        if (action == "cancel")
        {
            if (info.CancelButton is null) throw new ToolException("The dialog has no Cancel button (id 2); use close_window if you must.");
            PressInDialog(hwnd, info.CancelButton);
            var closed = WaitGone(hwnd, TimeSpan.FromSeconds(5), ct);
            return new { status = closed ? "canceled" : "cancel_pending", dialog = Hwnd.Format(hwnd), kind = kind.ToWire() };
        }

        if (kind == DialogKind.LegacyFolderBrowser && info.FileNameBox is null)
            throw new ToolException("This is the legacy Browse For Folder dialog without an edit box; pick the folder in its tree with describe_window and select, then invoke OK.");

        // 1. Put the full path in the file-name box (the Edit inside the ComboBox on Windows 11).
        var text = path ?? "";
        var (readBack, nameMethod) = SetFileName(hwnd, text, uiaOnly);
        if (!string.Equals(readBack, text, StringComparison.Ordinal))
            throw new ToolException($"Setting the file name did not stick: the box reads '{readBack}'.");

        // 2. Confirm, then watch for the outcome.
        var before = ScopeHwnds(target);
        PressInDialog(hwnd, info.ConfirmButton!);
        var deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(Math.Max(timeoutMs, 8000));
        var pressedAgain = false;
        var answeredOverwrite = false;
        var lastPress = DateTime.UtcNow;
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            if (Desktop.IsGone(hwnd))
                return new
                {
                    status = "confirmed",
                    kind = kind.ToWire(),
                    path = text,
                    dialog = Hwnd.Format(hwnd),
                    name_method = nameMethod,
                    overwrite_confirmed = answeredOverwrite ? true : (bool?)null,
                };

            var prompt = NewPrompt(target, before, hwnd);
            if (prompt is { } p)
            {
                if (overwrite && kind == DialogKind.FileSave && !answeredOverwrite && DialogRecognizer.YesButton(p.Info) is { } yes)
                {
                    PressInDialog(p.Hwnd, yes);
                    answeredOverwrite = true;
                    before.Add(p.Hwnd);
                    WaitGone(p.Hwnd, TimeSpan.FromSeconds(3), ct);
                    continue;
                }
                return new
                {
                    status = "prompt",
                    kind = kind.ToWire(),
                    path = text,
                    dialog = Hwnd.Format(hwnd),
                    prompt = new
                    {
                        hwnd = Hwnd.Format(p.Hwnd),
                        title = p.Info.Title,
                        text = p.Info.Text,
                        buttons = p.Info.Buttons.Select(b => new { name = b.Name, automation_id = b.AutomationId }).ToList(),
                    },
                    hint = "The dialog asked something. Answer with message_box(hwnd=<prompt hwnd>, button=<name>); for an existing file in a Save dialog, overwrite=true answers Yes.",
                };
            }

            // Folder picker: a folder path typed into the box may navigate into the folder instead of
            // returning it. Then the box is empty and the location is the folder: confirm once more.
            if (kind == DialogKind.FolderPicker && !pressedAgain && DateTime.UtcNow - lastPress > TimeSpan.FromMilliseconds(1200))
            {
                var now = TryRecognizeFull(hwnd);
                if (now is not null && now.ConfirmButton is not null && string.IsNullOrEmpty(now.FileNameBox?.Value))
                {
                    PressInDialog(hwnd, now.ConfirmButton);
                    pressedAgain = true;
                    lastPress = DateTime.UtcNow;
                }
            }
            Thread.Sleep(PollInterval);
        }

        var state = TryRecognizeFull(hwnd);
        return new
        {
            status = "still_open",
            kind = kind.ToWire(),
            path = text,
            dialog = Hwnd.Format(hwnd),
            current_folder = state?.CurrentFolder,
            file_name_box = state?.FileNameBox?.Value,
            hint = "The dialog did not close. If the path was a folder, the dialog may have navigated into it; describe_window shows its state.",
        };
    }

    private DialogInfo? TryRecognizeFull(nint hwnd)
    {
        try { return Recognize(hwnd).Info; }
        catch (COMException) { return null; }
    }

    /// <summary>
    /// Puts the path into the file-name box. ValuePattern first; then, unless the caller asked for
    /// UIA only, the text is committed with EM_REPLACESEL, because a Save dialog with a suggested
    /// name keeps that name when the box was only set through ValuePattern (measured on Windows 11).
    /// </summary>
    private (string? ReadBack, string Method) SetFileName(nint dialog, string text, bool uiaOnly)
    {
        var (info, cap) = Recognize(dialog);
        var box = info.FileNameBox ?? throw new ToolException("The dialog has no file-name box.");
        var el = cap.ElementOf(box);
        var how = box.Has("Value") ? "ValuePattern.SetValue" : "LegacyIAccessiblePattern.SetValue";
        var readBack = WriteValue(el, box, text, how);
        if (readBack != text && info.FileNameCombo is { } combo && !ReferenceEquals(combo, box) && combo.Has("Value"))
            readBack = WriteValue(cap.ElementOf(combo), combo, text, how = "ValuePattern.SetValue (combo)");
        var isWin32Edit = box.Is("Edit") && box.NativeWindowHandle != 0 && string.Equals(box.ClassName, "Edit", StringComparison.OrdinalIgnoreCase);
        if (!uiaOnly && isWin32Edit)
        {
            var committed = ReplaceInEdit(el, box, text, ref how);
            readBack = committed ?? readBack;
        }
        return (readBack, how);
    }

    /// <summary>Invokes a button of a dialog, re-resolving it in a fresh capture (no stale elements).</summary>
    private void PressInDialog(nint dialog, UiNode button)
    {
        var (_, cap) = Recognize(dialog);
        var live = cap.Root.SelfAndDescendants().FirstOrDefault(n =>
                       n.ControlType == button.ControlType && n.AutomationId == button.AutomationId && n.Name == button.Name)
                   ?? throw new ToolException($"Button '{button.Name}' (id {button.AutomationId}) is gone.");
        var el = cap.ElementOf(live);
        if (_uia.Pattern<IUIAutomationInvokePattern>(el, UiaIds.InvokePattern) is { } ip)
            RunBounded(ip.Invoke, ActionWait, "InvokePattern.Invoke");
        else if (_uia.Pattern<IUIAutomationLegacyIAccessiblePattern>(el, UiaIds.LegacyIAccessiblePattern) is { } lp)
            RunBounded(lp.DoDefaultAction, ActionWait, "LegacyIAccessiblePattern.DoDefaultAction");
        else throw new ToolException($"Button '{button.Name}' cannot be invoked.");
    }

    private HashSet<nint> ScopeHwnds(TargetSpec target)
    {
        try { return Desktop.Resolve(target).Windows.Select(w => w.Window.Hwnd).ToHashSet(); }
        catch (ScopeException) { return []; }
    }

    /// <summary>A visible dialog that appeared in scope after <paramref name="before"/> (a "replace?" prompt, an error box).</summary>
    private (nint Hwnd, DialogInfo Info)? NewPrompt(TargetSpec target, HashSet<nint> before, nint dialog)
    {
        Scope scope;
        try { scope = Desktop.Resolve(target); }
        catch (ScopeException) { return null; }
        foreach (var sw in scope.Visible)
        {
            var w = sw.Window;
            if (before.Contains(w.Hwnd) || w.Hwnd == dialog || !w.IsDialogClass) continue;
            var info = TryRecognize(w.Hwnd);
            if (info is { Kind: DialogKind.MessageBox or DialogKind.OtherDialog }) return (w.Hwnd, info);
        }
        return null;
    }

    public object MessageBox(TargetSpec target, string? button, int timeoutMs, CancellationToken ct)
    {
        var (hwnd, info) = FindDialog(target, d => d.Kind is DialogKind.MessageBox or DialogKind.OtherDialog,
            TimeSpan.FromMilliseconds(timeoutMs), ct, "message box", anyModal: true);
        var buttons = info.Buttons.Select(b => new { name = b.Name, automation_id = b.AutomationId, enabled = b.IsEnabled }).ToList();
        if (string.IsNullOrWhiteSpace(button))
            return new { status = "found", hwnd = Hwnd.Format(hwnd), kind = info.Kind.ToWire(), title = info.Title, text = info.Text, buttons };

        var wanted = Selector.Normalize(button);
        var b = info.Buttons.FirstOrDefault(x => string.Equals(Selector.Normalize(x.Name), wanted, StringComparison.OrdinalIgnoreCase))
                ?? info.Buttons.FirstOrDefault(x => x.AutomationId == button.Trim())
                // A task dialog's common buttons carry the Win32 id inside their automation id ("CommandButton_7" for No).
                ?? info.Buttons.FirstOrDefault(x => x.AutomationId == "CommandButton_" + button.Trim())
                ?? throw new ToolException($"No button '{button}' in \"{info.Title}\". Buttons: {string.Join(", ", info.Buttons.Select(x => x.Name))}.");
        if (!b.IsEnabled) throw new ToolException($"Button '{b.Name}' is disabled.");
        PressInDialog(hwnd, b);
        var closed = WaitGone(hwnd, TimeSpan.FromSeconds(3), ct);
        return new
        {
            status = closed ? "answered" : "pressed",
            hwnd = Hwnd.Format(hwnd),
            title = info.Title,
            text = info.Text,
            pressed = b.Name,
            note = closed ? null : "The dialog is still open after the press.",
        };
    }

    /// <summary>Finds a recognized dialog in scope (the named hwnd if it is one), polling up to the timeout.</summary>
    private (nint Hwnd, DialogInfo Info) FindDialog(TargetSpec target, Func<DialogInfo, bool> accept, TimeSpan timeout, CancellationToken ct, string what, bool anyModal = false)
    {
        var seen = new List<string>();
        var hit = Poll<(nint, DialogInfo)?>(() =>
        {
            Scope scope;
            try { scope = Desktop.Resolve(target); }
            catch (ScopeException e) when (e.Message.Contains("has no top-level windows")) { return null; }
            seen.Clear();
            foreach (var sw in scope.Visible)
            {
                DialogInfo? info;
                if (sw.Window.IsDialogClass) info = TryRecognize(sw.Window.Hwnd);
                // A message box an app draws itself (Qt, Avalonia, Java): a modal window with text and buttons.
                else if (anyModal && sw.Modal) info = TryRecognizeDrawn(sw.Window.Hwnd);
                else continue;
                if (info is null) continue;
                seen.Add($"{Hwnd.Format(sw.Window.Hwnd)} \"{sw.Window.Title}\" kind={info.Kind.ToWire()}");
                if (accept(info)) return (sw.Window.Hwnd, info);
            }
            return null;
        }, timeout, ct);
        if (hit is { } h) return h;
        throw new ToolException($"No {what} found in the target ({target}) within {(int)timeout.TotalMilliseconds} ms."
                                + (seen.Count > 0 ? " Dialogs seen: " + string.Join("; ", seen) : " No dialog windows are open."));
    }

    private object DialogDto(string status, nint hwnd, DialogInfo info, DialogKind kind) => new
    {
        status,
        dialog = Hwnd.Format(hwnd),
        kind = kind.ToWire(),
        title = info.Title,
        current_folder = info.CurrentFolder,
        file_name_box = info.FileNameBox is { } b ? new { automation_id = b.AutomationId, value = b.Value } : null,
        file_types = info.FileTypeCombo?.Value,
        confirm_button = info.ConfirmButton?.Name,
        cancel_button = info.CancelButton?.Name,
    };

    private static bool WaitGone(nint hwnd, TimeSpan timeout, CancellationToken ct)
        => Poll(() => Desktop.IsGone(hwnd) ? true : (bool?)null, timeout, ct) == true;

    // ======================= helpers =======================

    /// <summary>
    /// Runs a pattern call with a bound. A Win32 button whose click opens a modal loop can block the
    /// call until that modal closes; the action has happened by then, so a timeout is reported, not fatal.
    /// </summary>
    private static bool RunBounded(Action action, TimeSpan wait, string what, bool throwOnTimeout = false)
    {
        var task = Task.Run(action);
        try
        {
            if (task.Wait(wait)) return true;
        }
        catch (AggregateException ae) when (ae.InnerException is COMException ce)
        {
            throw new ToolException($"{what} failed: {DescribeHResult(ce)}");
        }
        catch (AggregateException ae) when (ae.InnerException is not null)
        {
            throw new ToolException($"{what} failed: {ae.InnerException.Message}");
        }
        if (throwOnTimeout) throw new ToolException($"{what} did not return within {wait.TotalSeconds:0} s (the target may be busy or showing a modal window).");
        return false;
    }

    internal static string DescribeHResult(COMException e) => UiaClient.DescribeHResult(e);

    private static T? Poll<T>(Func<T?> probe, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var r = probe();
            if (r is not null) return r;
            if (DateTime.UtcNow >= deadline) return default;
            Thread.Sleep(PollInterval);
        }
    }

    private static string? SafeGet(Func<string?> get)
    {
        try { return get(); }
        catch (COMException) { return null; }
    }

    private static T SafeGetStruct<T>(Func<T> get) where T : struct
    {
        try { return get(); }
        catch (COMException) { return default; }
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrEmpty(s) ? null : s;

    private static string? Truncate(string? s, int max) => s is null || s.Length <= max ? s : s[..max] + "...";
}

/// <summary>Window filter for wait_for.</summary>
public sealed record WindowFilter(string? Title, string? TitleContains, string? ClassName, string? Kind)
{
    public static readonly string[] Kinds = ["any", "dialog", "modal", "file_dialog", "file_open", "file_save", "folder_picker", "message_box"];

    public bool NeedsKind => Kind is not null and not ("any" or "dialog" or "modal");

    public bool MatchesWindow(WindowInfo w)
    {
        if (Title is not null && !string.Equals(w.Title, Title, StringComparison.OrdinalIgnoreCase)) return false;
        if (TitleContains is not null && w.Title.IndexOf(TitleContains, StringComparison.OrdinalIgnoreCase) < 0) return false;
        if (ClassName is not null && !string.Equals(w.ClassName, ClassName, StringComparison.OrdinalIgnoreCase)) return false;
        if (Kind == "dialog" && !w.IsDialogClass) return false;
        return true;
    }

    /// <summary>kind=modal: only a window that disables its owner. Checked without reading the UI tree.</summary>
    public bool MatchesModality(ScopedWindow sw) => Kind != "modal" || sw.Modal;

    public bool MatchesKind(DialogKind kind, ScopedWindow sw) => Kind switch
    {
        "modal" => sw.Modal,
        "file_dialog" => kind is DialogKind.FileOpen or DialogKind.FileSave or DialogKind.FolderPicker or DialogKind.LegacyFolderBrowser,
        "file_open" => kind == DialogKind.FileOpen,
        "file_save" => kind == DialogKind.FileSave,
        "folder_picker" => kind is DialogKind.FolderPicker or DialogKind.LegacyFolderBrowser,
        "message_box" => kind == DialogKind.MessageBox,
        _ => true,
    };
}

public static class DialogKindExtensions
{
    public static string ToWire(this DialogKind k) => k switch
    {
        DialogKind.FileOpen => "file_open",
        DialogKind.FileSave => "file_save",
        DialogKind.FolderPicker => "folder_picker",
        DialogKind.LegacyFolderBrowser => "legacy_folder_browser",
        DialogKind.MessageBox => "message_box",
        DialogKind.OtherDialog => "dialog",
        _ => "none",
    };
}
