using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>
/// What a mod's row says about its files in the game's other mod folders (B4 stage two, "toggle"). Pure
/// text from the toggle's own selection (<see cref="ExtraTreeRows"/>), so the wording lives in Core under
/// test and the App only binds it.
///
/// <para>Inputs: <c>moving</c>, the trees whose entries turn off and on with the mod; <c>heldBack</c>, the
/// trees where an entry with its name stays put, each with the rule that kept it, worded per rule so the
/// row always gives the true reason; <c>heldWhileOff</c>, the trees held in <c>disabled-trees/&lt;Mod&gt;</c>
/// while the mod is off; <c>stillOn</c>, for an off mod, the trees whose entries are still live (turned
/// off before stage two, say); and <c>heldUnknown</c>, the holding folder when files are held there under
/// no declared tree (<c>Readable</c>), or when 626 couldn't read it (not <c>Readable</c>: then the row never
/// says files are there). A tree can be both moving and held back (one entry moves, another
/// is kept); the line lists it once and the tooltip says SOME of its files stay.</para>
/// </summary>
public sealed record ModTreesText(string Line, string Tooltip)
{
    /// <summary>True when <see cref="Line"/> already ends as a sentence (it carries its own stop), so a sentence can follow it.</summary>
    public bool LineIsSentence { get; init; }

    public static readonly ModTreesText None = new("", "");

    public bool Visible => Line.Length > 0;

    public static string MovingTooltip => CoreText.Get("ModTrees_MovingTip");
    public static string OffTooltip => CoreText.Get("ModTrees_OffTip");
    public static string RowNotMovedTooltip => CoreText.Get("ModTrees_RowNotMovedTip");
    public static string StillOnTooltip => CoreText.Get("ModTrees_StillOnTip");
    public static string UnknownHeldTooltip => CoreText.Get("ModTrees_UnknownHeldTip");
    public static string UnreadableHeldTooltip => CoreText.Get("ModTrees_UnreadableHeldTip");

    public static ModTreesText For(
        IEnumerable<string> moving, IEnumerable<HeldTree> heldBack, IEnumerable<string> heldWhileOff,
        IEnumerable<string>? stillOn = null, TreeLeftover? heldUnknown = null)
    {
        var move = Distinct(moving);
        var back = DistinctHeld(heldBack);
        var off = Distinct(heldWhileOff);
        var still = Distinct(stillOn);
        var backSentences = HeldSentences(back, move);

        // Off: what is held, and what did not move, in one line.
        var heldPart = off.Count > 0 ? CoreText.Format("ModTrees_AlsoOff", CoreText.List(off, ListKind.Plain))
            : heldUnknown is { Readable: true } ? CoreText.Format("ModTrees_HeldIn", heldUnknown.Path)
            : heldUnknown is { Readable: false } ? CoreText.Format("ModTrees_CouldntRead", heldUnknown.Path)
            : null;
        if (heldPart is not null || still.Count > 0)
        {
            var stillLine = still.Count > 0 ? CoreText.Format("ModTrees_StillOnLine", CoreText.List(still, ListKind.Plain)) : null;
            // "Also turned off in x" has no stop of its own, so with the still-on sentence it gets a whole-sentence key.
            var line = heldPart is null ? stillLine!
                : stillLine is null ? heldPart
                : off.Count > 0 ? CoreText.Format("ModTrees_ClauseThenSentence", heldPart, stillLine)
                : CoreText.Sentences(heldPart, stillLine);

            var heldTip = off.Count > 0 ? OffTooltip
                : heldUnknown is { Readable: true } ? UnknownHeldTooltip
                : heldUnknown is { Readable: false } ? UnreadableHeldTooltip
                : null;
            var stillTip = still.Count == 0 ? null
                : heldPart is null ? StillOnTooltip
                : CoreText.Format("ModTrees_StillOnDetail", CoreText.List(still, ListKind.Plain));
            return new ModTreesText(line, Join(new[] { heldTip, stillTip }.Concat(backSentences))) { LineIsSentence = stillLine is not null || off.Count == 0 };
        }

        var trees = Distinct(move.Concat(back.Select(h => h.Tree)));
        if (trees.Count == 0) return None;
        var tooltip = back.Any(h => h.Reason == HeldReason.RowNotMoved) && move.Count == 0
            ? RowNotMovedTooltip
            : Join(new[] { move.Count > 0 ? MovingTooltip : null }.Concat(backSentences));
        return new ModTreesText(CoreText.Format("ModTrees_AlsoHas", CoreText.List(trees, ListKind.Plain)), tooltip);
    }

    /// <summary>This text with <c>Some files are held in &lt;path&gt;.</c> after the line, for a live row whose
    /// <c>disabled-trees/&lt;Mod&gt;</c> folder still holds files. The tooltip gains the unknown-held sentence, so
    /// a row that said nothing before still explains itself.</summary>
    public ModTreesText WithHeldLeftover(string path)
    {
        var held = CoreText.Format("ModTrees_HeldIn", path);
        var line = Line.Length == 0 ? held
            : LineIsSentence ? CoreText.Sentences(Line, held)
            : CoreText.Format("ModTrees_ClauseThenSentence", Line, held);
        return new ModTreesText(line, Join(new[] { Tooltip, UnknownHeldTooltip })) { LineIsSentence = true };
    }

    /// <summary>The status line after a turn-on that may have left files in <c>disabled-trees/&lt;Mod&gt;</c>.
    /// The mod is on; the user is told where the rest is, or that 626 couldn't look.</summary>
    public static string LeftoverStatus(string modName, TreeLeftover leftover)
        => leftover.Readable
            ? CoreText.Format("ModTrees_LeftoverHeld", modName, leftover.Path)
            : CoreText.Format("ModTrees_LeftoverUnreadable", modName, leftover.Path);

    // One sentence per reason, in a fixed order. "Some files in" when any named tree also has an entry
    // that moves. RowNotMoved is the whole tooltip on its own, never a sentence here.
    private static IEnumerable<string> HeldSentences(IReadOnlyList<HeldTree> back, IReadOnlyList<string> move)
    {
        var cantTell = back.Where(h => h.Reason is HeldReason.Contested or HeldReason.Protected)
            .Select(h => h.Tree).ToList();
        if (cantTell.Count > 0)
            yield return AlsoMoves(cantTell, move)
                ? CoreText.Format("ModTrees_CantTellSome", CoreText.List(cantTell, ListKind.Plain))
                : CoreText.Format("ModTrees_CantTellAll", CoreText.List(cantTell, ListKind.Plain));

        var owned = back.Where(h => h.Reason == HeldReason.OwnedTree).Select(h => h.Tree).ToList();
        if (owned.Count > 0)
            yield return AlsoMoves(owned, move)
                ? CoreText.Plural("ModTrees_OwnedSome", owned.Count, CoreText.List(owned, ListKind.Plain))
                : CoreText.Plural("ModTrees_OwnedAll", owned.Count, CoreText.List(owned, ListKind.Plain));
    }

    private static bool AlsoMoves(IReadOnlyList<string> trees, IReadOnlyList<string> move)
        => trees.Any(t => move.Contains(t, StringComparer.OrdinalIgnoreCase));

    private static string Join(IEnumerable<string?> parts)
        => CoreText.Sentences([.. parts.Select(s => s ?? "")]);

    private static List<string> Distinct(IEnumerable<string>? trees)
    {
        var result = new List<string>();
        foreach (var t in trees ?? Enumerable.Empty<string>())
            if (!string.IsNullOrWhiteSpace(t) && !result.Contains(t, StringComparer.OrdinalIgnoreCase))
                result.Add(t);
        return result;
    }

    private static List<HeldTree> DistinctHeld(IEnumerable<HeldTree>? held)
    {
        var result = new List<HeldTree>();
        foreach (var h in held ?? Enumerable.Empty<HeldTree>())
            if (!string.IsNullOrWhiteSpace(h.Tree)
                && !result.Any(r => string.Equals(r.Tree, h.Tree, StringComparison.OrdinalIgnoreCase)))
                result.Add(h);
        return result;
    }
}

/// <summary>What <see cref="Scanner.ExtraTreeLeftover"/> found after a turn-on: the mod's holding folder,
/// and whether 626 could read it. <c>Readable == false</c> means it could not look, NOT that files are
/// there.</summary>
public sealed record TreeLeftover(string Path, bool Readable);
