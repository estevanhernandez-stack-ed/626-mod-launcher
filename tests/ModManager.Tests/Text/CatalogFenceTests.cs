namespace ModManager.Tests.Text;

/// <summary>
/// Fences 2 to 6 over the translation tables (spec, L3 mechanism): x:Uid keys present, keys present per culture, tokens
/// match, plural forms present, product nouns untranslated. Fixtures are in-memory; the real tree is checked at the end.
/// </summary>
public class CatalogFenceTests
{
    private static IReadOnlyDictionary<string, string> T(params (string k, string v)[] rows)
        => rows.ToDictionary(r => r.k, r => r.v, StringComparer.Ordinal);

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Cultures(
        params (string culture, IReadOnlyDictionary<string, string> table)[] rows)
        => rows.ToDictionary(r => r.culture, r => r.table, StringComparer.Ordinal);

    // Fence 2

    [Fact]
    public void Uids_with_keys_pass()
        => Assert.Empty(CatalogFences.UidsWithoutKeys(["Save", "Cancel"], ["Save.Content", "Cancel.Content"]));

    [Fact]
    public void A_uid_with_no_key_is_named()
    {
        var problems = CatalogFences.UidsWithoutKeys(["Save", "Cancle"], ["Save.Content", "Cancel.Content"]);
        var p = Assert.Single(problems);
        Assert.Contains("Cancle", p);
    }

    // Fence 3

    [Fact]
    public void A_culture_missing_a_key_is_named()
    {
        var en = T(("A", "a"), ("B", "b"));
        var p = Assert.Single(CatalogFences.MissingKeys(en, Cultures(("de-DE", T(("A", "a"))))));
        Assert.Contains("de-DE", p);
        Assert.Contains("B", p);
    }

    [Fact]
    public void A_culture_with_an_extra_key_is_named()
    {
        var en = T(("A", "a"), ("B", "b"));
        var p = Assert.Single(CatalogFences.MissingKeys(en, Cultures(("de-DE", T(("A", "a"), ("B", "b"), ("C", "c"))))));
        Assert.Contains("C", p);
    }

    [Fact]
    public void Matching_keys_pass()
    {
        var en = T(("A", "a"), ("B", "b"));
        Assert.Empty(CatalogFences.MissingKeys(en, Cultures(("en-US", en), ("de-DE", T(("A", "x"), ("B", "y"))))));
    }

    [Fact]
    public void A_complete_ru_table_passes_fences_3_to_6_together()
    {
        var en = T(("Name", "n"), ("Mods_one", "{0} mod"), ("Mods_other", "{0} mods"));
        var ru = T(("Name", "и"), ("Mods_one", "{0} a"), ("Mods_few", "{0} b"), ("Mods_many", "{0} c"));
        var set = Cultures(("en-US", en), ("ru-RU", ru));
        Assert.Empty(CatalogFences.MissingKeys(en, set));
        Assert.Empty(CatalogFences.TokenMismatches(en, set));
        Assert.Empty(CatalogFences.MissingPluralForms(en, set));
        Assert.Empty(CatalogFences.TranslatedNouns(en, set));
    }

    [Fact]
    public void A_plural_form_English_lacks_is_token_checked_against_other()
    {
        var en = T(("Mods_one", "{0} mod"), ("Mods_other", "{0} mods"));
        var ru = T(("Mods_one", "{0} a"), ("Mods_few", "b"), ("Mods_many", "{0} c"));
        var p = Assert.Single(CatalogFences.TokenMismatches(en, Cultures(("ru-RU", ru))));
        Assert.Contains("Mods_few", p);
        Assert.Contains("ru-RU", p);
    }

    [Fact]
    public void A_plural_form_English_lacks_keeps_the_product_name_from_other()
    {
        var en = T(("Mods_one", "{0} Steam mod"), ("Mods_other", "{0} Steam mods"));
        var ru = T(("Mods_one", "{0} Steam a"), ("Mods_few", "{0} Steam b"), ("Mods_many", "{0} Пар модов"));
        var p = Assert.Single(CatalogFences.TranslatedNouns(en, Cultures(("ru-RU", ru))));
        Assert.Contains("Mods_many", p);
        Assert.Contains("Steam", p);
    }

    [Fact]
    public void A_zh_table_with_only_other_passes_fences_3_and_5_together()
    {
        var en = T(("Mods_one", "{0} mod"), ("Mods_other", "{0} mods"));
        var zh = T(("Mods_other", "{0}"));
        var set = Cultures(("en-US", en), ("zh-CN", zh));
        Assert.Empty(CatalogFences.MissingKeys(en, set));
        Assert.Empty(CatalogFences.MissingPluralForms(en, set));
    }

    [Fact]
    public void A_culture_missing_a_whole_plural_family_is_a_fence_3_problem()
    {
        var en = T(("Name", "n"), ("Mods_one", "{0} mod"), ("Mods_other", "{0} mods"));
        var p = Assert.Single(CatalogFences.MissingKeys(en, Cultures(("ru-RU", T(("Name", "и"))))));
        Assert.Contains("Mods", p);
    }

    [Fact]
    public void A_culture_with_an_extra_plural_family_is_a_fence_3_problem()
    {
        var en = T(("Name", "n"));
        var p = Assert.Single(CatalogFences.MissingKeys(en, Cultures(("ru-RU", T(("Name", "и"), ("Mods_one", "a"))))));
        Assert.Contains("Mods", p);
    }

    [Fact]
    public void Cultures_come_from_the_disk_not_a_list()
    {
        var root = Path.Combine(Path.GetTempPath(), "mmb-catalogs-" + Guid.NewGuid().ToString("N"));
        try
        {
            WriteResw(root, "en-US", ("A", "a"), ("B", "b"));
            WriteResw(root, "de-DE", ("A", "a"));
            var cultures = Catalogs.AppCultures(root);
            Assert.Equal(["de-DE", "en-US"], cultures.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            var p = Assert.Single(CatalogFences.MissingKeys(cultures["en-US"], cultures));
            Assert.Contains("de-DE", p);
            Assert.Contains("B", p);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    private static void WriteResw(string root, string culture, params (string k, string v)[] rows)
    {
        var dir = Path.Combine(root, "src", "ModManager.App", "Strings", culture);
        Directory.CreateDirectory(dir);
        var data = string.Concat(rows.Select(r => $"<data name=\"{r.k}\"><value>{r.v}</value></data>"));
        File.WriteAllText(Path.Combine(dir, "Resources.resw"), $"<?xml version=\"1.0\" encoding=\"utf-8\"?><root>{data}</root>");
    }

    // Fence 4

    [Fact]
    public void A_dropped_token_is_a_problem()
        => Assert.Single(CatalogFences.TokenMismatches(T(("K", "{0} of {1}")), Cultures(("de-DE", T(("K", "{0} von"))))));

    [Fact]
    public void Token_order_is_free()
        => Assert.Empty(CatalogFences.TokenMismatches(T(("K", "{0} of {1}")), Cultures(("de-DE", T(("K", "{1} von {0}"))))));

    [Fact]
    public void A_changed_number_format_is_a_problem()
        => Assert.Single(CatalogFences.TokenMismatches(T(("K", "{0:N0} items")), Cultures(("de-DE", T(("K", "{0} Dinge"))))));

    [Fact]
    public void An_escaped_brace_is_not_a_token()
        => Assert.Empty(CatalogFences.TokenMismatches(T(("K", "{{0}} {0}")), Cultures(("de-DE", T(("K", "{0}"))))));

    // Fence 5

    [Fact]
    public void A_missing_plural_form_is_named()
    {
        var en = T(("Mods_one", "{0} mod"), ("Mods_other", "{0} mods"));
        var ru = T(("Mods_one", "{0} мод"), ("Mods_many", "{0} модов"));
        var p = Assert.Single(CatalogFences.MissingPluralForms(en, Cultures(("ru-RU", ru))));
        Assert.Contains("Mods_few", p);
    }

    [Fact]
    public void A_complete_plural_family_passes()
    {
        var en = T(("Mods_one", "{0} mod"), ("Mods_other", "{0} mods"));
        var ru = T(("Mods_one", "a"), ("Mods_few", "b"), ("Mods_many", "c"));
        Assert.Empty(CatalogFences.MissingPluralForms(en, Cultures(("ru-RU", ru), ("de-DE", en))));
    }

    [Fact]
    public void A_language_with_no_plural_rule_is_a_problem()
    {
        var en = T(("Mods_one", "{0} mod"), ("Mods_other", "{0} mods"));
        var p = Assert.Single(CatalogFences.MissingPluralForms(en, Cultures(("fr-FR", en))));
        Assert.Contains("fr-FR", p);
        Assert.Contains("plural rule", p);
    }

    // Fence 6

    [Fact]
    public void A_kept_product_noun_passes()
        => Assert.Empty(CatalogFences.TranslatedNouns(
            T(("K", "Sign in to Nexus Mods")), Cultures(("de-DE", T(("K", "Bei Nexus Mods anmelden"))))));

    [Fact]
    public void A_translated_product_noun_is_named()
    {
        var p = Assert.Single(CatalogFences.TranslatedNouns(
            T(("K", "Open Steam")), Cultures(("de-DE", T(("K", "Dampf öffnen"))))));
        Assert.Contains("Steam", p);
    }

    [Fact]
    public void A_family_member_missing_a_token_is_reported()
        => Assert.Single(CatalogFences.UnequalFamilyTokens(T(("K_one", "one file"), ("K_other", "{0} files"))));

    [Fact]
    public void A_family_with_equal_tokens_is_clean()
        => Assert.Empty(CatalogFences.UnequalFamilyTokens(T(("K_one", "{0} file"), ("K_other", "{0} files"))));

    [Fact]
    public void Every_plural_family_member_has_the_same_tokens()
    {
        var root = RepoRoot();
        var problems = new List<string>();
        foreach (var (name, set) in new[] { ("App", Catalogs.AppCultures(root)), ("Core", Catalogs.CoreCultures(root)) })
            problems.AddRange(CatalogFences.UnequalFamilyTokens(set["en-US"]).Select(p => $"{name}: {p}"));
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    // The real tree

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void The_real_tables_pass_every_fence()
    {
        var root = RepoRoot();
        var app = Catalogs.AppCultures(root);
        var core = Catalogs.CoreCultures(root);
        Assert.True(app.ContainsKey("en-US"), "Strings/en-US/Resources.resw is missing.");
        Assert.True(core.ContainsKey("en-US"), "CoreStrings.resx is missing.");
        Assert.True(core["en-US"].Count > 500, $"Core's English table holds only {core["en-US"].Count} keys; the reader is broken.");

        foreach (var (name, set) in new[] { ("App", app), ("Core", core) })
        {
            var en = set["en-US"];
            var problems = CatalogFences.MissingKeys(en, set)
                .Concat(CatalogFences.TokenMismatches(en, set))
                .Concat(CatalogFences.MissingPluralForms(en, set))
                .Concat(CatalogFences.TranslatedNouns(en, set))
                .Select(p => $"{name}: {p}")
                .ToList();
            Assert.True(problems.Count == 0, string.Join("; ", problems));
        }
    }
}
