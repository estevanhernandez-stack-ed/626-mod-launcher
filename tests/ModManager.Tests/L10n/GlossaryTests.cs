using System.Text.Json;
using ModManager.Tests.Text;

namespace ModManager.Tests.L10n;

public class GlossaryTests
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private sealed record Glossary(int SchemaVersion, List<string> KeepEnglish, Dictionary<string, Dictionary<string, string>> Terms);

    private static Glossary Load()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "l10n", "glossary.json"));
        return JsonSerializer.Deserialize<Glossary>(json, JsonOpts)!;
    }

    [Fact]
    public void Keep_english_equals_fence_six()
        => Assert.Equal(CatalogFences.ProtectedNouns.OrderBy(n => n, StringComparer.Ordinal), Load().KeepEnglish.OrderBy(n => n, StringComparer.Ordinal));

    [Fact]
    public void The_glossary_round_trips_as_camelCase()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "l10n", "glossary.json"));
        Assert.Contains("\"schemaVersion\"", json);
        Assert.Contains("\"keepEnglish\"", json);
        Assert.Contains("\"terms\"", json);
        Assert.DoesNotContain("\"SchemaVersion\"", json);
        var g = Load();
        Assert.Equal(1, g.SchemaVersion);
        var back = JsonSerializer.Deserialize<Glossary>(JsonSerializer.Serialize(g, JsonOpts), JsonOpts)!;
        Assert.Equal(g.KeepEnglish, back.KeepEnglish);
        Assert.Equal(g.Terms.Keys.OrderBy(k => k, StringComparer.Ordinal), back.Terms.Keys.OrderBy(k => k, StringComparer.Ordinal));
    }

    [Fact]
    public void Every_term_has_a_slot_for_each_shipped_culture()
    {
        var g = Load();
        string[] terms = ["Safe Clear", "Patch Day", "restore point", "load order", "library check", "loadout", "mod", "loader",
            "plugin", "framework", "game folder", "holding folder", "ban risk", "vanilla", "modded"];
        Assert.Equal(terms.OrderBy(t => t, StringComparer.Ordinal), g.Terms.Keys.OrderBy(t => t, StringComparer.Ordinal));
        foreach (var (term, byCulture) in g.Terms)
            Assert.Equal(["de-DE", "ru-RU", "zh-Hans"], byCulture.Keys.OrderBy(k => k, StringComparer.Ordinal));
    }
}
