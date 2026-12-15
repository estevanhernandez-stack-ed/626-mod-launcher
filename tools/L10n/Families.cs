using ModManager.Core.Text;

namespace L10n;

/// <summary>One thing a culture's table must hold: a key, the English it answers, and the plural family it belongs to, if any.</summary>
public sealed record Slot(string Key, string English, string? Family, string? Category);

/// <summary>
/// The plural-family rule, in one place. English holds <c>_one</c> and <c>_other</c>; a culture holds the categories
/// <see cref="Plurals.Required"/> names for its language. Mirrors the fences' <c>EnglishFor</c>: a category English lacks answers the family's <c>_other</c>.
/// </summary>
public static class Families
{
    /// <summary>The plural categories a culture's language needs. A language with no entry falls back to English's two.</summary>
    public static IReadOnlyList<string> Required(string culture)
        => Plurals.Required.TryGetValue(culture.Split('-')[0], out var c) ? c : ["one", "other"];

    /// <summary>The family a key belongs to, by English's shape: a key ending <c>_one</c> or <c>_other</c>.</summary>
    public static string? FamilyOf(string key)
    {
        var i = key.LastIndexOf('_');
        if (i <= 0) return null;
        var cat = key[(i + 1)..];
        return cat is "one" or "other" ? key[..i] : null;
    }

    /// <summary>The slots a culture must fill, in English order, each family expanded to the culture's required categories.</summary>
    public static IReadOnlyList<Slot> Slots(IReadOnlyDictionary<string, string> english, string culture)
    {
        var slots = new List<Slot>();
        var done = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, value) in english)
        {
            var family = FamilyOf(key);
            if (family is null) { slots.Add(new Slot(key, value, null, null)); continue; }
            if (!done.Add(family)) continue;
            foreach (var cat in Required(culture))
                slots.Add(new Slot($"{family}_{cat}", EnglishFor(english, family, cat), family, cat));
        }
        return slots;
    }

    /// <summary>English of one family category. A category English lacks takes the family's <c>_other</c>, as the fences compare it.</summary>
    public static string EnglishFor(IReadOnlyDictionary<string, string> english, string family, string category)
    {
        if (english.TryGetValue($"{family}_{category}", out var v)) return v;
        if (english.TryGetValue($"{family}_other", out v)) return v;
        return english.TryGetValue($"{family}_one", out v) ? v : "";
    }

    /// <summary>The English forms a family holds, by category.</summary>
    public static IReadOnlyDictionary<string, string> EnglishForms(IReadOnlyDictionary<string, string> english, string family)
    {
        var forms = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var cat in new[] { "one", "other" })
            if (english.TryGetValue($"{family}_{cat}", out var v)) forms[cat] = v;
        return forms;
    }
}
