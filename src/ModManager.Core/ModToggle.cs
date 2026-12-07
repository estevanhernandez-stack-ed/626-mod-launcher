using ModManager.Core.LooseMods;

namespace ModManager.Core;

/// <summary>
/// The one write path for turning a single mod on or off, shared by the app's row toggle and the
/// agent-access MCP's <c>set_mod_enabled</c>.
///
/// <para><b>Why this exists.</b> Reading was already shared — <see cref="ModListing.Resolve"/> is one
/// path so the app and the MCP cannot disagree about what is installed. Writing was not. The app's
/// view-model picked a lane per game; the MCP tool sent every mod through the scanner's folder move. On
/// a direct-inject game that enable looked for a holding record in the scanner's holding folder, found
/// none, returned an outcome nobody read, and the tool reported success. On 2026-09-14 four Elden Ring
/// mods stayed off while an agent said it had turned them on. A lane chosen in two places is a lane
/// that will one day be chosen differently.</para>
///
/// <para><b>Order matters and mirrors the listing.</b> Proxy-loader and library rows are appended by
/// <see cref="ModListing.Resolve"/> whatever lane listed the game, so they are claimed first; then the
/// game's <see cref="ModListing.MechanismFor"/> decides, the same dispatch that listed the row.</para>
///
/// <para>Gates are not in here. The ban-risk acknowledgment, the loader-disable warning and the
/// managed-folder opt-in belong to each caller, which decides how to ask.</para>
/// </summary>
public static class ModToggle
{
    public static async Task SetEnabledAsync(GameContext ctx, Mod mod, bool enabled)
        => await DispatchAsync(ctx, mod, enabled, scope: null);

    /// <summary>
    /// The same dispatch for a caller that holds only a row's name and location, such as the vanilla stash.
    /// The row is looked up in <see cref="ModListing.Resolve"/>, the listing every lane shares, so a direct-inject,
    /// loose-root or appended row reaches its own lane. Calling Scanner directly by name would silently do
    /// nothing for those. A row already in the requested state, the game's own files, and an unknown name
    /// being turned off are skipped quietly, as a bulk change skips them. True when the change was sent to a lane;
    /// false when it was skipped, so a caller recording what moved (the vanilla stash) leaves it out.
    /// </summary>
    public static async Task<bool> SetEnabledByNameAsync(GameContext ctx, string name, string location, bool enabled)
    {
        var rows = ModListing.Resolve(ctx.Game);
        var mod = rows.FirstOrDefault(m => m.Name == name && m.Location == location)
                  ?? rows.FirstOrDefault(m => m.Name == name);
        if (mod is null)
        {
            if (!enabled) return false;
            mod = new Mod { Name = name, Base = name, Location = location };
        }
        if (mod.Enabled == enabled) return false;
        if (!enabled && mod.IsBase) return false;
        await DispatchAsync(ctx, mod, enabled, scope: null);
        return true;
    }

    /// <summary>
    /// <see cref="SetEnabledAsync(GameContext, Mod, bool)"/> for one change of a bulk operation (a profile
    /// load): the same dispatch, handing the scanner's lane the operation's <see cref="Scanner.BulkScope"/> so
    /// it reads the mod list and the extra-tree selection once per operation instead of once per change.
    /// Internal so the public signature the MCP calls stays as it is; still the one lane chooser.
    /// </summary>
    internal static async Task SetEnabledAsync(GameContext ctx, Mod mod, bool enabled, Scanner.BulkScope scope)
        => await DispatchAsync(ctx, mod, enabled, scope);

    /// <summary>
    /// The bulk overload, handing back the scanner's <see cref="Scanner.EnableOutcome"/> when the change went
    /// through the scanner's lane (null on every other lane and for a turn-off). For a bulk caller that
    /// reconciles once at the end (<see cref="NotApplied"/>) and only wants the lane's reason for a skip:
    /// unlike <see cref="SetEnabledWithOutcomeAsync"/> it pays no listing per change. Same dispatch.
    /// </summary>
    internal static Task<Scanner.EnableOutcome?> SetEnabledInScopeAsync(GameContext ctx, Mod mod, bool enabled, Scanner.BulkScope scope)
        => DispatchAsync(ctx, mod, enabled, scope);

    /// <summary>
    /// <see cref="SetEnabledAsync"/>, reporting whether the change took and, when it can say, why not. A
    /// turn-on skipped without throwing (the target folder is now another tool's, the holding record is
    /// unreadable) used to leave the row silent; this is what lets it say so.
    ///
    /// <para>Same dispatch, no second lane chooser: both methods run <see cref="DispatchAsync"/>. On the
    /// scanner's lane a turn-on carries <see cref="Scanner.EnableOutcome"/>, so <c>Applied</c> and
    /// <c>Reason</c> come from it, including the leftover warning on an applied turn-on. Every other lane and
    /// every turn-off reports <c>Applied</c> from <see cref="IsApplied"/>, with no reason.</para>
    ///
    /// <para><see cref="SetEnabledAsync"/> shares the dispatch rather than calling this and discarding the
    /// result: <see cref="IsApplied"/> is a full listing, and a profile load toggles every mod through
    /// <see cref="SetEnabledAsync"/>, so paying it there would make a loadout one listing per mod.</para>
    /// </summary>
    public static async Task<ToggleOutcome> SetEnabledWithOutcomeAsync(GameContext ctx, Mod mod, bool enabled)
    {
        var outcome = await DispatchAsync(ctx, mod, enabled, scope: null);
        if (outcome is not null) return new ToggleOutcome(outcome.Enabled, outcome.Reason);
        return new ToggleOutcome(IsApplied(ctx.Game, mod.Name, enabled), null);
    }

    // The one lane chooser. Returns the scanner's enable outcome when the change went through it, else null.
    // A bulk operation's scope rides through to the scanner's lane only; the other lanes never read it.
    private static async Task<Scanner.EnableOutcome?> DispatchAsync(GameContext ctx, Mod mod, bool enabled, Scanner.BulkScope? scope)
    {
        var game = ctx.Game;

        // A game with nowhere for mods to live has no lane to route to. Refuse in words, before any
        // lane could index an empty location list.
        if (ModListing.HasNoModLane(ctx))
            throw new InvalidOperationException(ModListEmptyState.NoModLane);

        // The game's own files are never turned off, whatever lane would carry the row. One explicit toggle
        // (no scope) is refused in words; one change of a bulk operation (a profile load, Safe Clear) is skipped
        // silently, like a row another tool owns. Turning one back ON is always allowed. The scanner's lane
        // checks again on the row it lists fresh, so a stale row without the flag is caught there too.
        if (!enabled && mod.IsBase)
        {
            if (scope is null)
                throw new BaseGameFileException(Scanner.BaseFileNameFor(mod, ctx), remove: false);
            return null;
        }

        // Appended by ModListing on any lane, so it must be claimed before the lane dispatch below
        // routes a DLL step-aside through a mod mover that knows nothing about it.
        if (mod.Location == ProxyLoaderRows.LocationTag)
        {
            SetProxyLoaderEnabled(game, mod.Name, enabled);
            return null;
        }

        // Also appended by ModListing, so BuildModList cannot resolve it by name and an ordinary move
        // would silently do nothing. The row itself goes over.
        if (mod.Class == "library")
        {
            await Scanner.SetAppendedRowEnabledAsync(mod, enabled, ctx, scope);
            return null;
        }

        switch (ModListing.MechanismFor(game, ctx))
        {
            case ListingMechanism.ModEngine2:
                ModEngine2Writer.SetEnabled(game, mod.Name, enabled);
                return null;
            case ListingMechanism.DirectInject:
                SetDirectInjectEnabled(game, mod.Name, enabled);
                return null;
            case ListingMechanism.LooseRoot:
                SetLooseRootEnabled(game, mod.Name, enabled);
                return null;
            default:
                return await Scanner.SetLoaderModEnabledWithOutcomeAsync(mod.Name, enabled, ctx, scope);
        }
    }

    /// <summary>The names in <paramref name="wanted"/> the listing does NOT show in the requested state,
    /// read with ONE listing however many there are (a loadout can be a hundred changes, and each listing
    /// walks every mod root). Empty means everything took.</summary>
    public static IReadOnlyList<string> NotApplied(GameEntry game, IEnumerable<(string Name, bool Enabled)> wanted)
    {
        var now = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in ModListing.Resolve(game)) now.TryAdd(m.Name, m.Enabled);
        return wanted.Where(w => !now.TryGetValue(w.Name, out var on) || on != w.Enabled)
            .Select(w => w.Name).ToList();
    }

    /// <summary>True when the listing now shows <paramref name="modName"/> in the requested state. A
    /// name the listing does not have is not applied. Callers that report an outcome to someone else —
    /// the MCP tool — check this after writing instead of assuming the write took.</summary>
    public static bool IsApplied(GameEntry game, string modName, bool enabled)
        => ModListing.Resolve(game).FirstOrDefault(m =>
               string.Equals(m.Name, modName, StringComparison.OrdinalIgnoreCase)) is { } row
           && row.Enabled == enabled;

    /// <summary>Direct-inject (FromSoft, no Mod Engine 2): a reversible move of the mod's own entries in
    /// the play folder to and from <see cref="DirectInjectListing.Holding"/>. Enabling an unknown or
    /// unrestorable name and disabling an unknown name are safe no-ops.</summary>
    public static void SetDirectInjectEnabled(GameEntry game, string modName, bool enabled)
    {
        var folder = DirectInjectListing.PlayFolder(game.GameRoot);
        if (folder is null) return;
        var holding = DirectInjectListing.Holding(game);
        if (enabled)
        {
            var filed = ClearLiveGameFileOrRefuse(game, folder, holding, modName);
            try { DirectInject.Enable(folder, holding, modName); }
            catch
            {
                // The verified copies go back, so a failed turn-on leaves the game able to start.
                foreach (var (batch, entry) in filed)
                    try { DirectInject.UnfileOriginal(folder, batch, entry); } catch { /* it stays in its batch, where Restore finds it */ }
                throw;
            }
            return;
        }

        var mod = DirectInjectListing.Enabled(folder).FirstOrDefault(m => m.Name == modName);
        if (mod is null) return;
        // Backstop for a caller that did not go through the row's IsBase mark (the app's Disable all walks names):
        // a file the game ships and 626 did not place is never moved. Skipped silently, like any bulk skip; the
        // single explicit toggle was already refused in words by DispatchAsync.
        if (BaseGameFiles.IsDirectInjectGameRow(mod.Entries, DirectInjectListing.PlacedBy626(game, folder))) return;
        DirectInject.Disable(folder, holding, mod);
    }

    // A held copy coming back over a live file the game ships (a fresh regulation.bin from Steam's verify). When that file
    // is byte-identical to an original 626 already keeps, it is filed into a batch beside the game, as an install's replace
    // would be, and the mod comes back: nothing is lost and a later turn-off swaps an original in. Otherwise (a patched file,
    // or no kept original) DirectInject.Enable's own advice, turn the live copy off or remove it, is impossible for the
    // game's file, so say what is true instead and move nothing. Returns what was filed, for the caller to undo.
    private static List<(string Batch, string Entry)> ClearLiveGameFileOrRefuse(GameEntry game, string folder, string holding, string modName)
    {
        var filed = new List<(string Batch, string Entry)>();
        var held = DirectInject.ListDisabled(holding).FirstOrDefault(m => m.Name == modName);
        if (held is null) return filed;
        var placed = DirectInjectListing.PlacedBy626(game, folder);
        // A game file this mod's own turn-off swapped back in is expected there: turning on returns it to its batch.
        var swappedIn = DirectInject.RestoredEntries(holding, modName, folder);
        var live = held.Entries.Where(e => !swappedIn.Contains(e.Replace('\\', '/').Trim('/').ToLowerInvariant())
                                           && BaseGameFiles.IsDirectInjectGameFile(e, placed)
                                           && (File.Exists(Path.Combine(folder, e)) || Directory.Exists(Path.Combine(folder, e))))
            .ToList();
        var heldDir = Path.Combine(holding, EnginePresets.Slugify(held.Name));
        foreach (var e in live)
        {
            string? batch = null;
            try { batch = DirectInject.FileAwayIdenticalOriginal(folder, e, Path.Combine(heldDir, e)); }
            catch { /* could not be filed: refused below, like a file that matches nothing */ }
            if (batch is not null) { filed.Add((batch, e)); continue; }

            foreach (var (b, f) in filed)
                try { DirectInject.UnfileOriginal(folder, b, f); } catch { /* it stays in its batch, where Restore finds it */ }
            throw new HeldCopyCollisionException(
                $"Couldn't turn \"{held.Name}\" back on: {e} in the game folder is the game's own file, so 626 won't move it or "
                + $"swap the held copy in over it. The held copy stays in {heldDir}; "
                + "remove it by hand if you don't want it. Nothing was moved.");
        }
        return filed;
    }

    /// <summary>A bulk direct-inject change that isn't from a tracked refusal: the name and why.</summary>
    public sealed record BulkRefusal(string Name, string Error);

    /// <summary>
    /// Enable all / Disable all on a direct-inject game: each row through <see cref="SetDirectInjectEnabled"/>, one at a
    /// time, so one refusal doesn't stop the rest. The game's own files are skipped on a turn-off (not a refusal);
    /// anything that throws is returned by name with its message for the status line. Turning one ON is always tried.
    /// </summary>
    public static IReadOnlyList<BulkRefusal> SetDirectInjectAll(GameEntry game, IEnumerable<Mod> rows, bool on)
    {
        var refused = new List<BulkRefusal>();
        foreach (var m in rows.Where(m => m.Enabled != on && !(m.IsBase && !on)).ToList())
        {
            try { SetDirectInjectEnabled(game, m.Name, on); }
            catch (Exception e) { refused.Add(new BulkRefusal(m.Name, ErrorRemedy.Describe(e))); }
        }
        return refused;
    }

    /// <summary>Loose-root (decima): the same reversible move, in the game root, with
    /// <see cref="LooseRootListing.Holding"/> as the holding root.</summary>
    public static void SetLooseRootEnabled(GameEntry game, string modName, bool enabled)
    {
        var folder = LooseRootListing.PlayFolder(game.GameRoot);
        if (folder is null) return;
        var holding = LooseRootListing.Holding(game);
        if (enabled) { DirectInject.Enable(folder, holding, modName); return; }

        var mod = LooseRootListing.Enabled(folder).FirstOrDefault(m => m.Name == modName);
        if (mod is not null) DirectInject.Disable(folder, holding, mod);
    }

    /// <summary>A process-load proxy DLL at the top of the play folder: stepped aside into, and restored
    /// from, the vanilla-proxy holding folder.</summary>
    public static void SetProxyLoaderEnabled(GameEntry game, string proxyDll, bool enabled)
    {
        var folder = DirectInjectListing.PlayFolder(game.GameRoot);
        if (folder is null) return;
        var holding = DirectInject.VanillaProxyHolding(folder);
        if (enabled) DirectInject.EnableSingleFile(folder, holding, proxyDll);
        else DirectInject.DisableSingleFile(folder, holding, proxyDll);
    }
}

/// <summary>What <see cref="ModToggle.SetEnabledWithOutcomeAsync"/> reports. <c>Applied</c>: the mod is now in
/// the requested state. <c>Reason</c>: why a skipped change was skipped, as a lowercase clause ("target folder
/// now owned by another tool"); on an applied turn-on, a warning (files left in <c>disabled-trees</c>). Null
/// when there is nothing to say or the lane can't say it.</summary>
public sealed record ToggleOutcome(bool Applied, string? Reason);
