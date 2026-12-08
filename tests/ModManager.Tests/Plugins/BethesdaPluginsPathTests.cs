using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class BethesdaPluginsPathTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-bpp-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private string Root(params string[] files)
    {
        var r = Path.Combine(_root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(r);
        foreach (var f in files) File.WriteAllText(Path.Combine(r, f), "x");
        return r;
    }

    [Theory]
    [InlineData(BethesdaGame.SkyrimSE, BethesdaStore.Steam, "Skyrim Special Edition")]
    [InlineData(BethesdaGame.SkyrimSE, BethesdaStore.Microsoft, "Skyrim Special Edition MS")]
    [InlineData(BethesdaGame.SkyrimSE, BethesdaStore.Gog, "Skyrim Special Edition GOG")]
    [InlineData(BethesdaGame.SkyrimSE, BethesdaStore.Epic, "Skyrim Special Edition EPIC")]
    [InlineData(BethesdaGame.Fallout4, BethesdaStore.Steam, "Fallout4")]
    [InlineData(BethesdaGame.Fallout4, BethesdaStore.Microsoft, "Fallout4 MS")]
    [InlineData(BethesdaGame.Fallout4, BethesdaStore.Gog, "Fallout4")]
    [InlineData(BethesdaGame.Fallout4, BethesdaStore.Epic, "Fallout4 EPIC")]
    [InlineData(BethesdaGame.Starfield, BethesdaStore.Steam, "Starfield")]
    [InlineData(BethesdaGame.Starfield, BethesdaStore.Microsoft, "Starfield")]
    public void Each_game_and_store_maps_to_its_folder(BethesdaGame g, BethesdaStore s, string folder)
        => Assert.Equal(folder, BethesdaPluginsPath.FolderName(g, s));

    [Fact]
    public void PluginsTxtPath_joins_the_root_folder_and_file()
        => Assert.Equal(Path.Combine("C:\\LA", "Skyrim Special Edition MS", "Plugins.txt"),
            BethesdaPluginsPath.PluginsTxtPath("C:\\LA",BethesdaGame.SkyrimSE, BethesdaStore.Microsoft));

    [Theory]
    [InlineData("SkyrimSE.exe", BethesdaGame.SkyrimSE)]
    [InlineData("Fallout4.exe", BethesdaGame.Fallout4)]
    [InlineData("Starfield.exe", BethesdaGame.Starfield)]
    public void A_game_with_no_manifest_identity_is_known_by_its_executable(string exe, BethesdaGame g)
        => Assert.Equal(g, BethesdaPluginsPath.GameOf(new GameEntry { Engine = "bethesda", GameName = "Custom" }, Root(exe)));

    [Fact]
    public void A_bethesda_game_outside_scope_is_null()
        => Assert.Null(BethesdaPluginsPath.GameOf(new GameEntry { Engine = "bethesda", GameName = "Custom" }, Root("Oblivion.exe")));

    [Fact]
    public void A_game_with_another_manifest_id_is_out_of_scope_even_with_a_Skyrim_executable()
    {
        // Enderal SE ships SkyrimSE.exe. It is not Skyrim, and 626 must not write its Plugins.txt as Skyrim's.
        var game = new GameEntry { Engine = "bethesda", GameName = "Enderal SE", ManifestId = "enderal-se" };
        var root = Root("SkyrimSE.exe");
        Assert.Null(BethesdaPluginsPath.GameOf(game, root));
        Assert.Null(PluginsTxtSync.For(Scanner.GameContext(new GameEntry
        {
            Engine = "bethesda", GameName = "Enderal SE", ManifestId = "enderal-se", GameRoot = root,
            DataDir = Path.Combine(_root, "d"), ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
        })));
    }

    [Fact]
    public void A_manifest_id_wins_without_an_executable()
        => Assert.Equal(BethesdaGame.Fallout4,
            BethesdaPluginsPath.GameOf(new GameEntry { Engine = "bethesda", ManifestId = "fallout-4" }, Root()));

    [Theory]
    [InlineData("xbox", BethesdaStore.Microsoft)]
    [InlineData("gog", BethesdaStore.Gog)]
    [InlineData("epic", BethesdaStore.Epic)]
    [InlineData("steam", BethesdaStore.Steam)]
    public void A_recorded_store_source_wins_over_a_contradicting_install_folder(string source, BethesdaStore s)
        => Assert.Equal(s, BethesdaPluginsPath.StoreOf(source, Root("MicrosoftGame.config")));

    [Theory]
    [InlineData("MicrosoftGame.config", BethesdaStore.Microsoft)]
    [InlineData("appxmanifest.xml", BethesdaStore.Microsoft)]
    [InlineData("Galaxy64.dll", BethesdaStore.Gog)]
    [InlineData("EOSSDK-Win64-Shipping.dll", BethesdaStore.Epic)]
    [InlineData("steam_api64.dll", BethesdaStore.Steam)]
    public void With_no_recorded_store_the_install_folder_decides(string marker, BethesdaStore s)
        => Assert.Equal(s, BethesdaPluginsPath.StoreOf("manual", Root(marker)));

    [Fact]
    public void An_unknown_install_folder_falls_back_to_steam()
        => Assert.Equal(BethesdaStore.Steam, BethesdaPluginsPath.StoreOf(null, Root()));

    [Fact]
    public void Starfield_uses_its_own_light_flag()
        => Assert.NotEqual(BethesdaPluginsPath.LightFlag(BethesdaGame.SkyrimSE), BethesdaPluginsPath.LightFlag(BethesdaGame.Starfield));
}
