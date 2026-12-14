using System.Net;

namespace ModManager.Core.Text;

/// <summary>A failed HTTP call callers catch as <see cref="HttpRequestException"/> whose message a person reads. Keeps
/// the base type and carries its key, so the log writes English.</summary>
public class CoreHttpRequestException(string textKey, object?[] textArgs, Exception? inner = null, HttpStatusCode? statusCode = null)
    : HttpRequestException(CoreText.Format(textKey, textArgs), inner, statusCode), ICoreText
{
    public string TextKey { get; } = textKey;
    public IReadOnlyList<object?> TextArgs { get; } = textArgs;
    public string EnglishMessage => CoreText.FormatInvariant(TextKey, [.. TextArgs]);
}
