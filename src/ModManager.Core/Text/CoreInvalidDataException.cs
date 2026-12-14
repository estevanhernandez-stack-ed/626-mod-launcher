namespace ModManager.Core.Text;

/// <summary>A malformed-file diagnostic (a bad BND4 container, a save that fails its own checks) whose message a person
/// reads. <see cref="InvalidDataException"/> is sealed, so this cannot be one: it is an <see cref="IOException"/>
/// instead, which <c>ErrorRemedy</c> shows the same way (its in-use and disk-full arms match on a Win32 code or
/// Windows' own text, neither of which these carry). Code that caught the old type catches this one by name. Carries its
/// key, so the log writes English.</summary>
public class CoreInvalidDataException(string textKey, object?[] textArgs, Exception? inner = null)
    : IOException(CoreText.Format(textKey, textArgs), inner), ICoreText
{
    public string TextKey { get; } = textKey;
    public IReadOnlyList<object?> TextArgs { get; } = textArgs;
    public string EnglishMessage => CoreText.FormatInvariant(TextKey, [.. TextArgs]);
}
