namespace ModManager.Core;

/// <summary>What the MISSING chip says and does. <paramref name="ActionLabel"/> is null when 626 has no original it can put
/// back (none kept, or only an older build's): the sentence then points at Steam's verify.</summary>
/// <param name="Entry">The play-folder entry (<c>regulation.bin</c>).</param>
/// <param name="ModName">The held direct-inject mod that owns it.</param>
public sealed record MissingGameFileOffer(string Entry, string ModName, string Detail, string? ActionLabel);

/// <summary>
/// A game file missing from the game folder because a build before #418 turned the mod that replaced it off without
/// putting the original back (Elden Ring's regulation.bin): the game can't start. The original usually still sits in
/// <c>_626\replaced\</c>. The way back is <see cref="DirectInject.PutBackMissingOriginal"/>, only on the user's click. Read
/// only otherwise, and never throws from <see cref="Offer"/>.
/// </summary>
public static class MissingGameFile
{
    public const string ActionText = "Put the game's original back";

    /// <summary>The offer for <paramref name="game"/>, or null when no game file a held mod owns is missing.</summary>
    public static MissingGameFileOffer? Offer(GameEntry game)
    {
        try
        {
            if (!DirectInjectListing.Applies(game)) return null;
            var folder = DirectInjectListing.PlayFolder(game.GameRoot);
            if (folder is null) return null;
            MissingGameFileOffer? fallback = null;   // one 626 can't act on; a usable one under another mod wins over it
            foreach (var held in DirectInject.ListDisabled(DirectInjectListing.Holding(game)))
            {
                foreach (var entry in held.Entries.Where(BaseGameFiles.IsDirectInjectGameFileName))
                {
                    var slot = Path.Combine(folder, entry);
                    if (File.Exists(slot) || Directory.Exists(slot)) continue;
                    var name = Path.GetFileName(entry);
                    var (original, older) = DirectInject.KeptOriginal(folder, entry);
                    var missing = $"{name} is missing from the game folder, so the game can't start. ";
                    if (original is not null && !older)
                        return new MissingGameFileOffer(entry, held.Name, missing
                            + $"An earlier version of 626 turned \"{held.Name}\" off without putting the game's own copy back. "
                            + $"626 still has it. Putting it back leaves \"{held.Name}\" off; turning it on later works as usual.",
                            ActionText);
                    // No usable copy can also follow a current turn-off whose stash was gone, so no build is blamed here.
                    fallback ??= new MissingGameFileOffer(entry, held.Name, missing
                        + (original is not null
                            ? $"\"{held.Name}\" is turned off, and the copy 626 kept is from an older version of the game, which "
                              + "won't start with this one. Verify the game's files in Steam to get the current one."
                            : $"\"{held.Name}\" is turned off, and 626 didn't keep a copy of the game's own. Verify the game's "
                              + "files in Steam to get it back."),
                        null);
                }
            }
            return fallback;
        }
        catch { return null; }
    }

    /// <summary>The MISSING chip's action: re-checks the offer, then puts the original back. Throws, moving nothing, when
    /// there is no original to put back or the slot was filled since.</summary>
    public static MissingGameFileOffer PutOriginalBack(GameEntry game)
    {
        var offer = Offer(game);
        if (offer?.ActionLabel is null)
            throw new InvalidOperationException(offer is null
                ? "The game's file is back already, so 626 left it as it is. Nothing was moved."
                : "626 doesn't have an original it can put back for the game version installed now. Nothing was moved. "
                  + "Verify the game's files in Steam to get it back.");
        DirectInject.PutBackMissingOriginal(DirectInjectListing.PlayFolder(game.GameRoot)!, DirectInjectListing.Holding(game),
            offer.ModName, offer.Entry);
        return offer;
    }
}
