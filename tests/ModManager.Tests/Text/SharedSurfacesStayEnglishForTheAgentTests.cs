using System.Globalization;
using System.Text.Json;
using ModManager.Core;
using ModManager.Core.Persistence;
using ModManager.Core.Text;
using ModManager.Mcp;
using ModManager.Mcp.Tools;

namespace ModManager.Tests.Text;

/// <summary>KnownGood and BrokenModLogs feed both the App's strip and the agent tool's get_what_changed. In the App's
/// process they follow the UI language; once the agent tool pins its culture they are plain English, from the same
/// table, even with the pseudo table in place.</summary>
[Collection("McpDataRoot")]   // register_game below writes through McpConfig.DataRoot
public class SharedSurfacesStayEnglishForTheAgentTests
{
    private static readonly DateTime Noon = new(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc);

    private static string Broken() => BrokenModLogs.Summary([new BrokenMod("Alpha", "a.log", Noon, "x")], Noon)!;
    private static string Changed() => new KnownGoodDiff(Noon, true, ["A"], [], []).Describe()!;

    [Fact]
    public void In_the_App_they_follow_the_UI_language()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.StartsWith("[", Broken());
        Assert.StartsWith("[", Changed());
    }

    [Fact]
    // Proves Pin plus Core only. The other links are McpCultureTests.The_agent_tool_pins_English_before_anything_else_runs
    // (Program calls Pin first) and McpCultureTests.Pin_sets_the_invariant_UI_culture.
    public void In_the_agent_tool_they_are_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            Assert.Equal("1 mod failed to start after the game's Nov 8 update: Alpha. They usually need a new release from their authors.", Broken());
            Assert.Equal("Since mods last loaded cleanly on Nov 8: the game updated; you turned on A.", Changed());
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    // get_game_shape hands GameShape.Of(game).Notes to the agent verbatim (ModTools.GetGameShape), so the notes are pinned
    // through GameShape.Of. Pre-conversion this holds because the sentences are literals; once they read the table it holds
    // because McpCulture.Pin() makes the table's English win over a German UI culture and a pseudo table.
    public void In_the_agent_tool_get_game_shape_notes_are_English()
    {
        var (game, _) = DiscoveryEnglishPinsTests.ScannerLoaderGame();
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            var notes = ModManager.Core.Discovery.GameShape.Of(game).Notes;

            Assert.Equal(new[]
            {
                "Loader present: REFramework (dinput8.dll) — sibling mods load from its folder, which the registration does not need to declare.",
                "No mod is inside a declared location — all 1 file(s) were found by the scanner lane instead. This is drift, not damage: the mods load normally; the registration simply describes a mechanism this install does not use.",
            }, notes);
            Assert.All(notes, n => Assert.DoesNotContain("[", n));
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    // The EA write refusal reaches the agent through SaveModTools (installBlocked, detail) and IntakeTools (writeRefusal).
    // Pinned as literal text first: today every test compares the constant to itself, which would stay green if the
    // sentence started reading the table under a German culture.
    public void In_the_agent_tool_the_ea_save_refusal_is_English()
    {
        var ea = new GameEntry { Id = "college-football-27", GameName = "college-football-27", Engine = "frostbite", EaContentId = "16425899" };
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            const string notice = "Backups only. This game's saves sync to EA's cloud, so the launcher doesn't write into them yet.";
            const string refusal = notice + " Nothing was changed.";

            Assert.Equal(refusal, SaveWritePolicy.EaRefusal);
            Assert.Equal(refusal, SaveWritePolicy.Refusal(ea));
            Assert.Equal(notice, SaveWritePolicy.EaNotice);
            Assert.Equal(notice, SaveWritePolicy.Notice(ea));
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    // The stale-loader sentence reaches the agent through get_game_shape too, with the "checked" suffix only when the user
    // marked loaders checked against this build. Same pin as above, both branches.
    public void In_the_agent_tool_the_stale_loader_note_is_English_checked_and_unchecked()
    {
        var (game, _) = DiscoveryEnglishPinsTests.ScannerLoaderGame(withExe: true);
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            const string stale =
                "REFramework (dinput8.dll, 2025-03-10) is older than the game's executable (Pin.exe, 2026-08-17). "
                + "REFramework usually needs a new release after a game patch; if the game has been patched since you installed it, "
                + "update it before launching (https://github.com/praydog/REFramework/releases).";

            Assert.Equal(stale, ModManager.Core.Discovery.GameShape.Of(game).Notes[1]);

            game.LoaderCheckedExeUtc = new DateTime(2026, 8, 17, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
            var checkedNotes = ModManager.Core.Discovery.GameShape.Of(game).Notes;

            Assert.Equal(stale + " The user marked loaders as checked against this build.", checkedNotes[1]);
            Assert.All(checkedNotes, n => Assert.DoesNotContain("[", n));
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    // A Plugins.txt refusal reaches the agent through set_mod_enabled and intake (ErrorRemedy.Describe, SkippedItem.Reason).
    // Thrown by the production toggle path, then described under a pseudo table and a German UI culture with the pin on.
    public async Task In_the_agent_tool_a_plugins_txt_refusal_through_ErrorRemedy_is_English()
    {
        using var rig = new FrameworksEnglishPinsTests.SkyrimRig("Caf\u00e9.esp");
        using var env = ModManager.Core.Plugins.PluginsTxtEnvironment.Use(rig.LocalAppData);
        await Scanner.DisableModAsync("Caf\u00e9", rig.Context);
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            var e = await Assert.ThrowsAsync<ModManager.Core.Plugins.PluginsTxtException>(
                () => Scanner.EnableModWithOutcomeAsync("Caf\u00e9", rig.Context));
            const string sentence = "626 can't list \"Caf\u00e9.esp\" in Plugins.txt yet: its name has characters outside plain English letters and numbers.";

            Assert.Equal(sentence, e.Message);
            Assert.Equal(sentence, ErrorRemedy.Describe(e));
            Assert.Equal(sentence, ErrorRemedy.DescribeEnglish(e));
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    // list_mods hands the agent each row's DisplayName as displayTitle (ModTools). Today the proxy row's title and a UE4SS
    // built-in's title are literals, so this holds trivially; it is here to stay green once the neighbouring sentences
    // read the table.
    public void In_the_agent_tool_a_proxy_row_and_a_ue4ss_builtin_title_are_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            var unnamed = Assert.Single(ProxyLoaderRows.Build(new[] { "dinput8.dll" }, null, null));
            var named = Assert.Single(ProxyLoaderRows.Build(new[] { "dinput8.dll" }, null, null, new[] { "reframework" }));

            Assert.Equal("dinput8.dll \u2014 mod loader", unnamed.DisplayName);
            Assert.Equal("REFramework (dinput8.dll)", named.DisplayName);
            Assert.Equal("Console Enabler", Ue4ssBuiltins.Lookup("ConsoleEnablerMod")!.Title);
            Assert.Equal("Shared (UE4SS internal)", Ue4ssBuiltins.Lookup("shared")!.Title);
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    // A busy games.json reaches the agent through register_game (ErrorRemedy.Describe at GameWriteTools, the add's catch).
    public void In_the_agent_tool_a_registry_busy_refusal_through_ErrorRemedy_is_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            var e = RegistrationEnglishPinsTests.RegistryBusy();
            const string english = "Another launcher window is saving its game list. Nothing was changed; try again. If it keeps happening, try again after a Refresh.";

            Assert.Equal(english, ErrorRemedy.Describe(e));
            Assert.Equal(english, ErrorRemedy.DescribeEnglish(e));
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    // A held per-game state file refuses any agent write that saves it (set_mod_enabled, apply_loadout, intake).
    public void In_the_agent_tool_an_ensure_writable_refusal_through_ErrorRemedy_is_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            var e = RegistrationEnglishPinsTests.HeldFileRefusal();
            const string english = "626 couldn't read metadata.json, so it won't save over it until it can. If it keeps happening, try again after a Refresh.";

            Assert.Equal(english, ErrorRemedy.Describe(e));
            Assert.Equal(english, ErrorRemedy.DescribeEnglish(e));
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    // register_game persists the entry's windowTitle. It is data in games.json, so it never follows the table or a German UI.
    public void In_the_agent_tool_register_game_persists_the_English_window_title()
    {
        var root = TestSupport.TempDir("mmb-agent-regtitle-");
        var savedDataRoot = McpConfig.DataRoot;
        McpConfig.DataRoot = Path.Combine(root, "appdata");
        var gameRoot = Path.Combine(root, "Valheim");
        Directory.CreateDirectory(Path.Combine(gameRoot, "BepInEx", "plugins"));
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            var r = JsonSerializer.SerializeToElement(GameWriteTools.RegisterGame("Valheim", gameRoot));
            Assert.True(r.GetProperty("ok").GetBoolean(), r.GetRawText());

            var entry = Assert.Single(RegistryStore.Load(McpConfig.DataRoot).Games);
            Assert.Equal("Valheim", entry.GameName);
            Assert.Equal("Valheim Mod Launcher", entry.WindowTitle);
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
            McpConfig.DataRoot = savedDataRoot;
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    // register_game returns launchTargets[].label to the agent and persists the same labels to games.json. They are data
    // (the library check compares them by value), so they stay English whatever the table and the UI culture are.
    public void In_the_agent_tool_register_game_returns_and_persists_English_launch_labels()
    {
        var root = TestSupport.TempDir("mmb-agent-launchlabels-");
        var savedDataRoot = McpConfig.DataRoot;
        McpConfig.DataRoot = Path.Combine(root, "appdata");
        var gameRoot = Path.Combine(root, "ELDEN RING");
        Directory.CreateDirectory(Path.Combine(gameRoot, "ModEngine"));
        File.WriteAllText(Path.Combine(gameRoot, "ModEngine", ModEngine2.LauncherExe), "exe");
        Directory.CreateDirectory(Path.Combine(gameRoot, "Game"));
        File.WriteAllText(Path.Combine(gameRoot, "Game", "ersc_launcher.exe"), "exe");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            var expected = new[] { "Play with mods (Mod Engine 2)", "Play (Seamless Co-op)", "Play vanilla (Steam)" };
            var r = JsonSerializer.SerializeToElement(GameWriteTools.RegisterGame("ELDEN RING", gameRoot, "fromsoft", "1245620"));
            Assert.True(r.GetProperty("ok").GetBoolean(), r.GetRawText());

            Assert.Equal(expected, r.GetProperty("launchTargets").EnumerateArray().Select(t => t.GetProperty("label").GetString()));
            var entry = Assert.Single(RegistryStore.Load(McpConfig.DataRoot).Games);
            Assert.Equal(expected, entry.LaunchTargets.Select(t => t.Label));
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
            McpConfig.DataRoot = savedDataRoot;
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    // list_themes returns each theme's ContrastReport as contrastWarnings. The ratio is formatted invariant in code and the
    // sentence is English for the agent, whatever the table, the UI culture or the formatting culture is.
    public void In_the_agent_tool_list_themes_contrast_warnings_are_English()
    {
        var root = TestSupport.TempDir("mmb-agent-contrast-");
        var savedDataRoot = McpConfig.DataRoot;
        McpConfig.DataRoot = Path.Combine(root, "appdata");
        var tokens = new Dictionary<string, string>(Themes.BuiltinThemes[Themes.DefaultThemeId].Tokens)
            { ["name"] = "Murk", ["text"] = "#111111", ["bg"] = "#111111" };
        Directory.CreateDirectory(Path.Combine(McpConfig.DataRoot, "themes"));
        File.WriteAllText(Path.Combine(McpConfig.DataRoot, "themes", "murk.json"), JsonSerializer.Serialize(tokens));
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        var wasFormat = CultureInfo.CurrentCulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var r = JsonSerializer.SerializeToElement(AppStateTools.ListThemes());
            var murk = r.GetProperty("themes").EnumerateArray().Single(t => t.GetProperty("id").GetString() == "murk");
            var warnings = murk.GetProperty("contrastWarnings").EnumerateArray().Select(w => w.GetString()).ToList();

            Assert.Contains("text on bg is 1.0:1 \u2014 below the 4.5:1 readability floor.", warnings);
            Assert.All(warnings, w => Assert.DoesNotContain("[", w));
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
            CultureInfo.CurrentCulture = wasFormat;
            McpConfig.DataRoot = savedDataRoot;
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    private static GameEntry SkyrimBaseGame(string root)
    {
        var gameRoot = Path.Combine(root, "Skyrim Special Edition");
        var data = Path.Combine(gameRoot, "Data");
        Directory.CreateDirectory(data);
        foreach (var f in new[] { "Skyrim.esm", "Update.esm", "MyMod.esp" })
            File.WriteAllText(Path.Combine(data, f), "bytes-of-" + f);
        File.WriteAllText(Path.Combine(gameRoot, "Skyrim.ccc"), "ccBGSSSE001-Fish.esm\r\n");
        var game = new GameEntry
        {
            Id = "skyrim-agent-pin", GameName = "Skyrim Pin", Engine = "bethesda", GameRoot = gameRoot,
            FileExtensions = new[] { "esp", "esl", "esm", "bsa" }, GroupingRule = "filename_no_ext",
            DataDir = Path.Combine(root, "data-skyrim"),
            ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
        };
        Directory.CreateDirectory(game.DataDir!);
        return game;
    }

    [Fact]
    // set_mod_enabled turning off a game file: the refusal is the row's detail, read by the agent. Pinned in English
    // under the pseudo table and a German UI, so it stays English once BaseGameFileException reads the table.
    public async Task In_the_agent_tool_set_mod_enabled_off_on_a_game_file_returns_the_English_detail()
    {
        var root = TestSupport.TempDir("mmb-agent-basefile-off-");
        var savedDataRoot = McpConfig.DataRoot;
        McpConfig.DataRoot = Path.Combine(root, "appdata");
        var game = SkyrimBaseGame(root);
        RegistryStore.Save(McpConfig.DataRoot, Registry.UpsertGame(Registry.EmptyRegistry(), game));
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            var result = JsonSerializer.SerializeToElement(await WriteTools.SetModEnabled(game.Id!, "Skyrim", enabled: false));

            Assert.False(result.GetProperty("ok").GetBoolean(), result.ToString());
            Assert.Equal("Skyrim.esm is part of the game, so 626 won't turn it off.", result.GetProperty("detail").GetString());
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
            McpConfig.DataRoot = savedDataRoot;
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    // uninstall_mod on a game file: the refusal reaches the agent through UninstallRefusal.EnglishMessage.
    public void In_the_agent_tool_uninstall_mod_on_a_game_file_returns_the_English_refusal()
    {
        var root = TestSupport.TempDir("mmb-agent-basefile-rm-");
        var savedDataRoot = McpConfig.DataRoot;
        McpConfig.DataRoot = Path.Combine(root, "appdata");
        var game = SkyrimBaseGame(root);
        RegistryStore.Save(McpConfig.DataRoot, Registry.UpsertGame(Registry.EmptyRegistry(), game));
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            var json = JsonSerializer.SerializeToElement(GameWriteTools.UninstallMod(game.Id!, "Skyrim", confirm: true));

            Assert.Equal("game_file", json.GetProperty("refusal").GetString());
            Assert.Equal("Skyrim.esm is part of the game, so 626 won't remove it.", json.GetProperty("detail").GetString());
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
            McpConfig.DataRoot = savedDataRoot;
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    // The no-mod-lane sentence reaches the agent twice: the intake refusal's detail and the dry run's blocked. Both stay
    // English under the pseudo table and a German UI, once the sentence reads the table.
    public void In_the_agent_tool_the_no_mod_lane_refusal_and_dry_run_blocked_are_English()
    {
        var root = TestSupport.TempDir("mmb-agent-nolane-");
        var savedDataRoot = McpConfig.DataRoot;
        McpConfig.DataRoot = Path.Combine(root, "appdata");
        var e = EnginePresets.BuildGameEntry(new GameInput { Id = "madden-nfl-27", Name = "Madden NFL 27", Engine = "frostbite", GameRoot = root }, null);
        e.DataDir = Path.Combine(root, "data-madden");
        RegistryStore.Save(McpConfig.DataRoot, Registry.UpsertGame(Registry.EmptyRegistry(), e));
        var drop = Path.Combine(root, "a.pak");
        File.WriteAllText(drop, "pak");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            const string sentence =
                "The launcher doesn't turn mods on or off for this game yet. It tracks the game and warns about its anti-cheat. "
                + "Mod tools for this game replace EA's anti-cheat launcher, which the launcher won't do.";

            var refused = JsonSerializer.SerializeToElement(IntakeTools.Intake("madden-nfl-27", new[] { drop }));
            Assert.Equal("refused", refused.GetProperty("refusal").GetString());
            Assert.Equal(sentence, refused.GetProperty("detail").GetString());

            var dry = JsonSerializer.SerializeToElement(IntakeTools.DryRunIntake("madden-nfl-27", new[] { drop }));
            Assert.Equal(sentence, dry.GetProperty("blocked").GetString());
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
            McpConfig.DataRoot = savedDataRoot;
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }
}
