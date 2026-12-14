using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>The status line once Play has launched the game: which game, with or without mods, and how it started. The
/// launch verifier replaces it later when it has something to say (a loader that didn't run).</summary>
public static class LaunchStatus
{
    public static string Launched(string gameName, string? targetLabel, LaunchMode mode)
    {
        var vanilla = mode == LaunchMode.Vanilla;
        if (string.IsNullOrWhiteSpace(targetLabel))
            return vanilla
                ? CoreText.Format("LaunchStatus_LaunchedWithoutMods", gameName)
                : CoreText.Format("LaunchStatus_LaunchedWithMods", gameName);
        var label = targetLabel.Trim();
        return vanilla
            ? CoreText.Format("LaunchStatus_LaunchedWithoutModsThrough", gameName, label)
            : CoreText.Format("LaunchStatus_LaunchedWithModsThrough", gameName, label);
    }
}
