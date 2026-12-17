using WinUiaMcp.Core;

namespace WinUiaMcp.Tests;

internal static class T
{
    public static UiNode N(string type, string? name = null, string? id = null, string? cls = null, params UiNode[] children)
    {
        var n = new UiNode { ControlType = type, Name = name, AutomationId = id, ClassName = cls };
        n.Children.AddRange(children);
        return n;
    }

    public static UiNode P(this UiNode n, params string[] patterns)
    {
        n.Patterns.AddRange(patterns);
        return n;
    }

    public static UiNode V(this UiNode n, string value)
    {
        if (!n.Has("Value")) n.Patterns.Add("Value");
        n.Value = value;
        return n;
    }
}

public class TreeFormatterTests
{
    private static UiNode Sample() => T.N("Window", "Settings", null, "#32770",
        T.N("TitleBar", "Settings", children: [T.N("Button", "Close").P("Invoke")]),
        T.N("Pane", null, "40965", "DUIViewWndClassName",
            T.N("Pane", null, null, null,
                T.N("Edit", "Name", "1001", "Edit").V("Model A"),
                T.N("Text", null),
                T.N("Text", "Hint text"))),
        T.N("ScrollBar", "Vertical", children: [T.N("Button", "Line up").P("Invoke")]),
        T.N("Group", "Options", null, null, T.N("CheckBox", "Enable", "12").P("Toggle")),
        T.N("Button", "Hidden", "99").P("Invoke"),
        T.N("Button", "OK", "1", "Button").P("Invoke")).Link();

    [Fact]
    public void Drops_scrollbars_titlebars_and_their_subtrees()
    {
        var text = TreeFormatter.Format(Sample(), new FormatOptions());
        Assert.DoesNotContain("TitleBar", text);
        Assert.DoesNotContain("ScrollBar", text);
        Assert.DoesNotContain("Line up", text);
        Assert.DoesNotContain("Close", text);
    }

    [Fact]
    public void Folds_unnamed_panes_and_hoists_their_children()
    {
        var text = TreeFormatter.Format(Sample(), new FormatOptions());
        Assert.DoesNotContain("Pane", text);
        // The edit two panes down is printed directly under the window.
        Assert.Contains("\n  - Edit \"Name\" id=1001 {Value} value=\"Model A\"\n", text);
    }

    [Fact]
    public void Keeps_named_groups_and_drops_unnamed_text()
    {
        var text = TreeFormatter.Format(Sample(), new FormatOptions());
        Assert.Contains("- Group \"Options\"", text);
        Assert.Contains("    - CheckBox \"Enable\" id=12 {Toggle}", text);
        Assert.Contains("- Text \"Hint text\"", text);
        Assert.DoesNotContain("- Text\n", text);
    }

    [Fact]
    public void Offscreen_elements_are_hidden_unless_asked_for()
    {
        var root = Sample();
        root.Children.Single(c => c.Name == "Hidden").IsOffscreen = true;
        Assert.DoesNotContain("Hidden", TreeFormatter.Format(root, new FormatOptions()));
        Assert.Contains("Button \"Hidden\" id=99 {Invoke} offscreen", TreeFormatter.Format(root, new FormatOptions(IncludeOffscreen: true)));
    }

    [Fact]
    public void Refs_are_printed_and_only_for_printed_nodes()
    {
        var root = Sample();
        var printed = TreeFormatter.PrintedNodes(root, new FormatOptions()).ToList();
        var refs = printed.Select((n, i) => (n, r: "e" + (i + 1))).ToDictionary(x => x.n, x => x.r);
        var text = TreeFormatter.Format(root, new FormatOptions(), n => refs.GetValueOrDefault(n));
        Assert.Equal(printed.Count, text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.StartsWith("- [e1] Window \"Settings\" class=#32770", text);
        Assert.Contains($"[{refs[printed.Single(n => n.Name == "OK")]}] Button \"OK\" id=1 {{Invoke}}", text);
        Assert.DoesNotContain(printed, n => n.Is("Pane") || n.Is("TitleBar"));
    }

    [Fact]
    public void Omitted_children_are_announced()
    {
        var list = T.N("List", "Items", children: [T.N("ListItem", "a")]);
        list.OmittedChildren = 250;
        var text = TreeFormatter.Format(T.N("Window", "w", children: [list]).Link(), new FormatOptions());
        Assert.Contains("- ... 250 more not captured", text);
    }

    [Fact]
    public void Long_names_and_values_are_truncated_and_escaped()
    {
        var n = T.N("Edit", new string('x', 300)).V("line1\nline2 \"quoted\"");
        var line = TreeFormatter.Line(n, new FormatOptions(MaxNameLength: 10), null);
        Assert.Contains("\"xxxxxxxxxx...\"", line);
        Assert.Contains("value=\"line1\\nline2 \\\"quoted\\\"\"", line);
    }

    [Fact]
    public void States_are_shown()
    {
        var n = T.N("CheckBox", "c").P("Toggle", "LegacyIAccessible");
        n.ToggleState = "On";
        n.IsEnabled = false;
        var line = TreeFormatter.Line(n, new FormatOptions(), "e3");
        Assert.Equal("[e3] CheckBox \"c\" {Toggle} toggle=On disabled", line);
    }
}

public class SelectorTests
{
    private static readonly UiNode Root = T.N("Window", "Open", null, "#32770",
        T.N("ComboBox", "File name:", "1148", "ComboBox", T.N("Edit", "File name:", "1148", "Edit").V("")),
        T.N("SplitButton", "&Open", "1", "Button").P("Invoke"),
        T.N("Button", "Cancel", "2", "Button").P("Invoke")).Link();

    [Fact]
    public void All_given_fields_must_match()
    {
        Assert.Single(new Selector(AutomationId: "1148", ControlType: "Edit").FindAll(Root));
        Assert.Equal(2, new Selector(AutomationId: "1148").FindAll(Root).Count());
        Assert.Empty(new Selector(AutomationId: "1148", ControlType: "Button").FindAll(Root));
    }

    [Fact]
    public void Name_ignores_case_and_mnemonics_automation_id_is_exact()
    {
        Assert.Equal(2, new Selector(Name: "open").FindAll(Root).Count()); // the window and "&Open"
        Assert.Single(new Selector(Name: "open", ControlType: "splitbutton").FindAll(Root));
        Assert.Single(new Selector(NameContains: "CANC").FindAll(Root));
        Assert.Empty(new Selector(AutomationId: "1 ").FindAll(Root));
    }

    [Fact]
    public void Empty_args_give_no_selector()
    {
        Assert.Null(Selector.FromArgs(null, "", null, null, null));
        Assert.NotNull(Selector.FromArgs("1", null, null, null, null));
    }
}
