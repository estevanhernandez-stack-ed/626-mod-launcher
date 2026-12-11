using System.Text;
using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

/// <summary>Real files in temp folders: a Skyrim SE install (known by SkyrimSE.exe), its Plugins.txt under a
/// fake LocalAppData, and the real Scanner toggle path every caller goes through.</summary>
public class PluginsTxtToggleTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-ptt-");
    private string GameRoot => Path.Combine(_root, "game");
    private string Data => Path.Combine(GameRoot, "Data");
    private string LocalAppData => Path.Combine(_root, "localappdata");
    private string PluginsPath => Path.Combine(LocalAppData, "Skyrim Special Edition MS", "Plugins.txt");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private GameContext Skyrim(string pluginsTxt = PluginsTxtTests.RealHeader, params string[] mods)
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(Path.Combine(GameRoot, "SkyrimSE.exe"), "exe");
        File.WriteAllText(Path.Combine(GameRoot, "MicrosoftGame.config"), "<Game/>");
        File.WriteAllText(Path.Combine(Data, "Skyrim.esm"), "base");
        foreach (var m in mods) PluginFixture.Write(Path.Combine(Data, m));
        Directory.CreateDirectory(Path.GetDirectoryName(PluginsPath)!);
        File.WriteAllBytes(PluginsPath, Encoding.Latin1.GetBytes(pluginsTxt));
        var game = new GameEntry
        {
            Id = "sse-test", GameName = "Skyrim Test", Engine = "bethesda", GameRoot = GameRoot,
            FileExtensions = new[] { "esp", "esl", "esm", "bsa" }, GroupingRule = "filename_no_ext",
            DataDir = Path.Combine(_root, "data"),
            ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
        };
        Directory.CreateDirectory(game.DataDir!);
        return Scanner.GameContext(game);
    }

    private string Txt() => File.ReadAllText(PluginsPath, Encoding.Latin1);

    [Fact]
    public async Task Turning_a_plugin_on_writes_its_star_line_and_off_removes_it()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader, "MyMod.esp");
        await Scanner.DisableModAsync("MyMod", c);
        Assert.DoesNotContain("MyMod.esp", Txt());
        await Scanner.EnableModAsync("MyMod", c);
        Assert.EndsWith("*MyMod.esp\n", Txt());
    }

    [Fact]
    public async Task Off_then_on_returns_the_plugin_to_the_same_place()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n*MyMod.esp\n*C.esp\n", "A.esp", "MyMod.esp", "C.esp");
        var before = Txt();
        await Scanner.DisableModAsync("MyMod", c);
        Assert.Equal(PluginsTxtTests.RealHeader + "*A.esp\n*C.esp\n", Txt());
        await Scanner.EnableModAsync("MyMod", c);
        Assert.Equal(before, Txt());
    }

    [Fact]
    public async Task The_hold_record_names_the_anchors_in_camelCase()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n*MyMod.esp\n", "A.esp", "MyMod.esp");
        await Scanner.DisableModAsync("MyMod", c);
        var meta = File.ReadAllText(Path.Combine(c.DisabledRoot, "MyMod", "meta.json"));
        Assert.Contains("\"anchors\"", meta);
        Assert.Contains("\"plugin\": \"MyMod.esp\"", meta);
        Assert.Contains("\"anchor\": \"A.esp\"", meta);
        Assert.DoesNotContain("\"Anchors\"", meta);
    }

    [Fact]
    public async Task A_hold_record_without_anchors_turns_on_at_the_end()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n*MyMod.esp\n", "A.esp", "MyMod.esp");
        await Scanner.DisableModAsync("MyMod", c);
        var metaPath = Path.Combine(c.DisabledRoot, "MyMod", "meta.json");
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(metaPath))!.AsObject();
        Assert.True(node.Remove("anchors"));
        File.WriteAllText(metaPath, node.ToJsonString());  // an older build's record
        await Scanner.EnableModAsync("MyMod", c);
        Assert.Equal(PluginsTxtTests.RealHeader + "*A.esp\n*MyMod.esp\n", Txt());
    }

    [Fact]
    public async Task A_failed_write_during_turn_on_moves_nothing_and_leaves_Plugins_txt_as_it_was()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader, "MyMod.esp", "MyMod.esm");
        await Scanner.DisableModAsync("MyMod", c);
        var txt = File.ReadAllBytes(PluginsPath);
        PluginsTxtFile.BeforeWriteForTests = _ => throw new IOException("disk full");
        try { await Assert.ThrowsAnyAsync<Exception>(() => Scanner.EnableModAsync("MyMod", c)); }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
        Assert.Equal(txt, File.ReadAllBytes(PluginsPath));
        Assert.False(File.Exists(Path.Combine(Data, "MyMod.esp")));
        Assert.False(File.Exists(Path.Combine(Data, "MyMod.esm")));
        Assert.True(File.Exists(Path.Combine(c.DisabledRoot, "MyMod", "MyMod.esp")));
    }

    [Fact]
    public async Task A_failed_write_during_turn_off_puts_every_file_back_and_leaves_Plugins_txt_as_it_was()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*MyMod.esm\n*MyMod.esp\n", "MyMod.esp", "MyMod.esm");
        var txt = File.ReadAllBytes(PluginsPath);
        var esp = File.ReadAllBytes(Path.Combine(Data, "MyMod.esp"));
        PluginsTxtFile.BeforeWriteForTests = _ => throw new IOException("disk full");
        try { await Assert.ThrowsAnyAsync<Exception>(() => Scanner.DisableModAsync("MyMod", c)); }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
        Assert.Equal(txt, File.ReadAllBytes(PluginsPath));
        Assert.Equal(esp, File.ReadAllBytes(Path.Combine(Data, "MyMod.esp")));
        Assert.True(File.Exists(Path.Combine(Data, "MyMod.esm")));
    }

    [Fact]
    public async Task A_running_game_is_refused_before_anything_moves()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData, new PluginsTxtTestEnvironment.FixedProbe(true));
        var c = Skyrim(PluginsTxtTests.RealHeader + "*MyMod.esp\n", "MyMod.esp");
        var e = await Assert.ThrowsAsync<PluginsTxtException>(() => Scanner.DisableModAsync("MyMod", c));
        Assert.Equal("Close Skyrim Test first. It rewrites its plugin list when it exits, and that would undo this change.", e.Message);
        Assert.True(File.Exists(Path.Combine(Data, "MyMod.esp")));
        Assert.Contains("*MyMod.esp", Txt());
    }

    [Fact]
    public async Task Turning_off_with_no_Plugins_txt_still_moves_the_files_and_creates_no_list()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader, "MyMod.esp");
        File.Delete(PluginsPath);
        await Scanner.DisableModAsync("MyMod", c);
        Assert.False(File.Exists(Path.Combine(Data, "MyMod.esp")));
        Assert.True(File.Exists(Path.Combine(c.DisabledRoot, "MyMod", "MyMod.esp")));
        Assert.False(File.Exists(PluginsPath));
    }

    [Fact]
    public async Task Turning_off_a_non_ASCII_plugin_succeeds_and_leaves_Plugins_txt_alone()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*Caf\u00e9.esp\n", "Caf\u00e9.esp");
        var txt = File.ReadAllBytes(PluginsPath);
        await Scanner.DisableModAsync("Caf\u00e9", c);
        Assert.False(File.Exists(Path.Combine(Data, "Caf\u00e9.esp")));
        Assert.True(File.Exists(Path.Combine(c.DisabledRoot, "Caf\u00e9", "Caf\u00e9.esp")));
        Assert.Equal(txt, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public async Task Turning_on_a_non_ASCII_plugin_throws_the_sentence_on_the_outcome_path_too()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader, "Caf\u00e9.esp");
        await Scanner.DisableModAsync("Caf\u00e9", c);
        var e = await Assert.ThrowsAsync<PluginsTxtException>(() => Scanner.EnableModWithOutcomeAsync("Caf\u00e9", c));
        Assert.Equal(PluginsTxt.UnsafeNameMessage("Caf\u00e9.esp"), e.Message);
        Assert.True(File.Exists(Path.Combine(c.DisabledRoot, "Caf\u00e9", "Caf\u00e9.esp")));
        Assert.False(File.Exists(Path.Combine(Data, "Caf\u00e9.esp")));
    }

    [Fact]
    public async Task Turning_on_with_no_Plugins_txt_throws_the_launch_first_sentence_and_moves_nothing()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader, "MyMod.esp");
        await Scanner.DisableModAsync("MyMod", c);
        File.Delete(PluginsPath);
        var e = await Assert.ThrowsAsync<PluginsTxtException>(() => Scanner.EnableModWithOutcomeAsync("MyMod", c));
        Assert.Equal(PluginsTxtFile.NoFileMessage, e.Message);
        Assert.True(File.Exists(Path.Combine(c.DisabledRoot, "MyMod", "MyMod.esp")));
    }

    [Fact]
    public async Task Enable_all_with_a_non_ASCII_row_surfaces_the_refusal_and_moves_nothing_for_that_row()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n*Caf\u00e9.esp\n*Z.esp\n", "A.esp", "Caf\u00e9.esp", "Z.esp");
        await Scanner.SetAllModsAsync(false, c);
        var e = await Assert.ThrowsAsync<PluginsTxtException>(() => Scanner.SetAllModsAsync(true, c));
        Assert.Equal(PluginsTxt.UnsafeNameMessage("Caf\u00e9.esp"), e.Message);
        Assert.True(File.Exists(Path.Combine(c.DisabledRoot, "Caf\u00e9", "Caf\u00e9.esp")));
        Assert.False(File.Exists(Path.Combine(Data, "Caf\u00e9.esp")));
    }

    [Fact]
    public async Task A_bring_back_with_one_refused_row_keeps_that_row_in_the_stash_and_brings_the_rest_back()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n*Caf\u00e9.esp\n*B.esp\n", "A.esp", "Caf\u00e9.esp", "B.esp");
        var ops = new VanillaLaunchOps
        {
            ActiveModRows = () => new[] { new StashedModRow { Name = "A", Location = "mods" }, new StashedModRow { Name = "Caf\u00e9", Location = "mods" }, new StashedModRow { Name = "B", Location = "mods" } },
            ActiveFrameworks = () => Array.Empty<string>(),
            ActiveDirectInjectProxies = () => Array.Empty<string>(),
            DisableModRow = async (n, _) => { await Scanner.DisableModAsync(n, c); return true; },
            EnableModRow = async (n, _) => { await Scanner.EnableModWithOutcomeAsync(n, c); },
            DisableFramework = _ => { },
            EnableFramework = _ => { },
            DisableDirectInjectProxy = _ => { },
            EnableDirectInjectProxy = _ => { },
        };
        Assert.True((await VanillaLaunch.StepAsideAsync(c.DataDir, ops)).Success);
        var result = await VanillaLaunch.RestoreAsync(c.DataDir, ops);
        Assert.False(result.Success);
        Assert.Contains(PluginsTxt.UnsafeNameMessage("Caf\u00e9.esp").TrimEnd('.'), result.Error);
        Assert.Equal(new[] { "Caf\u00e9" }, VanillaStashStore.Load(c.DataDir)!.ModRows.Select(r => r.Name));
        Assert.True(File.Exists(Path.Combine(Data, "A.esp")));
        Assert.True(File.Exists(Path.Combine(Data, "B.esp")));
        Assert.True(File.Exists(Path.Combine(c.DisabledRoot, "Caf\u00e9", "Caf\u00e9.esp")));
    }

    private const string Trio = PluginsTxtTests.RealHeader + "*W.esp\n*A.esp\n*B.esp\n";

    [Fact]
    public async Task Stepping_aside_two_adjacent_plugins_and_restoring_gives_the_original_bytes_back()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(Trio, "W.esp", "A.esp", "B.esp");
        var original = File.ReadAllBytes(PluginsPath);
        var ops = new VanillaLaunchOps
        {
            ActiveModRows = () => new[] { new StashedModRow { Name = "A", Location = "mods" }, new StashedModRow { Name = "B", Location = "mods" } },
            ActiveFrameworks = () => Array.Empty<string>(),
            ActiveDirectInjectProxies = () => Array.Empty<string>(),
            DisableModRow = async (n, _) => { await Scanner.DisableModAsync(n, c); return true; },
            EnableModRow = (n, _) => Scanner.EnableModAsync(n, c),
            DisableFramework = _ => { },
            EnableFramework = _ => { },
            DisableDirectInjectProxy = _ => { },
            EnableDirectInjectProxy = _ => { },
        };
        Assert.True((await VanillaLaunch.StepAsideAsync(c.DataDir, ops)).Success);
        Assert.True((await VanillaLaunch.RestoreAsync(c.DataDir, ops)).Success);
        Assert.Equal(original, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public async Task Disable_all_then_Enable_all_gives_the_original_bytes_back()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(Trio, "W.esp", "A.esp", "B.esp");
        var original = File.ReadAllBytes(PluginsPath);
        await Scanner.SetAllModsAsync(false, c);
        await Scanner.SetAllModsAsync(true, c);
        Assert.Equal(original, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public async Task A_bethesda_game_outside_scope_toggles_exactly_as_before_and_never_reads_Plugins_txt()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*MyMod.esp\n", "MyMod.esp");
        File.Delete(Path.Combine(GameRoot, "SkyrimSE.exe"));
        c = Scanner.GameContext(c.Game);
        await Scanner.DisableModAsync("MyMod", c);
        Assert.Contains("*MyMod.esp", Txt());
    }

    [Fact]
    public async Task A_move_that_fails_after_Plugins_txt_was_written_puts_every_file_and_the_list_back()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n*MyMod.esp\n", "A.esp", "MyMod.esp");
        File.WriteAllText(Path.Combine(Data, "MyMod.bsa"), "archive");
        var txt = File.ReadAllBytes(PluginsPath);
        var esp = File.ReadAllBytes(Path.Combine(Data, "MyMod.esp"));
        // One of the row's files is held open, so its move fails after Plugins.txt was already rewritten.
        using (new FileStream(Path.Combine(Data, "MyMod.bsa"), FileMode.Open, FileAccess.Read, FileShare.None))
            await Assert.ThrowsAnyAsync<Exception>(() => Scanner.DisableModAsync("MyMod", c));
        Assert.Equal(txt, File.ReadAllBytes(PluginsPath));
        Assert.Equal(esp, File.ReadAllBytes(Path.Combine(Data, "MyMod.esp")));
        Assert.True(File.Exists(Path.Combine(Data, "MyMod.bsa")));
    }

    [Fact]
    public async Task A_holding_folder_that_cannot_be_made_leaves_Plugins_txt_as_it_was()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*MyMod.esp\n", "MyMod.esp");
        Directory.CreateDirectory(c.DisabledRoot);
        File.WriteAllText(Path.Combine(c.DisabledRoot, "MyMod"), "a file where the holding folder belongs");
        var txt = File.ReadAllBytes(PluginsPath);
        await Assert.ThrowsAnyAsync<Exception>(() => Scanner.DisableModAsync("MyMod", c));
        Assert.Equal(txt, File.ReadAllBytes(PluginsPath));
        Assert.True(File.Exists(Path.Combine(Data, "MyMod.esp")));
    }
}
