using ModManager.Core.Text;

namespace ModManager.Core.LibraryCheck;

/// <summary>A finding's sentence as keys and data, joined as sentences and composed in the reader's language each time it
/// is read (L8a). In memory only: the check log stores the fingerprint and the change, never this text.</summary>
public sealed record FindingText(IReadOnlyList<StoredText> Parts)
{
    public static FindingText Of(string key, params string[] args) => new([StoredText.Of(key, args)]);

    public FindingText And(StoredText part) => new([.. Parts, part]);

    public string Show() => CoreText.Sentences([.. Parts.Select(Compose)]);

    private static string Compose(StoredText p)
    {
        var args = (p.Args ?? []).Cast<object?>().ToArray();
        return p.Count is { } n ? CoreText.Plural(p.Key, n, args) : CoreText.Format(p.Key, args);
    }
}
