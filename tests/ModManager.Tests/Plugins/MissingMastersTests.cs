using System.Text;
using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class MissingMastersTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-pmm-");
    private string GameRoot => Path.Combine(_root, "game");
    private string Data => Path.Combine(GameRoot, "Data");
    private string LocalAppData => Path.Combine(_root, "localappdata");
    private string PluginsPath => Path.Combine(LocalAppData, "Skyrim Special Edition", "Plugins.txt");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private GameContext Skyrim(string pluginsTxt)
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(Path.Combine(GameRoot, "SkyrimSE.exe"), "exe");
        File.WriteAllText(Path.Combine(Data, "Skyrim.esm"), "base");
        Directory.CreateDirectory(Path.GetDirectoryName(PluginsPath)!);
        File.WriteAllBytes(PluginsPath, Encoding.Latin1.GetBytes(pluginsTxt));
        var game = new GameEntry
        {
            Id = "sse-missing-master", GameName = "Skyrim Test", Engine = "bethesda", GameRoot = GameRoot,
            FileExtensions = new[] { "esp", "esl", "esm", "bsa" }, GroupingRule = "filename_no_ext",
            DataDir = Path.Combine(_root, "data"),
            ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
        };
        Directory.CreateDirectory(game.DataDir!);
        return Scanner.GameContext(game);
    }

    [Fact]
    public async Task An_active_plugin_whose_master_is_absent_is_reported()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*Patch.esp\n");
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "Skyrim.esm", "SkyUI_SE.esp");
        var m = Assert.Single(await Scanner.FindMissingMastersAsync(c));
        Assert.Equal(("Patch.esp", "SkyUI_SE.esp", (string?)null), (m.Plugin, m.Master, m.OffRow));
    }

    [Fact]
    public async Task A_master_turned_off_in_626_names_its_row()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*SkyUI_SE.esp\n*Patch.esp\n");
        PluginFixture.Write(Path.Combine(Data, "SkyUI_SE.esp"));
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "SkyUI_SE.esp");
        await Scanner.DisableModAsync("SkyUI_SE", c);
        Assert.Equal("SkyUI_SE", Assert.Single(await Scanner.FindMissingMastersAsync(c)).OffRow);
    }

    [Fact]
    public async Task Base_masters_and_creation_club_content_count_as_present()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*Patch.esp\n");
        File.WriteAllText(Path.Combine(GameRoot, "Skyrim.ccc"), "ccBGSSSE001-Fish.esm\r\n");
        File.WriteAllText(Path.Combine(Data, "ccBGSSSE001-Fish.esm"), "cc");
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "Skyrim.esm", "Update.esm", "ccBGSSSE001-Fish.esm");
        Assert.Empty(await Scanner.FindMissingMastersAsync(c));
    }

    [Fact]
    public async Task A_plugin_the_game_already_switched_off_is_still_reported()
    {
        // The game drops the * from a plugin whose master is missing. Reading only active plugins lost the chip right
        // then, and the plugin sat dark with nothing saying why.
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\nPatch.esp\n");
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "Skyrim.esm", "SkyUI_SE.esp");
        var m = Assert.Single(await Scanner.FindMissingMastersAsync(c));
        Assert.Equal(("Patch.esp", "SkyUI_SE.esp", true), (m.Plugin, m.Master, m.TurnedOffByGame));
    }

    [Fact]
    public async Task An_inactive_plugin_with_every_master_present_is_left_alone()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\nPatch.esp\n");
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "Skyrim.esm");
        Assert.Empty(await Scanner.FindMissingMastersAsync(c));
    }

    [Fact]
    public async Task An_active_plugin_is_not_marked_turned_off_by_the_game()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*Patch.esp\n");
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "SkyUI_SE.esp");
        Assert.False(Assert.Single(await Scanner.FindMissingMastersAsync(c)).TurnedOffByGame);
    }

    [Fact]
    public async Task No_Plugins_txt_yet_reports_nothing_and_does_not_throw()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n");
        File.Delete(PluginsPath);
        Assert.Empty(await Scanner.FindMissingMastersAsync(c));
    }
}
