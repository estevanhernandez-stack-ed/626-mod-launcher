namespace ModManager.Core.Text;

/// <summary>A failure callers catch as <see cref="IOException"/> (a Win32 HResult read off it, a bare catch in a
/// toggle) whose message a person reads. Keeps the base type and carries its key, so the log writes English.</summary>
public class CoreIOException : IOException, ICoreText
{
    private readonly CoreTextParts _parts;

    public CoreIOException(string textKey, object?[] textArgs, Exception? inner = null)
        : this(CoreText.Format(textKey, textArgs), new CoreTextParts(textKey, textArgs), inner) { }

    private CoreIOException(string message, CoreTextParts parts, Exception? inner) : base(message, inner)
        => _parts = parts;

    /// <summary>A sentence from a plural family (<c>key_one</c>, <c>key_other</c>): the form the person's language picks
    /// for <paramref name="n"/> is shown, the English form is logged. The count is <c>{0}</c>, <paramref name="args"/> follow.</summary>
    public static CoreIOException Plural(string key, long n, object?[] args, Exception? inner = null)
        => new(CoreText.Plural(key, n, args),
               new CoreTextParts($"{key}_{Plurals.Category(System.Globalization.CultureInfo.InvariantCulture, n)}", [n, .. args]), inner);

    public string TextKey => _parts.Key;
    public IReadOnlyList<object?> TextArgs => _parts.Args;
    public string EnglishMessage => _parts.English;
}
