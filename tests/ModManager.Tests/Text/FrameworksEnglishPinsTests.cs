using System.Text;
using ModManager.Core;
using ModManager.Core.Frameworks;
using ModManager.Core.Text;
using ModManager.Core.LooseMods;
using ModManager.Core.Plugins;
using ModManager.Tests.Plugins;

namespace ModManager.Tests.Text;

/// <summary>
/// Every sentence the frameworks, UE4SS, loader-identity, load-order and Plugins.txt surfaces show a person (or the
/// agent), pinned in today's English before L2 PR 6 moves them into CoreStrings.resx. Whole-string Equal on each,
/// through the production entry point; none may change to pass. A pin that goes red after a conversion is a conversion
/// bug, never a reason to edit it.
///
/// <para>Groups, by method-name prefix: LoadOrder_, PluginsTxt_, FrameworkDeps_, FrameworkUsage_, FrameworkRegistry_,
/// LoaderIdentity_, ProxyLoader_, Ue4ss_, BepInEx_. Em dashes are written as escapes so no editor can fold them.</para>
///
/// <para>Not reachable from a public entry point without a src change, and so not pinned here (the conversion task
/// pins each at table level):
/// <c>Scanner.cs:1630</c>'s throw of <c>LoadOrderSupport.BethesdaReason</c> (it is unreachable in practice: <c>For</c>
/// only picks the PluginsTxt mechanism when a sync exists, and that is the one case where Scanner needs the throw), so
/// the sentence is pinned through <c>LoadOrderSupport.For(...).Reason</c> and the constant instead;
/// <c>FrameworkDeps.Describe</c>'s <c>"part"</c> fallback for an unnamed component (no catalog entry has one, and the
/// record's constructor is the only way in, so it is pinned here by building the record, which is a public entry
/// point);
/// <c>Ue4ssAutoLocation.LocationLabel</c> (dead, never shown).</para>
/// </summary>
public class FrameworksEnglishPinsTests
{
    private const string Dash = "—";

    // ---------------------------------------------------------------------------------------------
    // LoadOrderSupport: the two reasons
    // ---------------------------------------------------------------------------------------------

    private static GameContext PluginGameNoSync()
        => Scanner.GameContext(new GameEntry
        {
            Id = "ba2", GameName = "Fo4", Engine = "custom", GameRoot = TestSupport.TempDir("mmb-fw-pin-"),
            FileExtensions = new[] { "ba2" }, GroupingRule = "filename_no_ext",
            DataDir = TestSupport.TempDir("mmb-fw-pin-data-"),
        });

    [Fact]
    public void LoadOrder_the_bethesda_reason_is_this_sentence()
    {
        const string english = "626 arranges plugins through Plugins.txt on Skyrim Special Edition, Fallout 4 and Starfield. On this game it won't rename them, because the game would stop finding them.";
        Assert.Equal(english, LoadOrderSupport.BethesdaReason);
        var support = LoadOrderSupport.For(PluginGameNoSync());
        Assert.Equal(LoadOrderMechanism.NotSupported, support.Mechanism);
        Assert.Equal(english, support.Reason);
    }

    [Fact]
    public void LoadOrder_the_independent_reason_is_this_sentence()
    {
        const string english = "Load order doesn't apply to these mods " + Dash + " they load independently.";
        Assert.Equal(english, LoadOrderSupport.IndependentReason);
        var support = LoadOrderSupport.For(PluginGameNoSync(), loadsIndependently: true);
        Assert.Equal(LoadOrderMechanism.NotSupported, support.Mechanism);
        Assert.Equal(english, support.Reason);
    }

    // ---------------------------------------------------------------------------------------------
    // LoadOrderUndoPlan.Describe: stuck (collision / mirror x one / many), prefix line, applied line
    // ---------------------------------------------------------------------------------------------

    private static LoadOrderUndoItem Free(string from, string to)
        => new("mods", from, to, new[] { "d" }, Collision: false);

    private static LoadOrderUndoItem Collides(string from, string to)
        => new("mods", from, to, new[] { "d" }, Collision: true, Taken: to);

    private static LoadOrderUndoItem Mirrored(string from, string to)
        => new("mods", from, to, new[] { "d" }, Collision: false, MirrorHeldBy: "Vortex");

    [Fact]
    public void LoadOrder_a_mirror_held_by_an_unnamed_tool_reads_another_tool()
        => Assert.Equal("626 left this as it is: 0010__A.pak (a mirror folder is managed by another tool).",
            new LoadOrderUndoResult(0, new[] { new LoadOrderUndoItem("mods", "0010__A.pak", "A.pak", new[] { "d" }, Collision: false, MirrorHeldBy: "") },
                Array.Empty<(string File, string Error)>(), false).Describe());

    [Fact]
    public void LoadOrder_stuck_by_a_collision_says_the_name_is_taken_for_one()
        => Assert.Equal("1 file carries 626's load-order prefix, but its original name is taken; see the status for which.",
            new LoadOrderUndoPlan(new[] { Collides("0010__A.esp", "A.esp") }).Describe(pluginGame: true));

    [Fact]
    public void LoadOrder_stuck_by_a_collision_says_the_names_are_taken_for_two()
        => Assert.Equal("2 files carry 626's load-order prefix, but their original names are taken; see the status for which.",
            new LoadOrderUndoPlan(new[] { Collides("0010__A.esp", "A.esp"), Collides("0020__B.esp", "B.esp") }).Describe(pluginGame: true));

    [Fact]
    public void LoadOrder_stuck_by_a_mirror_says_626_cant_put_the_name_back_for_one()
        => Assert.Equal("1 file carries 626's load-order prefix, but 626 can't safely put its original name back; see the status for which.",
            new LoadOrderUndoPlan(new[] { Mirrored("0010__A.pak", "A.pak") }).Describe(pluginGame: false));

    [Fact]
    public void LoadOrder_stuck_by_a_mirror_says_626_cant_put_the_names_back_for_two()
        => Assert.Equal("2 files carry 626's load-order prefix, but 626 can't safely put their original names back; see the status for which.",
            new LoadOrderUndoPlan(new[] { Mirrored("0010__A.pak", "A.pak"), Mirrored("0020__B.pak", "B.pak") }).Describe(pluginGame: false));

    [Fact]
    public void LoadOrder_a_mix_of_collision_and_mirror_reads_as_the_mirror_form()
        => Assert.Equal("2 files carry 626's load-order prefix, but 626 can't safely put their original names back; see the status for which.",
            new LoadOrderUndoPlan(new[] { Collides("0010__A.pak", "A.pak"), Mirrored("0020__B.pak", "B.pak") }).Describe(pluginGame: false));

    [Fact]
    public void LoadOrder_a_plugin_game_names_plugins_when_every_file_is_one()
    {
        Assert.Equal("1 plugin carries a load-order prefix from 626.",
            new LoadOrderUndoPlan(new[] { Free("0010__A.esp", "A.esp") }).Describe(pluginGame: true));
        Assert.Equal("2 plugins carry a load-order prefix from 626.",
            new LoadOrderUndoPlan(new[] { Free("0010__A.esp", "A.esp"), Free("0020__B.esm", "B.esm") }).Describe(pluginGame: true));
    }

    [Fact]
    public void LoadOrder_a_plugin_game_names_files_when_one_is_an_archive()
    {
        Assert.Equal("1 file carries a load-order prefix from 626.",
            new LoadOrderUndoPlan(new[] { Free("0010__A.bsa", "A.bsa") }).Describe(pluginGame: true));
        Assert.Equal("2 files carry a load-order prefix from 626.",
            new LoadOrderUndoPlan(new[] { Free("0010__A.esp", "A.esp"), Free("0020__A.bsa", "A.bsa") }).Describe(pluginGame: true));
    }

    [Fact]
    public void LoadOrder_a_pak_game_says_the_order_was_applied_in_one_and_many()
    {
        Assert.Equal("Load order applied by renaming 1 file. Undo puts the original name back.",
            new LoadOrderUndoPlan(new[] { Free("0010__A.pak", "A.pak") }).Describe(pluginGame: false));
        Assert.Equal("Load order applied by renaming 2 files. Undo puts the original names back.",
            new LoadOrderUndoPlan(new[] { Free("0010__A.pak", "A.pak"), Free("0020__B.pak", "B.pak") }).Describe(pluginGame: false));
    }

    // ---------------------------------------------------------------------------------------------
    // LoadOrderUndoResult.Describe
    // ---------------------------------------------------------------------------------------------

    private static LoadOrderUndoResult Undone(int renamed, LoadOrderUndoItem[] left, (string File, string Error)[]? failures = null)
        => new(renamed, left, failures ?? Array.Empty<(string, string)>(), LoadOrderCleared: false);

    [Fact]
    public void LoadOrder_undo_with_nothing_to_do_says_no_files_carry_the_prefix()
        => Assert.Equal("No files carry 626's load-order prefix.", Undone(0, Array.Empty<LoadOrderUndoItem>()).Describe());

    [Fact]
    public void LoadOrder_undo_says_how_many_files_lost_the_prefix_in_one_and_many()
    {
        Assert.Equal("Removed 626's prefix from 1 file.", Undone(1, Array.Empty<LoadOrderUndoItem>()).Describe());
        Assert.Equal("Removed 626's prefix from 4 files.", Undone(4, Array.Empty<LoadOrderUndoItem>()).Describe());
    }

    [Fact]
    public void LoadOrder_undo_leaves_one_file_and_says_why_for_a_collision_and_a_mirror()
    {
        Assert.Equal("626 left this as it is: 0010__A.esp (A.esp already exists).",
            Undone(0, new[] { Collides("0010__A.esp", "A.esp") }).Describe());
        Assert.Equal("626 left this as it is: 0010__A.pak (a mirror folder is managed by Vortex).",
            Undone(0, new[] { Mirrored("0010__A.pak", "A.pak") }).Describe());
    }

    [Fact]
    public void LoadOrder_undo_leaves_many_files_and_says_why()
        => Assert.Equal("626 left these as they are: 0010__A.esp (A.esp already exists), 0020__B.pak (a mirror folder is managed by Vortex).",
            Undone(0, new[] { Collides("0010__A.esp", "A.esp"), Mirrored("0020__B.pak", "B.pak") }).Describe());

    [Fact]
    public void LoadOrder_undo_that_renamed_some_and_left_some_joins_the_two_sentences_with_a_space()
        => Assert.Equal("Removed 626's prefix from 2 files. 626 left this as it is: 0010__A.esp (A.esp already exists).",
            Undone(2, new[] { Collides("0010__A.esp", "A.esp") }).Describe());

    [Fact]
    public void LoadOrder_undo_failures_ride_in_the_left_list_with_the_message_as_it_is()
        => Assert.Equal("626 left this as it is: 0010__A.pak (Access denied.).",
            Undone(0, Array.Empty<LoadOrderUndoItem>(), new[] { ("0010__A.pak", "Access denied.") }).Describe());

    // ---------------------------------------------------------------------------------------------
    // LoadOrderApplyResult.Describe
    // ---------------------------------------------------------------------------------------------

    private static readonly LoadOrderSupport Prefix = new(LoadOrderMechanism.PrefixRename, null);

    [Fact]
    public void LoadOrder_apply_shows_a_refusal_whole()
        => Assert.Equal("Whole sentence.", new LoadOrderApplyResult(Prefix, 0, Array.Empty<(string, string)>(), false, "Whole sentence.").Describe());

    [Fact]
    public void LoadOrder_apply_on_an_unsupported_game_says_its_reason()
        => Assert.Equal(LoadOrderSupport.BethesdaReason,
            new LoadOrderApplyResult(LoadOrderSupport.For(PluginGameNoSync()), 0, Array.Empty<(string, string)>(), false).Describe());

    [Fact]
    public void LoadOrder_apply_on_an_unsupported_game_with_no_reason_falls_back_to_the_independent_sentence()
        => Assert.Equal("Load order doesn't apply to these mods " + Dash + " they load independently.",
            new LoadOrderApplyResult(new LoadOrderSupport(LoadOrderMechanism.NotSupported, null), 0, Array.Empty<(string, string)>(), false).Describe());

    [Fact]
    public void LoadOrder_apply_that_saved_nothing_says_what_it_did_not_apply_and_why()
        => Assert.Equal("626 didn't apply the load order: A (the folder is read-only.), B (a mirror is managed).",
            new LoadOrderApplyResult(Prefix, 0, new[] { ("A", "the folder is read-only."), ("B", "a mirror is managed") }, false).Describe());

    [Fact]
    public void LoadOrder_apply_that_left_nothing_says_applied()
        => Assert.Equal("Load order applied.", new LoadOrderApplyResult(Prefix, 3, Array.Empty<(string, string)>(), true).Describe());

    [Fact]
    public void LoadOrder_apply_that_left_one_mod_says_this_mod_as_it_is()
        => Assert.Equal("Load order applied. 626 left this mod as it is: A (a mirror is managed.).",
            new LoadOrderApplyResult(Prefix, 3, new[] { ("A", "a mirror is managed.") }, true).Describe());

    [Fact]
    public void LoadOrder_apply_that_left_many_mods_says_these_mods_as_they_are()
        => Assert.Equal("Load order applied. 626 left these mods as they are: A (a mirror is managed.), B (it already exists).",
            new LoadOrderApplyResult(Prefix, 3, new[] { ("A", "a mirror is managed."), ("B", "it already exists") }, true).Describe());

    // ---------------------------------------------------------------------------------------------
    // PluginsTxt: the three refusals, each through the production path that throws it
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void PluginsTxt_the_unsafe_name_sentence_is_this_text()
        => Assert.Equal("626 can't list \"Café.esp\" in Plugins.txt yet: its name has characters outside plain English letters and numbers.",
            PluginsTxt.UnsafeNameMessage("Café.esp"));

    [Fact]
    public void PluginsTxt_the_no_file_sentence_is_this_text()
        => Assert.Equal("Launch the game once first, so it creates its plugin list.", PluginsTxtFile.NoFileMessage);

    [Fact]
    public void PluginsTxt_the_running_sentence_names_the_game_or_says_the_game()
    {
        Assert.Equal("Close Skyrim Test first. It rewrites its plugin list when it exits, and that would undo this change.",
            PluginsTxtSync.RunningMessage("Skyrim Test"));
        Assert.Equal("Close the game first. It rewrites its plugin list when it exits, and that would undo this change.",
            PluginsTxtSync.RunningMessage(null));
        Assert.Equal("Close the game first. It rewrites its plugin list when it exits, and that would undo this change.",
            PluginsTxtSync.RunningMessage("  "));
    }

    /// <summary>A Skyrim SE install in a temp folder with its Plugins.txt under a fake LocalAppData: the real Scanner
    /// toggle path, the same fixture PluginsTxtToggleTests uses.</summary>
    internal sealed class SkyrimRig : IDisposable
    {
        private readonly string _root = TestSupport.TempDir("mmb-fw-pins-sky-");
        public string LocalAppData => Path.Combine(_root, "localappdata");
        public string PluginsPath => Path.Combine(LocalAppData, "Skyrim Special Edition MS", "Plugins.txt");
        public string Data => Path.Combine(_root, "game", "Data");
        public GameContext Context { get; }

        public SkyrimRig(params string[] mods)
        {
            var gameRoot = Path.Combine(_root, "game");
            Directory.CreateDirectory(Data);
            File.WriteAllText(Path.Combine(gameRoot, "SkyrimSE.exe"), "exe");
            File.WriteAllText(Path.Combine(gameRoot, "MicrosoftGame.config"), "<Game/>");
            File.WriteAllText(Path.Combine(Data, "Skyrim.esm"), "base");
            foreach (var m in mods) PluginFixture.Write(Path.Combine(Data, m));
            Directory.CreateDirectory(Path.GetDirectoryName(PluginsPath)!);
            File.WriteAllBytes(PluginsPath, Encoding.Latin1.GetBytes(PluginsTxtTests.RealHeader));
            var game = new GameEntry
            {
                Id = "sse-test", GameName = "Skyrim Test", Engine = "bethesda", GameRoot = gameRoot,
                FileExtensions = new[] { "esp", "esl", "esm", "bsa" }, GroupingRule = "filename_no_ext",
                DataDir = Path.Combine(_root, "data"),
                ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
            };
            Directory.CreateDirectory(game.DataDir!);
            Context = Scanner.GameContext(game);
        }

        public void Dispose() { try { Directory.Delete(_root, true); } catch { } }
    }

    [Fact]
    public async Task PluginsTxt_turning_on_a_non_ascii_plugin_is_refused_with_the_unsafe_name_sentence()
    {
        using var rig = new SkyrimRig("Café.esp");
        using var env = PluginsTxtEnvironment.Use(rig.LocalAppData);
        await Scanner.DisableModAsync("Café", rig.Context);
        var e = await Assert.ThrowsAsync<PluginsTxtException>(() => Scanner.EnableModWithOutcomeAsync("Café", rig.Context));
        Assert.Equal("626 can't list \"Café.esp\" in Plugins.txt yet: its name has characters outside plain English letters and numbers.", e.Message);
    }

    [Fact]
    public async Task PluginsTxt_turning_on_with_no_list_is_refused_with_the_launch_first_sentence()
    {
        using var rig = new SkyrimRig("MyMod.esp");
        using var env = PluginsTxtEnvironment.Use(rig.LocalAppData);
        await Scanner.DisableModAsync("MyMod", rig.Context);
        File.Delete(rig.PluginsPath);
        var e = await Assert.ThrowsAsync<PluginsTxtException>(() => Scanner.EnableModWithOutcomeAsync("MyMod", rig.Context));
        Assert.Equal("Launch the game once first, so it creates its plugin list.", e.Message);
    }

    [Fact]
    public async Task PluginsTxt_turning_off_while_the_game_runs_is_refused_with_the_close_first_sentence()
    {
        using var rig = new SkyrimRig("MyMod.esp");
        using var env = PluginsTxtEnvironment.Use(rig.LocalAppData, new PluginsTxtTestEnvironment.FixedProbe(true));
        var e = await Assert.ThrowsAsync<PluginsTxtException>(() => Scanner.DisableModAsync("MyMod", rig.Context));
        Assert.Equal("Close Skyrim Test first. It rewrites its plugin list when it exits, and that would undo this change.", e.Message);
    }

    [Fact]
    public async Task PluginsTxt_a_refusal_through_ErrorRemedy_is_its_own_sentence_with_no_tail()
    {
        using var rig = new SkyrimRig("Caf\u00e9.esp");
        using var env = PluginsTxtEnvironment.Use(rig.LocalAppData);
        await Scanner.DisableModAsync("Caf\u00e9", rig.Context);
        var e = await Assert.ThrowsAsync<PluginsTxtException>(() => Scanner.EnableModWithOutcomeAsync("Caf\u00e9", rig.Context));
        const string sentence = "626 can't list \"Caf\u00e9.esp\" in Plugins.txt yet: its name has characters outside plain English letters and numbers.";
        Assert.Equal(sentence, ErrorRemedy.Describe(e));
        Assert.Equal("Couldn't turn on X " + Dash + " " + sentence, ErrorRemedy.Describe(e, "Couldn't turn on X"));
    }

    // ---------------------------------------------------------------------------------------------
    // FrameworkDeps: the six notes, and Describe's unnamed-part fallback
    // ---------------------------------------------------------------------------------------------

    private static string Note(string name) => FrameworkDeps.Catalog.Single(d => d.Name == name).Note;

    [Fact]
    public void FrameworkDeps_the_ue4ss_note_is_this_sentence()
        => Assert.Equal("Required for Lua mods and Blueprint LogicMods paks. Plain content paks don't need it.", Note("UE4SS"));

    [Fact]
    public void FrameworkDeps_the_bepinex_note_is_this_sentence()
        => Assert.Equal("Unity plugin loader. Required for any .dll mod under BepInEx/plugins/.", Note("BepInEx"));

    [Fact]
    public void FrameworkDeps_the_smapi_note_is_this_sentence()
        => Assert.Equal("Stardew Valley mod loader. Required for any folder mod under Mods/ with a manifest.json.", Note("SMAPI"));

    [Fact]
    public void FrameworkDeps_the_mod_engine_2_note_is_this_sentence()
        => Assert.Equal("FromSoft folder-based mod loader. Required for /mod folder mods; not needed for direct-inject loose files.", Note("Mod Engine 2"));

    [Fact]
    public void FrameworkDeps_the_elden_mod_loader_note_is_this_sentence()
        => Assert.Equal("Elden Mod Loader " + Dash + " DLL proxy that direct-inject ER mods chain through (dinput8.dll). Only needed if you run a direct-inject mod that doesn't bring its own proxy; Seamless Co-op and ReShade do.",
            Note("Elden Mod Loader"));

    [Fact]
    public void FrameworkDeps_the_forge_or_fabric_note_is_this_sentence()
        => Assert.Equal("Minecraft mod loader. Forge OR Fabric " + Dash + " install whichever matches your modpack.", Note("Forge or Fabric"));

    [Fact]
    public void FrameworkDeps_the_catalog_holds_exactly_these_six_names_in_this_order()
        => Assert.Equal(new[] { "UE4SS", "BepInEx", "SMAPI", "Mod Engine 2", "Elden Mod Loader", "Forge or Fabric" },
            FrameworkDeps.Catalog.Select(d => d.Name).ToArray());

    [Fact]
    public void FrameworkDeps_describe_names_each_half_of_a_partial_install()
    {
        var dep = FrameworkDeps.Catalog.Single(d => d.Name == "UE4SS");
        var runtime = dep.Components[0];
        var loader = dep.Components[1];
        Assert.Equal("UE4SS " + Dash + " loader present, runtime missing",
            new FrameworkPresence(dep, new[] { loader }, new[] { runtime }).Describe());
        Assert.Equal("UE4SS " + Dash + " runtime present, loader missing",
            new FrameworkPresence(dep, new[] { runtime }, new[] { loader }).Describe());
        Assert.Equal("UE4SS", new FrameworkPresence(dep, Array.Empty<FrameworkComponent>(), new[] { runtime, loader }).Describe());
    }

    [Fact]
    public void FrameworkDeps_describe_calls_an_unnamed_component_a_part()
    {
        var dep = new FrameworkDep("x", "X", new[] { FrameworkComponent.Of("", "a.dll"), FrameworkComponent.Of("loader", "b.dll") }, "https://x", "note");
        Assert.Equal("X " + Dash + " part present, loader missing",
            new FrameworkPresence(dep, new[] { dep.Components[0] }, new[] { dep.Components[1] }).Describe());
    }

    // ---------------------------------------------------------------------------------------------
    // FrameworkUsage
    // ---------------------------------------------------------------------------------------------

    private string Ue4ssInstall(string? iniBody)
    {
        var installRoot = Path.Combine(TestSupport.TempDir("mmb-fw-usage-pin-"), "R5", "Binaries", "Win64");
        var ue = Path.Combine(installRoot, "ue4ss");
        Directory.CreateDirectory(Path.Combine(ue, "Mods"));
        if (iniBody is not null) File.WriteAllText(Path.Combine(ue, "UE4SS-settings.ini"), iniBody);
        return installRoot;
    }

    [Fact]
    public void FrameworkUsage_ue4ss_with_the_console_off_reads_these_four_lines()
    {
        var root = Ue4ssInstall("[General]\nHotReloadKey = F5\n[Debug]\nConsoleEnabled = 0\nGuiConsoleEnabled = 0\n");
        var usage = FrameworkUsage.Describe("ue4ss", root);
        Assert.Equal("UE4SS", usage.DisplayName);
        Assert.Equal("https://docs.ue4ss.com", usage.DocsUrl);
        Assert.Equal(new[]
        {
            "UE4SS loads with the game " + Dash + " just launch it normally. There's no separate .exe to run.",
            "Hot-reload Lua mods in-game: Ctrl + F5.",
            "Debug console: off " + Dash + " enable ConsoleEnabled in ue4ss/UE4SS-settings.ini to turn it on.",
            "Mods go in: " + Path.Combine(root, "ue4ss", "Mods"),
        }, usage.Lines.ToArray());
    }

    [Fact]
    public void FrameworkUsage_ue4ss_with_the_console_on_and_no_hot_reload_key_reads_the_defaults()
    {
        var root = Ue4ssInstall("[Debug]\nConsoleEnabled = 1\n");
        var usage = FrameworkUsage.Describe("ue4ss", root);
        Assert.Equal(new[]
        {
            "UE4SS loads with the game " + Dash + " just launch it normally. There's no separate .exe to run.",
            "Hot-reload Lua mods in-game: Ctrl + R.",
            "Debug console: on " + Dash + " it opens with the game.",
            "Mods go in: " + Path.Combine(root, "ue4ss", "Mods"),
        }, usage.Lines.ToArray());
    }

    [Fact]
    public void FrameworkUsage_ue4ss_with_no_settings_file_reads_the_same_defaults_with_the_console_off()
    {
        var root = Ue4ssInstall(null);
        Assert.Equal(new[]
        {
            "UE4SS loads with the game " + Dash + " just launch it normally. There's no separate .exe to run.",
            "Hot-reload Lua mods in-game: Ctrl + R.",
            "Debug console: off " + Dash + " enable ConsoleEnabled in ue4ss/UE4SS-settings.ini to turn it on.",
            "Mods go in: " + Path.Combine(root, "ue4ss", "Mods"),
        }, FrameworkUsage.Describe("ue4ss", root).Lines.ToArray());
    }

    [Fact]
    public void FrameworkUsage_an_unknown_framework_says_where_it_is_installed()
    {
        var usage = FrameworkUsage.Describe("smapi", Path.Combine("C:", "Games", "Stardew"));
        Assert.Equal("smapi", usage.DisplayName);
        Assert.Null(usage.DocsUrl);
        Assert.Equal(new[] { "Installed at: " + Path.Combine("C:", "Games", "Stardew") }, usage.Lines.ToArray());
    }

    // ---------------------------------------------------------------------------------------------
    // FrameworkRegistry: the two messages, at each of their two sites
    // ---------------------------------------------------------------------------------------------

    private static string GameData(out string fwDir, string id)
    {
        var data = TestSupport.TempDir("mmb-fw-reg-pin-");
        fwDir = Path.Combine(data, "frameworks", id);
        return data;
    }

    private static void WriteNullManifest(string fwDir)
    {
        Directory.CreateDirectory(fwDir);
        File.WriteAllText(Path.Combine(fwDir, "install.json"), "null");
    }

    [Fact]
    public void FrameworkRegistry_uninstall_with_no_manifest_says_so()
    {
        var data = GameData(out _, "ghost");
        var e = Assert.ThrowsAny<FileNotFoundException>(() => FrameworkRegistry.Uninstall(data, "ghost", data));
        Assert.Equal("No install manifest for framework 'ghost'.", e.Message);
    }

    [Fact]
    public void FrameworkRegistry_uninstall_with_a_null_manifest_says_it_could_not_parse_it()
    {
        var data = GameData(out var fwDir, "ghost");
        WriteNullManifest(fwDir);
        var e = Assert.ThrowsAny<CoreInvalidDataException>(() => FrameworkRegistry.Uninstall(data, "ghost", data));
        Assert.Equal("Couldn't parse manifest for 'ghost'.", e.Message);
    }

    [Fact]
    public void FrameworkRegistry_disable_and_enable_with_no_manifest_say_so()
    {
        var data = GameData(out _, "ghost");
        Assert.Equal("No install manifest for framework 'ghost'.",
            Assert.ThrowsAny<FileNotFoundException>(() => FrameworkRegistry.Disable(data, "ghost")).Message);
        Assert.Equal("No install manifest for framework 'ghost'.",
            Assert.ThrowsAny<FileNotFoundException>(() => FrameworkRegistry.Enable(data, "ghost")).Message);
    }

    [Fact]
    public void FrameworkRegistry_disable_and_enable_with_a_null_manifest_say_it_could_not_be_parsed()
    {
        var data = GameData(out var fwDir, "ghost");
        WriteNullManifest(fwDir);
        Assert.Equal("Couldn't parse manifest for 'ghost'.",
            Assert.ThrowsAny<CoreInvalidDataException>(() => FrameworkRegistry.Disable(data, "ghost")).Message);
        Assert.Equal("Couldn't parse manifest for 'ghost'.",
            Assert.ThrowsAny<CoreInvalidDataException>(() => FrameworkRegistry.Enable(data, "ghost")).Message);
    }

    // ---------------------------------------------------------------------------------------------
    // LoaderIdentity
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void LoaderIdentity_a_reshade_file_says_reshade_and_its_addons_will_not_load()
        => Assert.Equal("\"dxgi.dll\" is ReShade. ReShade and any addons that ride on it will not load.",
            LoaderIdentity.Consequence("dxgi.dll", "ReShade"));

    [Fact]
    public void LoaderIdentity_a_dlss_enabler_file_says_dlss_and_frame_generation_will_not_be_available()
        => Assert.Equal("\"version.dll\" is DLSS Enabler. DLSS and frame generation will not be available.",
            LoaderIdentity.Consequence("version.dll", "DLSS Enabler"));

    [Fact]
    public void LoaderIdentity_both_asi_matchers_say_every_asi_plugin_will_not_load()
    {
        Assert.Equal("\"dinput8.dll\" is Ultimate ASI Loader. Every .asi plugin in the game folder will not load.",
            LoaderIdentity.Consequence("dinput8.dll", "Ultimate ASI Loader"));
        Assert.Equal("\"winmm.dll\" is ASI Loader. Every .asi plugin in the game folder will not load.",
            LoaderIdentity.Consequence("winmm.dll", "ASI Loader"));
    }

    [Fact]
    public void LoaderIdentity_a_product_nobody_recognises_is_named_without_a_guess_at_its_role()
        => Assert.Equal("\"dinput8.dll\" is REFramework. Anything that rides on it will stop loading.",
            LoaderIdentity.Consequence("dinput8.dll", "REFramework"));

    [Fact]
    public void LoaderIdentity_a_file_that_says_nothing_about_itself_gets_the_honest_admission()
    {
        const string english = "\"version.dll\" is a loader other mods ride on. Several different loaders ship under this filename, so 626 can't tell which one this is from the file alone " + Dash + " anything depending on it will stop loading.";
        Assert.Equal(english, LoaderIdentity.Consequence("version.dll", null));
        Assert.Equal(english, LoaderIdentity.Consequence("version.dll", "  "));
        Assert.Equal(english, LoaderIdentity.Consequence("version.dll", "-"));
    }

    [Fact]
    public void LoaderIdentity_the_label_has_three_forms()
    {
        Assert.Equal("version.dll (loader)", LoaderIdentity.Label("version.dll", null, null));
        Assert.Equal("dxgi.dll " + Dash + " ReShade", LoaderIdentity.Label("dxgi.dll", "ReShade", null));
        Assert.Equal("dxgi.dll " + Dash + " ReShade 6.7.3", LoaderIdentity.Label("dxgi.dll", "ReShade", "6.7.3"));
    }

    // ---------------------------------------------------------------------------------------------
    // ProxyLoaderRows
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void ProxyLoader_a_loader_no_one_can_name_reads_these_two_lines()
    {
        var row = Assert.Single(ProxyLoaderRows.Build(new[] { "dinput8.dll" }, null, null));
        Assert.Equal("dinput8.dll " + Dash + " mod loader", row.DisplayName);
        Assert.Equal("Loaded into the game by Windows on every start. 626 did not install this " + Dash + " several different loaders ship under this filename, so it can't be named from the file alone. Turning it off steps the file aside; mods that ride on it will stop loading.",
            row.Description);
    }

    [Fact]
    public void ProxyLoader_a_loader_named_from_its_sibling_reads_these_two_lines()
    {
        var row = Assert.Single(ProxyLoaderRows.Build(new[] { "dinput8.dll" }, null, null, new[] { "reframework" }));
        Assert.Equal("REFramework (dinput8.dll)", row.DisplayName);
        Assert.Equal("REFramework " + Dash + " loaded into the game by Windows on every start, and what the mods here ride on. 626 did not install this, so it isn't tracked for updates. Turning it off steps the file aside; every mod that needs it will stop loading.",
            row.Description);
    }

    [Fact]
    public void ProxyLoader_elden_mod_loader_and_reshade_are_named_the_same_way()
    {
        var eml = Assert.Single(ProxyLoaderRows.Build(new[] { "dinput8.dll" }, null, null, new[] { "mod_loader_config.ini" }));
        Assert.Equal("Elden Mod Loader (dinput8.dll)", eml.DisplayName);
        Assert.Equal("Elden Mod Loader " + Dash + " loaded into the game by Windows on every start, and what the mods here ride on. 626 did not install this, so it isn't tracked for updates. Turning it off steps the file aside; every mod that needs it will stop loading.", eml.Description);
        var reshade = Assert.Single(ProxyLoaderRows.Build(new[] { "dxgi.dll" }, null, null, new[] { "reshade-shaders" }));
        Assert.Equal("ReShade (dxgi.dll)", reshade.DisplayName);
    }

    // ---------------------------------------------------------------------------------------------
    // Ue4ssBuiltins
    // ---------------------------------------------------------------------------------------------

    public static IEnumerable<object[]> Builtins()
    {
        yield return new object[] { "BPModLoaderMod", "Blueprint Mod Loader", "Loads Blueprint (LogicMods) pak mods. Required for blueprint mods to load. Ships with UE4SS." };
        yield return new object[] { "BPML_GenericFunctions", "BP ModLoader Generic Functions", "Helper library used by the Blueprint Mod Loader. Ships with UE4SS." };
        yield return new object[] { "ConsoleEnablerMod", "Console Enabler", "Enables the in-game Unreal console. Ships with UE4SS." };
        yield return new object[] { "ConsoleCommandsMod", "Console Commands", "Adds extra UE4SS console commands. Ships with UE4SS." };
        yield return new object[] { "CheatManagerEnablerMod", "Cheat Manager Enabler", "Enables Unreal's CheatManager so cheat commands work. Ships with UE4SS." };
        yield return new object[] { "LineTraceMod", "Line Trace", "Debug tool: line-traces to identify the object under your crosshair. Ships with UE4SS." };
        yield return new object[] { "SplitScreenMod", "Split Screen", "Enables local split-screen support. Ships with UE4SS." };
        yield return new object[] { "Keybinds", "Keybinds", "UE4SS's built-in keybind registration. Ships with UE4SS." };
        yield return new object[] { "ActorDumperMod", "Actor Dumper", "Debug tool: dumps actor data. Ships with UE4SS." };
        yield return new object[] { "jsbLuaProfilerMod", "Lua Profiler", "Profiles Lua mod performance. Ships with UE4SS." };
        yield return new object[] { "shared", "Shared (UE4SS internal)", "Shared Lua library imported by other UE4SS mods " + Dash + " not a standalone mod." };
    }

    [Theory]
    [MemberData(nameof(Builtins))]
    public void Ue4ss_each_builtin_reads_this_title_and_this_description(string folder, string title, string description)
    {
        var b = Ue4ssBuiltins.Lookup(folder)!;
        Assert.Equal(title, b.Title);
        Assert.Equal(description, b.Description);
        Assert.Equal("https://docs.ue4ss.com", b.DocsUrl);
    }

    [Fact]
    public void Ue4ss_the_catalog_holds_these_eleven_folders_and_no_others()
    {
        Assert.All(Builtins().Select(r => (string)r[0]), n => Assert.True(Ue4ssBuiltins.IsBuiltin(n)));
        Assert.False(Ue4ssBuiltins.IsBuiltin("SomeoneElsesMod"));
        Assert.Null(Ue4ssBuiltins.Lookup("SomeoneElsesMod"));
        // Case-insensitive on the folder name.
        Assert.Equal("Console Enabler", Ue4ssBuiltins.Lookup("consoleenablermod")!.Title);
    }

    // ---------------------------------------------------------------------------------------------
    // BepInExPlugins
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void BepInEx_turning_off_over_an_existing_disabled_copy_says_resolve_it_first()
    {
        var d = TestSupport.TempDir("mmb-fw-bep-pin-");
        File.WriteAllText(Path.Combine(d, "A.dll"), "NEW");
        File.WriteAllText(Path.Combine(d, "A.dll.disabled"), "OLD");
        var e = Assert.ThrowsAny<IOException>(() => BepInExPlugins.SetEnabled(d, "A", false));
        Assert.Equal("\"A\" already has a disabled copy " + Dash + " resolve it first.", e.Message);
    }
}
