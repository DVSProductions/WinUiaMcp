namespace WinUiaMcp.Core;

/// <summary>
/// Finds elements by their UI Automation properties. All given fields must match. Name and class
/// comparisons ignore case; automation id is exact (it is an identifier, not text).
/// </summary>
public sealed record Selector(
    string? AutomationId = null,
    string? Name = null,
    string? NameContains = null,
    string? ControlType = null,
    string? ClassName = null)
{
    public static Selector? FromArgs(string? automationId, string? name, string? nameContains, string? controlType, string? className)
    {
        var s = new Selector(Clean(automationId), Clean(name), Clean(nameContains), Clean(controlType), Clean(className));
        return s.IsEmpty ? null : s;
    }

    private static string? Clean(string? v) => string.IsNullOrEmpty(v) ? null : v;

    public bool IsEmpty => AutomationId is null && Name is null && NameContains is null && ControlType is null && ClassName is null;

    public bool Matches(UiNode n)
    {
        if (AutomationId is not null && !string.Equals(n.AutomationId, AutomationId, StringComparison.Ordinal)) return false;
        if (Name is not null && !NameEquals(n.Name, Name)) return false;
        if (NameContains is not null && (n.Name is null || !NameContainsText(n.Name, NameContains))) return false;
        if (ControlType is not null && !string.Equals(n.ControlType, ControlType, StringComparison.OrdinalIgnoreCase)) return false;
        if (ClassName is not null && !string.Equals(n.ClassName, ClassName, StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    /// <summary>Win32 labels can carry a mnemonic ampersand ("&amp;Open"); compare without it.</summary>
    internal static string Normalize(string? s) => (s ?? "").Replace("&", "").Trim();

    /// <summary>
    /// The name without a WPF/Avalonia access-key marker: one '_' before the key ("_Save settings"); "__" is a
    /// literal underscore. Avalonia keeps the marker in a button's UIA name (measured on Avalonia 12).
    /// </summary>
    internal static string WithoutAccessKey(string s)
    {
        var i = s.IndexOf('_');
        while (i >= 0 && i + 1 < s.Length && s[i + 1] == '_') i = s.IndexOf('_', i + 2);
        return (i >= 0 && i + 1 < s.Length ? s.Remove(i, 1) : s).Replace("__", "_");
    }

    /// <summary>Equal names, ignoring case, '&amp;' mnemonics and an access-key underscore in the element's name.</summary>
    internal static bool NameEquals(string? actual, string wanted)
    {
        var a = Normalize(actual);
        var w = Normalize(wanted);
        return string.Equals(a, w, StringComparison.OrdinalIgnoreCase)
               || (a.Contains('_') && string.Equals(WithoutAccessKey(a), w, StringComparison.OrdinalIgnoreCase));
    }

    private static bool NameContainsText(string actual, string part)
    {
        var a = Normalize(actual);
        var p = Normalize(part);
        return a.Contains(p, StringComparison.OrdinalIgnoreCase)
               || (a.Contains('_') && WithoutAccessKey(a).Contains(p, StringComparison.OrdinalIgnoreCase));
    }

    public IEnumerable<UiNode> FindAll(UiNode root) => root.SelfAndDescendants().Where(Matches);

    public override string ToString()
    {
        var parts = new List<string>();
        if (AutomationId is not null) parts.Add($"automation_id='{AutomationId}'");
        if (Name is not null) parts.Add($"name='{Name}'");
        if (NameContains is not null) parts.Add($"name_contains='{NameContains}'");
        if (ControlType is not null) parts.Add($"control_type='{ControlType}'");
        if (ClassName is not null) parts.Add($"class_name='{ClassName}'");
        return string.Join(", ", parts);
    }
}
