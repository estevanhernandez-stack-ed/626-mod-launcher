namespace ModManager.Core.Text;

/// <summary>A malformed-file diagnostic (a bad BND4 container, a save that fails its own checks) whose message a person
/// reads. <see cref="InvalidDataException"/> is sealed, so this cannot be one: it is an <see cref="IOException"/>
/// instead, which <c>ErrorRemedy</c> shows the same way (its in-use and disk-full arms match on a Win32 code or
/// Windows' own text, neither of which these carry). Code that caught the old type catches this one by name. Carries its
/// key, so the log writes English.</summary>
public class CoreInvalidDataException : IOException, ICoreText
{
    private readonly CoreTextParts _parts;

    public CoreInvalidDataException(string textKey, object?[] textArgs, Exception? inner = null)
        : this(CoreText.Format(textKey, textArgs), new CoreTextParts(textKey, textArgs), inner) { }

    private CoreInvalidDataException(string message, CoreTextParts parts, Exception? inner) : base(message, inner)
        => _parts = parts;

    /// <summary>A sentence from a plural family (<c>key_one</c>, <c>key_other</c>): the form the person's language picks
    /// for <paramref name="n"/> is shown, the English form is logged. The count is <c>{0}</c>, <paramref name="args"/> follow.</summary>
    public static CoreInvalidDataException Plural(string key, long n, object?[] args, Exception? inner = null)
        => new(CoreText.Plural(key, n, args),
               new CoreTextParts($"{key}_{Plurals.Category(System.Globalization.CultureInfo.InvariantCulture, n)}", [n, .. args]), inner);

    public string TextKey => _parts.Key;
    public IReadOnlyList<object?> TextArgs => _parts.Args;
    public string EnglishMessage => _parts.English;
}
