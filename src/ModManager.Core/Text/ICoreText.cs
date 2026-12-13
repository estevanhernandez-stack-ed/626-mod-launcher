namespace ModManager.Core.Text;

/// <summary>An exception whose message comes from the table. Implemented by <see cref="CoreTextException"/> and by
/// typed exceptions that other code catches by type, so they keep their base class (IOException,
/// InvalidOperationException) and still log English.</summary>
public interface ICoreText
{
    string TextKey { get; }
    IReadOnlyList<object?> TextArgs { get; }
    string EnglishMessage { get; }
}

/// <summary>The key and arguments a typed exception carries. Pass <see cref="Localized"/> to the base constructor and
/// keep the parts for <see cref="ICoreText"/>.</summary>
public readonly record struct CoreTextParts(string Key, object?[] Args)
{
    public string Localized => CoreText.Format(Key, Args);
    public string English => CoreText.FormatInvariant(Key, Args);
}

/// <summary>A refusal that callers catch as <see cref="InvalidOperationException"/>. Use where a plain
/// InvalidOperationException was thrown and something catches that type; otherwise use <see cref="CoreUserException"/>.</summary>
public class CoreInvalidOperationException : InvalidOperationException, ICoreText
{
    private readonly CoreTextParts _parts;

    public CoreInvalidOperationException(string textKey, object?[] textArgs, Exception? inner = null)
        : this(CoreText.Format(textKey, textArgs), new CoreTextParts(textKey, textArgs), inner) { }

    private CoreInvalidOperationException(string message, CoreTextParts parts, Exception? inner) : base(message, inner)
        => _parts = parts;

    /// <summary>A sentence from a plural family (<c>key_one</c>, <c>key_other</c>): the form the person's language picks
    /// for <paramref name="n"/> is shown, the English form is logged. The count is <c>{0}</c>, <paramref name="args"/> follow.</summary>
    public static CoreInvalidOperationException Plural(string key, long n, object?[] args, Exception? inner = null)
        => new(CoreText.Plural(key, n, args),
               new CoreTextParts($"{key}_{Plurals.Category(System.Globalization.CultureInfo.InvariantCulture, n)}", [n, .. args]), inner);

    public string TextKey => _parts.Key;
    public IReadOnlyList<object?> TextArgs => _parts.Args;
    public string EnglishMessage => _parts.English;
}
