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

    private static void WriteTable(string path, (string Key, string En)[] rows, bool comments, bool bom = false, string nl = "\r\n")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var body = string.Concat(rows.Select(r => Data(r.Key, r.En, comments ? "note for translators" : null).Replace("\r\n", nl)));
        File.WriteAllText(path, "<?xml version=\"1.0\" encoding=\"utf-8\"?>" + nl + "<root>" + nl + body + "</root>" + nl, new System.Text.UTF8Encoding(bom));
    }

    private static string Fake(Action<string>? tweak = null, bool comments = false, bool bom = false, string nl = "\r\n")
    {
        var root = Path.Combine(Path.GetTempPath(), "l10n-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "src", "ModManager.Core"));
        WriteTable(Paths.English(root, Cat.App), App, comments, bom, nl);
        WriteTable(Paths.English(root, Cat.Core), Core, comments, bom, nl);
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

    private static void Edit(string root, Cat c, Action<CatalogFile> change, string culture = Culture)
    {
        var p = Paths.Json(root, culture, c);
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
        const string text = "x < y & z\nZeile \"zwei\" \u00e4\u0416 bare\rcr and\r\ncrlf";
        var root = Fake(r => Edit(r, Cat.App, f => f.Entries["Beta.Text"] = new Entry(text, Hash.Of(Tricky), null)));
        try
        {
            Assert.True(Generator.Generate(root, Culture).Written);
            var path = Paths.CultureTable(root, Cat.App, Culture);
            var app = Catalogs.ReadTable(path);
            Assert.Equal(text, app["Beta.Text"]);
            var raw = File.ReadAllText(path);
            Assert.Contains("&#xD;", raw);
            // A line feed in text is not entitized: the English writer leaves it raw, and the reader keeps it.
            Assert.Contains("z\nZeile", raw);
            Assert.DoesNotContain("z\r\nZeile", raw);
        }
        finally { Clean(root); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_BOM_follows_the_English_file(bool bom)
    {
        var root = Fake(bom: bom);
        try
        {
            Assert.True(Generator.Generate(root, Culture).Written);
            foreach (var c in new[] { Cat.App, Cat.Core })
            {
                Assert.Equal(HasBom(Paths.English(root, c)), bom);
                Assert.Equal(bom, HasBom(Paths.CultureTable(root, c, Culture)));
            }
        }
        finally { Clean(root); }
    }

    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    public void The_line_endings_follow_the_English_file(string nl)
    {
        var root = Fake(nl: nl);
        try
        {
            Assert.True(Generator.Generate(root, Culture).Written);
            foreach (var c in new[] { Cat.App, Cat.Core })
            {
                var raw = File.ReadAllText(Paths.CultureTable(root, c, Culture));
                var crlf = raw.Split("\r\n").Length - 1;
                var lf = raw.Split('\n').Length - 1;
                // Core's values hold no newline, so every line feed there is a line ending. App's Beta value holds two raw LFs of its own.
                if (nl == "\r\n") { Assert.True(crlf > 0); if (c == Cat.Core) Assert.Equal(lf, crlf); }
                else Assert.Equal(0, crlf);
                Assert.True(lf > 0);
            }
        }
        finally { Clean(root); }
    }

    [Fact]
    public void No_temp_file_is_left_after_Generate()
    {
        var root = Fake();
        try
        {
            Assert.True(Generator.Generate(root, Culture).Written);
            foreach (var c in new[] { Cat.App, Cat.Core })
                Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(Paths.CultureTable(root, c, Culture))!, "*.tmp"));
            Assert.Empty(Directory.GetFiles(Path.Combine(root, "docs"), "*.tmp", SearchOption.AllDirectories));
        }
        finally { Clean(root); }
    }

    private static bool HasBom(string path)
    {
        var b = File.ReadAllBytes(path);
        return b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF;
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

    private static readonly (string Key, string En)[] Fam =
        [("Before", "Before"), ("Mods_one", "{0} mod"), ("Mods_other", "{0} mods"), ("After", "After")];

    private static void FamilyRoot(string culture, (string Key, string Text)[] rows, out string root)
    {
        root = L10nFixture.NewRoot(Fam, Core);
        var en = new Dictionary<string, string>(Fam.ToDictionary(f => f.Key, f => f.En)) { ["Mods_few"] = "{0} mods", ["Mods_many"] = "{0} mods" };
        L10nFixture.Complete(root, Cat.App, culture, rows.Select(r => (r.Key, en[r.Key], r.Text)));
        L10nFixture.Complete(root, Cat.Core, culture, Core.Select(c => (c.Key, c.En, "X " + c.En)));
    }

    private static IReadOnlyList<string> Fences(string root, string culture)
    {
        var english = Catalogs.ReadTable(Paths.English(root, Cat.App));
        var cultures = new Dictionary<string, IReadOnlyDictionary<string, string>> { [culture] = Catalogs.ReadTable(Paths.CultureTable(root, Cat.App, culture)) };
        return CatalogFences.MissingKeys(english, cultures).Concat(CatalogFences.MissingPluralForms(english, cultures)).ToList();
    }

    [Fact]
    public void A_Russian_family_generates_one_few_and_many_and_no_other()
    {
        FamilyRoot("ru-RU", [("Before", "B"), ("Mods_one", "1"), ("Mods_few", "2"), ("Mods_many", "5"), ("After", "A")], out var root);
        try
        {
            var r = Generator.Generate(root, "ru-RU");
            Assert.Empty(r.Refusals);
            Assert.True(r.Written);
            var path = Paths.CultureTable(root, Cat.App, "ru-RU");
            var table = Catalogs.ReadTable(path);
            Assert.Equal(["Before", "Mods_one", "Mods_few", "Mods_many", "After"], table.Keys);
            Assert.Equal("2", table["Mods_few"]);
            Assert.Empty(Fences(root, "ru-RU"));
            // The added members sit in the surrounding format: CRLF between elements, the same two-space indent.
            var raw = File.ReadAllText(path);
            Assert.Contains("</data>\r\n  <data name=\"Mods_few\" xml:space=\"preserve\"><value>2</value></data>\r\n  <data name=\"Mods_many\"", raw);
        }
        finally { Clean(root); }
    }

    [Fact]
    public void A_Chinese_family_generates_only_other()
    {
        FamilyRoot("zh-CN", [("Before", "B"), ("Mods_other", "mods"), ("After", "A")], out var root);
        try
        {
            var r = Generator.Generate(root, "zh-CN");
            Assert.Empty(r.Refusals);
            var table = Catalogs.ReadTable(Paths.CultureTable(root, Cat.App, "zh-CN"));
            Assert.Equal(["Before", "Mods_other", "After"], table.Keys);
            Assert.Empty(Fences(root, "zh-CN"));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void A_family_form_outside_the_required_set_or_missing_is_refused()
    {
        FamilyRoot("ru-RU", [("Before", "B"), ("Mods_one", "1"), ("Mods_few", "2"), ("Mods_many", "5"), ("After", "A")], out var root);
        try
        {
            Edit(root, Cat.App, f => { f.Entries.Remove("Mods_many"); f.Entries["Mods_other"] = new Entry("o", Hash.Of("{0} mods"), null); }, "ru-RU");
            var r = Generator.Generate(root, "ru-RU");
            Assert.False(r.Written);
            Assert.Equal(2, r.Refusals.Count);
            Assert.Contains(r.Refusals, x => x.Contains("Mods_many"));
            Assert.Contains(r.Refusals, x => x.Contains("Mods_other"));
        }
        finally { Clean(root); }
    }
}
