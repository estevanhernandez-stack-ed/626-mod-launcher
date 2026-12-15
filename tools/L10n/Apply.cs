using System.Text;
using System.Text.Json;

namespace L10n;

public sealed record ApplyResult(int Applied, IReadOnlyList<string> Refusals, IReadOnlyList<string> HandFix, int Recorded);

/// <summary>
/// Takes the reviewer's verdicts back. Shape, as the RoRoRo verdicts file has it:
/// <c>{ "results": [ { "language" (the tool code or the culture tag), "field" (<c>app:&lt;key&gt;</c> or <c>core:&lt;key&gt;</c>), "verdict": "approve"|"revise", "issues": [ { "quote", "suggestedFix", "applicable" } ] } ] }</c>.
/// </summary>
public static class Apply
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    public static ApplyResult Run(string root, string culture, string verdictsPath, bool write)
    {
        var verdicts = JsonSerializer.Deserialize<Verdicts>(File.ReadAllText(verdictsPath, Encoding.UTF8), Options)
            ?? throw new InvalidDataException($"{verdictsPath} is empty.");
        var lang = Export.ToolLanguage(culture);
        var refusals = new List<string>();
        var handFix = new List<string>();
        var files = new Dictionary<Catalog, CatalogFile>();
        var reviewed = Reviewed.Load(Reviewed.PathFor(root, culture));
        var english_ = new Dictionary<Catalog, IReadOnlyDictionary<string, string>>();
        var applied = 0;
        var recorded = 0;

        foreach (var r in verdicts.Results ?? [])
        {
            var field = r.Field ?? "";
            if (r.Language is not null
                && !string.Equals(r.Language, lang, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(r.Language, culture, StringComparison.OrdinalIgnoreCase))
            {
                refusals.Add($"{field}: language \"{r.Language}\" is not {culture}'s: write \"{lang}\" or \"{culture}\".");
                continue;
            }
            var colon = field.IndexOf(':');
            if (colon <= 0 || !TryCatalog(field[..colon], out var catalog)) { refusals.Add($"{field}: not a field id (catalog:key)."); continue; }
            var key = field[(colon + 1)..];
            if (!files.TryGetValue(catalog, out var file))
            {
                var path = Paths.Json(root, culture, catalog);
                if (!File.Exists(path)) { refusals.Add($"{field}: {culture} has no {catalog.ToString().ToLowerInvariant()} catalog."); continue; }
                files[catalog] = file = CatalogFile.Load(path);
            }
            if (!file.Entries.TryGetValue(key, out var entry)) { refusals.Add($"{field}: {culture} holds no such key."); continue; }

            var english = english_.TryGetValue(catalog, out var en0) ? en0 : english_[catalog] = Tables.ReadEnglish(root, catalog);
            var want = Export.EnglishOf(english, key);
            if (want is null || entry.En != Hash.Of(want)) { refusals.Add($"{field}: stale: English changed since translation."); continue; }

            if (r.Verdict == "approve")
            {
                reviewed.Fields[field] = Reviewed.HashOf(entry);
                recorded++;
                continue;
            }
            if (r.Verdict != "revise") { refusals.Add($"{field}: unknown verdict \"{r.Verdict}\"."); continue; }

            var text = entry.Text;
            var allApplied = (r.Issues?.Count ?? 0) > 0;
            foreach (var issue in r.Issues ?? [])
            {
                if (issue.Applicable == false) { handFix.Add($"{field}: needs a hand fix: {issue.Quote}"); allApplied = false; continue; }
                if (string.IsNullOrEmpty(issue.Quote) || issue.SuggestedFix is null) { handFix.Add($"{field}: issue has no quote and suggestedFix, fix by hand."); allApplied = false; continue; }
                var hits = Count(text, issue.Quote);
                if (hits != 1)
                {
                    refusals.Add($"{field}: quote {(hits == 0 ? "not found" : $"found {hits} times")}: \"{issue.Quote}\".");
                    allApplied = false;
                    continue;
                }
                text = text.Replace(issue.Quote, issue.SuggestedFix, StringComparison.Ordinal);
                applied++;
            }
            if (text == entry.Text) continue;
            var updated = entry with { Text = text };
            file.Entries[key] = updated;
            if (allApplied) { reviewed.Fields[field] = Reviewed.HashOf(updated); recorded++; }
        }

        if (write)
        {
            foreach (var (catalog, file) in files) file.Save(Paths.Json(root, culture, catalog));
            if (recorded > 0) reviewed.Save(Reviewed.PathFor(root, culture));
        }
        return new ApplyResult(applied, refusals, handFix, recorded);
    }

    private static bool TryCatalog(string name, out Catalog catalog)
    {
        catalog = default;
        if (string.Equals(name, "app", StringComparison.OrdinalIgnoreCase)) catalog = Catalog.App;
        else if (string.Equals(name, "core", StringComparison.OrdinalIgnoreCase)) catalog = Catalog.Core;
        else return false;
        return true;
    }

    /// <summary>Counts every start position, overlapping ones included, so "aa" in "aaa" is two.</summary>
    private static int Count(string text, string quote)
    {
        var n = 0;
        for (var i = text.IndexOf(quote, StringComparison.Ordinal); i >= 0; i = text.IndexOf(quote, i + 1, StringComparison.Ordinal)) n++;
        return n;
    }

    private sealed record Verdicts(List<Result>? Results);
    private sealed record Result(string? Language, string? Field, string? Verdict, List<Issue>? Issues);
    private sealed record Issue(string? Quote, string? SuggestedFix, bool? Applicable);
}
