using System.Text.Json.Serialization;

namespace ModManager.Core.Text;

/// <summary>A sentence stored as its key and data, composed in the reader's language when shown. The English
/// beside it on disk is what older builds and logs read.</summary>
public sealed record StoredText(string Key,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Args = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Count = null)
{
    public static StoredText Of(string key, params string[] args) => new(key, args.Length == 0 ? null : args);
    public static StoredText PluralOf(string key, long n, params string[] args)
        => new(key, args.Length == 0 ? null : args, n);

    /// <summary>English, for the record's <c>reason</c> and for logs.</summary>
    public string English() => Count is { } n
        ? CoreText.PluralInvariant(Key, n, Objects())
        : CoreText.FormatInvariant(Key, Objects());

    /// <summary>In the UI language; <paramref name="storedEnglish"/> when this build has no such key or the
    /// arguments don't fit the value. Never throws.</summary>
    public string ShowOr(string storedEnglish)
    {
        if (!CoreText.Has(Count is null ? Key : Key + "_other")) return storedEnglish;
        try { return Count is { } n ? CoreText.Plural(Key, n, Objects()) : CoreText.Format(Key, Objects()); }
        catch (Exception e) when (e is FormatException or KeyNotFoundException) { return storedEnglish; }
    }

    private object?[] Objects() => (Args ?? Array.Empty<string>()).Cast<object?>().ToArray();
}
