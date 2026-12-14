namespace ModManager.Core.Manifest;

/// <summary>Result of validating a manifest: the surviving entries, plus what was dropped and why.</summary>
public sealed record ManifestValidationResult(
    GameManifest Manifest,
    IReadOnlyList<string> SkippedUnknownEngines,
    IReadOnlyList<string> RejectedEntries)
{
    /// <summary>Loader ids skipped because this binary does not know their engine.</summary>
    public IReadOnlyList<string> SkippedLoaders { get; init; } = Array.Empty<string>();

    /// <summary>Loader ids rejected as unsafe or incomplete (see <see cref="ManifestValidator.LoaderProblem"/>).</summary>
    public IReadOnlyList<string> RejectedLoaders { get; init; } = Array.Empty<string>();

    /// <summary>Game ids whose <c>modPathModOnly</c> was dropped (no modPath, the game root, or a known
    /// base-content folder); the rest of each entry was kept.</summary>
    public IReadOnlyList<string> DroppedModOnlyFlags { get; init; } = Array.Empty<string>();

    /// <summary>Loader names of <see cref="GameManifest.LoaderReleases"/> rows that were dropped (non-https
    /// url, future date, unreadable date, empty loader or version; "(null)" for a null row). The rest of
    /// the manifest, and the other rows, were kept.</summary>
    public IReadOnlyList<string> DroppedLoaderReleases { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Pure validation gate for a manifest from any source (embedded or, later, remote). Two rules:
///  - An entry whose non-null engine is unknown to this binary is SKIPPED (forward-compat: an old
///    binary reading a newer manifest simply doesn't see games it can't handle). Null engine is fine.
///  - An entry with an unsafe ModPath (absolute / drive-qualified / contains a ".." segment) is
///    REJECTED. ModPath is the one trust-sensitive field; the forbidden-paths gate at intake is the
///    downstream backstop, this is defense in depth.
/// Loaders get the same split: an unknown engine is skipped, and anything <see cref="LoaderProblem"/>
/// objects to is rejected. A rejected loader is dropped alone; the rest of the manifest still applies.
/// </summary>
public static class ManifestValidator
{
    public static ManifestValidationResult Validate(
        GameManifest manifest, IReadOnlySet<string> knownEngines, DateTime? nowUtc = null)
    {
        var kept = new List<GameManifestEntry>();
        var skipped = new List<string>();
        var rejected = new List<string>();

        var droppedFlags = new List<string>();
        foreach (var entry in manifest.Games)
        {
            var g = entry;
            // modPathModOnly is the second trust-sensitive field: it lets "Return to vanilla" move every
            // file in modPath. Kept only beside a modPath that could plausibly hold nothing but mods; on a
            // missing path, the game root or a known base-content folder (Skyrim's Data, a files-form
            // Content/Paks) the FLAG is dropped and reported, and the rest of the entry still applies.
            if (g.ModPathModOnly == true && ModOnlyFolders.ModOnlyFlagProblem(g.ModPath) is not null)
            {
                droppedFlags.Add(g.Id);
                g = g with { ModPathModOnly = null };
            }
            if (g.Engine is { } engine && !knownEngines.Contains(engine))
            {
                skipped.Add(g.Id);
                continue;
            }
            if (g.ModPath is { } path && !IsSafeRelativePath(path))
            {
                rejected.Add(g.Id);
                continue;
            }
            // The same gate for every extra tree (B4), but it drops the TREE, not the entry: these are
            // descriptive, and rejecting the whole entry over one bad tree would throw away its ban-risk,
            // store-id and modPath corrections with it. An unsafe tree is simply never read.
            if (g.ExtraModTrees is { } trees)
            {
                var safe = trees.Where(IsSafeExtraTree).ToList();
                if (safe.Count != trees.Count)
                    g = g with { ExtraModTrees = safe.Count > 0 ? safe : null };
            }
            // Save types drop one at a time, like the trees: a malformed extension is never read, and the rest of
            // the entry (and its other save types) still apply.
            if (g.SaveTypes is { } saveTypes)
            {
                var safeTypes = SafeSaveTypes(saveTypes);
                if (safeTypes is null || safeTypes.Count != saveTypes.Count)
                    g = g with { SaveTypes = safeTypes };
            }
            kept.Add(g);
        }

        var keptLoaders = new List<LoaderManifestEntry>();
        var skippedLoaders = new List<string>();
        var rejectedLoaders = new List<string>();
        var seenLoaderIds = new HashSet<string>(StringComparer.Ordinal);
        // A null list or a null entry is reachable from JSON ("loaders": null overrides the empty
        // default). It must degrade like any other bad entry; a throw here would escape
        // LoadVerifiedRemote, which only catches JsonException, and break its fall-back-to-embedded
        // contract at startup.
        foreach (var l in manifest.Loaders ?? Array.Empty<LoaderManifestEntry>())
        {
            if (l is null) { rejectedLoaders.Add("(null)"); continue; }
            // Same order as games: an engine this binary does not know is SKIPPED before anything else
            // is judged, so a newer feed's loader lands in the forward-compat bucket, not the unsafe one.
            if (!string.IsNullOrWhiteSpace(l.Engine) && !knownEngines.Contains(l.Engine)) { skippedLoaders.Add(l.Id); continue; }
            // A field this binary does not know may be a pin it cannot honour, so the loader is
            // skipped, not used as if unpinned. Forward-compat bucket, the same as an unknown engine.
            if (l.UnknownFields is { Count: > 0 }) { skippedLoaders.Add(l.Id); continue; }
            if (LoaderProblem(l) is not null) { rejectedLoaders.Add(l.Id); continue; }
            // One loader per id. The ban-risk gate keys a dictionary on the id, so a duplicate would
            // throw there; the first one wins, as the miner's own duplicate check would have demanded.
            if (!seenLoaderIds.Add(l.Id)) { rejectedLoaders.Add(l.Id); continue; }
            keptLoaders.Add(l);
        }

        // Release rows are judged one by one and dropped alone. "Now" is a seam (default: the clock) so a
        // row dated in the future is testable; no skew allowance, a row that early reappears on the next
        // fetch.
        var now = nowUtc ?? DateTime.UtcNow;
        var keptReleases = new List<LoaderReleaseEntry>();
        var droppedReleases = new List<string>();
        foreach (var r in manifest.LoaderReleases ?? Array.Empty<LoaderReleaseEntry>())
        {
            if (r is null) { droppedReleases.Add("(null)"); continue; }
            if (LoaderReleaseProblem(r, now) is not null) { droppedReleases.Add(r.Loader ?? ""); continue; }
            keptReleases.Add(r);
        }

        return new ManifestValidationResult(
            manifest with { Games = kept, Loaders = keptLoaders, LoaderReleases = keptReleases },
            skipped,
            rejected)
        {
            SkippedLoaders = skippedLoaders,
            RejectedLoaders = rejectedLoaders,
            DroppedModOnlyFlags = droppedFlags,
            DroppedLoaderReleases = droppedReleases,
        };
    }

    /// <summary>Why a <see cref="LoaderReleaseEntry"/> must not be used, or null when it may. Shared with
    /// the miner so a bad row is refused before it is signed.</summary>
    public static string? LoaderReleaseProblem(LoaderReleaseEntry release, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(release.Loader)) return "a release names no loader";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (string.IsNullOrWhiteSpace(release.Version)) return $"release of '{release.Loader}' has no version";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (!TryParseUtc(release.PublishedUtc, out var when)) return $"release of '{release.Loader}' publishedUtc is not a date";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (when > nowUtc) return $"release of '{release.Loader}' is dated in the future";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (!Uri.TryCreate(release.Url, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
            return $"release of '{release.Loader}' url is not an absolute https URL";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        return null;
    }

    /// <summary>Parse an ISO-8601 date to UTC; a value with no offset is read as UTC.</summary>
    public static bool TryParseUtc(string? text, out DateTime utc)
    {
        utc = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (!DateTimeOffset.TryParse(text, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out var dto)) return false;
        utc = dto.UtcDateTime;
        return true;
    }

    /// <summary>
    /// Why a loader entry must not be used, or null when it may. Shared with the miner, so a curated
    /// loader is refused before it is ever signed rather than after it ships.
    ///
    /// <para>The exe names are the trust-sensitive part: the app launches whatever file has one of
    /// these names in the game folder. Each must be a bare <c>*.exe</c> filename, with no directory, no
    /// drive, no traversal and no padding. The "Get it here" link must be absolute https.</para>
    /// </summary>
    public static string? LoaderProblem(LoaderManifestEntry loader)
    {
        if (string.IsNullOrWhiteSpace(loader.Id)) return "a loader has no id";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        // Lowercase kebab only. The merge matches ids exactly, so "Seamless-Coop" would sit beside the
        // built-in seamless-coop as a second loader rather than correct it. Refusing the spelling is
        // what makes exact matching safe.
        if (!IsLoaderId(loader.Id)) return $"loader id '{loader.Id}' is not lowercase kebab-case";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (string.IsNullOrWhiteSpace(loader.DisplayName)) return $"loader '{loader.Id}' has no displayName";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (string.IsNullOrWhiteSpace(loader.Engine)) return $"loader '{loader.Id}' has no engine";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        // A pin must be a real Steam app id. "" would pass a null check, pin the loader to nothing,
        // and make it vanish from every game without a word.
        if (loader.SteamAppId is { } app && !IsSteamAppId(app))
            return $"loader '{loader.Id}' steamAppId '{app}' is not a Steam app id; leave it out for an engine-wide loader";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        // Manifest ids are lowercase kebab, so any other spelling could never match a game. An empty
        // list is refused for the reason an empty steamAppId is: leave the field out for engine-wide.
        if (loader.GameIds is { } gameIds)
        {
            if (gameIds.Count == 0)
                return $"loader '{loader.Id}' has an empty gameIds list; leave it out for an engine-wide loader";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
            foreach (var gameId in gameIds)
                if (gameId is null || !IsLoaderId(gameId))
                    return $"loader '{loader.Id}' gameIds entry '{gameId}' is not a lowercase kebab-case manifest id";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        }
        if (loader.LauncherExeNames is not { Count: > 0 } exes) return $"loader '{loader.Id}' names no launcher exe";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        foreach (var exe in exes)
            if (!IsBareExeName(exe)) return $"loader '{loader.Id}' launcher name '{exe}' is not a bare .exe filename";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (!Uri.TryCreate(loader.GetUrl, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
            return $"loader '{loader.Id}' getUrl is not an absolute https URL";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        return null;
    }

    // Windows' invalid filename characters, spelled out rather than taken from
    // Path.GetInvalidFileNameChars(): on Linux that set is only '/' and NUL, so the miner (which runs
    // there) would sign names every Windows client then drops. One fixed set means one verdict.
    private static readonly char[] ForbiddenInExeName =
        "<>:\"/\\|?*".Concat(Enumerable.Range(0, 32).Select(c => (char)c)).ToArray();

    private static bool IsBareExeName(string? name)
        => !string.IsNullOrEmpty(name)
           && name == name.Trim()
           && name.Length > ".exe".Length
           && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
           && name.IndexOfAny(ForbiddenInExeName) < 0
           && !name.Contains("..", StringComparison.Ordinal);

    private static bool IsLoaderId(string id)
        => id.Length > 0
           && id[0] != '-' && id[^1] != '-'
           && !id.Contains("--", StringComparison.Ordinal)
           && id.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    private static bool IsSteamAppId(string app)
        => app.Length > 0 && app.All(char.IsAsciiDigit);

    /// <summary>
    /// Why an <see cref="GameManifestEntry.ExtraModTrees"/> entry may not be read (B4), or null when it
    /// may. A tree must name a folder below the game root, and the verdict must be the same on every OS:
    /// the miner signs the feed on Linux and the launcher reads it on Windows. So a leading slash or
    /// backslash counts as absolute whatever <see cref="Path.IsPathRooted"/> says here, and a segment of
    /// only dots or spaces ("...", " ") is refused because Windows strips it to nothing. Which trees are
    /// the game's own mod folders, or hold them, is a runtime question <see cref="ModTrees.Build"/>
    /// answers with the real locations, not this gate.
    /// </summary>
    public static string? ExtraTreeProblem(string? tree)
    {
        if (string.IsNullOrWhiteSpace(tree)) return "is empty";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (tree[0] is '/' or '\\' || Path.IsPathRooted(tree)) return "is absolute";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (tree.Contains(':')) return "is drive-qualified";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        var segments = tree.Split('/', '\\').Where(seg => seg.Length > 0 && seg != ".").ToList();
        if (segments.Contains("..")) return "climbs out with '..'";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (segments.Any(seg => seg.TrimEnd('.', ' ').Length == 0)) return "has a segment of only dots or spaces";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        if (segments.Count == 0) return "is the game root, not a folder below it";  // not-prose: curator diagnostic for the manifest miner, never shown in the app
        return null;
    }

    public static bool IsSafeExtraTree(string? tree) => ExtraTreeProblem(tree) is null;

    /// <summary>The save types that may be read: an extension of a dot and one to eight letters or digits (never a
    /// path), and a label that isn't blank. Null when none survive, so the engine fallback applies.</summary>
    public static IReadOnlyList<ManifestSaveType>? SafeSaveTypes(IReadOnlyList<ManifestSaveType>? types)
    {
        if (types is null) return null;
        var safe = types.Where(t => t is not null
                                    && System.Text.RegularExpressions.Regex.IsMatch(t.Extension ?? "", "^\\.[A-Za-z0-9]{1,8}$")
                                    && !string.IsNullOrWhiteSpace(t.Label)).ToList();
        return safe.Count > 0 ? safe : null;
    }

    private static bool IsSafeRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        if (Path.IsPathRooted(path)) return false;          // absolute
        if (path.Contains(':')) return false;               // drive-qualified (e.g. "D:relative")
        var segments = path.Split('/', '\\');
        return !segments.Contains("..");                    // traversal
    }
}
