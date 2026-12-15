using System.Xml.Linq;

namespace ModManager.Tests.Text;

/// <summary>
/// The App twin of <see cref="ConversionLedgerTests"/>: every literal an L3 surface moved into
/// Strings/en-US/Resources.resw, beside the key it became (Key TAB literal, under a "# file" header). A key with a dot is
/// an x:Uid key: the literal is the XAML attribute value as written, XML-decoded, and the table value equals it. A key
/// without a dot is a code key: the literal is the C# string body as written, and the table's English with its {n} holes
/// replaced by the literal's own holes in order reproduces it. A plural family ledgers each form by hand.
/// </summary>
public class AppConversionLedgerTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    /// <summary>Null when the table reads the same as the literal; otherwise what differs.</summary>
    internal static string? Check(string key, string literal, IReadOnlyDictionary<string, string> table)
    {
        if (!table.TryGetValue(key, out var value)) return $"{key}: no such key in the English table.";
        string expected, shown;
        if (key.Contains('.'))
        {
            try { expected = (string)XElement.Parse($"<a v=\"{literal}\"/>").Attribute("v")!; }
            catch (System.Xml.XmlException) { return $"{key}: literal is not valid XML attribute text."; }
            shown = value;
        }
        else
        {
            expected = ConversionLedgerTests.Decode(literal);
            shown = ConversionLedgerTests.Render(value, literal);
        }
        return shown == expected ? null : $"{key}: the table reads \"{shown}\", the literal read \"{expected}\".";
    }

    internal static List<string> Problems(IEnumerable<string> ledgerLines, IReadOnlyDictionary<string, string> table)
    {
        var problems = new List<string>();
        foreach (var raw in ledgerLines)
        {
            if (raw.Length == 0 || raw.StartsWith('#')) continue;
            var tab = raw.IndexOf('\t');
            if (tab < 0) { problems.Add($"Ledger line has no tab: {raw}"); continue; }
            if (Check(raw[..tab], raw[(tab + 1)..], table) is { } p) problems.Add(p);
        }
        return problems;
    }

    private static readonly Dictionary<string, string> Fixture = new(StringComparer.Ordinal)
    {
        ["SettingsFoo.Content"] = "Save & close",
        ["Settings_Moved"] = "{0} of {1}",
        ["Settings_Swapped"] = "{1} of {0}",
    };

    [Fact]
    public void An_x_Uid_row_that_differs_by_one_character_fails()
        => Assert.Single(Problems(["SettingsFoo.Content\tSave &amp; closf"], Fixture));

    [Fact]
    public void A_code_row_whose_hole_order_differs_fails()
    {
        Assert.Empty(Problems(["Settings_Moved\t{done} of {total}"], Fixture));
        Assert.Single(Problems(["Settings_Swapped\t{done} of {total}"], Fixture));
    }

    [Fact]
    public void A_code_row_whose_format_spec_differs_fails()
        => Assert.Single(Problems(["Settings_Moved\t{total} of {done:N0}"], Fixture));

    [Fact]
    public void A_literal_that_is_not_valid_XML_attribute_text_names_its_row()
        => Assert.Contains(Problems(["SettingsFoo.Content\tSay \"hi\""], Fixture),
            p => p.Contains("SettingsFoo.Content") && p.Contains("not valid XML attribute text"));

    [Fact]
    public void An_ampersand_entity_in_XAML_matches_the_plain_character_in_the_table()
        => Assert.Empty(Problems(["SettingsFoo.Content\tSave &amp; close"], Fixture));

    [Fact]
    public void A_ledger_key_missing_from_the_table_is_named()
        => Assert.Contains(Problems(["Gone_Key\tHello"], Fixture), p => p.Contains("Gone_Key"));

    [Fact]
    public void The_ledger_reads_the_same_as_the_table()
    {
        var root = RepoRoot();
        var cultures = Catalogs.AppCultures(root);
        Assert.True(cultures.ContainsKey("en-US"), "Strings/en-US/Resources.resw is missing.");
        var ledger = Path.Combine(root, "tests", "ModManager.Tests", "Text", "app-conversion-ledger.txt");
        var problems = Problems(File.ReadAllLines(ledger), cultures["en-US"]);
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }
}
