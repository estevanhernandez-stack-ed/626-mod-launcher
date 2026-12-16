using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>How a game's load order is applied, if at all.</summary>
public enum LoadOrderMechanism
{
    /// <summary>Filename prefixes (<c>0010__Name.pak</c>): the loader reads its folder alphabetically.</summary>
    PrefixRename,
    /// <summary>The mod loader's own config lists the mods in order (Mod Engine 2).</summary>
    Config,
    /// <summary>The game's own Plugins.txt (Skyrim SE, Fallout 4, Starfield).</summary>
    PluginsTxt,
    /// <summary>626 has no safe way to apply an order here. <see cref="LoadOrderSupport.Reason"/> says why.</summary>
    NotSupported,
}

/// <summary>
/// The one answer to "can 626 arrange this game's load order, and how". The App asks it before entering
/// load-order mode and <c>Scanner.ApplyLoadOrder</c> asks it again before renaming anything, so a caller
/// that skips the first check still cannot rename a Bethesda plugin.
///
/// <para><b>Why Bethesda is refused.</b> Prefix-renaming works where the loader reads a folder in
/// alphabetical order and nothing else names the files (Unreal paks). A Creation Engine game names its
/// plugins in Plugins.txt, and every plugin names its masters by filename inside the file itself, so
/// <c>0010__MyMod.esp</c> is simply a missing <c>MyMod.esp</c> — the mod stops loading and anything that
/// depends on it fails with it. The same holds for any game whose mods are <c>.esp</c>/<c>.esm</c>/<c>.esl</c>
/// plugins (a Morrowind added as a custom game), so the rule keys on the plugin extensions as well as the
/// engine id.</para>
/// </summary>
public sealed record LoadOrderSupport(LoadOrderMechanism Mechanism, string? Reason)
{
    public static string BethesdaReason => CoreText.Get("LoadOrder_BethesdaReason");

    public static string IndependentReason => CoreText.Get("LoadOrder_IndependentReason");

    // Plugins, plus the archives that load only because their name matches a plugin's (bsa/ba2) and
    // OpenMW's content files. No other engine uses any of these extensions.
    private static readonly HashSet<string> PluginGameExts = new(StringComparer.OrdinalIgnoreCase) { "esp", "esm", "esl", "bsa", "ba2", "omwaddon" };

    private static readonly HashSet<string> PluginExts = new(StringComparer.OrdinalIgnoreCase) { "esp", "esm", "esl" };

    /// <summary>True when <paramref name="fileName"/> is a Creation Engine plugin (esp/esm/esl).</summary>
    public static bool IsPluginFile(string fileName) => PluginExts.Contains(Path.GetExtension(fileName).TrimStart('.'));

    public bool Supported => Mechanism != LoadOrderMechanism.NotSupported;

    /// <summary>True when the game's mods are Creation Engine plugins, whose names other files refer to.</summary>
    public static bool IsPluginGame(string? engine, IEnumerable<string>? declaredExts)
        => string.Equals(engine, "bethesda", StringComparison.OrdinalIgnoreCase)
           || (declaredExts ?? Array.Empty<string>()).Any(PluginGameExts.Contains);

    /// <param name="c">The resolved game.</param>
    /// <param name="configBacked">The App's Mod Engine 2 config owns this game's order.</param>
    /// <param name="loadsIndependently">Direct-inject or loose-root mods: there is no order to arrange.</param>
    public static LoadOrderSupport For(GameContext c, bool configBacked = false, bool loadsIndependently = false)
    {
        if (configBacked) return new(LoadOrderMechanism.Config, null);
        if (loadsIndependently) return new(LoadOrderMechanism.NotSupported, IndependentReason);
        if (IsPluginGame(c.Game.Engine, c.DeclaredExts))
            return Plugins.PluginsTxtSync.InScope(c)
                ? new(LoadOrderMechanism.PluginsTxt, null)
                : new(LoadOrderMechanism.NotSupported, BethesdaReason);
        return new(LoadOrderMechanism.PrefixRename, null);
    }
}

/// <summary>One file 626's load order renamed, and what undoing it would do.</summary>
/// <param name="Location">The mod location's name.</param>
/// <param name="From">The prefixed filename as it is on disk.</param>
/// <param name="To">The original name the prefix is stripped back to.</param>
/// <param name="Dirs">Every folder (primary first, then mirrors) holding <paramref name="From"/>; renamed in lockstep.</param>
/// <param name="Collision">True when <paramref name="To"/> already exists in one of those folders: neither file is touched.</param>
/// <param name="MirrorHeldBy">The tool that owns a mirror holding <paramref name="From"/>, when one does. 626 never
/// renames inside another tool's folder, and renaming the primary alone would leave the two under different names,
/// so every copy is left as it is.</param>
/// <param name="Group">The mod this file belongs to (its mod key). Undo moves a group all or nothing.</param>
/// <param name="Taken">The original name, of any file in the group, that already exists — what blocks the group.</param>
public sealed record LoadOrderUndoItem(string Location, string From, string To, IReadOnlyList<string> Dirs, bool Collision,
    string? MirrorHeldBy = null, string? Group = null, string? Taken = null)
{
    /// <summary>True when undo will leave this file as it is.</summary>
    public bool Blocked => Collision || MirrorHeldBy is not null;

    /// <summary>Why it is left, in the words the status line uses.</summary>
    public string WhyLeft => Collision ? CoreText.Format("LoadOrder_AlreadyExists", Taken ?? To) : MirrorManagedClause(MirrorHeldBy ?? "");

    /// <summary>"a mirror folder is managed by Vortex", or by "another tool" when nothing names the owner (an empty name).</summary>
    internal static string MirrorManagedClause(string tool)
        => tool.Length == 0 ? CoreText.Get("LoadOrder_MirrorManagedAnotherTool") : CoreText.Format("LoadOrder_MirrorManaged", tool);
}

/// <summary>What undoing 626's load order would do, before anything moves.</summary>
public sealed record LoadOrderUndoPlan(IReadOnlyList<LoadOrderUndoItem> Items)
{
    public bool IsEmpty => Items.Count == 0;

    /// <summary>True when there are prefixes and Undo can take none of them off. Undo cannot clear the
    /// chip then, so the chip has to say so and be dismissible rather than nag on every reload.</summary>
    public bool Stuck => Items.Count > 0 && Items.All(i => i.Blocked);

    /// <summary>The line the game-state strip shows.</summary>
    public string Describe(bool pluginGame)
    {
        var n = Items.Count;
        if (Stuck)
            return Items.All(i => i.Collision)
                ? CoreText.Plural("LoadOrder_StuckTaken", n)
                : CoreText.Plural("LoadOrder_StuckMirror", n);
        if (pluginGame)
        {
            // "plugins" only when every one is a plugin: an archive or a sidecar is a file, not a plugin.
            return Items.All(i => LoadOrderSupport.IsPluginFile(i.From))
                ? CoreText.Plural("LoadOrder_PrefixPlugins", n)
                : CoreText.Plural("LoadOrder_PrefixFiles", n);
        }
        // Where the prefix IS the order working as asked, the chip says that, not something that reads like damage.
        return CoreText.Plural("LoadOrder_AppliedByRenaming", n);
    }
}

/// <summary>What an undo did.</summary>
/// <param name="LeftAlone">Planned files undo would not touch: a taken original name, or an owned mirror.</param>
public sealed record LoadOrderUndoResult(
    int Renamed,
    IReadOnlyList<LoadOrderUndoItem> LeftAlone,
    IReadOnlyList<(string File, string Error)> Failures,
    bool LoadOrderCleared)
{
    /// <summary>True when <see cref="Describe"/> says a reason that was composed when the undo ran (a failed rename's
    /// error), so the line cannot be said again in another language (L8a). A left-alone item's reason composes when read.</summary>
    public bool HoldsComposedReasons => Failures.Count > 0;

    /// <summary>The status line: what was renamed, then every file left as it is and why — blocked up
    /// front, or rolled back because a rename failed partway.</summary>
    public string Describe()
    {
        var parts = new List<string>();
        if (Renamed > 0) parts.Add(CoreText.Plural("LoadOrder_PrefixRemoved", Renamed));
        var left = LeftAlone.Select(i => CoreText.Format("LoadOrder_ItemReason", i.From, i.WhyLeft))
            .Concat(Failures.Select(f => CoreText.Format("LoadOrder_ItemReason", f.File, f.Error)))
            .ToList();
        if (left.Count > 0)
            parts.Add(left.Count == 1
                ? CoreText.Format("LoadOrder_LeftThis", CoreText.List(left, ListKind.Plain))
                : CoreText.Format("LoadOrder_LeftThese", CoreText.List(left, ListKind.Plain)));
        if (parts.Count == 0) parts.Add(CoreText.Get("LoadOrder_NoPrefix"));
        return CoreText.Sentences([.. parts]);
    }
}

/// <summary>What applying an order did.</summary>
/// <param name="Support">The rule's answer; when it refused, nothing was touched.</param>
/// <param name="Placed">Mods now in the requested order (renamed, already named for it, or reordered in a UE4SS manifest).</param>
/// <param name="LeftAlone">Mods 626 kept their names for, and why.</param>
/// <param name="Saved">Whether the order was recorded. Never when nothing was placed.</param>
/// <param name="Refusal">The sentence to show when a Plugins.txt reorder was refused; nothing was written.</param>
public sealed record LoadOrderApplyResult(
    LoadOrderSupport Support,
    int Placed,
    IReadOnlyList<(string Mod, string Why)> LeftAlone,
    bool Saved,
    string? Refusal = null)
{
    public LoadOrderMechanism Mechanism => Support.Mechanism;
    public string? Reason => Support.Reason;
    public bool Supported => Support.Supported;

    /// <summary>True when <see cref="Describe"/> says a reason that was composed when the apply ran: the refusal, the
    /// rule's reason, or why a mod was left alone. The line cannot be said again in another language then (L8a).</summary>
    public bool HoldsComposedReasons => Refusal is not null || (!Supported && Reason is not null) || LeftAlone.Count > 0;

    /// <summary>The status line. Says "applied" only when something was.</summary>
    public string Describe()
    {
        if (Refusal is not null) return Refusal;
        if (!Supported) return Reason ?? LoadOrderSupport.IndependentReason;
        var list = CoreText.List(LeftAlone.Select(x => CoreText.Format("LoadOrder_ItemReason", x.Mod, x.Why)), ListKind.Plain);
        if (!Saved) return CoreText.Format("LoadOrder_NotApplied", list);
        if (LeftAlone.Count == 0) return CoreText.Get("LoadOrder_Applied");
        return LeftAlone.Count == 1
            ? CoreText.Format("LoadOrder_AppliedLeftOne", list)
            : CoreText.Format("LoadOrder_AppliedLeftMany", list);
    }
}
