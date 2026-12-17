using System.Text;

namespace WinUiaMcp.Core;

public sealed record FormatOptions(bool IncludeOffscreen = false, int MaxNameLength = 120, int MaxValueLength = 200);

/// <summary>
/// Turns a captured tree into a compact, indented outline for an agent. Trimming rules:
/// scroll bars, thumbs and title bars are dropped with their subtrees; offscreen subtrees are
/// dropped unless asked for; unnamed structural containers (Pane, Group, Custom) without an
/// actionable pattern are not printed and their children move up a level; unnamed Text is dropped.
/// </summary>
public static class TreeFormatter
{
    private static readonly HashSet<string> DroppedTypes = new(StringComparer.OrdinalIgnoreCase)
        { "ScrollBar", "Thumb", "TitleBar" };

    private static readonly HashSet<string> StructuralTypes = new(StringComparer.OrdinalIgnoreCase)
        { "Pane", "Group", "Custom" };

    /// <summary>Patterns worth showing; LegacyIAccessible is on almost everything and only adds noise.</summary>
    private static readonly string[] ShownPatterns =
        ["Invoke", "Value", "SelectionItem", "Selection", "ExpandCollapse", "Toggle", "Window", "Text"];

    private static readonly HashSet<string> ActionPatterns = new(StringComparer.Ordinal)
        { "Invoke", "Value", "SelectionItem", "Selection", "ExpandCollapse", "Toggle", "Text" };

    /// <summary>Whether the node is printed at all (its subtree may still be).</summary>
    public static bool IsDropped(UiNode n, FormatOptions o)
        => DroppedTypes.Contains(n.ControlType) || (n.IsOffscreen && !o.IncludeOffscreen);

    /// <summary>Unnamed structural container without anything to act on: hoist its children.</summary>
    public static bool IsCollapsed(UiNode n)
        => n.Parent is not null
           && StructuralTypes.Contains(n.ControlType)
           && string.IsNullOrWhiteSpace(n.Name)
           && n.Unanswered is null
           && !n.Patterns.Any(ActionPatterns.Contains);

    public static bool IsNoise(UiNode n) => n.Is("Text") && string.IsNullOrWhiteSpace(n.Name);

    public static string Format(UiNode root, FormatOptions options, Func<UiNode, string?>? refOf = null)
    {
        var sb = new StringBuilder();
        Write(root, 0, options, refOf, sb);
        return sb.ToString();
    }

    /// <summary>The nodes that would be printed, in order; used to register refs only for what the agent sees.</summary>
    public static IEnumerable<UiNode> PrintedNodes(UiNode root, FormatOptions options)
    {
        if (IsDropped(root, options)) yield break;
        if (!IsCollapsed(root) && !IsNoise(root)) yield return root;
        foreach (var c in root.Children)
            foreach (var n in PrintedNodes(c, options))
                yield return n;
    }

    private static void Write(UiNode n, int depth, FormatOptions o, Func<UiNode, string?>? refOf, StringBuilder sb)
    {
        if (IsDropped(n, o)) return;
        var printed = !IsCollapsed(n) && !IsNoise(n);
        if (printed)
        {
            sb.Append(' ', depth * 2).Append("- ").Append(Line(n, o, refOf?.Invoke(n))).Append('\n');
            depth++;
        }
        foreach (var c in n.Children) Write(c, depth, o, refOf, sb);
        if (n.OmittedChildren > 0)
            sb.Append(' ', depth * 2).Append("- ... ").Append(n.OmittedChildren).Append(" more not captured\n");
        else if (n.MoreChildren)
            sb.Append(' ', depth * 2).Append("- ... more not captured (raise max_list_items)\n");
    }

    public static string Line(UiNode n, FormatOptions o, string? reference)
    {
        var sb = new StringBuilder();
        if (reference is not null) sb.Append('[').Append(reference).Append("] ");
        sb.Append(n.ControlType.Length > 0 ? n.ControlType : "Element");
        if (!string.IsNullOrEmpty(n.Name)) sb.Append(" \"").Append(Escape(Truncate(n.Name, o.MaxNameLength))).Append('"');
        if (!string.IsNullOrEmpty(n.AutomationId)) sb.Append(" id=").Append(Truncate(n.AutomationId, 60));
        if (!string.IsNullOrEmpty(n.ClassName) && !string.Equals(n.ClassName, n.ControlType, StringComparison.OrdinalIgnoreCase))
            sb.Append(" class=").Append(Truncate(n.ClassName, 40));
        var patterns = ShownPatterns.Where(n.Has).ToList();
        if (patterns.Count > 0) sb.Append(" {").Append(string.Join(',', patterns)).Append('}');
        if (n.Value is not null && n.Has("Value")) sb.Append(" value=\"").Append(Escape(Truncate(n.Value, o.MaxValueLength))).Append('"');
        else if (n.RangeValue is not null) sb.Append(" value=").Append(n.ShownValue);
        if (n.IsReadOnly == true && n.Has("Value")) sb.Append(" readonly");
        if (n.ToggleState is not null) sb.Append(" toggle=").Append(n.ToggleState);
        if (n.ExpandCollapseState is not null) sb.Append(" expand=").Append(n.ExpandCollapseState);
        if (n.IsSelected == true) sb.Append(" selected");
        if (n.IsModal == true) sb.Append(" modal");
        if (!n.IsEnabled) sb.Append(" disabled");
        if (n.IsOffscreen) sb.Append(" offscreen");
        if (n.Unanswered is not null) sb.Append(" [did not answer: ").Append(n.Unanswered).Append(']');
        return sb.ToString();
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "...";

    private static string Escape(string s) => s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\"", "\\\"");
}
