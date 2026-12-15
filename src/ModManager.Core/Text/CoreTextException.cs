namespace ModManager.Core.Text;

/// <summary>An exception whose message a person reads. <see cref="Exception.Message"/> is in the UI language; the key
/// and arguments ride along so the error log can write <see cref="EnglishMessage"/> instead, keeping
/// app-errors.log English and searchable whatever language the user runs.</summary>
public class CoreTextException : Exception, ICoreText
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

/// <summary>How an exception is written to a log: English wherever a <see cref="CoreTextException"/> sits in the chain,
/// <see cref="Exception.ToString"/> unchanged when none does. Never throws: the crash logger calls it.</summary>
public static class CoreTextLog
{
    public static string Describe(Exception ex)
    {
        try { return Compose(ex); }
        catch
        {
            try { return ex.ToString(); }
            catch { return ex.GetType().FullName ?? "Exception"; }
        }
    }

    /// <summary>The message to write to disk: English for a keyed exception, the message itself otherwise. Never
    /// throws. A restore point or audit line written on a German Windows still reads in English.</summary>
    public static string English(Exception ex)
    {
        try { return ex is ICoreText t ? t.EnglishMessage : ex.Message; }
        catch { return ex.GetType().FullName ?? "Exception"; }
    }

    private static readonly string[] PluralSuffixes = ["_zero", "_one", "_two", "_few", "_many", "_other"]; // not-prose: plural key suffixes

    /// <summary>The message in the current UI language. A keyed exception is composed again from its key and arguments,
    /// so a message made before a language switch reads in the new language (L8a). Any other exception gives its
    /// Message. Never throws.</summary>
    public static string Shown(Exception ex)
    {
        try
        {
            if (ex is not ICoreText t || !CoreText.Has(t.TextKey)) return ex.Message;
            var args = t.TextArgs.ToArray();
            if (PluralBase(t.TextKey) is { } key && args.Length > 0 && args[0] is long or int)
                return CoreText.Plural(key, Convert.ToInt64(args[0], System.Globalization.CultureInfo.InvariantCulture), args[1..]);
            return CoreText.Format(t.TextKey, args);
        }
        catch
        {
            try { return ex.Message; }
            catch { return ex.GetType().FullName ?? "Exception"; } // not-prose: type name fallback
        }
    }

    private static string? PluralBase(string key)
    {
        foreach (var s in PluralSuffixes)
            if (key.EndsWith(s, StringComparison.Ordinal)) return key[..^s.Length];
        return null;
    }

    private static string Compose(Exception ex)
    {
        var hasCore = false;
        for (var e = ex; e is not null; e = e.InnerException) hasCore |= e is ICoreText;
        if (!hasCore) return ex.ToString();

        return ComposeChain(ex);
    }

    /// <summary>The layout <see cref="Exception.ToString"/> uses, with Core links' messages swapped for their English:
    /// header, then <c> ---> </c> and the inner link, an end-of-inner marker, and this link's own stack trace.</summary>
    internal static string ComposeChain(Exception ex)
    {
        var line = ex is ICoreText c
            ? $"{ex.GetType().FullName}: {c.EnglishMessage} [{c.TextKey}]"
            : $"{ex.GetType().FullName}: {ex.Message}";
        if (ex.InnerException is { } inner)
            line += Environment.NewLine + " ---> " + ComposeChain(inner) + Environment.NewLine + "   --- End of inner exception stack trace ---"; // not-prose: .NET's own log marker, English on purpose
        if (ex.StackTrace is { } stack) line += Environment.NewLine + stack;
        return line;
    }
}
