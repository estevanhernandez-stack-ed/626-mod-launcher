using ModManager.Core.Manifest;
using ModManager.Core.Stores;
using ModManager.Core.Text;

namespace ModManager.Core.LibraryCheck;

/// <summary>
/// Reads the registry against the disk and the manifest and reports what is wrong with it. Pure apart from
/// reading the folders the entries name; it never writes and never mutates an entry (proposed fixes are copies).
/// Findings come back in registry order.
/// </summary>
public static class LibraryChecker
{
    public static IReadOnlyList<LibraryFinding> Find(
        GameRegistry registry, IReadOnlyList<GameManifestEntry> manifest, IReadOnlyList<InstalledGame> installed,
        bool manifestComplete = true)
    {
        var findings = new List<LibraryFinding>();
        foreach (var game in registry.Games)
        {
            var mismatch = StoreMismatch(game, installed);
            if (mismatch is not null) findings.Add(mismatch);
            // A dead manifestId usually means the remote feed did not load (embedded ids never disappear), so a
            // relink against the embedded snapshot alone would quietly point the game at a stale entry.
            if (manifestComplete && ManifestRelink(game, manifest) is { } relink) findings.Add(relink);
            if (string.IsNullOrWhiteSpace(game.GameRoot)) continue;
            if (Directory.Exists(game.GameRoot))
            {
                if (mismatch is null && LaunchStale(game) is { } stale) findings.Add(stale);
            }
            else if (Moved(game, installed) is { } moved) findings.Add(moved);
            // An unplugged drive, a sleeping USB disk or an offline share looks exactly like a deleted game. Only a
            // folder gone from a volume that IS there is missing; otherwise say nothing until the drive is back.
            else if (VolumeConnected(game.GameRoot)) findings.Add(Missing(game));
        }
        return findings;
    }

    private static bool VolumeConnected(string gameRoot)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(gameRoot));
            return !string.IsNullOrEmpty(root) && Directory.Exists(root);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static LibraryFinding? StoreMismatch(GameEntry game, IReadOnlyList<InstalledGame> installed)
    {
        if (string.IsNullOrWhiteSpace(game.GameRoot) || !Directory.Exists(game.GameRoot)) return null;
        var ms = MicrosoftStoreInstall.Read(game.GameRoot);
        if (ms is null) return null;
        // Steam itself listing this app at this folder outranks the config file: some Steam builds of GDK games
        // ship a MicrosoftGame.config, and a quiet fix must have exactly one possible answer.
        var root = DataDirMove.Norm(game.GameRoot);
        if (installed.Any(i => string.Equals(i.StoreKind, "steam", StringComparison.OrdinalIgnoreCase)
                && string.Equals(i.AppId, game.SteamAppId, StringComparison.Ordinal)
                && string.Equals(DataDirMove.Norm(i.InstallDir), root, StringComparison.OrdinalIgnoreCase)))
            return null;

        var steamUrl = game.LaunchUrl is { } u && u.StartsWith("steam://", StringComparison.OrdinalIgnoreCase);
        var steamTarget = game.LaunchTargets.Any(t =>
            string.Equals(t.Kind, "steam", StringComparison.OrdinalIgnoreCase)
            || t.Target.StartsWith("steam://", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrEmpty(game.SteamAppId) && !steamUrl && !steamTarget) return null;

        var proposed = game.CloneShallow();
        proposed.SteamAppId = null;
        proposed.StoreSource = MicrosoftStoreInstall.StoreSource;
        if (ms.LaunchUri is { } xbox) proposed.LaunchUrl = xbox;
        else if (steamUrl) proposed.LaunchUrl = null;
        var detected = LaunchScan.Detect(game.GameRoot, game.Engine, null);
        proposed.LaunchTargets = detected.Targets;
        if (detected.ModEngineConfig is not null) proposed.ModEngineConfig = detected.ModEngineConfig;

        return new LibraryFinding(
            game.Id, LibraryFindingKinds.StoreMismatch,
            FindingText.Of("LibraryCheck_StoreMismatch", game.GameName),
            FindingText.Of("LibraryCheck_StoreMismatchFix"),
            LibraryFindingTier.Quiet, proposed,
            string.Join("|", LibraryFindingKinds.StoreMismatch, ms.PackageFamilyName, game.SteamAppId ?? "", game.LaunchUrl ?? ""));
    }

    private static LibraryFinding? ManifestRelink(GameEntry game, IReadOnlyList<GameManifestEntry> manifest)
    {
        if (string.IsNullOrEmpty(game.ManifestId)) return null;
        if (manifest.Any(m => string.Equals(m.Id, game.ManifestId, StringComparison.OrdinalIgnoreCase))) return null;

        var xboxId = MicrosoftStoreInstall.Read(game.GameRoot)?.StoreId;
        var claimants = manifest.Where(m =>
                Claims(m.Stores.SteamAppId, game.SteamAppId)
                || Claims(m.Stores.EaContentId, game.EaContentId)
                || Claims(m.Stores.XboxStoreId, xboxId))
            .GroupBy(m => m.Id, StringComparer.Ordinal).Select(g => g.First()).ToList();
        if (claimants.Count != 1) return null;
        var target = claimants[0];

        var proposed = game.CloneShallow();
        proposed.ManifestId = target.Id;
        return new LibraryFinding(
            game.Id, LibraryFindingKinds.ManifestRelink,
            FindingText.Of("LibraryCheck_Relink", game.GameName, game.ManifestId),
            FindingText.Of("LibraryCheck_RelinkFix", target.Name),
            LibraryFindingTier.Quiet, proposed,
            string.Join("|", LibraryFindingKinds.ManifestRelink, game.ManifestId, target.Id));
    }

    private static LibraryFinding? LaunchStale(GameEntry game)
    {
        var proposed = GameRegistration.Redetected(game);
        // A mod folder the person set in Game setup is theirs: re-detection never proposes replacing it.
        if (game.UserSet?.Contains(GameEntry.UserSetModLocations, StringComparer.OrdinalIgnoreCase) == true)
            proposed.ModLocations = game.ModLocations;
        if (SameTargets(game.LaunchTargets, proposed.LaunchTargets) && SameLocations(game.ModLocations, proposed.ModLocations))
            return null;
        return new LibraryFinding(
            game.Id, LibraryFindingKinds.LaunchStale,
            FindingText.Of("LibraryCheck_LaunchStale", game.GameName),
            FindingText.Of("LibraryCheck_LaunchStaleFix"),
            LibraryFindingTier.Offered, proposed,
            string.Join("|", LibraryFindingKinds.LaunchStale,
                string.Join(";", proposed.LaunchTargets.Select(t => $"{t.Label}>{t.Kind}>{t.Target}>{t.Args}")),
                string.Join(";", proposed.ModLocations.Select(l => l.Path))));
    }

    private static bool SameTargets(IReadOnlyList<LaunchTarget> a, IReadOnlyList<LaunchTarget> b)
        => a.Count == b.Count && a.Zip(b).All(p =>
            p.First.Label == p.Second.Label && p.First.Kind == p.Second.Kind
            && string.Equals(p.First.Target, p.Second.Target, StringComparison.OrdinalIgnoreCase)
            && (p.First.Args ?? "") == (p.Second.Args ?? ""));

    private static bool SameLocations(IReadOnlyList<ModLocation> a, IReadOnlyList<ModLocation> b)
        => a.Count == b.Count && a.Zip(b).All(p =>
            string.Equals(p.First.Path, p.Second.Path, StringComparison.OrdinalIgnoreCase));

    private static LibraryFinding? Moved(GameEntry game, IReadOnlyList<InstalledGame> installed)
    {
        var oldRoot = DataDirMove.Norm(game.GameRoot);
        var hit = installed.FirstOrDefault(i =>
            ((i.StoreKind == "steam" && Claims(i.AppId, game.SteamAppId))
             || (i.StoreKind == EaInstallScan.StoreKind && Claims(i.AppId, game.EaContentId)))
            && !string.IsNullOrWhiteSpace(i.InstallDir) && Directory.Exists(i.InstallDir)
            && !string.Equals(DataDirMove.Norm(i.InstallDir), oldRoot, StringComparison.OrdinalIgnoreCase));
        if (hit is null) return null;

        var proposed = game.CloneShallow();
        proposed.GameRoot = hit.InstallDir;
        var plan = RegistrationChange.Plan(game, proposed);
        var problem = FindingText.Of("LibraryCheck_Moved", game.GameName, game.GameRoot, hit.InstallDir);
        var fingerprint = string.Join("|", LibraryFindingKinds.Moved, game.GameRoot, hit.InstallDir);

        // The blockers read the disk, so they are composed now and carried as data: they stay in the pass's language
        // until the next check.
        if (!plan.CanSave)
            return new LibraryFinding(game.Id, LibraryFindingKinds.Moved,
                problem.And(StoredText.Of("LibraryCheck_MovedBlocked", CoreText.Sentences([.. plan.Blockers]))),
                null, LibraryFindingTier.Offered, null, fingerprint);

        var fix = FindingText.Of("LibraryCheck_MovedFix", hit.InstallDir);
        if (plan.DataDir is { } move) fix = fix.And(StoredText.PluralOf("LibraryCheck_MovedData", move.FileCount));
        return new LibraryFinding(game.Id, LibraryFindingKinds.Moved, problem, fix,
            LibraryFindingTier.Offered, proposed, fingerprint);
    }

    private static LibraryFinding Missing(GameEntry game)
        => new(game.Id, LibraryFindingKinds.Missing,
            FindingText.Of("LibraryCheck_Missing", game.GameName, game.GameRoot),
            null, LibraryFindingTier.Offered, null,
            string.Join("|", LibraryFindingKinds.Missing, game.GameRoot));

    private static bool Claims(string? manifestValue, string? gameValue)
        => !string.IsNullOrEmpty(manifestValue) && string.Equals(manifestValue, gameValue, StringComparison.Ordinal);
}
