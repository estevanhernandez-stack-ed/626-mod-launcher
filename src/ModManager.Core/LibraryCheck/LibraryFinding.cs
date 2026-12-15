namespace ModManager.Core.LibraryCheck;

/// <summary>How a finding is handled. Quiet fixes are applied and mentioned; Offered fixes wait for a yes.</summary>
public enum LibraryFindingTier { Quiet, Offered }

/// <summary>The kinds of finding the library check raises, as stable string keys.</summary>
public static class LibraryFindingKinds
{
    public const string StoreMismatch = "store-mismatch";
    public const string ManifestRelink = "manifest-relink";
    public const string LaunchStale = "launch-stale";
    public const string Moved = "moved";
    public const string Missing = "missing";
}

/// <summary>
/// One thing the library check saw about one game. <see cref="Proposed"/> is the entry after the fix (a copy; the
/// stored entry is never touched) and null when there is no fix. <see cref="Fingerprint"/> sums up the disk facts
/// behind the finding, stable for the same facts, so a skip can stick until those facts change.
/// </summary>
public sealed record LibraryFinding(
    string GameId,
    string Kind,
    FindingText ProblemText,
    FindingText? FixText,
    LibraryFindingTier Tier,
    GameEntry? Proposed,
    string Fingerprint)
{
    /// <summary>What is wrong, in the current UI language.</summary>
    public string Problem => ProblemText.Show();

    /// <summary>What the fix does, in the current UI language, or null when there is no fix.</summary>
    public string? Fix => FixText?.Show();
}
