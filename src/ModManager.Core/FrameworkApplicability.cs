namespace ModManager.Core;

/// <summary>
/// Per-mod framework-dependency rules — which mods actually need a given framework, so the row chip
/// is mod-aware rather than engine-wide. Today: UE4SS. A ue-pak game's UE4SS dependency applies only
/// to Lua/script mods and Blueprint LogicMods paks; a plain content pak (in ~mods or a paks-root
/// location) loads with no framework. Pure — decides from the Mod + its resolved location path.
/// </summary>
public static class FrameworkApplicability
{
    /// <summary>True when <paramref name="mod"/> needs UE4SS: it's a Lua/script mod (driven through the
    /// UE4SS manifest, <c>Loader == "ue4ss"</c>) OR a Blueprint pak in a LogicMods location (UE4SS's
    /// BPModLoader mounts that folder). A plain content pak needs nothing. <paramref name="locationPath"/>
    /// is the row's mod-location path (relative or absolute); the LogicMods check is case- and
    /// separator-insensitive.</summary>
    public static bool ModNeedsUe4ss(Mod mod, string locationPath)
    {
        if (mod is not null && string.Equals(mod.Loader, "ue4ss", StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.IsNullOrEmpty(locationPath)) return false;
        var norm = locationPath.Replace('\\', '/').TrimEnd('/');
        var leaf = norm.Length == 0 ? "" : norm[(norm.LastIndexOf('/') + 1)..];
        return string.Equals(leaf, "LogicMods", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The framework a FromSoft row loads through: Mod Engine 2 for a folder mod, the DLL loader (Elden Mod
    /// Loader) for a loose direct-inject one. There is no cross-fallback, because a direct-inject mod does not load
    /// through Mod Engine 2. The game's own file (<see cref="Mod.IsBase"/>, Elden Ring's regulation.bin) is read by
    /// the game itself and needs neither.</summary>
    public static string? FromSoftRowNeeds(Mod mod)
        => mod.IsBase ? null : mod.IsFolder ? "Mod Engine 2" : "Elden Mod Loader";  // not-prose: catalog name, matched by value

    /// <summary>
    /// The missing frameworks the game-state strip names. A framework with a per-row rule (both FromSoft loaders,
    /// UE4SS) is named only when some row needs it: the strip's sentence is "mods that need it will not load", which
    /// is false when no mod does. Before this, Elden Ring on a direct-inject setup read "Missing: Mod Engine 2"
    /// while its own status line said Mod Engine 2 isn't needed (0.28.2 packaged smoke). A framework with no
    /// per-row rule (SMAPI, BepInEx, ...) is needed by every mod of its game, so it stays.
    /// </summary>
    /// <param name="neededByRows">The framework names the rows flagged, as their own chips name them.</param>
    public static IReadOnlyList<FrameworkDep> ForStrip(string? engine, IEnumerable<FrameworkDep> missing, IEnumerable<string> neededByRows)
    {
        var needed = new HashSet<string>(neededByRows, StringComparer.Ordinal);
        return missing.Where(d => !HasRowRule(engine, d.Name) || needed.Contains(d.Name)).ToList();
    }

    private static bool HasRowRule(string? engine, string framework)
        => engine == "fromsoft" || framework == "UE4SS";
}
