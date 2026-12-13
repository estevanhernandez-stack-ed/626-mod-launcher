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
public class CoreInvalidOperationException(string textKey, object?[] textArgs, Exception? inner = null)
    : InvalidOperationException(CoreText.Format(textKey, textArgs), inner), ICoreText
{
    public string TextKey { get; } = textKey;
    public IReadOnlyList<object?> TextArgs { get; } = textArgs;
    public string EnglishMessage => CoreText.FormatInvariant(TextKey, [.. TextArgs]);
}
