using ModManager.Core.Manifest;
using ModManager.Core.Stores;

namespace ModManager.Core.LibraryCheck;

/// <summary>
/// Reads the registry against the disk and the manifest and reports what is wrong with it. Pure apart from
/// reading the folders the entries name; it never writes and never mutates an entry (proposed fixes are copies).
/// Findings come back in registry order.
/// </summary>
public static class LibraryChecker
{
    public static IReadOnlyList<LibraryFinding> Find(
        GameRegistry registry, IReadOnlyList<GameManifestEntry> manifest, IReadOnlyList<InstalledGame> installed)
    {
        var findings = new List<LibraryFinding>();
        foreach (var game in registry.Games)
        {
            if (StoreMismatch(game) is { } mismatch) findings.Add(mismatch);
            if (ManifestRelink(game, manifest) is { } relink) findings.Add(relink);
        }
        return findings;
    }

    private static LibraryFinding? StoreMismatch(GameEntry game)
    {
        if (string.IsNullOrWhiteSpace(game.GameRoot) || !Directory.Exists(game.GameRoot)) return null;
        var ms = MicrosoftStoreInstall.Read(game.GameRoot);
        if (ms is null) return null;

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
            $"{game.GameName} is a Game Pass copy, but 626 has it down as a Steam game.",
            "Launch it through the Xbox app and drop the Steam id.",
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
            $"{game.GameName} points at a game definition ({game.ManifestId}) that no longer exists.",
            $"Link it to {target.Name}, the definition that claims its store id.",
            LibraryFindingTier.Quiet, proposed,
            string.Join("|", LibraryFindingKinds.ManifestRelink, game.ManifestId, target.Id));
    }

    private static bool Claims(string? manifestValue, string? gameValue)
        => !string.IsNullOrEmpty(manifestValue) && string.Equals(manifestValue, gameValue, StringComparison.Ordinal);
}
