using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>
/// Maps exceptions to user-facing copy that says what happened AND what to do next
/// (vibe-glow F-024). The App routes StatusText failure paths through this instead of
/// surfacing raw .NET exception messages. Pure — no I/O, no UI.
/// </summary>
public static class ErrorRemedy
{
    /// <summary>Describe a failure with an optional leading action context
    /// (e.g. "Couldn't toggle Faster Ships").</summary>
    public static string Describe(Exception e, string? action = null)
    {
        var body = Body(e);
        return string.IsNullOrWhiteSpace(action) ? body : CoreText.Format("ErrorRemedy_WithAction", action, body);
    }

    /// <summary>The same sentence in English, whatever the UI culture: for a record written to disk. Composed from the
    /// same keys as <see cref="Describe"/>, with an inner message taken as <see cref="CoreTextLog.English"/>.</summary>
    public static string DescribeEnglish(Exception e, string? action = null)
    {
        var body = BodyEnglish(e);
        return string.IsNullOrWhiteSpace(action) ? body : CoreText.FormatInvariant("ErrorRemedy_WithAction", action, body);
    }

    private static string BodyEnglish(Exception e) => e switch
    {
        HeldCopyCollisionException or HeldFolderLeftException or Plugins.PluginsTxtException
            or BaseGameFileException or OlderBuildOriginalException => CoreTextLog.English(e),
        // Every keyed invalid-data failure (tools.json, the framework registry, the save editor's BND4 and Elden Ring
        // reads) takes the default arm, as the sealed InvalidDataException it replaced always did. As an IOException
        // stand-in its message could quote an inner "being used by another process" and take the in-use arm.
        Text.CoreInvalidDataException => CoreText.SentencesInvariant(Sentence(CoreTextLog.English(e)), CoreText.FormatInvariant("ErrorRemedy_TryAgainSuffix")),
        IOException io when Win32(io) is 32 or 33 || Mentions(io, "being used by another process") => // not-prose: matches Windows' own message text
            CoreText.FormatInvariant("ErrorRemedy_InUse"),
        IOException io when Win32(io) is 112 or 39 || Mentions(io, "not enough space") => // not-prose: matches Windows' own message text
            CoreText.FormatInvariant("ErrorRemedy_DiskFull"),
        UnauthorizedAccessException => CoreText.FormatInvariant("ErrorRemedy_Denied"),
        FileNotFoundException or DirectoryNotFoundException => CoreText.FormatInvariant("ErrorRemedy_Missing"),
        _ => CoreText.SentencesInvariant(Sentence(CoreTextLog.English(e)), CoreText.FormatInvariant("ErrorRemedy_TryAgainSuffix")),
    };

    private static string Body(Exception e) => e switch
    {
        // Already says what happened, that nothing moved, and what to do. The generic remedy below
        // would add "try again after a Refresh", which cannot help: the fix is choosing a copy.
        HeldCopyCollisionException => e.Message,
        // Already says the mod went, which folder is left, and what to do; the in-use wording below would
        // hide the folder.
        HeldFolderLeftException => e.Message,
        // A Plugins.txt refusal (game running, no list yet, an unlistable name) is a whole sentence with its own fix.
        Plugins.PluginsTxtException => e.Message,
        // A whole sentence already: which file, and that it is the game's. Nothing to retry.
        BaseGameFileException => e.Message,
        // Says the game updated, that nothing moved, and to get the current file from Steam. A Refresh can't help.
        OlderBuildOriginalException => e.Message,
        // Win32 error codes discriminate first — exception MESSAGES are localized to the OS
        // language, so English fragments only serve as a fallback for non-Win32 IOExceptions.
        Text.CoreInvalidDataException => CoreText.Sentences(Sentence(e.Message), CoreText.Get("ErrorRemedy_TryAgainSuffix")),
        IOException io when Win32(io) is 32 or 33 || Mentions(io, "being used by another process") => // not-prose: matches Windows' own message text
            CoreText.Get("ErrorRemedy_InUse"),
        IOException io when Win32(io) is 112 or 39 || Mentions(io, "not enough space") => // not-prose: matches Windows' own message text
            CoreText.Get("ErrorRemedy_DiskFull"),
        UnauthorizedAccessException =>
            CoreText.Get("ErrorRemedy_Denied"),
        FileNotFoundException or DirectoryNotFoundException =>
            CoreText.Get("ErrorRemedy_Missing"),
        _ => CoreText.Sentences(Sentence(e.Message), CoreText.Get("ErrorRemedy_TryAgainSuffix")),
    };

    // ERROR_SHARING_VIOLATION 32 / ERROR_LOCK_VIOLATION 33 / ERROR_HANDLE_DISK_FULL 39 /
    // ERROR_DISK_FULL 112, carried as 0x8007xxxx on Win32-sourced exceptions.
    private static int Win32(Exception e)
        => (e.HResult & unchecked((int)0xFFFF0000)) == unchecked((int)0x80070000) ? e.HResult & 0xFFFF : 0;

    private static string Sentence(string s)
    {
        var t = s.TrimEnd();
        return t.Length > 0 && t[^1] is '.' or '!' or '?' ? t : t + ".";
    }

    private static bool Mentions(Exception e, string fragment)
        => e.Message.Contains(fragment, StringComparison.OrdinalIgnoreCase);
}
