namespace ModManager.Core.Text;

/// <summary>A missing-file failure callers catch as <see cref="FileNotFoundException"/> (<see cref="ErrorRemedy"/> maps that
/// type to its own sentence) whose message a person reads. Keeps the base type and the file name, and carries its key, so
/// the log writes English.</summary>
public class CoreFileNotFoundException(string textKey, object?[] textArgs, string? fileName)
    : FileNotFoundException(CoreText.Format(textKey, textArgs), fileName), ICoreText
{
    public string TextKey { get; } = textKey;
    public IReadOnlyList<object?> TextArgs { get; } = textArgs;
    public string EnglishMessage => CoreText.FormatInvariant(TextKey, [.. TextArgs]);
}
