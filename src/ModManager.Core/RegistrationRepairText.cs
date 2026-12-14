using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>
/// The words a registration save reports back, for every outcome that involves a moved data dir.
///
/// <para>These are the highest-stakes strings in the registration-repair feature. Each one is read by
/// a user deciding whether to delete a folder that may hold the only complete copy of their disabled
/// mods, so each one has to say exactly where the data is, where the game expects it, and which copy
/// was verified. They lived inline in the App's <c>RegistrationRepairService</c>, where no test could
/// reach them; here, <c>RegistrationRepairTextTests</c> holds each to the facts it must state.</para>
///
/// <para>One rule runs through all of them: NEVER CALL A LEFTOVER COPY A SPARE. A recursive delete
/// removes children one at a time, so a lock hit partway leaves the old folder partly deleted while
/// the new one is the tree that was verified complete. Naming either copy disposable can point the
/// user at deleting the only complete one. Name which is which and let them compare.</para>
/// </summary>
public static class RegistrationRepairText
{
    /// <summary>The save landed and nothing needs saying beyond that.</summary>
    public static string Saved => CoreText.Get("RegistrationRepair_Saved");

    /// <summary>
    /// The move succeeded and the save landed, but the old folder could not be removed — a file held
    /// open at delete time, the likeliest failure on this path since the game may be running. Still a
    /// success: the data is at the target and verified. Saying nothing would leave a duplicate of the
    /// user's disabled mods on the old volume with no hint it is there.
    /// </summary>
    public static string SavedOldFolderRemains(string movedFrom, string movedTo)
        => CoreText.Format("RegistrationRepair_SavedOldFolderRemains", movedFrom, movedTo);

    /// <summary>
    /// The data moved, the save then failed, and the move back did not complete. Two very different
    /// situations, told apart by <paramref name="sourceSurvived"/>:
    /// <list type="bullet">
    /// <item><b>The old folder survived</b> (the forward move could not delete it). The registration is
    /// unchanged and still points at it, so nothing about the game changed — but the old copy may be
    /// partial, and the new one is the verified one. Telling this user their mods are orphaned would be
    /// worse than saying nothing.</item>
    /// <item><b>It did not.</b> The data is only at <paramref name="movedTo"/> and the game still expects
    /// it at <paramref name="movedFrom"/>. Both absolute paths go into the message: silence is the only
    /// unacceptable outcome.</item>
    /// </list>
    /// </summary>
    public static string SaveFailedAfterMove(string movedFrom, string movedTo, bool sourceSurvived)
        => sourceSurvived
            ? CoreText.Format("RegistrationRepair_SaveFailedSourceSurvived", movedFrom, movedTo)
            : CoreText.Format("RegistrationRepair_SaveFailedMovedAway", movedTo, movedFrom);

    /// <summary>
    /// The save landed and was then overwritten by another writer holding a stale snapshot of
    /// <c>games.json</c> — the read-back caught it. Says what the game now reads as, what was asked
    /// for, and — when data was moved — where it is now, because that is the case where carrying on
    /// would have the launcher look for this game's disabled mods where they no longer are.
    /// </summary>
    /// <param name="writtenGameRoot">The game folder the registry holds after the read-back, or null
    /// when the game is missing from it altogether.</param>
    /// <param name="writtenDataDir">The data dir the registry holds after the read-back.</param>
    /// <param name="movedFrom">Where the data was moved from this save, or null when nothing moved.</param>
    /// <param name="movedTo">Where the data was moved this save, or null when nothing moved.</param>
    /// <param name="sourceSurvived">The move could not remove the old folder. With the registration
    /// reverted, the game now reads from that old folder — which may be partly deleted — so the message
    /// has to say which copy is the verified one.</param>
    public static string Clobbered(
        string? writtenGameRoot, string? writtenDataDir,
        string? proposedGameRoot, string? proposedDataDir,
        string? movedFrom, string? movedTo, bool sourceSurvived)
    {
        var wg = Describe(writtenGameRoot);
        var wd = Describe(writtenDataDir);
        var pg = Describe(proposedGameRoot);
        var pd = Describe(proposedDataDir);
        if (movedTo is null)
            return CoreText.Format("RegistrationRepair_Clobbered_NothingMoved", wg, wd, pg, pd);
        if (sourceSurvived && movedFrom is not null)
            return CoreText.Format("RegistrationRepair_Clobbered_MovedSourceRemains", wg, wd, pg, pd, movedTo, movedFrom);
        return CoreText.Format("RegistrationRepair_Clobbered_Moved", wg, wd, pg, pd, movedTo);
    }

    private static string Describe(string? path)
        => string.IsNullOrWhiteSpace(path) ? CoreText.Get("RegistrationRepair_NotSet") : path;
}
