namespace ModManager.Core.Plugins;

public enum BethesdaGame { SkyrimSE, Fallout4, Starfield }
public enum BethesdaStore { Steam, Microsoft, Gog, Epic }

/// <summary>Which in-scope Creation Engine game this is, which store it came from, and where its Plugins.txt
/// lives. Skyrim SE's Microsoft folder ("Skyrim Special Edition MS") was measured on Game Pass, 2026-12-08;
/// the rest follow libloadorder (see the plan's Task 0 ledger lines).</summary>
public static class BethesdaPluginsPath
{
    public static BethesdaGame? GameOf(GameEntry game, string gameRoot)
    {
        var entryId = ManifestIdLookup.EntryFor(game)?.Id;
        var byId = entryId switch
        {
            "skyrim-se" or "the-elder-scrolls-v-skyrim-special-edition" => BethesdaGame.SkyrimSE,   // snapshot id, and the feed id that wins the merge
            "fallout-4" => BethesdaGame.Fallout4,
            "starfield" => BethesdaGame.Starfield,
            _ => (BethesdaGame?)null,
        };
        if (byId is not null) return byId;
        // A game with an identity of its own that isn't one of the three (Enderal SE ships SkyrimSE.exe) is not
        // Skyrim: the executable probe is only for a game with no manifest identity at all.
        if (entryId is not null || !string.IsNullOrWhiteSpace(game.ManifestId)) return null;
        foreach (var g in Enum.GetValues<BethesdaGame>())
            if (File.Exists(Path.Combine(gameRoot, ExeName(g)))) return g;
        return null;
    }

    public static BethesdaStore StoreOf(string? storeSource, string gameRoot)
    {
        switch (storeSource?.ToLowerInvariant())
        {
            case "xbox": return BethesdaStore.Microsoft;
            case "gog": return BethesdaStore.Gog;
            case "epic": return BethesdaStore.Epic;
            case "steam": return BethesdaStore.Steam;
        }
        bool Has(string f) => File.Exists(Path.Combine(gameRoot, f));
        if (Has("MicrosoftGame.config") || Has("appxmanifest.xml")) return BethesdaStore.Microsoft;
        if (Has("Galaxy64.dll") || (Directory.Exists(gameRoot) && Directory.EnumerateFiles(gameRoot, "goggame-*.info").Any())) return BethesdaStore.Gog;
        if (Has("EOSSDK-Win64-Shipping.dll")) return BethesdaStore.Epic;
        return BethesdaStore.Steam;
    }

    public static string FolderName(BethesdaGame g, BethesdaStore s) => (g, s) switch
    {
        (BethesdaGame.SkyrimSE, BethesdaStore.Steam) => "Skyrim Special Edition",  // not-prose: the game's own AppData folder name
        (BethesdaGame.SkyrimSE, BethesdaStore.Microsoft) => "Skyrim Special Edition MS",  // not-prose: the game's own AppData folder name
        (BethesdaGame.SkyrimSE, BethesdaStore.Gog) => "Skyrim Special Edition GOG",  // not-prose: the game's own AppData folder name
        (BethesdaGame.SkyrimSE, BethesdaStore.Epic) => "Skyrim Special Edition EPIC",  // not-prose: the game's own AppData folder name
        (BethesdaGame.Fallout4, BethesdaStore.Microsoft) => "Fallout4 MS",  // not-prose: the game's own AppData folder name
        (BethesdaGame.Fallout4, BethesdaStore.Epic) => "Fallout4 EPIC",  // not-prose: the game's own AppData folder name
        (BethesdaGame.Fallout4, _) => "Fallout4",
        (BethesdaGame.Starfield, _) => "Starfield",
        _ => throw new ArgumentOutOfRangeException(nameof(g)),
    };

    public static string PluginsTxtPath(string localAppData, BethesdaGame g, BethesdaStore s)
        => Path.Combine(localAppData, FolderName(g, s), "Plugins.txt");

    public static uint LightFlag(BethesdaGame g) => g == BethesdaGame.Starfield ? 0x100u : 0x200u;

    public static string ExeName(BethesdaGame g) => g switch
    {
        BethesdaGame.SkyrimSE => "SkyrimSE.exe",
        BethesdaGame.Fallout4 => "Fallout4.exe",
        _ => "Starfield.exe",
    };
}
