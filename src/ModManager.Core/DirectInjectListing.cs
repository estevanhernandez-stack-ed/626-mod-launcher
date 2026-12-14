using ModManager.Core.Text;
using System.IO;

namespace ModManager.Core;

/// <summary>
/// Read-only direct-inject (FromSoft loose-file) listing. Lists enabled mods recognized in the
/// game's play folder alongside disabled ones held in the data dir. Extracted from the App's
/// DirectInjectService so the App and the headless agent-access MCP list direct-inject mods through
/// one path. Recognition + holding logic is pure/tested in <see cref="DirectInject"/>; this resolves
/// the folders and maps to <see cref="Mod"/>.
/// </summary>
public static class DirectInjectListing
{
    /// <summary>True for FromSoft games (the engine whose mods can be direct-inject).</summary>
    public static bool Applies(GameEntry game) => game.Engine == "fromsoft";

    public static IReadOnlyList<Mod> List(GameEntry game)
    {
        var folder = PlayFolder(game.GameRoot);
        var placed = PlacedBy626(game, folder);
        // While a mod that replaced a game file is off, the game's original is back in place under the mod's name. It is
        // the game's file, already represented by the held row, so it is not listed a second time as an enabled one.
        var restored = folder is null ? new HashSet<string>() : DirectInject.RestoredEntries(Holding(game), folder);
        return Enabled(folder)
            .Where(d => restored.Count == 0 || !d.Entries.All(e => restored.Contains(e.Replace('\\', '/').Trim('/').ToLowerInvariant())))
            .Select(d => Row(d, enabled: true, placed, copyRoot: null))
            // A held row is judged by its HELD copy: a 626 mod held while the game's original is live at the same path is
            // still the mod, and a game file an older build moved aside is still the game's.
            .Concat(DirectInject.ListDisabled(Holding(game))
                .Select(d =>
                {
                    var row = Row(d, enabled: false, placed, copyRoot: Path.Combine(Holding(game), EnginePresets.Slugify(d.Name)));
                    // Its turn-off put the game's original back and that original is still live: the held copy is the
                    // one that sat over it, never the original.
                    row.HeldOverOriginal = row.IsBase && folder is not null
                        && DirectInject.RestoredEntries(Holding(game), d.Name, folder).Count > 0;
                    return row;
                }))
            .ToList();
    }

    /// <summary>What 626 can prove it put in this game's play folder. Reads nothing until a row asks, so a
    /// listing with no file the game also ships costs no disk.</summary>
    public static BaseGameFiles.Placed PlacedBy626(GameEntry game, string? folder)
        => new(game.GameRoot, Scanner.DataDirForGame(game), folder);

    // All currently-enabled direct-inject mods: top-level signatures PLUS the individual mods a DLL
    // loader runs from its mods\ folder. The bare "DLL mod loader" row is KEPT (tagged IsLoader in
    // Row) even when its mods\ folder has contents — it's load-bearing infrastructure the user must
    // be able to see and toggle, and its toggle cascades the whole stack (DirectInject.SetLoaderEnabled).
    public static IReadOnlyList<DirectInjectMod> Enabled(string? folder)
    {
        if (folder is null) return Array.Empty<DirectInjectMod>();
        var top = DirectInject.Detect(Names(folder, Directory.GetFiles), Names(folder, Directory.GetDirectories));

        var modsDir = Path.Combine(folder, "mods");
        var loaderMods = Directory.Exists(modsDir)
            ? DirectInject.DetectLoaderMods(Names(modsDir, Directory.GetFiles), Names(modsDir, Directory.GetDirectories))
            : Array.Empty<DirectInjectMod>();

        return top.Concat(loaderMods).ToList();
    }

    /// <summary>FromSoft games keep the exe + mods under a "Game" subfolder; fall back to the root.</summary>
    public static string? PlayFolder(string? gameRoot)
    {
        if (string.IsNullOrEmpty(gameRoot) || !Directory.Exists(gameRoot)) return null;
        var game = Path.Combine(gameRoot, "Game");
        return Directory.Exists(game) ? game : gameRoot;
    }

    public static string Holding(GameEntry game) => Path.Combine(Scanner.DataDirForGame(game), "direct-disabled");

    private static Mod Row(DirectInjectMod d, bool enabled, BaseGameFiles.Placed placed, string? copyRoot) => new()
    {
        // A catalog row that owns a file the game ships (Elden Ring's regulation.bin) is the game's unless 626
        // placed it: the one game-file mark, so every guard that reads Mod.IsBase applies. Held rows too, so a
        // game file an older build moved aside can come back and can never be turned off again.
        IsBase = BaseGameFiles.IsDirectInjectGameRow(d.Entries, placed, copyRoot),
        Name = d.Name,
        Base = d.Name,
        Class = d.Kind,                 // chip: GRAPHICS / CO-OP / UPSCALER / DISPLAY / GAMEPLAY / DLL
        Location = "direct-inject",       // chip: loose-file mod, not Mod Engine 2
        Enabled = enabled,
        Description = CoreText.Format("ModRow_Detected", d.Evidence),
        Files = d.Entries.ToList(),
        // The bare DLL mod loader row: rendered distinguished (LOADER chip) and its toggle cascades.
        // DetectLoaderMods never emits LoaderName, so hosted-mod rows are never mis-tagged.
        IsLoader = d.Name == DirectInject.LoaderName,
    };

    private static IReadOnlyList<string> Names(string folder, Func<string, string[]> list)
    {
        try { return list(folder).Select(Path.GetFileName).Where(n => n is not null).Select(n => n!).ToList(); }
        catch { return Array.Empty<string>(); }
    }
}
