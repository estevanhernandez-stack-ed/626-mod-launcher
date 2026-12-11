using System.Threading;

namespace ModManager.Core.Manifest;

/// <summary>
/// Produces the effective game manifest: the embedded snapshot overlaid with a verified remote
/// manifest (when one has been set). The facades read <see cref="Current"/>. <see cref="SetRemote"/>
/// is called once at startup by the App layer after it loads + verifies a cached remote manifest;
/// until then the remote is null and Current == the embedded manifest, so behavior is unchanged.
/// </summary>
public static class EffectiveManifest
{
    // Reference assignment is atomic; volatile gives cross-thread visibility. SetRemote is a
    // startup-time, single-writer operation in production; reads are lock-free.
    private static volatile GameManifest? _remote;
    private static int _generation;

    /// <summary>Monotonic counter; advances on every <see cref="SetRemote"/>. Consumers cache by it.</summary>
    public static int Generation => Volatile.Read(ref _generation);

    /// <summary>The embedded manifest overlaid with the current remote (if any).</summary>
    public static GameManifest Current => Merge(EmbeddedGameManifest.Current, _remote);

    /// <summary>True once a verified remote feed is in effect. Without it the manifest is the embedded snapshot
    /// alone, so a game's manifestId missing from it says nothing about whether that entry still exists.</summary>
    public static bool HasRemote => _remote is not null;

    /// <summary>Set (or clear, with null) the verified remote manifest. Bumps <see cref="Generation"/>.</summary>
    public static void SetRemote(GameManifest? remote)
    {
        _remote = remote;
        Interlocked.Increment(ref _generation);
    }

    public static GameManifest Merge(GameManifest embedded, GameManifest? remote)
    {
        if (remote is null)
            return embedded;

        var byId = new Dictionary<string, GameManifestEntry>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var g in embedded.Games)
        {
            if (byId.TryAdd(g.Id, g)) order.Add(g.Id);
            else byId[g.Id] = g;
        }
        foreach (var g in remote.Games) // new ids appended in remote order; collisions field-merge (below)
        {
            if (byId.TryAdd(g.Id, g)) order.Add(g.Id);
            else byId[g.Id] = MergeEntry(byId[g.Id], g);
        }

        // A Steam app id names the GAME; an id names an ENTRY. Merging on the id alone let the feed
        // and the snapshot describe one game twice under two ids -- Skyrim Special Edition was
        // skyrim-se in the snapshot and the-elder-scrolls-v-skyrim-special-edition in the feed. The
        // quick-pick then offered it twice under two names, and whichever the user happened to pick
        // decided the id their install carried. Landing on the snapshot's stale alias meant every
        // later feed correction for that game -- ban risk, save layout, nexus domain -- attached to
        // an id they did not have, silently and permanently. So: where the feed names a game the
        // snapshot also names, the feed's id wins, and what only the snapshot knew folds into it.
        //
        // An EA app content id names the game the same way, and a game sold only there has no Steam id
        // to collide on. Left unfolded, a feed rename of an EA game would leave two entries claiming one
        // content id, and every by-store lookup (ban risk, the manifest join, the save facts) takes the
        // first: the snapshot's stale one, never the feed's correction.
        var remoteIdByApp = new Dictionary<string, string>(StringComparer.Ordinal);
        var remoteIdByEa = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var g in remote.Games)
        {
            if (g.Stores.SteamAppId is { Length: > 0 } appId) remoteIdByApp.TryAdd(appId, g.Id);
            if (g.Stores.EaContentId is { Length: > 0 } eaId) remoteIdByEa.TryAdd(eaId, g.Id);
        }

        foreach (var g in embedded.Games)
        {
            string? winner = null;
            if (g.Stores.SteamAppId is { Length: > 0 } app) remoteIdByApp.TryGetValue(app, out winner);
            if (winner is null && g.Stores.EaContentId is { Length: > 0 } ea) remoteIdByEa.TryGetValue(ea, out winner);
            if (winner is null) continue;                                      // the feed never names it
            if (winner == g.Id || !byId.ContainsKey(g.Id)) continue;           // same entry, or already folded

            // Folded, not dropped. MergeEntry keeps the FIRST argument's id, so the remote id is
            // reasserted explicitly -- the whole point is that the feed's id is the surviving one.
            byId[winner] = MergeEntry(byId[g.Id], byId[winner]) with { Id = winner };
            byId.Remove(g.Id);
            order.Remove(g.Id);
        }

        return embedded with
        {
            Games = order.Select(id => byId[id]).ToList(),
            Loaders = MergeLoaders(embedded.Loaders, remote.Loaders),
            // One whole list, not a per-loader merge: the feed publishes the newest release per loader
            // as a set, so a remote that has any rows is the fresher statement. No rows falls back.
            LoaderReleases = remote.LoaderReleases is { Count: > 0 } ? remote.LoaderReleases : embedded.LoaderReleases,
        };
    }

    /// <summary>
    /// A feed loader REPLACES the built-in loader with the same id; a new id is appended; absence from
    /// the feed never removes a built-in loader.
    ///
    /// <para>Replace, not field-merge as game entries do, because a feed loader is always complete: the
    /// remote manifest is validated on its own before it gets here, and
    /// <see cref="ManifestValidator.LoaderProblem"/> rejects an entry missing its identity, exe names or
    /// URL. A partial "just flip banSafe" entry would never arrive, so field-merging would only blur
    /// what the feed actually said. Replacement also lets the feed widen a pinned loader to engine-wide
    /// (a null <c>steamAppId</c>), or withdraw a ban-safety claim with <c>"banSafe": false</c>.</para>
    /// </summary>
    private static IReadOnlyList<LoaderManifestEntry> MergeLoaders(
        IReadOnlyList<LoaderManifestEntry> embedded, IReadOnlyList<LoaderManifestEntry> remote)
    {
        var merged = new List<LoaderManifestEntry>(embedded ?? Array.Empty<LoaderManifestEntry>());
        foreach (var r in remote ?? Array.Empty<LoaderManifestEntry>())
        {
            var i = merged.FindIndex(e => string.Equals(e.Id, r.Id, StringComparison.Ordinal));
            if (i < 0) merged.Add(r);
            else merged[i] = r;
        }
        return merged;
    }

    // Two spellings of one relative mod path: separators, surrounding slashes and case don't matter.
    private static bool SameModPath(string? a, string? b)
    {
        static string N(string? p) => (p ?? "").Replace('\\', '/').Trim('/');
        return a is not null && b is not null && string.Equals(N(a), N(b), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Field-merge a remote entry onto the embedded one they share an id with. The feed UPDATES but
    /// never DOWNGRADES: a remote non-null value wins (so the feed can correct a built-in), but a
    /// remote null can never blank a field the built-in had. Provenance sources union (so functional
    /// facade tags from the curated baseline — e.g. <c>popular-games</c> — survive a feed collision),
    /// and a curated status is never downgraded to auto. Prevents an auto-mined feed entry from
    /// silently wiping a curated built-in out of a facade (the Stardew quick-pick regression).
    /// </summary>
    private static GameManifestEntry MergeEntry(GameManifestEntry embedded, GameManifestEntry remote)
    {
        // Union provenance sources, embedded order first, then any new from remote.
        var sources = new List<string>(embedded.Provenance.Sources);
        foreach (var s in remote.Provenance.Sources)
            if (!sources.Contains(s)) sources.Add(s);

        // Never downgrade trust: if either side is curated, the merged entry is curated.
        var status = embedded.Provenance.Status == "curated" || remote.Provenance.Status == "curated"
            ? "curated"
            : remote.Provenance.Status;

        return embedded with
        {
            Name = Prefer(remote.Name, embedded.Name),
            Engine = remote.Engine ?? embedded.Engine,
            Stores = MergeStores(embedded.Stores, remote.Stores),
            NexusDomain = remote.NexusDomain ?? embedded.NexusDomain,
            CurseforgeGameId = remote.CurseforgeGameId ?? embedded.CurseforgeGameId,
            ModPath = remote.ModPath ?? embedded.ModPath,
            ExtraModTrees = remote.ExtraModTrees ?? embedded.ExtraModTrees,
            // Bound to the path it describes (review r4, I-1; r5, I-A). A flag-only remote can't attach to the
            // snapshot's path. A remote that names a path brings its own flag when it states one (false
            // overrides); when it states none, the snapshot's flag survives only if the remote RESTATES the
            // same path (the live feed restates Cyberpunk's archive/pc/mod without the flag). A corrected
            // path drops an inherited true.
            ModPathModOnly = remote.ModPath is null ? embedded.ModPathModOnly
                : remote.ModPathModOnly ?? (SameModPath(remote.ModPath, embedded.ModPath) ? embedded.ModPathModOnly : null),
            SaveDirHint = remote.SaveDirHint ?? embedded.SaveDirHint,
            FileExtensions = remote.FileExtensions ?? embedded.FileExtensions,
            GroupingRule = remote.GroupingRule ?? embedded.GroupingRule,
            Featured = remote.Featured ?? embedded.Featured,
            BanRisk = BanRiskRules.MaxString(embedded.BanRisk, remote.BanRisk),
            // Added late, and forgotten here when they were - so for the three ids the feed and the
            // snapshot BOTH carry, the remote value was silently dropped. Those three were
            // elden-ring, dark-souls-iii and palworld: a game is in the embedded snapshot BECAUSE it
            // matters, so the bug fell exclusively on the games where a safe route matters most.
            // EveryOptionalFieldMerges pins this shape for whatever gets added next.
            SaveLayout = remote.SaveLayout ?? embedded.SaveLayout,
            SavePlayerPaths = remote.SavePlayerPaths ?? embedded.SavePlayerPaths,
            SaveTypes = remote.SaveTypes ?? embedded.SaveTypes,
            SafeRoute = remote.SafeRoute ?? embedded.SafeRoute,
            SafeRouteHint = remote.SafeRouteHint ?? embedded.SafeRouteHint,
            Provenance = embedded.Provenance with { Sources = sources, Status = status },
        };
    }

    private static StoreIds MergeStores(StoreIds embedded, StoreIds remote) => new()
    {
        SteamAppId = remote.SteamAppId ?? embedded.SteamAppId,
        GogId = remote.GogId ?? embedded.GogId,
        EpicAppName = remote.EpicAppName ?? embedded.EpicAppName,
        XboxStoreId = remote.XboxStoreId ?? embedded.XboxStoreId,
        EaContentId = remote.EaContentId ?? embedded.EaContentId,
    };

    // Non-empty remote string wins; otherwise keep the embedded one (Name is non-nullable).
    private static string Prefer(string remote, string embedded)
        => string.IsNullOrEmpty(remote) ? embedded : remote;
}
