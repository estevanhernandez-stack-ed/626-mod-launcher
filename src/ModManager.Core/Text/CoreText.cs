using System.Globalization;
using System.Resources;

namespace ModManager.Core.Text;

/// <summary>Where Core's sentences come from: a table, by key, in the language the process asks for.</summary>
internal interface ITextTable
{
    string? Get(string key, CultureInfo culture);
}

internal sealed class ResourceTable : ITextTable
{
    private static readonly ResourceManager Manager =
        new("ModManager.Core.Text.CoreStrings", typeof(ResourceTable).Assembly);

    public string? Get(string key, CultureInfo culture) => Manager.GetString(key, culture);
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

    public static string Get(string key) => Lookup(key, CultureInfo.CurrentUICulture);

    public static string Format(string key, params object?[] args)
        => string.Format(CultureInfo.CurrentCulture, Lookup(key, CultureInfo.CurrentUICulture), args);

    /// <summary>A plural family: <c>key_one</c>, <c>key_few</c>, … picked by the UI culture's rule, with the count
    /// as <c>{0}</c> and <paramref name="args"/> after it. When the culture's form is missing (no table for that
    /// language yet), English's rule picks the English form, so a Russian Windows never shows a key.</summary>
    public static string Plural(string key, long n, params object?[] args)
    {
        var ui = CultureInfo.CurrentUICulture;
        var value = Table.Get($"{key}_{Plurals.Category(ui, n)}", ui)
            ?? Lookup($"{key}_{Plurals.Category(CultureInfo.InvariantCulture, n)}", ui);
        return string.Format(CultureInfo.CurrentCulture, value, [n, .. args]);
    }

    /// <summary>The English sentence, whatever the culture: for logs, never for a person.</summary>
    public static string FormatInvariant(string key, params object?[] args)
        => string.Format(CultureInfo.InvariantCulture, Lookup(key, CultureInfo.InvariantCulture), args);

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
