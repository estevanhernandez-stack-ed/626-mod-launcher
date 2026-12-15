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
        => Assert.Equal($"Installed UE4SS ({n} file{S(n)} to D:/g)", A("MainVm_FrameworkInstalled", n, "UE4SS", "D:/g"));

    [Theory, MemberData(nameof(Counts))]
    public void The_data_move_progress_counts_its_total(int n)
        => Assert.Equal($"Moving launcher data: 0 of {n} file{S(n)}.", A("MainVm_MovingData", n, 0));

    /// <summary>The one-game form takes a whole sentence that already ends in its own period, so the form adds none: a
    /// period there would read "app..".</summary>
    [Fact]
    public void The_library_check_sentence_ends_in_one_period_in_both_forms()
    {
        Assert.Equal("626 corrected 1 game: Elden Ring launches through the Xbox app.", A("Library_CheckFixed", 1, "Elden Ring launches through the Xbox app."));
        Assert.Equal("626 corrected 2 games: A and B.", A("Library_CheckFixed", 2, "A and B"));
    }

    // ---- Core ----
}
