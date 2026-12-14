using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;
using ModManager.Core.Persistence;

namespace ModManager.Tests.Text;

/// <summary>
/// Every sentence the registration, game-setup and persistence-edge surfaces show a person (or the agent), pinned in
/// today's English before L2 PR 7a moves them into CoreStrings.resx. Whole-string Equal on each, through the production
/// entry point; none may change to pass. A pin that goes red after a conversion is a conversion bug, never a reason to
/// edit it. Today's oddities are pinned as they are: the <c>''</c> for an unset engine, the dropped Clobbered tail when
/// <c>movedFrom</c> is null, the lowercase "the copy has extra files.". Em dashes are written as escapes so no editor can
/// fold them.
///
/// <para>Groups, by method-name prefix: RegistrationChange_, RegistrationRepair_, GameDefinition_, DataDirMove_,
/// DataDirMoveJournal_, RegistryStore_, DamagedFiles_, EnginePresets_, LibraryCheck_.</para>
///
/// <para>Not reachable from a public entry point without a src change: none. The three DataDirMove mismatch sentences are
/// forced through <c>Execute</c> by changing the source from inside the progress callback, after the last file is copied
/// and before the verify pass re-walks it.</para>
/// </summary>
public class RegistrationEnglishPinsTests
{
    private const string Dash = "\u2014";

    // ---------------------------------------------------------------------------------------------
    // RegistrationChange.Plan
    // ---------------------------------------------------------------------------------------------

    private static GameEntry Stored(string root) => new()
    {
        Id = "elden-ring", GameName = "ELDEN RING", Engine = "fromsoft", GameRoot = root,
        FileExtensions = Array.Empty<string>(), GroupingRule = "by_folder",
        ModLocations = new[] { new ModLocation("mods", "mods", "mod") },
    };

    private static GameEntry Copy(GameEntry g) => new()
    {
        Id = g.Id, GameName = g.GameName, Engine = g.Engine, GameRoot = g.GameRoot,
        FileExtensions = g.FileExtensions, GroupingRule = g.GroupingRule,
        ModLocations = g.ModLocations, UserSet = g.UserSet,
        SteamAppId = g.SteamAppId, RequiredLauncher = g.RequiredLauncher,
    };

    [Fact]
    public void RegistrationChange_the_id_change_blocker()
    {
        var stored = Stored(TestSupport.TempDir("regpin-"));
        var proposed = Copy(stored);
        proposed.Id = "renamed";

        var plan = RegistrationChange.Plan(stored, proposed);

        Assert.Equal(new[]
        {
            "A game's id cannot change once it is registered " + Dash + " it is how the launcher finds this game's "
            + "disabled mods, profiles, and installed tools. Rename the game instead; the id stays as it is.",
        }, plan.Blockers);
    }

    [Fact]
    public void RegistrationChange_the_blank_game_folder_blocker()
    {
        var stored = Stored(TestSupport.TempDir("regpin-"));
        var proposed = Copy(stored);
        proposed.GameRoot = "";

        var plan = RegistrationChange.Plan(stored, proposed);

        Assert.Equal(new[]
        {
            "A game folder is required " + Dash + " the launcher keeps this game's disabled mods and installed tools next to it.",
        }, plan.Blockers);
    }

    [Fact]
    public void RegistrationChange_the_missing_folder_blocker()
    {
        var stored = Stored(TestSupport.TempDir("regpin-"));
        var proposed = Copy(stored);
        proposed.GameRoot = Path.Combine(TestSupport.TempDir("regpin-new-"), "not-there");

        var plan = RegistrationChange.Plan(stored, proposed);

        Assert.Equal(new[] { $"There is no folder at {proposed.GameRoot}." }, plan.Blockers);
    }

    [Fact]
    public void RegistrationChange_the_blank_mod_folder_blocker()
    {
        var stored = Stored(TestSupport.TempDir("regpin-"));
        var proposed = Copy(stored);
        proposed.ModLocations = RegistrationChange.EditLocation(stored.ModLocations, 0, "   ");

        var plan = RegistrationChange.Plan(stored, proposed);

        Assert.Equal(new[]
        {
            "A mod folder can't be blank. Type the folder your mods go in, relative to the game folder "
            + Dash + " or \".\" if they sit in the game folder itself.",
        }, plan.Blockers);
    }

    [Fact]
    public void RegistrationChange_the_engine_change_note()
    {
        var stored = Stored(TestSupport.TempDir("regpin-"));
        var proposed = Copy(stored);
        proposed.Engine = "custom";

        var plan = RegistrationChange.Plan(stored, proposed);

        Assert.Equal(new[]
        {
            "Changing the engine from 'fromsoft' to 'custom' changes which defaults this game is compared against, "
            + "so it can change whether future definition updates reach it.",
        }, plan.Notes);
    }

    [Fact]
    public void RegistrationChange_the_engine_change_note_with_no_stored_engine_prints_empty_quotes()
    {
        var stored = Stored(TestSupport.TempDir("regpin-"));
        stored.Engine = null;
        var proposed = Copy(stored);
        proposed.Engine = "custom";

        var plan = RegistrationChange.Plan(stored, proposed);

        Assert.Equal(new[]
        {
            "Changing the engine from '' to 'custom' changes which defaults this game is compared against, "
            + "so it can change whether future definition updates reach it.",
        }, plan.Notes);
    }

    [Fact]
    public void RegistrationChange_the_game_folder_note()
    {
        var stored = Stored(TestSupport.TempDir("regpin-"));
        var proposed = Copy(stored);
        proposed.GameRoot = TestSupport.TempDir("regpin-new-");

        var plan = RegistrationChange.Plan(stored, proposed);

        Assert.Empty(plan.Blockers);
        Assert.Equal(new[]
        {
            "Changing the game folder does not re-check how this game launches. Use Re-detect afterwards if the Launch button stops working.",
        }, plan.Notes);
    }

    // ---------------------------------------------------------------------------------------------
    // RegistrationRepairText
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void RegistrationRepair_saved()
        => Assert.Equal("Saved.", RegistrationRepairText.Saved);

    [Fact]
    public void RegistrationRepair_saved_but_the_old_folder_remains()
        => Assert.Equal(
            @"Saved. The old launcher data folder at D:\old could not be removed and may be partly deleted; "
            + @"this game now reads its data from E:\new, which was verified complete, so check the old folder before you remove it.",
            RegistrationRepairText.SavedOldFolderRemains(@"D:\old", @"E:\new"));

    [Fact]
    public void RegistrationRepair_save_failed_after_the_move_when_the_old_folder_survived()
        => Assert.Equal(
            @"Your settings could not be saved, so nothing about this game changed, and its launcher data is still at D:\old "
            + @"where this game expects to find it. The copy at E:\new is the one that was verified complete, so compare the two "
            + "before you remove either.",
            RegistrationRepairText.SaveFailedAfterMove(@"D:\old", @"E:\new", sourceSurvived: true));

    [Fact]
    public void RegistrationRepair_save_failed_after_the_move_when_it_did_not()
        => Assert.Equal(
            @"Your settings could not be saved, and the launcher data could not be moved back. It is at E:\new; this game still expects it at D:\old.",
            RegistrationRepairText.SaveFailedAfterMove(@"D:\old", @"E:\new", sourceSurvived: false));

    private const string ClobberedHead =
        "Your settings were saved and then changed back by something else running at the same time. ";

    [Fact]
    public void RegistrationRepair_clobbered_with_nothing_moved()
        => Assert.Equal(
            ClobberedHead + @"This game now reads as being at C:\g\old with its launcher data at C:\d\old; you asked for C:\g\new and C:\d\new. "
            + "Nothing was moved. Open the setup again and re-apply the change.",
            RegistrationRepairText.Clobbered(@"C:\g\old", @"C:\d\old", @"C:\g\new", @"C:\d\new", null, null, sourceSurvived: false));

    [Fact]
    public void RegistrationRepair_clobbered_after_a_move()
        => Assert.Equal(
            ClobberedHead + @"This game now reads as being at C:\g\old with its launcher data at C:\d\old; you asked for C:\g\new and C:\d\new. "
            + @"This game's launcher data has already been moved to E:\new, so open the setup again and re-apply the change before using this game.",
            RegistrationRepairText.Clobbered(@"C:\g\old", @"C:\d\old", @"C:\g\new", @"C:\d\new", @"D:\old", @"E:\new", sourceSurvived: false));

    [Fact]
    public void RegistrationRepair_clobbered_after_a_move_that_left_the_old_folder()
        => Assert.Equal(
            ClobberedHead + @"This game now reads as being at C:\g\old with its launcher data at C:\d\old; you asked for C:\g\new and C:\d\new. "
            + @"This game's launcher data has already been moved to E:\new, so open the setup again and re-apply the change before using this game."
            + @" The old folder at D:\old could not be removed and may be partly deleted; the copy at E:\new is the one that was verified complete.",
            RegistrationRepairText.Clobbered(@"C:\g\old", @"C:\d\old", @"C:\g\new", @"C:\d\new", @"D:\old", @"E:\new", sourceSurvived: true));

    [Fact]
    public void RegistrationRepair_clobbered_says_not_set_for_a_missing_or_blank_path()
        => Assert.Equal(
            ClobberedHead + "This game now reads as being at not set with its launcher data at not set; you asked for not set and C:\\d\\new. "
            + "Nothing was moved. Open the setup again and re-apply the change.",
            RegistrationRepairText.Clobbered(null, "   ", "", @"C:\d\new", null, null, sourceSurvived: false));

    [Fact]
    public void RegistrationRepair_clobbered_drops_the_old_folder_tail_when_the_source_survived_but_movedFrom_is_null()
        => Assert.Equal(
            ClobberedHead + @"This game now reads as being at C:\g\old with its launcher data at C:\d\old; you asked for C:\g\new and C:\d\new. "
            + @"This game's launcher data has already been moved to E:\new, so open the setup again and re-apply the change before using this game.",
            RegistrationRepairText.Clobbered(@"C:\g\old", @"C:\d\old", @"C:\g\new", @"C:\d\new", null, @"E:\new", sourceSurvived: true));

    // ---------------------------------------------------------------------------------------------
    // GameDefinitionImport
    // ---------------------------------------------------------------------------------------------

    private static string Only(GameDefinitionImportResult r) => Assert.Single(r.Errors);

    [Fact]
    public void GameDefinition_expected_an_array()
    {
        var r = Assert.Single(GameDefinitionImport.LoadMany("{}"));
        Assert.Equal("Expected a JSON array of profiles.", Only(r));
    }

    [Fact]
    public void GameDefinition_not_valid_json_from_load_many()
    {
        // The JsonException text is the runtime's; the prefix is ours. Pinned whole and against the exception itself.
        var expected = "Not valid JSON: " + JsonMessage(() => System.Text.Json.JsonDocument.Parse("[1,"));
        var r = Assert.Single(GameDefinitionImport.LoadMany("[1,"));
        Assert.Equal(expected, Only(r));
        Assert.Equal(
            "Not valid JSON: Expected start of a property name or value, but instead reached end of data. LineNumber: 0 | BytePositionInLine: 2.",
            Only(r));
    }

    [Fact]
    public void GameDefinition_not_valid_json_from_load()
    {
        var expected = "Not valid JSON: " + JsonMessage(() =>
            System.Text.Json.JsonSerializer.Deserialize<GameDefinitionDraft>("{not json",
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }));
        var r = GameDefinitionImport.Load("{not json");
        Assert.Equal(expected, Only(r));
        Assert.Equal(
            "Not valid JSON: 'n' is an invalid start of a property name. Expected a '\"'. Path: $ | LineNumber: 0 | BytePositionInLine: 1.",
            Only(r));
    }

    private static string JsonMessage(Action parse)
        => Assert.ThrowsAny<System.Text.Json.JsonException>(parse).Message;

    [Fact]
    public void GameDefinition_an_empty_profile()
        => Assert.Equal("Empty profile.", Only(GameDefinitionImport.Load("null")));

    [Fact]
    public void GameDefinition_missing_required_fields_each_named()
        => Assert.Equal(new[]
        {
            "Missing required field: name.",
            "Missing required field: engine.",
            "Missing required field: saveRoot.",
            "Missing required field: saveSubPath.",
        }, GameDefinitionImport.Load("{}").Errors);

    [Fact]
    public void GameDefinition_unknown_engine_lists_the_allowed_ids()
        => Assert.Equal(
            "Unknown engine 'quake'. Allowed: ue-pak, bethesda, minecraft, bepinex, smapi, source, melonloader, fromsoft, decima, custom, frostbite.",
            Only(GameDefinitionImport.Load(
                "{\"name\":\"G\",\"engine\":\"quake\",\"saveRoot\":\"AppData\",\"saveSubPath\":\"G\"}")));

    [Fact]
    public void GameDefinition_unknown_save_root_lists_the_allowed_roots()
        => Assert.Equal(
            "Unknown saveRoot 'Desktop'. Allowed: DocumentsMyGames, AppData, LocalAppData, SteamUserData, GameInstall.",
            Only(GameDefinitionImport.Load(
                "{\"name\":\"G\",\"engine\":\"custom\",\"saveRoot\":\"Desktop\",\"saveSubPath\":\"G\"}")));

    [Fact]
    public void GameDefinition_an_absolute_path_is_refused_naming_the_field()
        => Assert.Equal(
            "The modPath path must be relative (no absolute path, drive root, or '..'): C:\\Mods",
            Only(GameDefinitionImport.Load(
                "{\"name\":\"G\",\"engine\":\"custom\",\"saveRoot\":\"AppData\",\"saveSubPath\":\"G\",\"modPath\":\"C:\\\\Mods\"}")));

    [Fact]
    public void GameDefinition_a_steam_app_id_must_be_digits()
        => Assert.Equal(
            "steamAppId must be digits only: 12ab",
            Only(GameDefinitionImport.Load(
                "{\"name\":\"G\",\"engine\":\"custom\",\"saveRoot\":\"AppData\",\"saveSubPath\":\"G\",\"steamAppId\":\"12ab\"}")));

    // ---------------------------------------------------------------------------------------------
    // DataDirMove
    // ---------------------------------------------------------------------------------------------

    private static string Src(params string[] names)
    {
        var d = TestSupport.TempDir("ddmpin-src-");
        foreach (var n in names) TestSupport.Write(Path.Combine(d, n), n);
        return d;
    }

    [Fact]
    public void DataDirMove_the_already_launcher_data_refusal()
    {
        var from = Src("a.txt");
        var to = TestSupport.TempDir("ddmpin-to-");
        TestSupport.Write(Path.Combine(to, "occupied.txt"), "x");

        Assert.Equal(
            "There is already launcher data in that location. Move or remove it first " + Dash
            + " merging two data folders would leave no way to tell the two games' files apart.",
            DataDirMove.Plan(from, to).Refusal);
    }

    [Fact]
    public void DataDirMove_the_space_refusal_with_fixed_byte_counts()
    {
        var payload = 40L << 30;
        var space = SpaceCheck.Evaluate(@"D:\", payload, 2L << 30);

        Assert.Equal(
            @"Moving 40,960 MB to D:\ needs 45,056 MB free, and there is 2,048 MB. Free up some space and try again.",
            DataDirMove.SpaceRefusal(payload, space));
    }

    [Fact]
    public void DataDirMove_the_in_use_sentence()
    {
        var from = Src("a.txt", "locked.txt");
        var to = Path.Combine(TestSupport.TempDir("ddmpin-to-"), "moved");
        var forced = DataDirMove.Plan(from, to) with { Kind = DataDirMoveKind.CopyVerifyDelete };

        DataDirMoveResult result;
        using (File.Open(Path.Combine(from, "locked.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
            result = DataDirMove.Execute(forced);

        Assert.Equal(
            "One of these files is in use, so nothing was moved. Close the game and any tool that has its folder open, then try again.",
            result.Error);
    }

    /// <summary>Runs after the last file is copied and before Verify re-walks the source.</summary>
    private sealed class AfterLastCopy(Action change) : IProgress<(int Copied, int Total)>
    {
        public void Report((int Copied, int Total) value) { if (value.Copied == value.Total) change(); }
    }

    private static string MismatchError(Action<string> changeSource, params string[] names)
    {
        var from = Src(names);
        var to = TestSupport.TempDir("ddmpin-to-");   // exists and empty: a copy, not a rename
        var plan = DataDirMove.Plan(from, to);
        Assert.Equal(DataDirMoveKind.CopyVerifyDelete, plan.Kind);

        var result = DataDirMove.Execute(plan, new AfterLastCopy(() => changeSource(from)));

        Assert.False(result.Moved);
        return result.Error!;
    }

    [Fact]
    public void DataDirMove_a_file_that_landed_in_the_source_mid_copy_is_missing_from_the_copy()
        => Assert.Equal(
            "The copy did not match the original: late.txt is missing.",
            MismatchError(src => File.WriteAllText(Path.Combine(src, "late.txt"), "late"), "a.txt", "b.txt"));

    [Fact]
    public void DataDirMove_a_file_that_grew_in_the_source_mid_copy_is_a_different_size()
        => Assert.Equal(
            "The copy did not match the original: a.txt is a different size.",
            MismatchError(src => File.AppendAllText(Path.Combine(src, "a.txt"), "more"), "a.txt"));

    [Fact]
    public void DataDirMove_a_file_that_left_the_source_mid_copy_leaves_the_copy_with_extra_files()
        => Assert.Equal(
            "The copy did not match the original: the copy has extra files.",
            MismatchError(src => File.Delete(Path.Combine(src, "a.txt")), "a.txt", "b.txt"));

    // ---------------------------------------------------------------------------------------------
    // DataDirMoveJournal
    // ---------------------------------------------------------------------------------------------

    private static DataDirMoveRecord Record() => new("cp2077", @"D:\old", @"E:\new",
        new GameEntry { Id = "cp2077", GameName = "Cyberpunk 2077", Engine = "custom", DataDir = @"E:\new" }, DateTime.UtcNow);

    [Fact]
    public void DataDirMoveJournal_the_needs_you_message()
        => Assert.Equal(
            @"A change to Cyberpunk 2077's folders was interrupted, and its launcher data is in both D:\old and E:\new. "
            + @"The game still uses D:\old. Nothing was moved or deleted; if E:\new is the copy you want, "
            + "open the game's setup and point it there.",
            DataDirMoveJournal.NeedsYouMessage(Record(), "Cyberpunk 2077"));

    [Fact]
    public void DataDirMoveJournal_the_finished_message()
        => Assert.Equal(
            @"Finished an interrupted change to Cyberpunk 2077: its launcher data is in E:\new.",
            DataDirMoveJournal.FinishedMessage(Record(), "Cyberpunk 2077"));

    // ---------------------------------------------------------------------------------------------
    // RegistryStore
    // ---------------------------------------------------------------------------------------------

    /// <summary>The Busy refusal, forced by another process holding games.json's lock. Shared with the agent pins.</summary>
    internal static IOException RegistryBusy()
    {
        var root = TestSupport.TempDir("regpin-store-");
        RegistryStore.Save(root, Registry.EmptyRegistry());
        var lockPath = Path.GetFullPath(RegistryStore.PathFor(root)) + ".lock";
        using (new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            return Assert.ThrowsAny<IOException>(() =>
                RegistryStore.Update(root, reg => reg.ActiveGameId = "a", TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public void RegistryStore_busy()
        => Assert.Equal("Another launcher window is saving its game list. Nothing was changed; try again.", RegistryBusy().Message);

    [Fact]
    public void RegistryStore_an_unreadable_games_json()
    {
        var root = TestSupport.TempDir("regpin-store-");
        File.WriteAllText(RegistryStore.PathFor(root), "{ \"games\": [ { \"id\": \"a\" }, ");

        var e = Assert.ThrowsAny<IOException>(() => RegistryStore.Update(root, reg => reg.ActiveGameId = "a"));

        Assert.Equal(
            "Couldn't read the game list (games.json), so nothing was changed. If you edited it by hand, check it is valid JSON.",
            e.Message);
    }

    // ---------------------------------------------------------------------------------------------
    // DamagedFiles.EnsureWritable
    // ---------------------------------------------------------------------------------------------

    /// <summary>The refusal a save gets over a file 626 couldn't read, thrown by the production save. Shared with the agent pins.</summary>
    internal static IOException HeldFileRefusal()
    {
        var root = TestSupport.TempDir("regpin-damaged-");
        var gameRoot = Path.Combine(root, "game");
        Directory.CreateDirectory(gameRoot);
        var c = Scanner.GameContext(new GameEntry
        {
            Id = "t", GameName = "T", GameRoot = gameRoot,
            ModLocations = new[] { new ModLocation("mods", "mods", "mods") },
            FileExtensions = new[] { "pak" },
        });
        Scanner.SaveMetadata(c, new Dictionary<string, ModMeta> { ["modA"] = new ModMeta { Title = "A" } });
        try
        {
            using (new FileStream(c.MetadataPath, FileMode.Open, FileAccess.Read, FileShare.None))
                Scanner.LoadMetadata(c);   // unreadable: the file is held
            return Assert.ThrowsAny<IOException>(() => Scanner.SaveMetadata(c, new Dictionary<string, ModMeta>()));
        }
        finally { Scanner.LoadMetadata(c); }   // reads fine again: the hold is released
    }

    [Fact]
    public void DamagedFiles_the_ensure_writable_refusal()
        => Assert.Equal("626 couldn't read metadata.json, so it won't save over it until it can.", HeldFileRefusal().Message);

    // ---------------------------------------------------------------------------------------------
    // EnginePresets.BuildGameEntry (persisted defaults, never localized)
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void EnginePresets_the_default_window_title_is_the_name_and_mod_launcher()
    {
        var e = EnginePresets.BuildGameEntry(new GameInput { Name = "Valheim", Engine = "bepinex" }, null);
        Assert.Equal("Valheim", e.GameName);
        Assert.Equal("Valheim Mod Launcher", e.WindowTitle);
    }

    [Fact]
    public void EnginePresets_a_blank_name_falls_back_to_Game_with_the_id_game()
    {
        var e = EnginePresets.BuildGameEntry(new GameInput { Name = "", Engine = "custom" }, null);
        Assert.Equal("Game", e.GameName);
        Assert.Equal("game", e.Id);
        Assert.Equal("Game Mod Launcher", e.WindowTitle);
    }

    [Fact]
    public void EnginePresets_a_name_with_no_ascii_letters_gets_the_id_game()
    {
        var e = EnginePresets.BuildGameEntry(new GameInput { Name = "\u65e5\u672c\u8a9e", Engine = "custom" }, null);
        Assert.Equal("\u65e5\u672c\u8a9e", e.GameName);
        Assert.Equal("game", e.Id);
        Assert.Equal("\u65e5\u672c\u8a9e Mod Launcher", e.WindowTitle);
    }

    // ---------------------------------------------------------------------------------------------
    // LibraryChecker: the moved-game finding with a blocker (LC:157 splices plan.Blockers)
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void LibraryCheck_a_moved_game_the_plan_blocks_reads_the_whole_joined_line()
    {
        var oldRoot = Path.Combine(TestSupport.TempDir("regpin-lc-old-"), "ELDEN RING");
        var newRoot = Path.Combine(TestSupport.TempDir("regpin-lc-lib-"), "ELDEN RING");
        Directory.CreateDirectory(newRoot);
        var stored = new GameEntry { Id = "elden-ring", GameName = "ELDEN RING", Engine = "custom", GameRoot = oldRoot, SteamAppId = "1245620" };
        TestSupport.Write(Path.Combine(Scanner.DataDirForGame(stored), "disabled", "Held.dll"), "held");
        var proposed = stored.CloneShallow();
        proposed.GameRoot = newRoot;
        TestSupport.Write(Path.Combine(Scanner.DataDirForGame(proposed), "occupied.txt"), "x");

        var f = Assert.Single(LibraryChecker.Find(
            new GameRegistry { Games = new List<GameEntry> { stored } }, Array.Empty<GameManifestEntry>(),
            new[] { new InstalledGame("steam", "1245620", "ELDEN RING", newRoot) }));

        Assert.Equal(
            $"ELDEN RING's folder is gone from {oldRoot}, but it is installed at {newRoot}. "
            + "626 can't point it there yet: There is already launcher data in that location. Move or remove it first "
            + Dash + " merging two data folders would leave no way to tell the two games' files apart.",
            f.Problem);
    }
}
