using ModManager.Core.Text;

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
    public static string ActionText => CoreText.Get("GameFile_PutOriginalBack");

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
                    var missing = CoreText.Format("MissingGameFile_Missing", name);
                    if (original is not null && !older)
                        return new MissingGameFileOffer(entry, held.Name,
                            CoreText.Sentences(missing, CoreText.Format("MissingGameFile_PutBack", held.Name, held.Name)),
                            ActionText);
                    // No usable copy can also follow a current turn-off whose stash was gone, so no build is blamed here.
                    fallback ??= new MissingGameFileOffer(entry, held.Name,
                        CoreText.Sentences(missing, original is not null
                            ? CoreText.Format("MissingGameFile_OlderCopy", held.Name)
                            : CoreText.Format("MissingGameFile_NoCopy", held.Name)),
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
        if (offer is null) throw new CoreInvalidOperationException("MissingGameFile_BackAlready", []);
        if (offer.ActionLabel is null) throw new CoreInvalidOperationException("MissingGameFile_NoOriginalToPutBack", []);
        DirectInject.PutBackMissingOriginal(DirectInjectListing.PlayFolder(game.GameRoot)!, DirectInjectListing.Holding(game),
            offer.ModName, offer.Entry);
        return offer;
    }
}
