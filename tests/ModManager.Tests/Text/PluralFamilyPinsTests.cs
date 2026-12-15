using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>
/// L6 Task 5. Every sentence whose English plural used to be built into one key ("file(s)", "1 files") is a plural
/// family, and these pins hold the English at counts 1, 2 and 21. The pin for 1 asserts the corrected English. The
/// App cannot run headless, so its pins format the table values by the category the count falls in, the way the call
/// does through <c>Loc.Plural</c>. The Core pins do the same against CoreStrings.resx.
/// </summary>
public class PluralFamilyPinsTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static IReadOnlyDictionary<string, string> AppEnglish() => Catalogs.AppCultures(Root())["en-US"];
    private static IReadOnlyDictionary<string, string> CoreEnglish() => Catalogs.CoreCultures(Root())["en-US"];

    private static string Fmt(IReadOnlyDictionary<string, string> table, string key, long n, params object[] args)
    {
        var category = Plurals.Category(CultureInfo.InvariantCulture, n);
        return string.Format(CultureInfo.InvariantCulture, table[$"{key}_{category}"], [n, .. args]);
    }

    private static string A(string key, long n, params object[] args) => Fmt(AppEnglish(), key, n, args);
    private static string C(string key, long n, params object[] args) => Fmt(CoreEnglish(), key, n, args);
    private static string S(long n) => n == 1 ? "" : "s";

    public static IEnumerable<object[]> Counts() => [[1], [2], [21]];

    // ---- the App ----

    [Theory, MemberData(nameof(Counts))]
    public void The_batch_prompt_names_its_games(int n)
        => Assert.Equal($"Batch prompt copied for {n} game{S(n)} — run it, paste the array back, then Apply all.", A("AddGame_BatchPromptCopied", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_framework_overwrite_warning_counts_its_files(int n)
        => Assert.Equal($"{n} existing file{S(n)} will be replaced and backed up to _626mods/<game>/frameworks/ue4ss/backup/. Replaced: a.dll, b.dll",
            A("FrameworkInstall_OverwriteWarning", n, "ue4ss", "a.dll, b.dll"));

    [Theory, MemberData(nameof(Counts))]
    public void The_game_setup_move_line_counts_its_files(int n)
        => Assert.Equal($"ask whether to move this game's launcher data ({n} file{S(n)}) from D:/old", A("GameSetup_MoveData", n, "D:/old"));

    [Theory, MemberData(nameof(Counts))]
    public void The_batch_added_status_counts_its_games(int n)
        => Assert.Equal(n == 1
            ? "Added 1 game. Use More -> Find existing mods on it to sweep for hand-installed mods."
            : $"Added {n} games. Use More -> Find existing mods on each to sweep for hand-installed mods.", A("Main_BatchAdded", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_move_data_head_counts_its_files(int n)
        => Assert.Equal($"You changed the game folder. This game's launcher data — disabled mods, profiles, saves, installed tools — is {n} file{S(n)} at D:/old.",
            A("Main_MoveDataHead", n, "D:/old"));

    [Theory, MemberData(nameof(Counts))]
    public void The_family_uninstall_counts_its_variants(int n)
        => Assert.Equal(n == 1
            ? "Permanently delete \"Mod\" and its variant? This removes the variant's files and can't be undone."
            : $"Permanently delete \"Mod\" and all {n} variants? This removes every variant's files and can't be undone.",
            A("Main_UninstallFamilyBody", n, "Mod"));

    [Theory, MemberData(nameof(Counts))]
    public void The_character_detail_counts_its_runes(int n)
        => Assert.Equal($"Lv 12  ·  {n} rune{S(n)}  ·  Samurai", A("Saves_CharacterDetail", n, 12, "Samurai"));

    [Fact]
    public void The_character_detail_groups_a_large_rune_count()
        => Assert.Equal("Lv 12  ·  1,234 runes  ·  Samurai", A("Saves_CharacterDetail", 1234, 12, "Samurai"));

    [Theory, MemberData(nameof(Counts))]
    public void The_scanned_no_slots_line_counts_its_save_files(int n)
        => Assert.Equal($"Scanned {n} save file{S(n)} — no editable character slots found. Slots are skipped when the MD5 doesn't match or every stat is zero.",
            A("Saves_ScannedNoSlots", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_name_budget_counts_its_bytes(int n)
    {
        Assert.Equal($"5 of {n} byte{S(n)}", A("Saves_BudgetUsed", n, 5));
        Assert.Equal($"5 of {n} byte{S(n)} - too long for the save", A("Saves_BudgetOver", n, 5));
    }

    [Theory, MemberData(nameof(Counts))]
    public void The_tool_removal_counts_its_files(int n)
        => Assert.Equal($"The launcher will undo its own install of Tool: it removes the {n} file{S(n)} it added to D:/g, and puts back anything it replaced when it installed. Mods that need it will stop loading until you install it again. Nothing else in the game folder is touched.",
            A("Tools_RemoveBody", n, "Tool", "D:/g"));

    [Theory, MemberData(nameof(Counts))]
    public void The_update_dialog_counts_the_files_it_adds(int n)
        => Assert.Equal($"Will also install {n} new file{S(n)}:", A("UpdateMods_AlsoInstall", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_updates_row_counts_its_files(int n)
        => Assert.Equal($"{n} file{S(n)} — a, b", A("UpdatesView_Files", n, "a, b"));

    [Theory, MemberData(nameof(Counts))]
    public void The_file_count_in_settings_agrees_with_its_count(int n)
        => Assert.Equal($"{n} file{S(n)}", A("Settings_FileCount", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_partial_set_back_counts_its_changes(int n)
        => Assert.Equal($"Made {n - 1} of {n} change{S(n)} back to your Jan 3 setup; A couldn't be changed (boom).", A("MainVm_PartialBack", n, n - 1, "Jan 3", "A", "boom"));

    [Theory, MemberData(nameof(Counts))]
    public void The_apply_failure_counts_its_changes(int n)
        => Assert.Equal($"Couldn't apply {n} change{S(n)}: x", A("MainVm_ApplyFailed", n, "x"));

    [Theory, MemberData(nameof(Counts))]
    public void The_vortex_fill_counts_its_mods(int n)
        => Assert.Equal($"Filled {n} Vortex mod{S(n)} from Nexus.", A("MainVm_FilledVortex", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_backfill_counts_its_mods_and_its_archives(int n)
    {
        Assert.Equal($"{n} Nexus archive{S(n)}", A("MainVm_NexusArchiveCount", n));
        Assert.Equal($"Backfilled 4 mod{S(4)} from {A("MainVm_NexusArchiveCount", n)}.", A("MainVm_Backfilled", 4, A("MainVm_NexusArchiveCount", n)));
        Assert.Equal($"Backfilled {n} mod{S(n)} from 7 Nexus archives.", A("MainVm_Backfilled", n, A("MainVm_NexusArchiveCount", 7)));
    }

    [Theory, MemberData(nameof(Counts))]
    public void The_scan_with_no_matches_counts_its_archives(int n)
        => Assert.Equal($"Scanned {n} archive{S(n)} — no Nexus matches (must be the ORIGINAL Nexus archive{S(n)} for this game).", A("MainVm_ScannedNoMatches", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_framework_install_status_counts_its_files(int n)
        => Assert.Equal($"Installed UE4SS ({n} file{S(n)} to D:/g).", A("MainVm_FrameworkInstalled", n, "UE4SS", "D:/g"));

    [Theory, MemberData(nameof(Counts))]
    public void The_data_move_progress_counts_its_total(int n)
        => Assert.Equal($"Moving launcher data: 0 of {n} file{S(n)}.", A("MainVm_MovingData", n, 0));

    /// <summary>The one-game form takes a whole sentence that already ends in its own period, so the form adds none: a
    /// period there would read "app..".</summary>
    [Fact]
    public void The_library_check_sentence_ends_in_one_period_in_both_forms()
    {
        Assert.Equal("626 corrected 1 game: Elden Ring launches through the Xbox app.", string.Format(CultureInfo.InvariantCulture, AppEnglish()["Library_CheckFixedSingle"], "Elden Ring launches through the Xbox app."));
        Assert.Equal("626 corrected 3 games: A, B and C.", A("Library_CheckFixed", 3, "A, B and C"));
    }

    /// <summary>The plural family always takes a list, so each of its forms ends the sentence itself: a language whose "one"
    /// category holds 21 (Russian) gets a list with its period, not a bare list.</summary>
    [Fact]
    public void The_library_check_plural_family_always_takes_a_list_and_ends_in_one_period()
    {
        var table = AppEnglish();
        foreach (var form in new[] { "one", "other" })
        {
            var s = string.Format(CultureInfo.InvariantCulture, table[$"Library_CheckFixed_{form}"], 21, "A, B and C");
            Assert.EndsWith("A, B and C.", s);
            Assert.DoesNotContain("..", s);
        }
        var source = File.ReadAllText(Path.Combine(Root(), "src", "ModManager.App", "ViewModels", "LibraryViewModel.cs"));
        Assert.Contains("Library_CheckFixedSingle", source);
        Assert.DoesNotContain("fixes.Count == 1 ? QuietSentence", source);
    }

    /// <summary>Three count keys that held a bare number with no family. The count is {0}; the English reads as it did,
    /// and "And N more." is a whole sentence now, not a lowercase tail.</summary>
    [Theory, MemberData(nameof(Counts))]
    public void The_and_more_tails_are_families_with_the_count_first(int n)
    {
        Assert.Equal($"A, B, C, D, and {n} more", A("Settings_LeftoverNamesAndMore", n, "A, B, C, D"));
        Assert.Equal($"And {n} more.", A("Saves_AndMore", n));
        Assert.Equal($"{n} skipped: elden-ring \u2014 the game is running.", C("ProfileRestore_Skipped", n, $"elden-ring \u2014 the game is running"));
    }

    // ---- Core ----

    [Theory, MemberData(nameof(Counts))]
    public void The_all_disabled_note_counts_its_mods(int n)
        => Assert.Equal(n == 1
            ? "1 mod is registered and is not currently placed on disk — it is switched off and held aside. Not the same as having no mods, and nothing here is missing: enabling it puts its files back."
            : $"{n} mods are registered and none is currently placed on disk — every one is switched off and held aside. Not the same as having no mods, and nothing here is missing: enabling any of them puts its files back.",
            C("Shape_AllDisabled", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_drift_note_counts_its_files_in_every_lane(int n)
    {
        foreach (var (key, lane) in new[]
        {
            ("Shape_Drift_ModEngine2", "Mod Engine 2 config"), ("Shape_Drift_DirectInject", "direct-inject"),
            ("Shape_Drift_LooseRoot", "loose-root"), ("Shape_Drift_Scanner", "scanner"),
        })
        {
            Assert.Equal(n == 1
                ? $"No mod is inside a declared location — the 1 file was found by the {lane} lane instead. This is drift, not damage: the mod loads normally; the registration simply describes a mechanism this install does not use."
                : $"No mod is inside a declared location — all {n} files were found by the {lane} lane instead. This is drift, not damage: the mods load normally; the registration simply describes a mechanism this install does not use.",
                C(key, n));
        }
    }

    [Theory, MemberData(nameof(Counts))]
    public void The_downloads_cap_counts_its_archives(int n)
        => Assert.Equal($"Checked the first 1 of {n} archive{S(n)} in that downloads folder — that's the per-run limit on Nexus hash lookups. Point at a smaller folder to check the rest.",
            C("Identify_Downloads_Capped", n, 1));

    [Theory, MemberData(nameof(Counts))]
    public void The_all_loaded_line_counts_its_loaders(int n)
        => Assert.Equal(n == 1 ? "Game started, and its loader loaded." : $"Game started, and all {n} loaders loaded.", C("LaunchVerification_AllLoaded", n, "Game"));

    [Theory, MemberData(nameof(Counts))]
    public void The_library_in_use_note_counts_the_mods_that_need_it(int n)
        => Assert.Equal(n == 1
            ? "Mod A is on and needs it — turning it off would stop that mod loading. To play without mods for a session, use Play vanilla, which steps everything aside together and puts it back afterwards."
            : $"{n} mods that are on need it (A and B) — turning it off would stop all of them loading. To play without mods for a session, use Play vanilla, which steps everything aside together and puts it back afterwards.",
            C("ModListing_LibraryInUse", n, n == 1 ? "Mod A" : "A and B"));

    [Theory, MemberData(nameof(Counts))]
    public void The_palworld_name_limit_counts_its_bytes(int n)
        => Assert.Equal($"That name is {n} byte{S(n)} and this world has room for 0. Palworld stores the name in a fixed space inside the save, so a new one has to fit it.",
            C("Palworld_NameTooLong", n, 0));

    [Theory, MemberData(nameof(Counts))]
    public void The_sheet_counts_its_save_backups(int n)
        => Assert.Equal($"Plus {n} save backup{S(n)} the launcher made {(n == 1 ? "is" : "are")} preserved in your restore point.", C("Sheet_Saves_Backups", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_remainder_reason_counts_its_files(int n)
        => Assert.Equal($"{n} file{S(n)} no mod claims", C("Engine_Reason_FilesNoModClaims", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_safe_clear_warning_counts_the_files_that_stayed(int n)
        => Assert.Equal($"Game: {n} file{S(n)} in the mod folders couldn't be moved and {(n == 1 ? "is" : "are")} still in place, e.g. x.dll (locked).",
            C("SafeClear_FilesStayed", n, "Game", "x.dll", "locked"));

    [Theory, MemberData(nameof(Counts))]
    public void The_cant_tell_note_counts_its_files(int n)
        => Assert.Equal($"626 can't tell the game's own files from mods in Data; {n} file{S(n)} no mod claims {(n == 1 ? "is" : "are")} still in place", C("Remainder_CantTellFolder", n, "Data"));

    [Theory, MemberData(nameof(Counts))]
    public void The_none_marked_line_counts_its_mods(int n)
        => Assert.Equal(n == 1
            ? "None of your 1 mod is marked Updated. Switch the loadout back to All to see it."
            : $"None of your {n} mods are marked Updated. Switch the loadout back to All to see them.", C("ModList_NoneMarked", n, "Updated"));

    [Theory, MemberData(nameof(Counts))]
    public void The_profile_apply_failure_counts_its_changes(int n)
        => Assert.Equal($"Couldn't apply {n} change{S(n)}: x", C("Scanner_ProfileApplyFailed", n, "x"));

    [Theory, MemberData(nameof(Counts))]
    public void The_profile_report_counts_its_save_files(int n)
        => Assert.Equal($"{n} save file{S(n)} (1.0 KB)", C("ProfileReport_DetailSaves", n, "1.0 KB"));

    [Theory, MemberData(nameof(Counts))]
    public void The_save_diagnostics_count_their_bytes(int n)
    {
        Assert.Equal($"BND4 buffer is too small to contain a header (got {n} byte{S(n)}, need at least 64).", C("Bnd4_BufferTooSmall", n, 64));
        Assert.Equal($"Save file is too small ({n} byte{S(n)}) to be a valid Elden Ring .sl2 — expected at least 99.", C("EldenRing_FileTooSmall", n, 99));
        Assert.Equal($"Post-write verify: file is too small ({n} byte{S(n)}) — expected at least 99.", C("EldenRing_VerifyFileTooSmall", n, 99));
    }
}
