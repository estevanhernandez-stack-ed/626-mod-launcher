namespace ModManager.Core.Text;

/// <summary>A failure callers catch as <see cref="IOException"/> (a Win32 HResult read off it, a bare catch in a
/// toggle) whose message a person reads. Keeps the base type and carries its key, so the log writes English.</summary>
public class CoreIOException(string textKey, object?[] textArgs, Exception? inner = null)
    : IOException(CoreText.Format(textKey, textArgs), inner), ICoreText
{
    public string TextKey { get; } = textKey;
    public IReadOnlyList<object?> TextArgs { get; } = textArgs;
    public string EnglishMessage => CoreText.FormatInvariant(TextKey, [.. TextArgs]);
}
