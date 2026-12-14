using ModManager.Plugins.Abstractions;

namespace ModManager.Core;

/// <summary>
/// The outcome of a sweep / candidate refresh: how many mods were re-fetched, how many of those
/// now show a newer Nexus version, whether the sweep stopped early on a rate limit, and the
/// refreshed <see cref="ModMeta"/> entries (to persist). On a 429 mid-sweep, <see cref="RateLimited"/>
/// is true and the counts/list reflect only the partial progress made before the throttle.
/// </summary>
/// <summary>How far a <see cref="NexusRefresh.RefreshAllAsync"/> sweep has got. Reported after each
/// row settles; <paramref name="Completed"/> counts rows CONSIDERED (including ones skipped for
/// having no resolvable mod id), so it always reaches <paramref name="Total"/> on a full run.</summary>
public sealed record NexusRefreshProgress(int Completed, int Total);

public sealed record NexusRefreshResult(
    int Refreshed,
    int UpdatesAvailable,
    bool RateLimited,
    IReadOnlyList<ModMeta> Updated);

/// <summary>
/// The per-mod Nexus refresh primitive: poll Nexus <em>by mod id</em> (no archive required) to
/// refresh live stats and capture the current upstream version, while preserving the installed
/// side of the update compare. One primitive (<see cref="RefreshOneAsync"/>) feeds two paths —
/// the manual sweep and the debounced auto-check.
///
/// <para>The mod id is recovered two ways: the stored <see cref="ModMeta.NexusModId"/> (set by
/// Backfill) or, failing that, parsed from the stored <see cref="ModMeta.Url"/> (Nexus only).</para>
///
/// <para>Update-available is never trusted from disk: it is computed on the in-memory
/// <see cref="Mod"/> as <c>NexusLatestVersion is not null &amp;&amp; NexusLatestVersion != Version</c>.</para>
/// </summary>
public static class NexusRefresh
{
    /// <summary>
    /// Resolve the Nexus mod id for an entry: the stored <see cref="ModMeta.NexusModId"/> wins;
    /// otherwise parse <see cref="ModMeta.Url"/> (Nexus mod pages only). A CurseForge URL, an
    /// unparseable URL, or no id at all returns null (the mod is skipped — no archive, no id).
    /// </summary>
    public static int? ResolveModId(ModMeta meta)
    {
        if (meta.NexusModId is { } id) return id;

        var parts = ModSiteUrl.Parse(meta.Url);
        if (parts is { Provider: ModSiteProvider.Nexus } && int.TryParse(parts.ModRef, out var parsed))
            return parsed;

        return null;
    }

    /// <summary>
    /// Refresh one mod's Nexus stats by id. Resolves the id (<see cref="ResolveModId"/>); if none,
    /// returns null without calling the source. Otherwise fetch the metadata by id over the
    /// <see cref="IModSource"/> contract and overlay only the live stats + the upstream current
    /// version onto a clone of <paramref name="existing"/>:
    /// <list type="bullet">
    ///   <item>refresh <see cref="ModMeta.EndorsementCount"/>, <see cref="ModMeta.Downloads"/>,
    ///         <see cref="ModMeta.Available"/>,</item>
    ///   <item>set <see cref="ModMeta.NexusLatestVersion"/> = the fetched current version,</item>
    ///   <item><strong>preserve</strong> the installed <see cref="ModMeta.Version"/> and
    ///         <see cref="ModMeta.NexusFileId"/> (the "what you have" side), plus all identity
    ///         (Title/Author/Source/links), <see cref="ModMeta.IsManual"/>, <see cref="ModMeta.Endorsed"/>.</item>
    /// </list>
    /// A <see cref="SourceRateLimitException"/> from the source propagates (the caller decides how to
    /// handle a 429 — the sweep stops and reports partial progress).
    /// </summary>
    public static async Task<ModMeta?> RefreshOneAsync(ModMeta existing, string domain, IModSource source)
    {
        var id = ResolveModId(existing);
        if (id is null) return null;

        var dto = await source.FetchMetadataAsync(new SourceModRef("nexus", domain, id.Value, existing.Version ?? ""));
        if (dto is null) return null;

        return Overlay(existing, dto);
    }

    /// <summary>
    /// Fold the bulk user-endorsements list back onto the library: for each meta whose resolved
    /// Nexus id (<see cref="ResolveModId"/>) matches an entry in <paramref name="endorsements"/>
    /// for the active <paramref name="domain"/>, set <see cref="ModMeta.Endorsed"/> to
    /// <c>status == "Endorsed"</c> (so an <c>Abstained</c> / <c>Undecided</c> match clears it to
    /// false). Metas with no matching entry — or an unresolvable id, or a same-id entry from a
    /// different game domain — are left untouched: the bulk list only knows about mods the user has
    /// interacted with, so absence means "unknown", not "abstained". Pure (mutates the supplied
    /// metas in place); never throws.
    /// </summary>
    public static void ApplyEndorsements(
        IEnumerable<ModMeta> metas,
        IEnumerable<SourceEndorsement> endorsements,
        string domain)
    {
        // id -> status, for the active domain only (last entry wins if Nexus ever repeats an id).
        var byId = new Dictionary<int, string>();
        foreach (var e in endorsements)
            if (string.Equals(e.DomainName, domain, StringComparison.OrdinalIgnoreCase))
                byId[e.ModId] = e.Status;

        foreach (var meta in metas)
        {
            var id = ResolveModId(meta);
            if (id is null) continue;
            if (!byId.TryGetValue(id.Value, out var status)) continue;
            meta.Endorsed = string.Equals(status, "Endorsed", StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Pick the <c>updated.json</c> window by how long it's been since the last poll: under a day
    /// → <c>"1d"</c>, under a week → <c>"1w"</c>, otherwise <c>"1m"</c>. Updates older than the
    /// chosen window are caught only by the full manual sweep (which does not use a window).
    /// </summary>
    public static string PeriodFor(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.FromDays(1)) return "1d";
        if (elapsed < TimeSpan.FromDays(7)) return "1w";
        return "1m";
    }

    /// <summary>
    /// Narrow a library down to the mods worth re-fetching for an auto-check: those whose resolved
    /// id appears in <paramref name="updatedEntries"/> <em>and</em> whose Nexus
    /// <c>latest_file_update</c> (unix seconds → UTC) is newer than the mod's baseline. The baseline
    /// is the mod's own <see cref="ModMeta.InstalledUtc"/> when set (you only care about updates that
    /// landed after you installed), otherwise <paramref name="baselineUtc"/> (the last-poll time).
    /// Unresolvable ids are skipped.
    /// </summary>
    public static IReadOnlyList<ModMeta> SelectCandidates(
        IEnumerable<ModMeta> installedMetas,
        IEnumerable<SourceUpdateEntry> updatedEntries,
        DateTime baselineUtc)
    {
        // id -> latest_file_update (keep the freshest if the feed ever repeats an id).
        var byId = new Dictionary<int, long>();
        foreach (var e in updatedEntries)
            if (!byId.TryGetValue(e.ModId, out var existing) || e.LatestFileUpdate > existing)
                byId[e.ModId] = e.LatestFileUpdate;

        var candidates = new List<ModMeta>();
        foreach (var meta in installedMetas)
        {
            var id = ResolveModId(meta);
            if (id is null) continue;
            if (!byId.TryGetValue(id.Value, out var fileUpdate)) continue;

            var baseline = meta.InstalledUtc ?? baselineUtc;
            var fileUpdateUtc = DateTimeOffset.FromUnixTimeSeconds(fileUpdate).UtcDateTime;
            if (fileUpdateUtc > baseline)
                candidates.Add(meta);
        }
        return candidates;
    }

    /// <summary>
    /// Run <see cref="RefreshOneAsync"/> over every resolvable mod in <paramref name="metas"/>,
    /// throttled by an injectable <paramref name="throttle"/> delay between calls (tests pass a
    /// no-op; the App passes a small inter-call delay well under the burst ceiling). Returns a
    /// <see cref="NexusRefreshResult"/> with the refreshed metas. If a call throws
    /// <see cref="SourceRateLimitException"/>, the sweep stops cleanly — <see cref="NexusRefreshResult.RateLimited"/>
    /// is set and the partial progress is returned, never re-thrown. Unresolvable metas are skipped
    /// (no source call, not counted).
    ///
    /// <para>After the stats sweep, the bulk user-endorsements list is fetched <em>once</em> and
    /// folded onto the refreshed metas (<see cref="ApplyEndorsements"/>) so hearts reflect reality
    /// library-wide — including mods endorsed outside the launcher — without per-mod calls. That
    /// single call is best-effort: any failure (offline, 4xx, even a 429) is swallowed so it can
    /// never sink the stats refresh. Endorsements are read-only state sync, not the
    /// <see cref="NexusRefreshResult.RateLimited"/> signal — that flag stays owned by the stats
    /// sweep's own throttle.</para>
    /// </summary>
    /// <summary>
    /// Rows that are identified but still have holes a by-mod-id fetch can fill — no description,
    /// or no cover image.
    ///
    /// <para>Distinct from <see cref="SelectCandidates"/> on purpose. That one answers "what might
    /// have a NEWER FILE upstream", so it only ever returns mods listed in Nexus's recently-updated
    /// feed — the right question for an update check and the wrong one entirely here. A mod that
    /// hasn't shipped a file in three years still has a description and a picture we never stored,
    /// and it would never appear in that feed, so an enrichment pass driven by update candidates
    /// reaches almost nothing. A name-search identify writes neither field (the search response
    /// carries no full description), so a library identified that way needs exactly this sweep.</para>
    /// </summary>
    public static IReadOnlyList<ModMeta> SelectEnrichmentCandidates(IEnumerable<ModMeta> metas)
        => metas.Where(m => ResolveModId(m) is not null
                            && (string.IsNullOrWhiteSpace(m.Description) || string.IsNullOrWhiteSpace(m.Image)))
                .ToList();

    public static async Task<NexusRefreshResult> RefreshAllAsync(
        IEnumerable<ModMeta> metas, string domain, IModSource source, Func<Task>? throttle = null,
        IProgress<NexusRefreshProgress>? progress = null, CancellationToken ct = default)
    {
        var updated = new List<ModMeta>();
        int refreshed = 0, updatesAvailable = 0;
        bool rateLimited = false;
        bool first = true;

        // Materialized so progress can name a total. Stays sequential and throttled — unlike the
        // name search, this path is explicitly rate-limit-aware and must not be widened.
        var all = metas.ToList();
        var seen = 0;

        foreach (var meta in all)
        {
            if (ct.IsCancellationRequested) break; // partial progress is already accumulated
            if (ResolveModId(meta) is null) { seen++; continue; } // skip non-Nexus rows without a network call

            // Throttle between (not before) calls so a one-item sweep pays no delay.
            if (!first && throttle is not null) await throttle();
            first = false;

            ModMeta? result;
            try
            {
                result = await RefreshOneAsync(meta, domain, source);
            }
            catch (SourceRateLimitException)
            {
                rateLimited = true;
                break; // stop the sweep, return partial progress
            }

            progress?.Report(new NexusRefreshProgress(++seen, all.Count));

            if (result is null) continue;
            refreshed++;
            updated.Add(result);
            if (result.NexusLatestVersion is { } latest && latest != result.Version)
                updatesAvailable++;
        }

        // One cheap bulk call to sync endorse hearts library-wide. Best-effort: guarded in its own
        // try/catch (including a 429) so it can never abort or downgrade the stats sweep above.
        try
        {
            var endorsements = await source.GetUserEndorsementsAsync();
            ApplyEndorsements(updated, endorsements, domain);
        }
        catch
        {
            // Endorsements are read-only state sync — swallow and keep the stats result intact.
        }

        return new NexusRefreshResult(refreshed, updatesAvailable, rateLimited, updated);
    }

    /// <summary>
    /// Produce a refreshed clone: copy every field from <paramref name="existing"/> (the installed
    /// truth) then overwrite only the live-stat fields from <paramref name="dto"/> and capture the
    /// upstream version (<see cref="SourceModMetadata.LatestVersion"/>) as
    /// <see cref="ModMeta.NexusLatestVersion"/>.
    ///
    /// <para>This is a <strong>selective</strong> overlay, not <c>SourceMetadataMapper.Apply</c>:
    /// the stats refresh deliberately ignores the DTO's identity/credit fields (Title, Author, Url,
    /// Image, Category, …). The installed <see cref="ModMeta.Version"/> /
    /// <see cref="ModMeta.NexusFileId"/> are never touched, and <see cref="ModMeta.Endorsed"/>
    /// (persisted user intent) is carried through verbatim — the sweep persists these clones
    /// wholesale, so a dropped <c>Endorsed</c> here, or a clobbered manual-match Title, would
    /// silently corrupt user state on disk whenever the best-effort bulk endorsements call fails.</para>
    /// </summary>
    private static ModMeta Overlay(ModMeta existing, SourceModMetadata dto) => new()
    {
        // identity + installed side — preserved verbatim from existing (the DTO's identity fields,
        // if any, are intentionally ignored: a stats refresh must never rewrite a manual match's title)
        Title = existing.Title,
        // FILL-ONLY, never rewrite. The rule this file guards is that a stats refresh must not
        // RESTATE identity the user or a stronger identify already established — so a value that
        // exists is kept verbatim. A NULL is not identity, it's a hole, and refusing to fill it
        // strands rows permanently: a name-search identify carries no description or thumbnail,
        // and nothing else ever revisits an already-identified row, so those rows would render
        // blank forever despite the API returning the text and the image on every poll.
        Description = existing.Description ?? dto.Description,
        Author = existing.Author,
        AuthorUrl = existing.AuthorUrl,
        Url = existing.Url,
        Source = existing.Source,
        Donate = existing.Donate,
        Image = existing.Image ?? dto.ImageUrl,
        CurseforgeId = existing.CurseforgeId,
        Category = existing.Category ?? dto.Category,
        IsManual = existing.IsManual,
        InstalledUtc = existing.InstalledUtc,
        SourceConfidence = existing.SourceConfidence,
        ContainsAdultContent = existing.ContainsAdultContent,
        NexusModId = existing.NexusModId,
        NexusFileId = existing.NexusFileId,   // installed file — NOT the upstream latest
        Version = existing.Version,           // installed version, the side that records what you have
        Endorsed = existing.Endorsed,         // persisted user intent (like IsManual) — preserved, never recomputed-or-wiped
        // Nexus's per-user update flag arrives ONLY on a search hit; a by-mod-id fetch is never told
        // it. Preserved verbatim for the same reason as Endorsed — a refresh that was not told
        // something must not conclude the opposite. Omitting it made this method erase the flag on
        // every identified row, and the toolbar Refresh button runs this path over all of them.
        NexusUpdateAvailable = existing.NexusUpdateAvailable,

        // live stats — refreshed from the fetched metadata
        EndorsementCount = dto.Endorsements ?? existing.EndorsementCount,
        Downloads = dto.Downloads ?? existing.Downloads,
        Available = dto.Available ?? existing.Available,

        // the "what's available" side of the compare
        NexusLatestVersion = dto.LatestVersion ?? existing.NexusLatestVersion,
    };
}
