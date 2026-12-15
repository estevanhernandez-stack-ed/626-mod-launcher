using System.Text.RegularExpressions;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The pure checks behind fences 2 to 6. Each returns the problems it found, empty when the tables are clean.</summary>
internal static class CatalogFences
{
    private static readonly Regex Token = new(@"\{\d+(?:[,:][^{}]*)?\}", RegexOptions.Compiled);

    /// <summary>The product nouns that stay English in every language, longest first where one holds another. Spec, "What stays English".</summary>
    public static readonly string[] ProtectedNouns =
    [
        "Nexus Mods", "Nexus", "Steam", "Xbox", "Game Pass", "Microsoft Store", "EA app", "Discord",
        "Claude Code", "Claude Desktop", "Claude", "MCP", "626", "UE4SS", "Mod Engine 2",
        "BepInEx", "MelonLoader", "SMAPI", "ReShade", "Vortex", "MO2", "Mica", "Acrylic",
    ];

    private static IEnumerable<KeyValuePair<string, IReadOnlyDictionary<string, string>>> Translations(
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> cultures)
        => cultures.Where(c => c.Key != Catalogs.English).OrderBy(c => c.Key, StringComparer.Ordinal);

    /// <summary>Fence 2: every x:Uid has at least one key that starts with "&lt;uid&gt;.".</summary>
    public static IReadOnlyList<string> UidsWithoutKeys(IEnumerable<string> uids, IEnumerable<string> englishKeys)
    {
        var keys = englishKeys.ToList();
        return uids.Distinct(StringComparer.Ordinal)
            .Where(u => !keys.Any(k => k.StartsWith(u + ".", StringComparison.Ordinal)))
            .Select(u => $"x:Uid \"{u}\" has no key starting \"{u}.\" in the English table.")
            .ToList();
    }

    private static readonly string[] PluralCategories = ["zero", "one", "two", "few", "many", "other"];

    /// <summary>A plural key belongs to its family by base name; fence 5 checks which categories a culture needs.</summary>
    internal static string Unit(string key)
    {
        var i = key.LastIndexOf('_');
        return i > 0 && PluralCategories.Contains(key[(i + 1)..], StringComparer.Ordinal) ? key[..i] : key;
    }

    /// <summary>
    /// Fence 3: a culture holds exactly English's keys. A plural family counts once, by base name, in both directions;
    /// which categories it holds is fence 5's question.
    /// </summary>
    public static IReadOnlyList<string> MissingKeys(
        IReadOnlyDictionary<string, string> english,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> cultures)
    {
        var problems = new List<string>();
        var enUnits = english.Keys.Select(Unit).ToHashSet(StringComparer.Ordinal);
        foreach (var (culture, table) in Translations(cultures))
        {
            var units = table.Keys.Select(Unit).ToHashSet(StringComparer.Ordinal);
            foreach (var u in enUnits.Where(u => !units.Contains(u)).OrderBy(u => u, StringComparer.Ordinal))
                problems.Add($"{culture} is missing {(english.ContainsKey(u) ? "key" : "plural family")} {u}.");
            foreach (var u in units.Where(u => !enUnits.Contains(u)).OrderBy(u => u, StringComparer.Ordinal))
                problems.Add($"{culture} has {(table.ContainsKey(u) ? "key" : "plural family")} {u}, which English does not.");
        }
        return problems;
    }

    /// <summary>English's value for a key. A plural form English lacks (ru Mods_few) is compared against the family's _other.</summary>
    private static bool EnglishFor(IReadOnlyDictionary<string, string> english, string key, out string value)
    {
        if (english.TryGetValue(key, out value!)) return true;
        var unit = Unit(key);
        return unit != key && english.TryGetValue(unit + "_other", out value!);
    }

    private static List<string> Tokens(string value)
        => Token.Matches(value.Replace("{{", "").Replace("}}", "")).Select(m => m.Value).OrderBy(t => t, StringComparer.Ordinal).ToList();

    /// <summary>Fence 4: the whole tokens ({0}, {0:N0}) match as a multiset; order is free.</summary>
    public static IReadOnlyList<string> TokenMismatches(
        IReadOnlyDictionary<string, string> english,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> cultures)
    {
        var problems = new List<string>();
        foreach (var (culture, table) in Translations(cultures))
            foreach (var (key, value) in table.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                if (!EnglishFor(english, key, out var en)) continue;
                var want = Tokens(en);
                var got = Tokens(value);
                if (!want.SequenceEqual(got))
                    problems.Add($"{culture} key {key} has tokens [{string.Join(" ", got)}], English has [{string.Join(" ", want)}].");
            }
        return problems;
    }

    /// <summary>
    /// Every member of an English plural family holds the token multiset of its <c>_other</c>. A language whose "one" covers
    /// more than 1 (Russian 21, 31) cannot read a count the English form left out, and fence 4 forbids a translator adding it.
    /// </summary>
    public static IReadOnlyList<string> UnequalFamilyTokens(IReadOnlyDictionary<string, string> english)
    {
        var problems = new List<string>();
        foreach (var (key, value) in english.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            var unit = Unit(key);
            if (unit == key || key.EndsWith("_other", StringComparison.Ordinal)) continue;
            if (!english.TryGetValue(unit + "_other", out var other)) continue;
            var want = Tokens(other);
            var got = Tokens(value);
            if (!want.SequenceEqual(got))
                problems.Add($"English key {key} has tokens [{string.Join(" ", got)}], its _other has [{string.Join(" ", want)}].");
        }
        return problems;
    }

    /// <summary>Fence 5: every plural family holds a key per category the culture's language needs.</summary>
    public static IReadOnlyList<string> MissingPluralForms(
        IReadOnlyDictionary<string, string> english,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> cultures)
    {
        var families = english.Keys
            .Where(k => k.EndsWith("_one", StringComparison.Ordinal) || k.EndsWith("_other", StringComparison.Ordinal))
            .Select(k => k[..k.LastIndexOf('_')])
            .Distinct(StringComparer.Ordinal)
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();

        var problems = new List<string>();
        foreach (var (culture, table) in Translations(cultures))
        {
            var lang = culture.Split('-')[0];
            if (!Plurals.Required.TryGetValue(lang, out var categories))
            {
                problems.Add($"{culture}: its plural rule is missing from Plurals.Required.");
                continue;
            }
            foreach (var family in families)
                foreach (var cat in categories)
                    if (!table.ContainsKey($"{family}_{cat}"))
                        problems.Add($"{culture} is missing plural form {family}_{cat}.");
        }
        return problems;
    }

    /// <summary>Fence 6: a protected noun in the English value stays, spelled the same, in the translation.</summary>
    public static IReadOnlyList<string> TranslatedNouns(
        IReadOnlyDictionary<string, string> english,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> cultures)
    {
        var problems = new List<string>();
        foreach (var (culture, table) in Translations(cultures))
            foreach (var (key, value) in table.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                if (!EnglishFor(english, key, out var en)) continue;
                foreach (var noun in ProtectedNouns)
                    if (en.Contains(noun, StringComparison.Ordinal) && !value.Contains(noun, StringComparison.Ordinal))
                        problems.Add($"{culture} key {key} does not keep the product name {noun}.");
            }
        return problems;
    }
}
