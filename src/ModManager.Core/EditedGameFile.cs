using ModManager.Core.RestorePoints;

namespace ModManager.Core;

/// <summary>What the EDITED chip says and does: one game file 626 replaced that now matches neither copy 626 knows.</summary>
/// <param name="Entry">The play-folder entry (<c>regulation.bin</c>).</param>
/// <param name="ModName">The direct-inject row that owns it, which the action turns off.</param>
public sealed record EditedGameFileOffer(string Entry, string ModName, string Detail, string ActionLabel);

/// <summary>
/// A game file 626 replaced, then edited in place (Elden Ring's regulation.bin, by a param editor such as Smithbox). The
/// live copy is neither the game's original nor the file 626 placed, so provenance reads it as the game's: locked on,
/// turn-off refused, return to vanilla leaves it. Nothing is lost (the original is still stashed), but there was no way
/// back to the game's file.
///
/// <para>The catch is that a patch which ships only a new regulation.bin, with the executable untouched, is byte-for-byte
/// the same situation. Reading THAT as a mod would swap the old version's original over the patched file, and the game
/// won't start (the #418 bug). So the way back is offered only when the Steam build is the one 626 placed the file under,
/// and the original sits in the play folder's own store. A record from before builds were recorded, a changed build, or a
/// game off Steam stays locked as the game's: the side the laws accept.</para>
///
/// <para>The action is an ordinary direct-inject turn-off: the edited copy moves to holding (kept, never deleted) and the
/// stashed original swaps in, with the same record a turn-off writes. Turning the row on brings the edited copy back.</para>
/// </summary>
public static class EditedGameFile
{
    /// <summary>The offer for <paramref name="game"/>, or null. <paramref name="liveBuild"/> is the installed Steam build
    /// when the caller already has it; null reads it from the game's own appmanifest. Read-only and never throws.</summary>
    public static EditedGameFileOffer? Offer(GameEntry game, string? liveBuild = null)
    {
        try
        {
            if (!DirectInjectListing.Applies(game)) return null;
            var folder = DirectInjectListing.PlayFolder(game.GameRoot);
            if (folder is null) return null;
            var build = string.IsNullOrWhiteSpace(liveBuild) ? SteamInstall.BuildIdFor(game.GameRoot, game.SteamAppId) : liveBuild.Trim();
            if (build is null) return null;

            var held = DirectInject.ListDisabled(DirectInjectListing.Holding(game)).Select(h => h.Name).ToHashSet(StringComparer.Ordinal);
            List<(ReplacedStore.ReplacedEntry Entry, string BatchDir)>? records = null;
            foreach (var mod in DirectInjectListing.Enabled(folder))
            {
                // A held copy under the same name would make the turn-off refuse; no offer it can't keep.
                if (held.Contains(mod.Name)) continue;
                foreach (var entry in mod.Entries.Where(BaseGameFiles.IsDirectInjectGameFileName))
                {
                    var live = Path.Combine(folder, entry);
                    if (!File.Exists(live) || DirectInject.StashedOriginal(folder, entry) is not { } original) continue;

                    records ??= ReplacedStore.ReadAllWithBatch(DirectInject.ReplacedRoot(folder)).ToList();
                    var mine = records.Where(r => Norm(r.Entry.RelPath) == Norm(entry)).Select(r => r.Entry).ToList();
                    // The last time 626 placed this file, and the build it was placed under. No build recorded: locked.
                    var last = mine.OrderBy(r => r.TakenUtc).LastOrDefault();
                    if (last?.PlacedBuildId is not { Length: > 0 } placedUnder
                        || !string.Equals(placedUnder, build, StringComparison.OrdinalIgnoreCase)) continue;

                    var sha = FileTally.Sha256(live);
                    // The original itself (Steam's verify), or a file 626 placed: not an edit, and the toggle already
                    // handles a 626 file.
                    if (string.Equals(sha, FileTally.Sha256(original), StringComparison.OrdinalIgnoreCase)) continue;
                    if (mine.Any(r => string.Equals(r.PlacedSha256, sha, StringComparison.OrdinalIgnoreCase))) continue;

                    var name = Path.GetFileName(entry);
                    return new EditedGameFileOffer(entry, mod.Name,
                        $"{name} isn't the game's original or the copy 626 put there, so it may be an edited copy (a param "
                        + $"editor such as Smithbox changes it in place). 626 still has the game's original. Putting it back "
                        + $"keeps your copy: turn {name} on again to bring it back.",
                        "Put the game's original back");
                }
            }
            return null;
        }
        catch { return null; }
    }

    /// <summary>The EDITED chip's action: re-checks the offer, then turns the owning row off through
    /// <see cref="DirectInject.Disable"/> (edited copy to holding, stashed original swapped in). Throws when the offer no
    /// longer holds, before anything moves.</summary>
    public static EditedGameFileOffer PutOriginalBack(GameEntry game)
    {
        var offer = Offer(game)
            ?? throw new InvalidOperationException("The file changed since 626 offered to put the original back, so 626 left it where it is. Nothing was moved.");
        var folder = DirectInjectListing.PlayFolder(game.GameRoot)!;
        var mod = DirectInjectListing.Enabled(folder).First(m => m.Name == offer.ModName);
        DirectInject.Disable(folder, DirectInjectListing.Holding(game), mod);
        return offer;
    }

    private static string Norm(string? p) => (p ?? "").Replace('\\', '/').Trim('/').ToLowerInvariant();
}
