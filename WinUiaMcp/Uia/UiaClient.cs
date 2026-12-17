using System.Runtime.InteropServices;
using Interop.UIAutomationClient;
using WinUiaMcp.Core;

namespace WinUiaMcp.Uia;

public sealed record CaptureOptions(
    int MaxDepth = 30,
    int MaxNodes = 300,
    int MaxListChildren = 40,
    bool SkipOffscreenSubtrees = true,
    int BudgetMs = 20000,
    // All of an element's children before any of their subtrees, so the node budget shows the window's outline
    // (every tab of a tab bar) first. For windows out of sight, where nothing is skipped as offscreen: a WPF
    // dialog's first page used the whole budget before its later tabs (measured 2026-12-15).
    bool SiblingsFirst = false);

/// <summary>A captured tree plus the live elements behind it (node.Key indexes Elements).</summary>
internal sealed class Capture(UiNode root, List<IUIAutomationElement> elements, bool outOfTime)
{
    public UiNode Root { get; } = root;
    public List<IUIAutomationElement> Elements { get; } = elements;
    public IUIAutomationElement ElementOf(UiNode n) => Elements[n.Key];

    /// <summary>The walk stopped at its time budget; nodes not reached are counted as not captured.</summary>
    public bool OutOfTime { get; } = outOfTime;
}

/// <summary>
/// Thin wrapper over the UI Automation 3 COM client (UIAutomationCore). Reads properties in bulk
/// through a cache request and acts only through control patterns. The client lives in the MTA,
/// which is what UIA recommends for out-of-process clients.
/// </summary>
internal sealed class UiaClient
{
    private static readonly Lazy<UiaClient> LazyInstance = new(() => new UiaClient(), LazyThreadSafetyMode.ExecutionAndPublication);
    public static UiaClient Instance => LazyInstance.Value;

    private readonly object _notSupported;

    private static readonly int[] CachedProperties =
    [
        UiaIds.ProcessId, UiaIds.ControlType, UiaIds.Name, UiaIds.IsEnabled, UiaIds.AutomationId, UiaIds.ClassName,
        UiaIds.NativeWindowHandle, UiaIds.IsOffscreen, UiaIds.FrameworkId,
        UiaIds.IsExpandCollapsePatternAvailable, UiaIds.IsInvokePatternAvailable, UiaIds.IsSelectionItemPatternAvailable,
        UiaIds.IsSelectionPatternAvailable, UiaIds.IsTextPatternAvailable, UiaIds.IsTogglePatternAvailable,
        UiaIds.IsValuePatternAvailable, UiaIds.IsWindowPatternAvailable, UiaIds.IsLegacyIAccessiblePatternAvailable,
        UiaIds.ValueValue, UiaIds.ValueIsReadOnly, UiaIds.ExpandCollapseState, UiaIds.WindowIsModal,
        UiaIds.SelectionItemIsSelected, UiaIds.ToggleState, UiaIds.IsRangeValuePatternAvailable, UiaIds.RangeValueValue,
    ];

    private UiaClient()
    {
        Automation = new CUIAutomation8();
        if (Automation is IUIAutomation2 a2)
        {
            // UIA moves keyboard focus to the target of a pattern call unless told not to
            // (AutoSetFocus defaults to TRUE). We never want that: the user keeps their focus.
            a2.AutoSetFocus = 0;
            // Fail fast on a hung target instead of the 20 s default.
            a2.ConnectionTimeout = 2000;
            a2.TransactionTimeout = 6000;
        }
        AutoSetFocusDisabled = Automation is IUIAutomation2;
        _notSupported = Automation.ReservedNotSupportedValue;
        ControlView = Automation.ControlViewCondition;
        Cache = Automation.CreateCacheRequest();
        foreach (var id in CachedProperties) Cache.AddProperty(id);
        Cache.TreeScope = TreeScope.TreeScope_Element;
        Cache.TreeFilter = ControlView;
        Cache.AutomationElementMode = AutomationElementMode.AutomationElementMode_Full;
        SearchCache = Automation.CreateCacheRequest();
        foreach (var id in SearchProperties) SearchCache.AddProperty(id);
        SearchCache.TreeScope = TreeScope.TreeScope_Element;
        SearchCache.TreeFilter = ControlView;
        SearchCache.AutomationElementMode = AutomationElementMode.AutomationElementMode_Full;
        BareCache = Automation.CreateCacheRequest();
        BareCache.TreeScope = TreeScope.TreeScope_Element;
        BareCache.AutomationElementMode = AutomationElementMode.AutomationElementMode_Full;
        Walker = Automation.CreateTreeWalker(ControlView);
    }

    /// <summary>What a search needs of every element it passes; a match gets the full <see cref="Cache"/>.
    /// All 24 properties of each of 1,500 buttons took most of 17 s on WinForms, .NET Framework.</summary>
    private static readonly int[] SearchProperties =
    [
        UiaIds.ProcessId, UiaIds.ControlType, UiaIds.Name, UiaIds.IsEnabled, UiaIds.AutomationId, UiaIds.ClassName,
        UiaIds.NativeWindowHandle, UiaIds.IsOffscreen, UiaIds.FrameworkId,
        UiaIds.IsSelectionItemPatternAvailable, UiaIds.SelectionItemIsSelected,
    ];

    private IUIAutomationCacheRequest SearchCache { get; }

    /// <summary>No properties: elements only, for when fetching properties in bulk timed out.</summary>
    private IUIAutomationCacheRequest BareCache { get; }

    private IUIAutomationTreeWalker Walker { get; }

    public IUIAutomation Automation { get; }
    public bool AutoSetFocusDisabled { get; }
    public IUIAutomationCacheRequest Cache { get; }
    public IUIAutomationCondition ControlView { get; }

    public IUIAutomationElement FromHandle(nint hwnd) => Automation.ElementFromHandleBuildCache(hwnd, Cache);

    public IUIAutomationElement Refresh(IUIAutomationElement e) => e.BuildUpdatedCache(Cache);

    /// <summary>The element's parent in the control view, with the standard cache; null at the root.</summary>
    public IUIAutomationElement? Parent(IUIAutomationElement e) => Walker.GetParentElementBuildCache(e, Cache);

    /// <summary>The element's children in the control view, with the standard cache.</summary>
    public List<IUIAutomationElement> Children(IUIAutomationElement e)
    {
        var all = e.FindAllBuildCache(TreeScope.TreeScope_Children, ControlView, Cache);
        if (OutOfSightWindowChildren((nint)e.CurrentNativeWindowHandle, all, Cache) is { } withWindows) return withWindows;
        var list = new List<IUIAutomationElement>();
        for (var i = 0; i < (all?.Length ?? 0); i++) list.Add(all!.GetElement(i));
        return list;
    }

    /// <summary>The child windows of the element's window that UIA leaves out while it is out of sight (a list view's
    /// column header), for searches UIA runs itself; empty when the window is in sight.</summary>
    public List<IUIAutomationElement> LeftOutChildWindows(IUIAutomationElement el)
    {
        nint hwnd;
        try { hwnd = (nint)el.CurrentNativeWindowHandle; }
        catch (COMException) { return []; }
        return OutOfSightWindowChildren(hwnd, null, Cache) ?? [];
    }

    /// <summary>
    /// The children of a window inside a top-level window out of sight (minimized, cloaked, on another virtual
    /// desktop), its child windows included. Windows' own UIA proxy leaves the child windows of such a window out,
    /// while each of them still answers on its own and names the window as its parent: a WinForms form showed its
    /// title bar alone, a tab page none of its controls, and native dialogs nothing (measured on WinForms, Win32,
    /// MFC and wxWidgets, in all three states, 2026-12-15). So the visible child windows that UIA left out are
    /// added. Null for any other element: its children are UIA's as they are.
    /// </summary>
    private List<IUIAutomationElement>? OutOfSightWindowChildren(nint hwnd, IUIAutomationElementArray? children, IUIAutomationCacheRequest cache)
    {
        if (hwnd == 0 || !Native.User32.OutOfSight(Native.User32.GetAncestor(hwnd, Native.User32.GA_ROOT))) return null;
        var list = new List<IUIAutomationElement>();
        var listed = new HashSet<nint>();
        for (var i = 0; i < (children?.Length ?? 0); i++)
        {
            var c = children!.GetElement(i);
            list.Add(c);
            try { listed.Add((nint)c.CachedNativeWindowHandle); } catch (COMException) { }
        }
        foreach (var child in Native.User32.DirectChildren(hwnd))
        {
            if (listed.Contains(child) || !Native.User32.IsWindowVisible(child)) continue;
            // Chromium's legacy accessibility window answers with the whole page again, which Chromium already shows
            // under its frame (RootView, Document): a WebView2 dialog's page came out twice (measured 2026-12-15).
            if (Native.User32.GetClassName(child) == "Chrome_RenderWidgetHostHWND") continue;
            try { list.Add(Automation.ElementFromHandleBuildCache(child, cache)); }
            catch (COMException) { /* gone meanwhile, or not answering: the others still count */ }
        }
        return list;
    }

    // ---------- capture ----------

    public Capture CaptureTree(IUIAutomationElement root, CaptureOptions options)
    {
        var elements = new List<IUIAutomationElement>();
        var count = 0;
        var deadline = DateTime.UtcNow.AddMilliseconds(options.BudgetMs);
        var outOfTime = false;

        UiNode Add(IUIAutomationElement el, UiNode node)
        {
            node.Key = elements.Count;
            elements.Add(el);
            count++;
            return node;
        }

        bool Stop()
        {
            if (DateTime.UtcNow > deadline) outOfTime = true;
            return outOfTime || count >= options.MaxNodes;
        }

        void Attach(UiNode parent, UiNode child)
        {
            child.Parent = parent;
            parent.Children.Add(child);
        }

        UiNode Build(IUIAutomationElement el, int depth)
        {
            var node = Add(el, ToNode(el));
            Expand(el, node, depth);
            return node;
        }

        // The node's children and their subtrees.
        void Expand(IUIAutomationElement el, UiNode node, int depth)
        {
            if (node.Is("ScrollBar") || node.Is("TitleBar") || node.Is("Thumb")) return;
            if (options.SkipOffscreenSubtrees && node.IsOffscreen && depth > 0) return;
            if (IsListLike(node))
            {
                WalkItems(el, node, depth);
                return;
            }

            IUIAutomationElementArray? children;
            try { children = el.FindAllBuildCache(TreeScope.TreeScope_Children, ControlView, Cache); }
            catch (COMException e)
            {
                ChildrenOneByOne(el, node, depth, e);
                return;
            }
            var fromWindows = OutOfSightWindowChildren((nint)node.NativeWindowHandle, children, Cache);
            var length = fromWindows?.Count ?? children?.Length ?? 0;
            if (length == 0) return;
            if (depth >= options.MaxDepth) { node.OmittedChildren = length; return; }

            if (options.SiblingsFirst)
            {
                var added = new List<(IUIAutomationElement Element, UiNode Node)>();
                for (var i = 0; i < length; i++)
                {
                    if (Stop()) { node.OmittedChildren = length - i; break; }
                    var child = fromWindows is not null ? fromWindows[i] : children!.GetElement(i);
                    var childNode = Add(child, ToNode(child));
                    Attach(node, childNode);
                    added.Add((child, childNode));
                }
                foreach (var (child, childNode) in added)
                {
                    if (outOfTime) break;
                    try { Expand(child, childNode, depth + 1); }
                    catch (COMException) { /* element vanished while we walked; skip it */ }
                }
                return;
            }

            for (var i = 0; i < length; i++)
            {
                if (Stop()) { node.OmittedChildren = length - i; break; }
                try { Attach(node, Build(fromWindows is not null ? fromWindows[i] : children!.GetElement(i), depth + 1)); }
                catch (COMException) { /* element vanished while we walked; skip it */ }
            }
        }

        // A list's items one at a time, up to the cap. Fetched in bulk, every item of a 10,000-item
        // list came with all its properties before the cap applied (21 s on WinForms, .NET Framework).
        void WalkItems(IUIAutomationElement el, UiNode node, int depth)
        {
            // In a window out of sight the list's own child windows are left out too: a list view's column header
            // (find_cell found no columns, measured 2026-12-15). They come first, as UIA lists a header, and the walk
            // below skips any of them it does bring.
            var fromWindows = new HashSet<nint>();
            if (depth < options.MaxDepth && OutOfSightWindowChildren((nint)node.NativeWindowHandle, null, Cache) is { Count: > 0 } windows)
            {
                foreach (var w in windows)
                {
                    if (Stop()) { node.MoreChildren = true; return; }
                    try
                    {
                        Attach(node, Build(w, depth + 1));
                        fromWindows.Add((nint)w.CachedNativeWindowHandle);
                    }
                    catch (COMException) { /* vanished */ }
                }
            }
            IUIAutomationElement? item;
            try { item = Walker.GetFirstChildElementBuildCache(el, Cache); }
            catch (COMException e) { node.Unanswered = "its items: " + DescribeHResult(e); return; }
            var i = 0;
            while (item is not null)
            {
                if (depth >= options.MaxDepth || i >= options.MaxListChildren || Stop()) { node.MoreChildren = true; return; }
                try
                {
                    if (fromWindows.Count == 0 || !fromWindows.Contains((nint)item.CachedNativeWindowHandle))
                        Attach(node, Build(item, depth + 1));
                }
                catch (COMException) { /* vanished */ }
                i++;
                try { item = Walker.GetNextSiblingElementBuildCache(item, Cache); }
                catch (COMException e) { node.Unanswered = "its further items: " + DescribeHResult(e); return; }
            }
        }

        // The bulk fetch of the children timed out: one element, or the app, is slow. Take the
        // children without properties, then each child's properties on its own, so an element that
        // does not answer costs only itself and shows as such.
        void ChildrenOneByOne(IUIAutomationElement el, UiNode node, int depth, COMException first)
        {
            IUIAutomationElementArray? bare;
            try { bare = el.FindAllBuildCache(TreeScope.TreeScope_Children, ControlView, BareCache); }
            catch (COMException) { node.Unanswered = "its children: " + DescribeHResult(first); return; }
            var length = bare?.Length ?? 0;
            if (depth >= options.MaxDepth) { node.OmittedChildren = length; return; }
            for (var i = 0; i < length; i++)
            {
                if (Stop()) { node.OmittedChildren = length - i; break; }
                var element = bare!.GetElement(i);
                IUIAutomationElement full;
                try { full = element.BuildUpdatedCache(Cache); }
                catch (COMException e)
                {
                    Attach(node, Add(element, new UiNode { ControlType = "Element", Unanswered = DescribeHResult(e) }));
                    continue;
                }
                try { Attach(node, Build(full, depth + 1)); }
                catch (COMException) { /* vanished */ }
            }
        }

        var rootNode = Build(root, 0);
        return new Capture(rootNode, elements, outOfTime);
    }

    internal static string DescribeHResult(COMException e) => (uint)e.HResult switch
    {
        0x80040201 => "the element is no longer available (UIA_E_ELEMENTNOTAVAILABLE)",
        0x80040200 => "the element is not enabled (UIA_E_ELEMENTNOTENABLED)",
        0x80131509 => "the operation is not valid in the element's current state (UIA_E_INVALIDOPERATION)",
        0x80131505 => "the target did not answer in time (UIA_E_TIMEOUT)",
        0x80070005 => "access denied (the target probably runs elevated)",
        _ => $"0x{(uint)e.HResult:X8} {e.Message}",
    };

    /// <summary>Elements whose children are never what a search is after (a button's label, an edit's
    /// scroll bars; not Text, which can hold links in WPF and WinUI). The search in parts does not ask for them: one call per button of a 1,500-button
    /// panel took 23 s on WinForms, .NET Framework.</summary>
    private static bool IsLeafLike(UiNode n)
        => n.Is("Button") || n.Is("CheckBox") || n.Is("RadioButton") || n.Is("Edit") || n.Is("Image")
           || n.Is("Hyperlink") || n.Is("ProgressBar") || n.Is("Separator") || n.Is("Thumb") || n.Is("ScrollBar") || n.Is("Slider");

    private static bool IsListLike(UiNode n)
        => n.Is("List") || n.Is("Tree") || n.Is("DataGrid") || n.Is("Table") || n.Is("Menu");

    /// <summary>Converts the cached properties of one element into a node (no children).</summary>
    public UiNode ToNode(IUIAutomationElement el)
    {
        var n = new UiNode
        {
            ControlType = UiaIds.ControlTypeName(el.CachedControlType),
            Name = NullIfEmpty(el.CachedName),
            AutomationId = NullIfEmpty(el.CachedAutomationId),
            ClassName = NullIfEmpty(el.CachedClassName),
            FrameworkId = NullIfEmpty(el.CachedFrameworkId),
            NativeWindowHandle = (long)el.CachedNativeWindowHandle,
            IsEnabled = el.CachedIsEnabled != 0,
            IsOffscreen = el.CachedIsOffscreen != 0,
        };
        void Pattern(int availabilityProperty, string name)
        {
            if (Bool(el, availabilityProperty) == true) n.Patterns.Add(name);
        }
        Pattern(UiaIds.IsInvokePatternAvailable, "Invoke");
        Pattern(UiaIds.IsValuePatternAvailable, "Value");
        Pattern(UiaIds.IsSelectionItemPatternAvailable, "SelectionItem");
        Pattern(UiaIds.IsSelectionPatternAvailable, "Selection");
        Pattern(UiaIds.IsExpandCollapsePatternAvailable, "ExpandCollapse");
        Pattern(UiaIds.IsTogglePatternAvailable, "Toggle");
        Pattern(UiaIds.IsWindowPatternAvailable, "Window");
        Pattern(UiaIds.IsTextPatternAvailable, "Text");
        Pattern(UiaIds.IsLegacyIAccessiblePatternAvailable, "LegacyIAccessible");
        Pattern(UiaIds.IsRangeValuePatternAvailable, "RangeValue");
        if (n.Has("RangeValue") && Cached(el, UiaIds.RangeValueValue) is double rv) n.RangeValue = rv;

        if (n.Has("Value"))
        {
            n.Value = Str(el, UiaIds.ValueValue) ?? "";
            n.IsReadOnly = Bool(el, UiaIds.ValueIsReadOnly);
        }
        if (n.Has("Toggle") && Int(el, UiaIds.ToggleState) is { } t) n.ToggleState = UiaIds.ToggleStateName(t);
        if (n.Has("ExpandCollapse") && Int(el, UiaIds.ExpandCollapseState) is { } e) n.ExpandCollapseState = UiaIds.ExpandStateName(e);
        if (n.Has("SelectionItem")) n.IsSelected = Bool(el, UiaIds.SelectionItemIsSelected);
        if (n.Has("Window")) n.IsModal = Bool(el, UiaIds.WindowIsModal);
        return n;
    }

    public int CachedProcessId(IUIAutomationElement el) => Int(el, UiaIds.ProcessId) ?? 0;

    private object? Cached(IUIAutomationElement el, int property)
    {
        object v;
        try { v = el.GetCachedPropertyValue(property); }
        catch (Exception e) when (e is COMException or ArgumentException) { return null; } // ArgumentException: not in this cache (the search cache holds fewer)
        return ReferenceEquals(v, _notSupported) ? null : v;
    }

    private bool? Bool(IUIAutomationElement el, int p) => Cached(el, p) switch { bool b => b, int i => i != 0, _ => null };
    private int? Int(IUIAutomationElement el, int p) => Cached(el, p) switch { int i => i, _ => null };
    private string? Str(IUIAutomationElement el, int p) => Cached(el, p) as string;

    private static string? NullIfEmpty(string? s) => string.IsNullOrEmpty(s) ? null : s;

    // ---------- search ----------

    /// <summary>
    /// Server-side search under <paramref name="root"/> (control view, descendants), narrowed by
    /// the selector's exact fields; name matching is finished client-side by <see cref="Selector.Matches"/>.
    /// </summary>
    /// <summary>The elements under <paramref name="root"/> (itself included) that match; <paramref name="visit"/>
    /// sees every element the search passed, e.g. to name the unselected tabs when nothing matched.</summary>
    public List<IUIAutomationElement> FindAll(IUIAutomationElement root, Selector selector, int max, Action<UiNode>? visit = null, Action<string>? skipped = null)
    {
        var conditions = new List<IUIAutomationCondition> { ControlView };
        if (selector.AutomationId is { } id) conditions.Add(Automation.CreatePropertyCondition(UiaIds.AutomationId, id));
        if (selector.ControlType is { } ct)
        {
            var ctId = UiaIds.ControlTypeId(ct)
                       ?? throw new ArgumentException($"Unknown control_type '{ct}'. Known: {string.Join(", ", UiaIds.AllControlTypeNames)}.");
            conditions.Add(Automation.CreatePropertyCondition(UiaIds.ControlType, ctId));
        }
        if (selector.ClassName is { } cls) conditions.Add(Automation.CreatePropertyCondition(UiaIds.ClassName, cls));
        var condition = conditions.Count == 1 ? conditions[0] : Automation.CreateAndConditionFromArray(conditions.ToArray());

        return FindAllInParts(root, selector, condition, max, visit, skipped);
    }

    private const uint UiaTimeout = 0x80131505;
    private static readonly TimeSpan InPartsLimit = TimeSpan.FromSeconds(25);

    /// <summary>A search goes no deeper and visits no more: an endless accessible tree (a provider whose
    /// child has it as its child) otherwise keeps the walk going until its deadline.</summary>
    private const int SearchMaxDepth = 40;
    private const int SearchMaxNodes = 20000;
    private static readonly TimeSpan ListSearchLimit = TimeSpan.FromSeconds(5);

    /// <summary>Leaves a UIA call running that cannot be cancelled, without an unobserved exception later.</summary>
    internal static void Abandon(Task t) => t.ContinueWith(x => _ = x.Exception, TaskContinuationOptions.OnlyOnFaulted);

    /// <summary>
    /// The search. Not one UIA search call over the whole window: UIA bounds each transaction, not the
    /// search, and one call through a 5,000-row list view of a 32-bit WinForms app ran for days
    /// (measured 2026-12-11); a call cannot be stopped once started. Instead the window is walked level
    /// by level, one call per element for its children, skipping the children of leaf-like elements;
    /// lists, trees and tables come last, and only when nothing else matched, each searched on its own
    /// within a time limit, so the rest of the window is found even when a big list does not answer.
    /// Throws the timeout only when nothing at all could be searched.
    /// </summary>
    /// <summary>A list's rows, where it says (GridPattern); null when it does not.</summary>
    public int? RowCount(IUIAutomationElement list)
    {
        try { return Pattern<IUIAutomationGridPattern>(list, UiaIds.GridPattern)?.CurrentRowCount; }
        catch (COMException) { return null; }
    }

    /// <summary>A search does not go through a list longer than this: the app has to produce every row for it
    /// (a WinForms virtual list of 100,000 rows hung its app). select(item=...) looks items up directly.</summary>
    public const int SearchMaxListRows = 5000;

    private List<IUIAutomationElement> FindAllInParts(IUIAutomationElement root, Selector selector, IUIAutomationCondition condition, int max, Action<UiNode>? visit, Action<string>? skipped)
    {
        var result = new List<IUIAutomationElement>();
        var lists = new List<IUIAutomationElement>();
        var queue = new Queue<(IUIAutomationElement El, int Depth)>();
        queue.Enqueue((root, 0));
        var answered = false;
        var visited = 0;
        var deadline = DateTime.UtcNow + InPartsLimit;
        void Take(IUIAutomationElement el, UiNode n)
        {
            visit?.Invoke(n);
            // selector.Matches checks every field, the server-side ones (id, type, class) included.
            if (result.Count >= max || !selector.Matches(n)) return;
            try { result.Add(el.BuildUpdatedCache(Cache)); }
            catch (COMException) { /* gone meanwhile */ }
        }
        try { Take(root, ToNode(root.BuildUpdatedCache(SearchCache))); } catch (COMException) { }
        while (queue.Count > 0 && result.Count < max && visited < SearchMaxNodes && DateTime.UtcNow < deadline)
        {
            var (el, depth) = queue.Dequeue();
            IUIAutomationElementArray? children;
            try { children = el.FindAllBuildCache(TreeScope.TreeScope_Children, ControlView, SearchCache); }
            catch (COMException) { continue; }
            answered = true;
            var fromWindows = OutOfSightWindowChildren((nint)el.CachedNativeWindowHandle, children, SearchCache);
            var count = fromWindows?.Count ?? children?.Length ?? 0;
            for (var i = 0; i < count; i++)
            {
                var child = fromWindows is not null ? fromWindows[i] : children!.GetElement(i);
                var n = ToNode(child);
                visited++;
                Take(child, n);
                if (IsListLike(n)) lists.Add(child);
                else if (!IsLeafLike(n) && depth + 1 < SearchMaxDepth) queue.Enqueue((child, depth + 1));
            }
        }
        // List contents only when nothing outside lists matched. A list's search makes the app produce its
        // items: a virtual list of 100,000 rows kept a WinForms app (.NET Framework) busy past every timeout,
        // and a search left running cannot be stopped.
        foreach (var list in result.Count > 0 ? [] : lists)
        {
            if (result.Count >= max || DateTime.UtcNow >= deadline) break;
            if (RowCount(list) is > SearchMaxListRows and var rows)
            {
                skipped?.Invoke($"'{ToNode(list).Name ?? ToNode(list).AutomationId ?? "a list"}' ({rows} rows)");
                continue;
            }
            var search = Task.Run(() => list.FindAllBuildCache(TreeScope.TreeScope_Descendants, condition, SearchCache));
            IUIAutomationElementArray? found;
            try
            {
                if (!search.Wait(ListSearchLimit)) { Abandon(search); continue; }
                found = search.Result;
            }
            catch (AggregateException) { continue; }
            for (var i = 0; i < (found?.Length ?? 0) && result.Count < max; i++)
            {
                var el = found!.GetElement(i);
                Take(el, ToNode(el));
            }
        }
        if (!answered) throw new COMException("the target did not answer in time", unchecked((int)UiaTimeout));
        return result;
    }

    // ---------- patterns ----------

    public T? Pattern<T>(IUIAutomationElement el, int patternId) where T : class
    {
        try { return el.GetCurrentPattern(patternId) as T; }
        catch (COMException) { return null; }
    }
}
