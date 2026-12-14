using System.Globalization;
using System.Resources;

namespace ModManager.Core.Text;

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
