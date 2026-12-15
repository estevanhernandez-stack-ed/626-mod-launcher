using global::L10n;
using ModManager.Tests.L10n;
using Cat = global::L10n.Catalog;

namespace ModManager.Tests.Text;

/// <summary>Fence 8: a translation is stale when its English moves, and a generated table is never edited by hand.</summary>
public class StaleTranslationFenceTests
{
    private const string Culture = "de-DE";

    private static readonly (string Key, string En)[] App = [("Alpha.Content", "Alpha"), ("Beta.Text", "Beta")];
    private static readonly (string Key, string En)[] Core = [("Core_One", "One"), ("Core_Two", "Two")];

    private static string CleanRoot()
    {
        var root = L10nFixture.NewRoot(App, Core);
        L10nFixture.Complete(root, Cat.App, Culture, App.Select(r => (r.Key, r.En, "DE " + r.En)));
        L10nFixture.Complete(root, Cat.Core, Culture, Core.Select(r => (r.Key, r.En, "DE " + r.En)));
        var r = Generator.Generate(root, Culture);
        Assert.True(r.Written, string.Join("; ", r.Refusals));
        return root;
    }

    [Fact]
    public void A_clean_culture_reports_nothing()
    {
        var root = CleanRoot();
        try { Assert.Empty(StaleTranslationFence.Problems(root)); }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void A_stale_entry_is_reported()
    {
        var root = CleanRoot();
        try
        {
            var path = Paths.English(root, Cat.Core);
            File.WriteAllText(path, File.ReadAllText(path).Replace("<value>One</value>", "<value>One, reworded</value>"));
            var problems = StaleTranslationFence.Problems(root);
            Assert.Contains(problems, p => p.Contains("Core_One") && p.Contains("stale"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void A_hand_edited_table_is_reported()
    {
        var root = CleanRoot();
        try
        {
            var path = Paths.CultureTable(root, Cat.App, Culture);
            var text = File.ReadAllText(path);
            Assert.Contains("DE Alpha", text);
            File.WriteAllText(path, text.Replace("DE Alpha", "Hand edit"));
            var problems = StaleTranslationFence.Problems(root);
            Assert.Contains(problems, p => p.Contains("Alpha.Content") && p.Contains("hand"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void A_key_removed_from_the_table_on_disk_is_reported()
    {
        var root = CleanRoot();
        try
        {
            var path = Paths.CultureTable(root, Cat.App, Culture);
            var doc = System.Xml.Linq.XDocument.Load(path);
            doc.Root!.Elements("data").First(d => (string?)d.Attribute("name") == "Alpha.Content").Remove();
            doc.Save(path);
            Assert.Contains(StaleTranslationFence.Problems(root), p => p.Contains("Alpha.Content") && p.Contains("missing from the table"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void A_key_added_to_the_table_on_disk_is_reported()
    {
        var root = CleanRoot();
        try
        {
            var path = Paths.CultureTable(root, Cat.App, Culture);
            var doc = System.Xml.Linq.XDocument.Load(path);
            doc.Root!.Add(new System.Xml.Linq.XElement("data",
                new System.Xml.Linq.XAttribute("name", "Extra.Content"),
                new System.Xml.Linq.XElement("value", "Extra")));
            doc.Save(path);
            Assert.Contains(StaleTranslationFence.Problems(root), p => p.Contains("Extra.Content") && p.Contains("not in the generated one"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void A_culture_with_no_generated_table_is_reported()
    {
        var root = CleanRoot();
        try
        {
            File.Delete(Paths.CultureTable(root, Cat.Core, Culture));
            Assert.Contains(StaleTranslationFence.Problems(root), p => p.Contains("no generated table"));
        }
        finally { L10nFixture.Clean(root); }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void The_real_tree_has_no_stale_translation()
    {
        var root = RepoRoot();
        foreach (var c in new[] { Cat.App, Cat.Core })
        {
            var n = Tables.ReadEnglish(root, c).Count;
            Assert.True(n > 500, $"{c}'s English table holds only {n} keys; the reader is broken.");
        }
        var problems = StaleTranslationFence.Problems(root);
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }
}
