namespace WinUiaMcp.Uia;

/// <summary>UI Automation ids (UIAutomationClient.h). Kept as numbers so they are easy to check.</summary>
internal static class UiaIds
{
    // Properties
    public const int ProcessId = 30002;
    public const int ControlType = 30003;
    public const int Name = 30005;
    public const int IsEnabled = 30010;
    public const int AutomationId = 30011;
    public const int ClassName = 30012;
    public const int NativeWindowHandle = 30020;
    public const int IsOffscreen = 30022;
    public const int FrameworkId = 30024;
    public const int IsExpandCollapsePatternAvailable = 30028;
    public const int IsInvokePatternAvailable = 30031;
    public const int IsSelectionItemPatternAvailable = 30036;
    public const int IsSelectionPatternAvailable = 30037;
    public const int IsTextPatternAvailable = 30040;
    public const int IsTogglePatternAvailable = 30041;
    public const int IsValuePatternAvailable = 30043;
    public const int IsWindowPatternAvailable = 30044;
    public const int ValueValue = 30045;
    public const int ProviderDescription = 30107;
    public const int ValueIsReadOnly = 30046;
    public const int ExpandCollapseState = 30070;
    public const int WindowIsModal = 30077;
    public const int SelectionItemIsSelected = 30079;
    public const int ToggleState = 30086;
    public const int IsLegacyIAccessiblePatternAvailable = 30090;
    public const int IsRangeValuePatternAvailable = 30033;
    public const int RangeValueValue = 30047;

    // Patterns
    public const int InvokePattern = 10000;
    public const int SelectionPattern = 10001;
    public const int ValuePattern = 10002;
    public const int RangeValuePattern = 10003;
    public const int ExpandCollapsePattern = 10005;
    public const int WindowPattern = 10009;
    public const int SelectionItemPattern = 10010;
    public const int TextPattern = 10014;
    public const int TogglePattern = 10015;
    public const int LegacyIAccessiblePattern = 10018;
    public const int GridPattern = 10006;
    public const int ItemContainerPattern = 10019;
    public const int VirtualizedItemPattern = 10020;

    // Control types
    public const int ButtonControlType = 50000;
    public const int ComboBoxControlType = 50003;
    public const int EditControlType = 50004;
    public const int WindowControlType = 50032;

    private static readonly string[] ControlTypeNames =
    [
        "Button", "Calendar", "CheckBox", "ComboBox", "Edit", "Hyperlink", "Image", "ListItem", "List", "Menu",
        "MenuBar", "MenuItem", "ProgressBar", "RadioButton", "ScrollBar", "Slider", "Spinner", "StatusBar", "Tab",
        "TabItem", "Text", "ToolBar", "ToolTip", "Tree", "TreeItem", "Custom", "Group", "Thumb", "DataGrid",
        "DataItem", "Document", "SplitButton", "Window", "Pane", "Header", "HeaderItem", "Table", "TitleBar",
        "Separator", "SemanticZoom", "AppBar",
    ];

    public static string ControlTypeName(int id)
        => id >= 50000 && id - 50000 < ControlTypeNames.Length ? ControlTypeNames[id - 50000] : $"ControlType{id}";

    public static int? ControlTypeId(string name)
    {
        for (var i = 0; i < ControlTypeNames.Length; i++)
            if (string.Equals(ControlTypeNames[i], name, StringComparison.OrdinalIgnoreCase)) return 50000 + i;
        return null;
    }

    public static readonly string[] AllControlTypeNames = ControlTypeNames;

    public static string ToggleStateName(int v) => v switch { 0 => "Off", 1 => "On", 2 => "Indeterminate", _ => v.ToString() };

    public static string ExpandStateName(int v) => v switch
    {
        0 => "Collapsed", 1 => "Expanded", 2 => "PartiallyExpanded", 3 => "LeafNode", _ => v.ToString(),
    };
}
