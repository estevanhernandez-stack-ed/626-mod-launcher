using L10n;
using ModManager.Tests.Text;

namespace ModManager.Tests.L10n;

// The tests have a Catalog namespace of their own, so the enum goes by another name here.
using Cat = global::L10n.Catalog;

public class GeneratorTests
{
    private const string Culture = "de-DE";
    private const string Tricky = "a < b & c\nsecond line \"q\"";

    private static readonly (string Key, string En)[] App =
        [("Alpha.Content", "Alpha"), ("Beta.Text", Tricky), ("Gamma.Content", "Gamma")];
    private static readonly (string Key, string En)[] Core = [("Core_One", "One"), ("Core_Two", "Two")];

    private static string Data(string key, string value, string? comment = null) =>
        $"  <data name=\"{key}\" xml:space=\"preserve\"><value>{System.Security.SecurityElement.Escape(value)}</value>"
        + (comment is null ? "" : $"<comment>{comment}</comment>") + "</data>\r\n";

    private static void WriteTable(string path, (string Key, string En)[] rows, bool comments)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var body = string.Concat(rows.Select(r => Data(r.Key, r.En, comments ? "note for translators" : null)));
        File.WriteAllText(path, "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<root>\r\n" + body + "</root>\r\n", new System.Text.UTF8Encoding(false));
    }

    private static string Fake(Action<string>? tweak = null, bool comments = false)
    {
        var root = Path.Combine(Path.GetTempPath(), "l10n-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "src", "ModManager.Core"));
        WriteTable(Paths.English(root, Cat.App), App, comments);
        WriteTable(Paths.English(root, Cat.Core), Core, comments);
        Complete(root, Cat.App, App);
        Complete(root, Cat.Core, Core);
        tweak?.Invoke(root);
        return root;
    }

    private static void Complete(string root, Cat c, (string Key, string En)[] rows)
    {
        var f = new CatalogFile(1, Culture, new(StringComparer.Ordinal));
        foreach (var (k, en) in rows) f.Entries[k] = new Entry("DE " + en, Hash.Of(en), null);
        f.Save(Paths.Json(root, Culture, c));
    }

    private static void Edit(string root, Cat c, Action<CatalogFile> change)
    {
        var p = Paths.Json(root, Culture, c);
        var f = CatalogFile.Load(p);
        change(f);
        f.Save(p);
    }

    private static void Clean(string root) { try { Directory.Delete(root, true); } catch { } }

    [Fact]
    public void A_complete_culture_writes_both_tables_in_English_order()
    {
        var root = Fake();
        try
        {
            var r = Generator.Generate(root, Culture);
            Assert.True(r.Written);
            Assert.Empty(r.Refusals);
            var app = Catalogs.ReadTable(Paths.CultureTable(root, Cat.App, Culture));
            Assert.Equal(App.Select(x => x.Key), app.Keys);
            Assert.Equal("DE Alpha", app["Alpha.Content"]);
            var core = Catalogs.ReadTable(Paths.CultureTable(root, Cat.Core, Culture));
            Assert.Equal(Core.Select(x => x.Key), core.Keys);
            Assert.Equal("DE Two", core["Core_Two"]);
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Special_characters_round_trip_exactly()
    {
        var root = Fake(r => Edit(r, Cat.App, f => f.Entries["Beta.Text"] = new Entry("x < y & z\nZeile \"zwei\" \u00e4\u0416", Hash.Of(Tricky), null)));
        try
        {
            Assert.True(Generator.Generate(root, Culture).Written);
            var app = Catalogs.ReadTable(Paths.CultureTable(root, Cat.App, Culture));
            Assert.Equal("x < y & z\nZeile \"zwei\" \u00e4\u0416", app["Beta.Text"]);
        }
        finally { Clean(root); }
    }

    [Fact]
    public void A_missing_key_is_refused_and_nothing_is_written()
    {
        var root = Fake(r => Edit(r, Cat.Core, f => f.Entries.Remove("Core_Two")));
        try
        {
            var r = Generator.Generate(root, Culture);
            Assert.False(r.Written);
            Assert.Single(r.Refusals);
            Assert.Contains("Core_Two", r.Refusals[0]);
            Assert.False(File.Exists(Paths.CultureTable(root, Cat.App, Culture)));
            Assert.False(File.Exists(Paths.CultureTable(root, Cat.Core, Culture)));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void An_extra_key_is_refused()
    {
        var root = Fake(r => Edit(r, Cat.App, f => f.Entries["Ghost.Text"] = new Entry("Geist", Hash.Of("x"), null)));
        try
        {
            var r = Generator.Generate(root, Culture);
            Assert.False(r.Written);
            Assert.Contains(r.Refusals, x => x.Contains("Ghost.Text"));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void An_empty_text_is_refused()
    {
        var root = Fake(r => Edit(r, Cat.App, f => f.Entries["Alpha.Content"] = new Entry("  ", Hash.Of("Alpha"), null)));
        try
        {
            var r = Generator.Generate(root, Culture);
            Assert.False(r.Written);
            Assert.Contains(r.Refusals, x => x.Contains("Alpha.Content") && x.Contains("empty"));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void A_stale_hash_is_refused()
    {
        var root = Fake(r => Edit(r, Cat.Core, f => f.Entries["Core_One"] = new Entry("DE One", Hash.Of("Old English"), null)));
        try
        {
            var r = Generator.Generate(root, Culture);
            Assert.False(r.Written);
            Assert.Contains(r.Refusals, x => x.Contains("Core_One"));
            Assert.False(File.Exists(Paths.CultureTable(root, Cat.App, Culture)));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Every_refusal_is_reported_not_just_the_first()
    {
        var root = Fake(r =>
        {
            Edit(r, Cat.App, f => f.Entries.Remove("Alpha.Content"));
            Edit(r, Cat.Core, f => f.Entries.Remove("Core_One"));
        });
        try
        {
            var r = Generator.Generate(root, Culture);
            Assert.Equal(2, r.Refusals.Count);
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Comments_are_dropped_from_the_culture_table()
    {
        var root = Fake(comments: true);
        try
        {
            Assert.True(Generator.Generate(root, Culture).Written);
            var text = File.ReadAllText(Paths.CultureTable(root, Cat.App, Culture));
            Assert.DoesNotContain("<comment>", text);
            Assert.Contains("<comment>", File.ReadAllText(Paths.English(root, Cat.App)));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Render_writes_nothing_and_returns_the_xml()
    {
        var root = Fake();
        try
        {
            var r = Generator.Render(root, Culture);
            Assert.Empty(r.Result.Refusals);
            Assert.Contains("DE Alpha", r.Xml[Cat.App]);
            Assert.Contains("DE One", r.Xml[Cat.Core]);
            Assert.False(File.Exists(Paths.CultureTable(root, Cat.App, Culture)));
            Assert.False(File.Exists(Paths.CultureTable(root, Cat.Core, Culture)));
        }
        finally { Clean(root); }
    }
}
