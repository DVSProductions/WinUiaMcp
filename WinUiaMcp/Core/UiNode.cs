using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinUiaMcp.Core;

/// <summary>
/// A captured UI Automation element (control view). Plain data: the live layer captures it, the
/// formatter, selector matching and dialog recognizer work on it, and tests load recorded trees
/// of real dialogs as JSON.
/// </summary>
public sealed class UiNode
{
    public string ControlType { get; set; } = "";
    public string? Name { get; set; }
    public string? AutomationId { get; set; }
    public string? ClassName { get; set; }
    public string? FrameworkId { get; set; }
    public long NativeWindowHandle { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool IsOffscreen { get; set; }

    /// <summary>Supported patterns, by short name: Invoke, Value, SelectionItem, Selection, ExpandCollapse, Toggle, Window, Text, LegacyIAccessible.</summary>
    public List<string> Patterns { get; set; } = [];

    public string? Value { get; set; }

    /// <summary>A RangeValue element's number (a progress bar, a slider): WPF, Avalonia and native progress bars
    /// offer no ValuePattern, so this is the only value they show.</summary>
    public double? RangeValue { get; set; }

    /// <summary>What the element reads as: its ValuePattern value, else its range value.</summary>
    [JsonIgnore]
    public string? ShownValue => Has("Value") ? Value : RangeValue?.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public bool? IsReadOnly { get; set; }
    public string? ToggleState { get; set; }
    public string? ExpandCollapseState { get; set; }
    public bool? IsSelected { get; set; }
    public bool? IsModal { get; set; }

    /// <summary>Children that exist but were not captured (node budget or list cap).</summary>
    public int OmittedChildren { get; set; }

    /// <summary>A list walked item by item stopped at its cap; how many items follow is not known.</summary>
    public bool MoreChildren { get; set; }

    /// <summary>Why this element (or its children) is missing from the capture: it did not answer, e.g. UIA_E_TIMEOUT.</summary>
    public string? Unanswered { get; set; }

    public List<UiNode> Children { get; set; } = [];

    /// <summary>Index into the live element table of the capture that produced this node; -1 for loaded trees.</summary>
    [JsonIgnore] public int Key { get; set; } = -1;

    [JsonIgnore] public UiNode? Parent { get; set; }

    public bool Has(string pattern) => Patterns.Contains(pattern, StringComparer.Ordinal);

    public bool Is(string controlType) => string.Equals(ControlType, controlType, StringComparison.OrdinalIgnoreCase);

    public IEnumerable<UiNode> Descendants()
    {
        foreach (var c in Children)
        {
            yield return c;
            foreach (var d in c.Descendants()) yield return d;
        }
    }

    public IEnumerable<UiNode> SelfAndDescendants() => Descendants().Prepend(this);

    public IEnumerable<UiNode> Ancestors()
    {
        for (var p = Parent; p is not null; p = p.Parent) yield return p;
    }

    /// <summary>Sets Parent links after a capture or a JSON load.</summary>
    public UiNode Link()
    {
        foreach (var c in Children)
        {
            c.Parent = this;
            c.Link();
        }
        return this;
    }

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static UiNode FromJson(string json)
        => (JsonSerializer.Deserialize<UiNode>(json, JsonOptions) ?? throw new JsonException("empty tree")).Link();
}
