using System.Text.Json;
using L10n;

namespace ModManager.Tests.L10n;

using Cat = global::L10n.Catalog;

public class ExportApplyTests
{
    private const string De = "de-DE";
    private const string Ru = "ru-RU";

    private static readonly (string Key, string En)[] App =
    [
        ("Settings_Backdrop", "Backdrop"), ("Settings_Theme", "Theme"), ("Library_Title", "Library"),
    ];
    private static readonly (string Key, string En)[] Core = [("Size_KB", "{0} KB"), ("Mods_one", "{0} mod"), ("Mods_other", "{0} mods")];

    private static string Root() => L10nFixture.NewRoot(App, Core);

    private static void Seed(string root)
    {
        L10nFixture.Complete(root, Cat.App, De, [("Settings_Backdrop", "Backdrop", "Hintergrund"), ("Settings_Theme", "Theme", "Design"), ("Library_Title", "Library", "Bibliothek")]);
        L10nFixture.Complete(root, Cat.Core, De, [("Size_KB", "{0} KB", "{0} KB"), ("Mods_one", "{0} mod", "{0} Mod"), ("Mods_other", "{0} mods", "{0} Mods")]);
    }

    private static JsonElement Read(string path) => JsonDocument.Parse(File.ReadAllText(path)).RootElement;

    private static string Verdicts(string root, string json)
    {
        var p = Path.Combine(root, "verdicts.json");
        File.WriteAllText(p, json);
        return p;
    }

    private static string Revise(string field, string quote, string fix, string extra = "")
        => $$"""{ "results": [ { "language": "de", "field": "{{field}}", "verdict": "revise", "issues": [ { "quote": "{{quote}}", "suggestedFix": "{{fix}}"{{extra}} } ] } ] }""";

    private static string AppText(string root, string key) => CatalogFile.Load(Paths.Json(root, De, Cat.App)).Entries[key].Text;

    [Fact]
    public void Export_writes_the_fields_contract_for_one_surface()
    {
        var root = Root();
        try
        {
            Seed(root);
            var r = Export.Write(root, De, "Settings", all: false, sourceCommit: "abc1234");
            Assert.Equal(2, r.Count);
            Assert.Equal(Path.Combine(root, "dist", "l10n", "de-DE-Settings.json"), r.Path);
            var j = Read(r.Path);
            Assert.Equal("626 Mod Launcher", j.GetProperty("product").GetString());
            Assert.Equal("app-ui-strings", j.GetProperty("dataset").GetString());
            Assert.Equal("626-ui", j.GetProperty("profile").GetString());
            Assert.Equal("en", j.GetProperty("sourceLanguage").GetString());
            Assert.Equal("de", j.GetProperty("languages")[0].GetString());
            Assert.Equal("abc1234", j.GetProperty("sourceCommit").GetString());
            var f = j.GetProperty("fields").EnumerateArray().Single(x => x.GetProperty("field").GetString() == "app:Settings_Backdrop");
            Assert.Equal("Backdrop", f.GetProperty("en").GetString());
            Assert.Equal("Hintergrund", f.GetProperty("translations").GetProperty("de").GetString());
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Export_surface_is_a_prefix_and_chunks_by_skip_and_max()
    {
        var root = Root();
        try
        {
            Seed(root);
            var all = Export.Write(root, De, "Settings", all: false, sourceCommit: "x");
            Assert.Equal(2, all.Count);
            var first = Export.Write(root, De, "Set", all: false, sourceCommit: "x", skip: 0, max: 1);
            Assert.Equal(1, first.Count);
            Assert.Equal(Path.Combine(root, "dist", "l10n", "de-DE-Set-max1.json"), first.Path);
            var second = Export.Write(root, De, "Set", all: false, sourceCommit: "x", skip: 1, max: 1);
            Assert.Equal("app:Settings_Theme", Read(second.Path).GetProperty("fields")[0].GetProperty("field").GetString());
            Assert.Equal("app:Settings_Backdrop", Read(first.Path).GetProperty("fields")[0].GetProperty("field").GetString());
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Export_with_a_prefix_that_selects_nothing_writes_nothing_and_says_why()
    {
        var root = Root();
        try
        {
            Seed(root);
            var r = Export.Write(root, De, "Nope", all: false, sourceCommit: "x");
            Assert.Contains("Nope", r.Problem);
            Assert.False(File.Exists(r.Path));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Theory]
    [InlineData("de")]
    [InlineData("de-DE")]
    [InlineData("DE-de")]
    public void Apply_takes_the_tool_code_or_the_culture_tag_as_the_language(string language)
    {
        var root = Root();
        try
        {
            Seed(root);
            var json = Revise("app:Settings_Backdrop", "Hintergrund", "Fond").Replace("\"de\"", $"\"{language}\"");
            var r = Apply.Run(root, De, Verdicts(root, json), write: true);
            Assert.Empty(r.Refusals);
            Assert.Equal(1, r.Applied);
            Assert.Equal("Fond", AppText(root, "Settings_Backdrop"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_refuses_a_language_that_is_not_the_cultures_and_says_so()
    {
        var root = Root();
        try
        {
            Seed(root);
            var json = Revise("app:Settings_Backdrop", "Hintergrund", "Fond").Replace("\"de\"", "\"ru\"");
            var r = Apply.Run(root, De, Verdicts(root, json), write: true);
            var refusal = Assert.Single(r.Refusals);
            Assert.Contains("ru", refusal);
            Assert.Contains("de-DE", refusal);
            Assert.Equal("Hintergrund", AppText(root, "Settings_Backdrop"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Export_uses_the_other_form_for_a_plural_category_english_lacks()
    {
        var root = Root();
        try
        {
            L10nFixture.Complete(root, Cat.Core, Ru, [("Mods_few", "{0} mods", "{0} мода"), ("Mods_other", "{0} mods", "{0} модов")]);
            var j = Read(Export.Write(root, Ru, "Mods", all: false, sourceCommit: "x").Path);
            Assert.Equal("ru", j.GetProperty("languages")[0].GetString());
            var few = j.GetProperty("fields").EnumerateArray().Single(x => x.GetProperty("field").GetString() == "core:Mods_few");
            Assert.Equal("{0} mods", few.GetProperty("en").GetString());
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Export_skips_reviewed_unchanged_fields()
    {
        var root = Root();
        try
        {
            Seed(root);
            var entry = CatalogFile.Load(Paths.Json(root, De, Cat.App)).Entries["Settings_Backdrop"];
            var rev = Reviewed.Empty();
            rev.Fields["app:Settings_Backdrop"] = Reviewed.HashOf(entry);
            rev.Fields["app:Settings_Theme"] = "sha256:stale";
            rev.Save(Reviewed.PathFor(root, De));

            var j = Read(Export.Write(root, De, "Settings", all: false, sourceCommit: "x").Path);
            var ids = j.GetProperty("fields").EnumerateArray().Select(x => x.GetProperty("field").GetString()).ToList();
            Assert.Equal(["app:Settings_Theme"], ids);
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Export_all_includes_them()
    {
        var root = Root();
        try
        {
            Seed(root);
            var entry = CatalogFile.Load(Paths.Json(root, De, Cat.App)).Entries["Settings_Backdrop"];
            var rev = Reviewed.Empty();
            rev.Fields["app:Settings_Backdrop"] = Reviewed.HashOf(entry);
            rev.Save(Reviewed.PathFor(root, De));

            var r = Export.Write(root, De, "Settings", all: true, sourceCommit: "x");
            Assert.Equal(2, r.Count);
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_replaces_a_unique_quote()
    {
        var root = Root();
        try
        {
            Seed(root);
            var r = Apply.Run(root, De, Verdicts(root, Revise("app:Settings_Backdrop", "grund", "grundbild")), write: true);
            Assert.Empty(r.Refusals);
            Assert.Equal(1, r.Applied);
            Assert.Equal("Hintergrundbild", AppText(root, "Settings_Backdrop"));
            // A fully applied field is recorded against the new text.
            var rev = Reviewed.Load(Reviewed.PathFor(root, De));
            Assert.True(rev.IsReviewed("app:Settings_Backdrop", CatalogFile.Load(Paths.Json(root, De, Cat.App)).Entries["Settings_Backdrop"]));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_refuses_a_missing_quote()
    {
        var root = Root();
        try
        {
            Seed(root);
            var r = Apply.Run(root, De, Verdicts(root, Revise("app:Settings_Backdrop", "Nirgends", "x")), write: true);
            var refusal = Assert.Single(r.Refusals);
            Assert.Contains("app:Settings_Backdrop", refusal);
            Assert.Contains("not found", refusal);
            Assert.Equal("Hintergrund", AppText(root, "Settings_Backdrop"));
            Assert.False(File.Exists(Reviewed.PathFor(root, De)));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_refuses_a_quote_found_twice()
    {
        var root = Root();
        try
        {
            Seed(root);
            // "n" occurs twice in "Hintergrund".
            var r = Apply.Run(root, De, Verdicts(root, Revise("app:Settings_Backdrop", "n", "N")), write: true);
            var refusal = Assert.Single(r.Refusals);
            Assert.Contains("found 2 times", refusal);
            Assert.Equal("Hintergrund", AppText(root, "Settings_Backdrop"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_reports_an_inapplicable_issue_for_a_hand_fix_and_never_applies_it()
    {
        var root = Root();
        try
        {
            Seed(root);
            var r = Apply.Run(root, De, Verdicts(root, Revise("app:Settings_Backdrop", "grund", "x", ", \"applicable\": false")), write: true);
            Assert.Single(r.HandFix);
            Assert.Equal(0, r.Applied);
            Assert.Equal("Hintergrund", AppText(root, "Settings_Backdrop"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_without_write_changes_nothing()
    {
        var root = Root();
        try
        {
            Seed(root);
            var json = Verdicts(root, """
                { "results": [
                  { "language": "de", "field": "app:Settings_Backdrop", "verdict": "revise", "issues": [ { "quote": "grund", "suggestedFix": "grundbild" } ] },
                  { "language": "de", "field": "app:Settings_Theme", "verdict": "approve" } ] }
                """);
            var appPath = Paths.Json(root, De, Cat.App);
            var before = File.ReadAllBytes(appPath);
            var r = Apply.Run(root, De, json, write: false);
            Assert.Equal(1, r.Applied);
            Assert.Equal(before, File.ReadAllBytes(appPath));
            Assert.False(File.Exists(Reviewed.PathFor(root, De)));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_records_approved_fields_as_reviewed()
    {
        var root = Root();
        try
        {
            Seed(root);
            var json = Verdicts(root, """{ "results": [ { "language": "de", "field": "app:Settings_Theme", "verdict": "approve", "issues": [] } ] }""");
            var r = Apply.Run(root, De, json, write: true);
            Assert.Equal(1, r.Recorded);
            var entry = CatalogFile.Load(Paths.Json(root, De, Cat.App)).Entries["Settings_Theme"];
            var rev = Reviewed.Load(Reviewed.PathFor(root, De));
            Assert.True(rev.IsReviewed("app:Settings_Theme", entry));
            Assert.Equal(Hash.Of(entry.En + "\n" + entry.Text), rev.Fields["app:Settings_Theme"]);
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Reviewed_round_trips_as_camelCase()
    {
        var root = Root();
        try
        {
            var rev = Reviewed.Empty();
            rev.Fields["app:Settings_Theme"] = "sha256:abc";
            var path = Reviewed.PathFor(root, De);
            rev.Save(path);
            var json = File.ReadAllText(path);
            Assert.Contains("\"schemaVersion\"", json);
            Assert.Contains("\"fields\"", json);
            Assert.DoesNotContain("\"SchemaVersion\"", json);
            Assert.DoesNotContain("\"Fields\"", json);
            var back = Reviewed.Load(path);
            Assert.Equal(1, back.SchemaVersion);
            Assert.Equal("sha256:abc", back.Fields["app:Settings_Theme"]);
        }
        finally { L10nFixture.Clean(root); }
    }

    private static void SeedText(string root, string key, string en, string text)
        => L10nFixture.Complete(root, Cat.App, De, [(key, en, text)]);

    private static string Many(string field, params (string Quote, string Fix)[] issues)
        => "{ \"results\": [ { \"language\": \"de\", \"field\": \"" + field + "\", \"verdict\": \"revise\", \"issues\": ["
           + string.Join(",", issues.Select(x => "{ \"quote\": \"" + x.Quote + "\", \"suggestedFix\": \"" + x.Fix + "\" }")) + "] } ] }";

    [Fact]
    public void Apply_refuses_an_overlapping_quote()
    {
        var root = Root();
        try
        {
            SeedText(root, "Settings_Backdrop", "Backdrop", "aaa");
            var r = Apply.Run(root, De, Verdicts(root, Revise("app:Settings_Backdrop", "aa", "b")), write: true);
            Assert.Contains("found 2 times", Assert.Single(r.Refusals));
            Assert.Equal("aaa", AppText(root, "Settings_Backdrop"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_refuses_a_stale_entry_and_does_not_record_it()
    {
        var root = Root();
        try
        {
            Seed(root);
            var path = Paths.English(root, Cat.App);
            File.WriteAllText(path, File.ReadAllText(path).Replace("<value>Backdrop</value>", "<value>Window backdrop</value>"));
            var json = Verdicts(root, """
                { "results": [
                  { "language": "de", "field": "app:Settings_Backdrop", "verdict": "approve" },
                  { "language": "de", "field": "app:Settings_Theme", "verdict": "approve" } ] }
                """);
            var r = Apply.Run(root, De, json, write: true);
            var refusal = Assert.Single(r.Refusals);
            Assert.Contains("app:Settings_Backdrop", refusal);
            Assert.Contains("stale: English changed since translation", refusal);
            var rev = Reviewed.Load(Reviewed.PathFor(root, De));
            Assert.False(rev.Fields.ContainsKey("app:Settings_Backdrop"));
            Assert.True(rev.Fields.ContainsKey("app:Settings_Theme"));

            var r2 = Apply.Run(root, De, Verdicts(root, Revise("app:Settings_Backdrop", "grund", "x")), write: true);
            Assert.Contains("stale", Assert.Single(r2.Refusals));
            Assert.Equal("Hintergrund", AppText(root, "Settings_Backdrop"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_does_not_record_a_partially_applied_field()
    {
        var root = Root();
        try
        {
            Seed(root);
            var r = Apply.Run(root, De, Verdicts(root, Many("app:Settings_Backdrop", ("Hinter", "Vorder"), ("Nirgends", "x"))), write: true);
            Assert.Equal(1, r.Applied);
            Assert.Single(r.Refusals);
            Assert.Equal("Vordergrund", AppText(root, "Settings_Backdrop"));
            Assert.Equal(0, r.Recorded);
            Assert.False(File.Exists(Reviewed.PathFor(root, De)));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_matches_quotes_ordinally()
    {
        var root = Root();
        try
        {
            // A culture-sensitive search ignores the soft hyphen and would find "Hintergrund" here.
            SeedText(root, "Settings_Backdrop", "Backdrop", "Hinter\u00ADgrund");
            var r = Apply.Run(root, De, Verdicts(root, Revise("app:Settings_Backdrop", "Hintergrund", "x")), write: true);
            Assert.Contains("not found", Assert.Single(r.Refusals));
            Assert.Equal("Hinter\u00ADgrund", AppText(root, "Settings_Backdrop"));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_applies_several_issues_on_one_field_in_order_against_the_text_as_fixed_so_far()
    {
        var root = Root();
        try
        {
            Seed(root);
            // The second quote exists only after the first fix.
            var r = Apply.Run(root, De, Verdicts(root, Many("app:Settings_Backdrop", ("Hinter", "Vorder"), ("Vordergr", "Bildgr"))), write: true);
            Assert.Empty(r.Refusals);
            Assert.Equal(2, r.Applied);
            Assert.Equal("Bildgrund", AppText(root, "Settings_Backdrop"));
            Assert.Equal(1, r.Recorded);
        }
        finally { L10nFixture.Clean(root); }
    }

    [Fact]
    public void Apply_refuses_a_field_not_in_the_catalog()
    {
        var root = Root();
        try
        {
            Seed(root);
            var r = Apply.Run(root, De, Verdicts(root, Revise("app:Nope_Missing", "a", "b")), write: true);
            Assert.Contains("no such key", Assert.Single(r.Refusals));
        }
        finally { L10nFixture.Clean(root); }
    }

    [Theory]
    [InlineData("2:Settings_Backdrop")]
    [InlineData("1:Settings_Backdrop")]
    [InlineData("other:Settings_Backdrop")]
    [InlineData("App:Settings_Backdrop")]
    public void Apply_accepts_only_app_and_core_as_the_catalog(string field)
    {
        var root = Root();
        try
        {
            Seed(root);
            var json = Verdicts(root, """{ "results": [ { "language": "de", "field": "FIELD", "verdict": "approve" } ] }""".Replace("FIELD", field));
            var r = Apply.Run(root, De, json, write: true);
            if (field.StartsWith("App:")) Assert.Empty(r.Refusals);
            else Assert.Contains("not a field id", Assert.Single(r.Refusals));
        }
        finally { L10nFixture.Clean(root); }
    }
}
