using System.Xml.Linq;

namespace ModManager.Tests.Text;

/// <summary>
/// Fence 7. A key in Resources.resw shaped &lt;Uid&gt;.&lt;Property&gt; sets that property on every element that carries
/// the x:Uid. A property the element lacks does not fail the build and no walk sees it: the XAML throws when it loads.
/// Each key's property must be in the table below for the element type that carries the x:Uid. The attached forms
/// ([using:...]AutomationProperties.Name and ToolTipService.ToolTip) are legal on any element. The table grows only from
/// what the App's XAML uses, and each row is checked against the WinUI docs first.
/// </summary>
public class XUidKeyPropertyTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string[] Attached =
    [
        "[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name",
        "[using:Microsoft.UI.Xaml.Automation]AutomationProperties.HelpText",
        "[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip",
    ];

    /// <summary>Element type (no XML prefix) to the properties an x:Uid key may set on it.</summary>
    internal static readonly IReadOnlyDictionary<string, string[]> Legal = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["TextBlock"] = ["Text"],
        ["Run"] = ["Text"],
        ["MenuFlyoutItem"] = ["Text"],
        ["MenuFlyoutSubItem"] = ["Text"],
        ["Button"] = ["Content"],
        ["CheckBox"] = ["Content"],
        ["RadioButton"] = ["Content"],
        ["ToggleButton"] = ["Content"],
        ["HyperlinkButton"] = ["Content"],
        ["DropDownButton"] = ["Content"],
        ["ComboBoxItem"] = ["Content"],
        ["ListViewItem"] = ["Content"],
        ["TextBox"] = ["Header", "PlaceholderText", "Text"],
        ["NumberBox"] = ["Header"],
        ["ContentDialog"] = ["Title", "PrimaryButtonText", "SecondaryButtonText", "CloseButtonText"],
        ["ToggleSwitch"] = ["Header", "OnContent", "OffContent"],
        // Only the attached forms are keyed on these today.
        ["ComboBox"] = ["Header", "PlaceholderText"],
        ["Expander"] = ["Header"],
        ["StackPanel"] = [],
        ["ListView"] = [],
    };

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    /// <summary>uid to the element types that carry it, from the XAML sources.</summary>
    internal static Dictionary<string, HashSet<string>> UidElements(IEnumerable<string> xamlSources)
    {
        var map = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var src in xamlSources)
            foreach (var e in XDocument.Parse(src).Descendants())
                if (e.Attribute(X + "Uid")?.Value is { Length: > 0 } uid)
                {
                    if (!map.TryGetValue(uid, out var set)) map[uid] = set = new HashSet<string>(StringComparer.Ordinal);
                    set.Add(e.Name.LocalName);
                }
        return map;
    }

    /// <summary>One line per key whose property an element carrying its x:Uid does not have. Empty when all are legal.</summary>
    internal static List<string> Problems(IEnumerable<string> keys, IReadOnlyDictionary<string, HashSet<string>> uidElements)
    {
        var problems = new List<string>();
        foreach (var key in keys)
        {
            var dot = key.IndexOf('.');
            if (dot < 0) continue; // a code key, not an x:Uid key
            var uid = key[..dot];
            var property = key[(dot + 1)..];
            if (!uidElements.TryGetValue(uid, out var elements)) continue; // fence 2's question, not this one
            if (Attached.Contains(property, StringComparer.Ordinal)) continue;
            foreach (var element in elements.OrderBy(e => e, StringComparer.Ordinal))
            {
                if (!Legal.TryGetValue(element, out var legal))
                    problems.Add($"{key}: <{element}> is not in the table; add it only after checking the WinUI docs for '{property}'.");
                else if (!legal.Contains(property, StringComparer.Ordinal))
                    problems.Add($"{key}: <{element}> has no '{property}' property here; the XAML would throw when it loads.");
            }
        }
        return problems;
    }

    [Fact]
    public void Every_x_Uid_key_names_a_property_its_element_has()
    {
        var root = RepoRoot();
        var xaml = XamlProseFenceTests.XamlFiles(root).Select(File.ReadAllText).ToList();
        var uids = UidElements(xaml);
        Assert.True(uids.Count > 100, $"Found only {uids.Count} x:Uid values; the walk is broken.");
        var table = Catalogs.AppCultures(root)["en-US"];
        var problems = Problems(table.Keys, uids);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void A_planted_key_with_a_property_the_element_lacks_is_caught()
    {
        var uids = UidElements(["<Page xmlns=\"x\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"><TextBlock x:Uid=\"A\"/><Button x:Uid=\"B\"/><Grid x:Uid=\"C\"/></Page>"]);
        Assert.Empty(Problems(["A.Text", "B.Content", "B.[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip", "Code_Key"], uids));
        Assert.Single(Problems(["A.Header"], uids));
        Assert.Single(Problems(["B.Text"], uids));
        Assert.Single(Problems(["C.Text"], uids));
    }
}
