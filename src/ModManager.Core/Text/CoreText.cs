using System.Globalization;
using System.Resources;

namespace ModManager.Core.Text;

/// <summary>Which joining word a list takes: "a, b and c", "a, b or c", or only separators.</summary>
public enum ListKind { And, Or, Plain, Clauses }

/// <summary>Where Core's sentences come from: a table, by key, in the language the process asks for.</summary>
internal interface ITextTable
{
    string? Get(string key, CultureInfo culture);

    /// <summary>Whether this table holds translations for <paramref name="culture"/> or one of its parents (short of
    /// the invariant culture). Plurals use a language's own rule only when this is true.</summary>
    bool HasCulture(CultureInfo culture);
}

internal sealed class ResourceTable : ITextTable
{
    private static readonly ResourceManager Manager =
        new("ModManager.Core.Text.CoreStrings", typeof(ResourceTable).Assembly);

    public string? Get(string key, CultureInfo culture) => Manager.GetString(key, culture);

    public bool HasCulture(CultureInfo culture)
    {
        // GetString caches the neutral set under a culture it fell back from, so a set that IS the neutral set
        // is not a translation: compare against it rather than trusting non-null.
        var neutral = Manager.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false);
        for (var c = culture; !c.Equals(CultureInfo.InvariantCulture); c = c.Parent)
        {
            var set = Manager.GetResourceSet(c, createIfNotExists: true, tryParents: false);
            if (set is not null && !ReferenceEquals(set, neutral)) return true;
        }
        return false;
    }
}

/// <summary>
/// Every sentence Core shows a person, by key (L2 spec, docs/superpowers/specs/2026-12-13-l2-core-text-design.md).
/// The language is the process's <see cref="CultureInfo.CurrentUICulture"/>: the App sets it from the language
/// setting, the agent tool pins the invariant culture and so stays English from the same table.
/// </summary>
public static class CoreText
{
    internal static readonly ITextTable DefaultTable = new ResourceTable();
    private static readonly AsyncLocal<ITextTable?> Override = new();

    private static ITextTable Table => Override.Value ?? DefaultTable;

    /// <summary>The table's English with its holes unfilled, from the default table and never the test override. A
    /// missing key throws so a typo in the conversion ledger is red. For the ledger test only.</summary>
    internal static string RawEnglish(string key)
        => DefaultTable.Get(key, CultureInfo.InvariantCulture) ?? throw new KeyNotFoundException(key); // not-prose

    public static string Get(string key) => Lookup(key, CultureInfo.CurrentUICulture);

    public static string Format(string key, params object?[] args)
        => string.Format(CultureInfo.CurrentCulture, Lookup(key, CultureInfo.CurrentUICulture), args);

    /// <summary>A plural family: <c>key_one</c>, <c>key_few</c>, … picked by the UI culture's rule, with the count
    /// as <c>{0}</c> and <paramref name="args"/> after it. A language's own rule applies only when the table has that
    /// language; until then English's rule picks the English form ("21 probes", never "21 probe"). A table that has
    /// the language but lacks one form falls back to English's form for that count.</summary>
    public static string Plural(string key, long n, params object?[] args)
    {
        var ui = CultureInfo.CurrentUICulture;
        var rule = Table.HasCulture(ui) ? ui : CultureInfo.InvariantCulture;
        var value = Table.Get($"{key}_{Plurals.Category(rule, n)}", ui)
            ?? Lookup($"{key}_{Plurals.Category(CultureInfo.InvariantCulture, n)}", ui);
        return string.Format(CultureInfo.CurrentCulture, value, [n, .. args]);
    }

    /// <summary>Whether the English table holds <paramref name="key"/>. Never throws.</summary>
    public static bool Has(string? key) => key is not null && Table.Get(key, CultureInfo.InvariantCulture) is not null;

    /// <summary>A plural family in English, whatever the culture: English's rule, English's form, formatted through
    /// <see cref="EnglishFormat"/>, count as <c>{0}</c>. For a stored <c>reason</c> and for logs.</summary>
    public static string PluralInvariant(string key, long n, params object?[] args)
    {
        var value = Lookup($"{key}_{Plurals.Category(CultureInfo.InvariantCulture, n)}", CultureInfo.InvariantCulture);
        return string.Format(EnglishFormat.Instance, value, [n, .. args]);
    }

    /// <summary>The English sentence, whatever the culture: for logs, never for a person.</summary>
    public static string FormatInvariant(string key, params object?[] args)
        => string.Format(EnglishFormat.Instance, Lookup(key, CultureInfo.InvariantCulture), args);

    /// <summary>Items joined by the table's list patterns (CLDR start, middle, end and two forms), so each language
    /// picks its own words and punctuation.</summary>
    public static string List(IEnumerable<string> items, ListKind kind = ListKind.And)
        => ComposeList(items, kind, Format);

    /// <summary>The same list in English, whatever the culture: for logs and disk.</summary>
    public static string ListInvariant(IEnumerable<string> items, ListKind kind = ListKind.And)
        => ComposeList(items, kind, FormatInvariant);

    private static string ComposeList(IEnumerable<string> items, ListKind kind, Func<string, object?[], string> format)
    {
        ArgumentNullException.ThrowIfNull(items);
        var list = items.ToList();
        if (list.Contains(null!)) throw new ArgumentException("A list item is null.", nameof(items)); // not-prose
        if (list.Count == 0) return "";
        if (list.Count == 1) return list[0];
        var (two, start, middle, end) = kind switch
        {
            ListKind.Or => ("List_Or_Two", "List_Or_Start", "List_Or_Middle", "List_Or_End"),
            ListKind.Plain => ("List_Plain_Two", "List_Plain_Start", "List_Plain_Middle", "List_Plain_End"),
            ListKind.Clauses => ("List_Clauses_Two", "List_Clauses_Start", "List_Clauses_Middle", "List_Clauses_End"),
            _ => ("List_And_Two", "List_And_Start", "List_And_Middle", "List_And_End"),
        };
        if (list.Count == 2) return format(two, [list[0], list[1]]);
        var tail = format(end, [list[^2], list[^1]]);
        for (var i = list.Count - 3; i >= 1; i--) tail = format(middle, [list[i], tail]);
        return format(start, [list[0], tail]);
    }

    /// <summary>Whole sentences joined in the reader's language; empty parts are skipped.</summary>
    public static string Sentences(params string[] parts)
        => parts.Where(p => !string.IsNullOrEmpty(p)).Aggregate("", (a, b) => a.Length == 0 ? b : Format("Sentence_Join", a, b));

    /// <summary>Short detail phrases joined for one display line, in the reader's language; empty parts are skipped.</summary>
    public static string Details(params string[] parts)
        => parts.Where(p => !string.IsNullOrEmpty(p)).Aggregate("", (a, b) => a.Length == 0 ? b : Format("Detail_Join", a, b));

    /// <summary>The same join in English, whatever the culture: for logs and disk.</summary>
    public static string SentencesInvariant(params string[] parts)
        => parts.Where(p => !string.IsNullOrEmpty(p)).Aggregate("", (a, b) => a.Length == 0 ? b : FormatInvariant("Sentence_Join", a, b));

    /// <summary>Tests only: read from <paramref name="table"/> on this async flow until disposed.</summary>
    internal static IDisposable UseTable(ITextTable table)
    {
        var was = Override.Value;
        Override.Value = table;
        return new Restore(() => Override.Value = was);
    }

    private static string Lookup(string key, CultureInfo culture)
    {
        if (Table.Get(key, culture) is { } value) return value;
#if DEBUG
        throw new KeyNotFoundException("CoreStrings has no key " + key); // not-prose
#else
        return key;
#endif
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
