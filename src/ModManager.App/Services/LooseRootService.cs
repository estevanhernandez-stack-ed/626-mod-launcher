using ModManager.Core;
using ModManager.Core.LooseMods;

namespace ModManager.App.Services;

/// <summary>
/// App-layer bridge for loose-root (decima) mods — loose files in the GAME ROOT recognized by the
/// DirectInject signature catalog + the by-nature detector (<see cref="LooseModScan"/>). The toggle
/// is not a new mechanism: it reuses the proven <see cref="DirectInject.Disable"/> /
/// <see cref="DirectInject.Enable"/> reversible move with <see cref="LooseRootListing.Holding"/>
/// (&lt;dataDir&gt;/loose-disabled) as the holding root — byte-for-byte restore, no-clobber, never a
/// delete. Structural twin of <see cref="DirectInjectService.SetEnabled"/>; the listing itself stays
/// in Core (<see cref="LooseRootListing"/>, dispatched by <c>ModListing.Resolve</c>). Stateless, so
/// static — no DI registration needed.
///
/// <para>One difference from the direct-inject lane: this lane writes no replaced store beside the game. A loose-root
/// intake backs replaced files up under <c>&lt;dataDir&gt;/replaced</c> (<c>Scanner.ExecuteIntake</c>), while the
/// original-swap inside <see cref="DirectInject.Disable"/> reads only <c>&lt;game root&gt;/_626/replaced</c>. That is
/// safe only because the swap fires for a file the game itself ships (<c>BaseGameFiles.IsDirectInjectGameFileName</c>,
/// Elden Ring's regulation.bin today) and no loose-root game ships one. Add such a name for a loose-root game and the
/// swap would find no original, and a turn-off would leave the game without the file.</para>
/// </summary>
public static class LooseRootService
{
    /// <summary>True for loose-root games (mods drop as loose files into the game root). Delegates
    /// to the ONE predicate (<see cref="LooseRootListing.Applies(GameContext)"/>, form-derived) so
    /// the App lane and <c>ModListing.Resolve</c> can never route the same game differently.</summary>
    public static bool Applies(GameEntry game) => LooseRootListing.Applies(game);

    /// <summary>Overload for callers already holding the resolved context (the VM's game context).</summary>
    public static bool Applies(GameContext ctx) => LooseRootListing.Applies(ctx);

    /// <summary>Toggle one loose-root mod by name — a reversible move to/from the holding root.
    /// Enabling an unrestorable holding entry (corrupt/missing sidecar) is a safe no-op inside
    /// <see cref="DirectInject.Enable"/>; disabling an unknown name is a safe no-op here.</summary>
    public static void SetEnabled(GameEntry game, string modName, bool enabled)
        => ModToggle.SetLooseRootEnabled(game, modName, enabled);
}
