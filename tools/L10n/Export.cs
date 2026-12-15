using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace L10n;

public sealed record ExportResult(string Path, int Count, string? Problem = null);

/// <summary>Writes a review dataset in the Translation Verification tool's <c>fields</c> contract.</summary>
public static class Export
{
    private static readonly string[] PluralCategories = ["zero", "one", "two", "few", "many", "other"];

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The tool's code for a culture: <c>de-DE</c> is <c>de</c>, <c>zh-Hans</c> is <c>zh-hans</c>.</summary>
    public static string ToolLanguage(string culture)
        => culture.StartsWith("zh-", StringComparison.OrdinalIgnoreCase) ? culture.ToLowerInvariant() : culture.Split('-')[0].ToLowerInvariant();

    /// <summary>
    /// The English a key answers. A plural category English lacks (ru <c>Mods_few</c>) takes the family's <c>_other</c>,
    /// the same rule the catalog's hash uses. Null when the key is not English's at all.
    /// </summary>
    public static string? EnglishOf(IReadOnlyDictionary<string, string> english, string key)
    {
        if (english.TryGetValue(key, out var v)) return v;
        var i = key.LastIndexOf('_');
        if (i <= 0 || Array.IndexOf(PluralCategories, key[(i + 1)..]) < 0) return null;
        var family = key[..i];
        return english.ContainsKey($"{family}_other") || english.ContainsKey($"{family}_one")
            ? Families.EnglishFor(english, family, key[(i + 1)..])
            : null;
    }

    public static ExportResult Write(string root, string culture, string? surface, bool all, string? sourceCommit = null, int skip = 0, int? max = null)
    {
        var name = $"{culture}-{surface ?? "all"}" + (skip > 0 ? $"-skip{skip}" : "") + (max is { } mx ? $"-max{mx}" : "") + ".json";
        var outPath = Path.Combine(root, "dist", "l10n", name);
        if (max is < 1) return new(outPath, 0, $"--max {max} selects nothing: give 1 or more.");
        if (skip < 0) return new(outPath, 0, $"--skip {skip} is below 0.");
        if (surface is not null && !Todo.AnyEnglishKey(root, surface))
            return new(outPath, 0, $"No English key starts with \"{surface}\" (a prefix match, case counts).");
        var reviewed = Reviewed.Load(Reviewed.PathFor(root, culture));
        var lang = ToolLanguage(culture);
        var rows = new List<(string Key, Catalog Catalog, Row Row)>();
        foreach (var catalog in new[] { Catalog.App, Catalog.Core })
        {
            var path = Paths.Json(root, culture, catalog);
            if (!File.Exists(path)) continue;
            var english = Tables.ReadEnglish(root, catalog);
            foreach (var (key, entry) in CatalogFile.Load(path).Entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Text)) continue;
                if (!Todo.Matches(key, surface)) continue;
                var en = EnglishOf(english, key);
                if (en is null) continue;
                var id = Reviewed.FieldId(catalog, key);
                if (!all && reviewed.IsReviewed(id, entry)) continue;
                rows.Add((key, catalog, new Row(id, en, new SortedDictionary<string, string>(StringComparer.Ordinal) { [lang] = entry.Text })));
            }
        }

        var chunk = rows.OrderBy(r => r.Key, StringComparer.Ordinal).ThenBy(r => r.Catalog).Select(r => r.Row).Skip(skip);
        if (max is { } m) chunk = chunk.Take(m);
        var fields = chunk.ToList();
        if (skip > 0 && fields.Count == 0)
            return new(outPath, 0, $"--skip {skip} is past the end: {rows.Count} fields match.");

        var dataset = new Dataset("626 Mod Launcher", "app-ui-strings", "626-ui", "en", [lang],
            sourceCommit ?? GitShortSha(root), DateTime.UtcNow.ToString("O"), fields);
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        var tmp = outPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(dataset, Options) + "\n", new UTF8Encoding(false));
            File.Move(tmp, outPath, overwrite: true);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        return new ExportResult(outPath, fields.Count);
    }

    private static string GitShortSha(string root)
    {
        try
        {
            var psi = new ProcessStartInfo("git", ["-C", root, "rev-parse", "--short", "HEAD"]) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            using var p = Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit();
            return p.ExitCode == 0 && o.Length > 0 ? o : "unknown";
        }
        catch { return "unknown"; }
    }

    private sealed record Row([property: System.Text.Json.Serialization.JsonPropertyName("field")] string Id, string En, SortedDictionary<string, string> Translations);

    private sealed record Dataset(string Product, [property: System.Text.Json.Serialization.JsonPropertyName("dataset")] string Dataset_, string Profile, string SourceLanguage, IReadOnlyList<string> Languages,
        string SourceCommit, string GeneratedUtc, IReadOnlyList<Row> Fields);
}
