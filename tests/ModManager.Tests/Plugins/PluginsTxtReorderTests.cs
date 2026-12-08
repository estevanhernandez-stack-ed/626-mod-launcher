using System.Text;
using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginsTxtReorderTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-ptr-");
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
            Id = "sse-reorder", GameName = "Skyrim Test", Engine = "bethesda", GameRoot = GameRoot,
            FileExtensions = new[] { "esp", "esl", "esm", "bsa" }, GroupingRule = "filename_no_ext",
            DataDir = Path.Combine(_root, "data"),
            ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
        };
        Directory.CreateDirectory(game.DataDir!);
        return Scanner.GameContext(game);
    }

    private string Txt() => File.ReadAllText(PluginsPath, Encoding.Latin1);

    [Fact]
    public void An_in_scope_game_reorders_through_Plugins_txt()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n");
        Assert.Equal(LoadOrderMechanism.PluginsTxt, LoadOrderSupport.For(c).Mechanism);
    }

    [Fact]
    public async Task Apply_writes_the_new_order_and_renames_nothing()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\n*B.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "B.esp"));
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "B", "A" });
        Assert.Null(result.Refusal);
        Assert.Equal("# h\n*B.esp\n*A.esp\n", Txt());
        Assert.True(File.Exists(Path.Combine(Data, "A.esp")));
        Assert.False(File.Exists(c.LoadOrderPath));
    }

    [Fact]
    public async Task GetLoadOrder_reads_the_order_from_Plugins_txt()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*B.esp\n*A.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "B.esp"));
        Assert.Equal(new[] { "B", "A" }, await Scanner.GetLoadOrderAsync(c));
    }

    [Fact]
    public async Task A_regular_plugin_dragged_above_a_master_is_refused_and_nothing_is_written()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*Lib.esm\n*A.esp\n");
        PluginFixture.Write(Path.Combine(Data, "Lib.esm"), PluginFixture.Master);
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        var before = File.ReadAllBytes(PluginsPath);
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "A", "Lib" });
        Assert.Equal(PluginOrderRules.GroupRefusal("A", "Lib"), result.Refusal);
        Assert.Equal(before, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public async Task A_plugin_moved_above_its_own_master_is_refused_with_the_plugin_names()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*Base.esp\n*Patch.esp\n");
        PluginFixture.Write(Path.Combine(Data, "Base.esp"));
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "Base.esp");
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "Patch", "Base" });
        Assert.Equal(PluginOrderRules.MasterRefusal("Patch.esp", "Base.esp"), result.Refusal);
    }

    [Fact]
    public async Task Reorder_activates_an_enabled_row_whose_line_is_inactive()
    {
        // An older 626 build placed this plugin and the game appended it inactive.
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\nOld.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "Old.esp"));
        var order = await Scanner.GetLoadOrderAsync(c);
        Assert.Contains("Old", order);
        await Scanner.ApplyLoadOrderAsync(c, order);
        Assert.Contains("*Old.esp", Txt());
    }

    [Fact]
    public async Task A_running_game_refuses_apply_with_its_sentence()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData, new PluginsTxtTestEnvironment.FixedProbe(true));
        var c = Skyrim("# h\n*A.esp\n*B.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "B.esp"));
        var before = File.ReadAllBytes(PluginsPath);
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "B", "A" });
        Assert.Equal(PluginsTxtSync.RunningMessage("Skyrim Test"), result.Refusal);
        Assert.Equal(before, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public async Task A_missing_Plugins_txt_refuses_with_its_sentence_and_creates_nothing()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\n*B.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "B.esp"));
        File.Delete(PluginsPath);
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "B", "A" });
        Assert.Equal(PluginsTxtFile.NoFileMessage, result.Refusal);
        Assert.False(File.Exists(PluginsPath));
    }

    [Fact]
    public async Task Disabled_and_base_rows_never_appear_and_apply_skips_them()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\n*B.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "B.esp"));
        await Scanner.DisableModAsync("B", c);
        var order = await Scanner.GetLoadOrderAsync(c);
        Assert.Equal(new[] { "A" }, order);
        Assert.DoesNotContain("Skyrim", order);
        await Scanner.ApplyLoadOrderAsync(c, new[] { "B", "Skyrim", "A" });
        var txt = Txt();
        Assert.DoesNotContain("*B.esp", txt);
        Assert.DoesNotContain("Skyrim.esm", txt);
    }

    [Fact]
    public async Task A_repeated_key_places_the_plugin_once()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\n*B.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "B.esp"));
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "B", "A", "B" });
        Assert.Null(result.Refusal);
        Assert.Equal("# h\n*B.esp\n*A.esp\n", Txt());
    }
}
