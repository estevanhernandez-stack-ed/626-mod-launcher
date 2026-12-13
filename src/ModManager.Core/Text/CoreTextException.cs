namespace ModManager.Core.Text;

/// <summary>An exception whose message a person reads. <see cref="Exception.Message"/> is in the UI language; the key
/// and arguments ride along so the error log can write <see cref="EnglishMessage"/> instead, keeping
/// app-errors.log English and searchable whatever language the user runs.</summary>
public class CoreTextException : Exception
{
    public CoreTextException(string textKey, object?[] textArgs, Exception? inner = null)
        : base(CoreText.Format(textKey, textArgs), inner)
    {
        TextKey = textKey;
        TextArgs = textArgs;
    }

    public string TextKey { get; }
    public IReadOnlyList<object?> TextArgs { get; }
    public string EnglishMessage => CoreText.FormatInvariant(TextKey, [.. TextArgs]);
}

/// <summary>The general case: Core refuses or fails and says why, in a sentence a person reads. Replaces
/// <c>throw new InvalidOperationException("Couldn't …")</c> wherever that message reaches the screen.</summary>
public sealed class CoreUserException(string textKey, object?[] textArgs, Exception? inner = null)
    : CoreTextException(textKey, textArgs, inner);

/// <summary>How an exception is written to a log: English for a <see cref="CoreTextException"/>, unchanged otherwise.</summary>
public static class CoreTextLog
{
    public static string Describe(Exception ex)
    {
        if (ex is not CoreTextException c) return ex.ToString();
        var line = $"{c.GetType().FullName}: {c.EnglishMessage} [{c.TextKey}]";
        if (c.InnerException is { } inner) line += $"{Environment.NewLine} ---> {Describe(inner)}";
        if (c.StackTrace is { } stack) line += Environment.NewLine + stack;
        return line;
    }
}
