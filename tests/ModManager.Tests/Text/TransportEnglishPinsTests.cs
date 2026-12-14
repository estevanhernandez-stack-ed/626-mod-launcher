using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using ModManager.Core;
using ModManager.Core.Text;
using ModManager.Core.Tools;
using ModManager.Core.Transport;

namespace ModManager.Tests.Text;

/// <summary>The profile, backup and transport sentences, pinned whole in English before PR 7c moves any of them into the
/// table. Tests run under the invariant culture (CultureTestEnvironment), so the English table and these literals are the
/// same: "1,000" is N0 under the invariant culture. Known English bugs are pinned as they are ("1 save files", "1 mod file
/// from an earlier backup are waiting", the double "try again"): a conversion keeps every byte, a copy fix is a separate change.</summary>
public class TransportEnglishPinsTests
{
    private const string Dash = "—";   // em-dash
    private const string Dot = "·";    // the list separator in ProfileReportText.DetailFor
    private const string Suffix = " If it keeps happening, try again after a Refresh.";

    // --- ProfileReport.Headline -----------------------------------------------------------------------

    private static ProfileGame G(string id, int saves = 0, long saveBytes = 0, int mods = 0, int data = 0)
        => new()
        {
            Game = new BundleGame(id, "1", id),
            SaveIncluded = saves > 0,
            SaveFileCount = saves,
            SaveBytes = saveBytes,
            ModFileCount = mods,
            DataFileCount = data,
        };

    private static ProfileReport Report(string createdUtc, string[] hereIds, params ProfileGame[] games)
        => ProfileInspector.Inspect(
            new ProfileArchiveManifest { CreatedUtc = createdUtc, Games = games },
            hereIds.ToDictionary(i => i, _ => (IReadOnlyCollection<string>)Array.Empty<string>()));

    [Fact]
    public void Headline_with_no_games_is_pinned_whole()
        => Assert.Equal("This archive has no games in it.", Report("", [], Array.Empty<ProfileGame>()).Headline);

    [Fact]
    public void Headline_with_one_game_and_one_file_is_singular_throughout()
        => Assert.Equal("1 game, 1 file (512 B). You already have all of them.",
            Report("", ["a"], G("a", saves: 1, saveBytes: 512)).Headline);

    [Fact]
    public void Headline_with_two_games_counts_files_with_a_thousands_separator_and_sizes_with_Human()
        => Assert.Equal("2 games, 1,000 files (2 KB). None of them are set up on this machine yet.",
            Report("", [], G("a", saves: 600, saveBytes: 1024), G("b", saves: 400, saveBytes: 1024)).Headline);

    [Fact]
    public void Headline_all_here_is_pinned_whole()
        => Assert.Equal("2 games, 3 files (1.5 KB). You already have all of them.",
            Report("", ["a", "b"], G("a", saves: 1, saveBytes: 512), G("b", saves: 2, saveBytes: 1024)).Headline);

    [Fact]
    public void Headline_with_a_backup_date_adds_the_backed_up_clause()
    {
        // WhenMade is local time, so the expected stamp is computed with the same zone the production code reads.
        var made = TimeZoneInfo.ConvertTimeFromUtc(new DateTime(2026, 8, 20, 12, 0, 0, DateTimeKind.Utc), TimeZoneInfo.Local)
            .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        Assert.Equal($"2 games, 3 files (1.5 KB), backed up {made}. 1 of them is set up here; 1 is waiting on the game.",
            Report("2026-08-20T12:00:00.0000000Z", ["a"], G("a", saves: 1, saveBytes: 512), G("b", saves: 2, saveBytes: 1024)).Headline);
        Assert.Matches(@"^2 games, 3 files \(1\.5 KB\), backed up \d{4}-\d{2}-\d{2} \d{2}:\d{2}\. ",
            Report("2026-08-20T12:00:00.0000000Z", ["a"], G("a", saves: 1, saveBytes: 512), G("b", saves: 2, saveBytes: 1024)).Headline);
    }

    [Fact]
    public void Headline_with_one_game_and_a_backup_date_is_singular_with_the_backed_up_clause()
    {
        // The machine's zone, as above: a clean-room stamp, never ProfileReportText.WhenMade.
        var made = TimeZoneInfo.ConvertTimeFromUtc(new DateTime(2026, 8, 20, 12, 0, 0, DateTimeKind.Utc), TimeZoneInfo.Local)
            .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        Assert.Equal($"1 game, 1 file (512 B), backed up {made}. You already have all of them.",
            Report("2026-08-20T12:00:00.0000000Z", ["a"], G("a", saves: 1, saveBytes: 512)).Headline);
    }

    [Theory]
    [InlineData(1, 1, "2 games, 2 files (1 KB). 1 of them is set up here; 1 is waiting on the game.")]
    [InlineData(1, 2, "3 games, 3 files (1.5 KB). 1 of them is set up here; 2 are waiting on the game.")]
    [InlineData(2, 1, "3 games, 3 files (1.5 KB). 2 of them are set up here; 1 is waiting on the game.")]
    public void Headline_mixed_here_and_waiting_agrees_each_verb_with_its_own_count(int here, int waiting, string expected)
    {
        var games = Enumerable.Range(0, here + waiting).Select(i => G("g" + i, saves: 1, saveBytes: 512)).ToArray();
        var ids = games.Take(here).Select(g => g.Game.Id).ToArray();

        Assert.Equal(expected, Report("", ids, games).Headline);
    }

    // --- ProfileReportText.DetailFor ------------------------------------------------------------------

    private static ProfileGameReport Detail(ProfileGame game, bool here = true, params string[] missing)
        => new(game, here, missing.Select(m => new BundleMod(m, "1", null, true)).ToList());

    private static ProfileGame WithMods(ProfileGame g, int n)
        => g with { Mods = Enumerable.Range(0, n).Select(i => new BundleMod("m" + i, "1", null, true)).ToList() };

    [Fact]
    public void Detail_with_saves_mods_and_settings_is_pinned_whole()
        => Assert.Equal($"79 save files (2 KB)  {Dot}  2 mods  {Dot}  settings",
            ProfileReportText.DetailFor(Detail(WithMods(G("a", saves: 79, saveBytes: 2048, data: 1), 2))));

    [Fact]
    public void Detail_with_one_save_file_still_says_save_files_a_known_bug_kept_byte_identical()
        => Assert.Equal("1 save files (512 B)", ProfileReportText.DetailFor(Detail(G("a", saves: 1, saveBytes: 512))));

    [Fact]
    public void Detail_with_a_thousand_save_files_uses_a_thousands_separator()
        => Assert.Equal("1,000 save files (2 KB)", ProfileReportText.DetailFor(Detail(G("a", saves: 1000, saveBytes: 2048))));

    [Fact]
    public void Detail_with_one_mod_is_singular()
        => Assert.Equal("1 mod", ProfileReportText.DetailFor(Detail(WithMods(G("a"), 1))));

    [Fact]
    public void Detail_with_nothing_says_nothing()
        => Assert.Equal("nothing", ProfileReportText.DetailFor(Detail(G("a"))));

    [Fact]
    public void Detail_for_a_game_not_set_up_here_appends_the_tail_after_the_separator()
        => Assert.Equal($"nothing  {Dot}  not set up here yet", ProfileReportText.DetailFor(Detail(G("a"), here: false)));

    [Fact]
    public void Detail_with_missing_mods_counts_them_singular_and_plural()
    {
        Assert.Equal($"1 mod  {Dot}  1 mod not installed here",
            ProfileReportText.DetailFor(Detail(WithMods(G("a"), 1), true, "m0")));
        Assert.Equal($"2 mods  {Dot}  2 mods not installed here",
            ProfileReportText.DetailFor(Detail(WithMods(G("a"), 2), true, "m0", "m1")));
    }

    // --- RestoreResult.Summary ------------------------------------------------------------------------

    private static RestoreOutcome Did(string id, int files, long bytes, int relocated = 0)
        => new(id, RestoreParts.Saves, files, bytes, false) { RelocatedModFiles = relocated };

    private static RestoreOutcome Skip(string id, string why) => new(id, RestoreParts.None, 0, 0, false, why);

    private static string Summary(params RestoreOutcome[] games) => new RestoreResult { Games = games }.Summary;

    [Fact]
    public void Summary_with_nothing_selected_is_pinned_whole()
        => Assert.Equal("Nothing was selected, so nothing changed.", Summary());

    [Fact]
    public void Summary_when_every_game_was_skipped_says_nothing_was_restored()
        => Assert.Equal($"Nothing was restored. 1 skipped: elden-ring {Dash} the game is running.",
            Summary(Skip("elden-ring", "the game is running")));

    [Fact]
    public void Summary_restored_one_game_and_one_file_is_singular()
        => Assert.Equal($"Restored 1 game {Dash} 1 file (512 B).", Summary(Did("palworld", 1, 512)));

    [Fact]
    public void Summary_restored_two_games_and_a_thousand_files_is_plural()
        => Assert.Equal($"Restored 2 games {Dash} 1,000 files (2 KB).", Summary(Did("a", 500, 1024), Did("b", 500, 1024)));

    [Fact]
    public void Summary_relocated_mod_files_are_named_singular_and_plural()
    {
        Assert.Equal($"Restored 1 game {Dash} 3 files (1.5 KB). 1 mod file came from a different folder than this machine uses, and went to the main mod folder.",
            Summary(Did("a", 3, 1536, relocated: 1)));
        Assert.Equal($"Restored 1 game {Dash} 3 files (1.5 KB). 2 mod files came from a different folder than this machine uses, and went to the main mod folder.",
            Summary(Did("a", 3, 1536, relocated: 2)));
    }

    [Fact]
    public void Summary_with_two_skipped_joins_them_with_a_semicolon_and_ends_with_a_period()
        => Assert.Equal(
            $"Restored 1 game {Dash} 1 file (512 B). 2 skipped: elden-ring {Dash} this backup does not contain that game; "
            + $"windrose {Dash} this backup holds nothing for the parts you chose.",
            Summary(Did("palworld", 1, 512),
                Skip("elden-ring", "this backup does not contain that game"),
                Skip("windrose", "this backup holds nothing for the parts you chose")));

    // --- Thrown sentences, whole, and once through ErrorRemedy.Describe -------------------------------

    private static void AssertThrown<T>(Func<object?> act, string expected) where T : Exception
    {
        var ex = Assert.ThrowsAny<Exception>(act);
        Assert.IsAssignableFrom<T>(ex);   // a keyed stand-in (CoreInvalidOperationException) is still a T
        Assert.Equal(expected, ex.Message);
        Assert.Equal(expected + Suffix, ErrorRemedy.Describe(ex));
    }

    private static string Junk(string prefix, string ext)
    {
        var path = Path.Combine(TestSupport.TempDir(prefix), "junk" + ext);
        File.WriteAllText(path, "not a zip");
        return path;
    }

    private static string ZipWith(string prefix, string ext, string manifestEntry, string manifestJson)
    {
        var path = Path.Combine(TestSupport.TempDir(prefix), "x" + ext);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using var w = new StreamWriter(zip.CreateEntry(manifestEntry).Open());
        w.Write(manifestJson);
        return path;
    }

    [Fact]
    public void ProfileRestore_not_a_backup_is_pinned_whole()
        => AssertThrown<InvalidOperationException>(
            () => ProfileRestore.Restore(Junk("pin-pr-junk-", ProfileArchive.Extension), [], _ => false),
            "That file is not a 626 backup, or its description could not be read. Nothing was changed.");

    [Fact]
    public void ProfileRestore_newer_format_is_pinned_whole_with_an_em_dash()
        => AssertThrown<InvalidOperationException>(
            () => ProfileRestore.Restore(
                ZipWith("pin-pr-new-", ProfileArchive.Extension, ProfileArchive.ManifestEntry, """{"archiveVersion":99,"games":[]}"""),
                [], _ => false),
            $"This backup was made by a newer version of the launcher (format 99). Update, then try again {Dash} nothing was changed.");

    [Fact]
    public void SaveBundle_not_a_bundle_is_pinned_whole()
        => AssertThrown<InvalidOperationException>(
            () => SaveBundle.Restore(Junk("pin-sb-junk-", SaveBundle.Extension), TestSupport.TempDir("pin-sb-dest-"),
                TestSupport.TempDir("pin-sb-snaps-"), "palworld"),
            "That file is not a save bundle, or its description could not be read. Nothing was changed.");

    [Fact]
    public void SaveBundle_newer_format_is_pinned_whole_with_a_hyphen_minus()
        => AssertThrown<InvalidOperationException>(
            () => SaveBundle.Restore(
                ZipWith("pin-sb-new-", SaveBundle.Extension, SaveBundle.ManifestEntry, """{"bundleVersion":99,"game":{"id":"palworld"}}"""),
                TestSupport.TempDir("pin-sb-new-dest-"), TestSupport.TempDir("pin-sb-new-snaps-"), "palworld"),
            "This bundle was made by a newer version of the launcher (format 99). Update, then try again - nothing was changed.");

    [Fact]
    public void SaveBundle_wrong_game_names_the_bundles_game_when_it_has_a_name_and_its_id_when_it_has_none()
    {
        AssertThrown<InvalidOperationException>(
            () => SaveBundle.Restore(
                ZipWith("pin-sb-wg1-", SaveBundle.Extension, SaveBundle.ManifestEntry,
                    """{"bundleVersion":1,"game":{"id":"palworld","name":"Palworld"}}"""),
                TestSupport.TempDir("pin-sb-wg1-dest-"), TestSupport.TempDir("pin-sb-wg1-snaps-"), "elden-ring"),
            "That bundle is a save for Palworld. Restoring it here would replace a different game's save.");

        AssertThrown<InvalidOperationException>(
            () => SaveBundle.Restore(
                ZipWith("pin-sb-wg2-", SaveBundle.Extension, SaveBundle.ManifestEntry,
                    """{"bundleVersion":1,"game":{"id":"palworld"}}"""),
                TestSupport.TempDir("pin-sb-wg2-dest-"), TestSupport.TempDir("pin-sb-wg2-snaps-"), "elden-ring"),
            "That bundle is a save for palworld. Restoring it here would replace a different game's save.");
    }

    [Fact]
    public void PendingRestore_hold_refusals_are_pinned_whole()
    {
        AssertThrown<InvalidOperationException>(
            () => PendingRestore.Hold(Junk("pin-pd-junk-", ProfileArchive.Extension), "palworld", TestSupport.TempDir("pin-pd-held-")),
            "That file is not a 626 backup, or its description could not be read. Nothing was held.");

        AssertThrown<InvalidOperationException>(
            () => PendingRestore.Hold(
                ZipWith("pin-pd-abs-", ProfileArchive.Extension, ProfileArchive.ManifestEntry,
                    """{"archiveVersion":1,"games":[{"game":{"id":"palworld"}}]}"""),
                "elden-ring", TestSupport.TempDir("pin-pd-held2-")),
            "This backup does not contain elden-ring, so there is nothing to hold.");
    }

    [Fact]
    public void SafeExtractPath_refusal_names_the_entry_and_is_pinned_whole()
        => AssertThrown<InvalidOperationException>(
            () => SafeExtractPath.ResolveOrThrow(TestSupport.TempDir("pin-sep-"), "../../escaped.txt"),
            "This archive tries to write outside the folder it was given (../../escaped.txt). Refused.");

    [Fact]
    public void ToolRegistry_malformed_json_is_pinned_whole_with_its_inner_message()
    {
        var dir = TestSupport.TempDir("pin-tr-bad-");
        File.WriteAllText(Path.Combine(dir, "tools.json"), "not json");

        // Any type: the exception type is Task 5's to change (a keyed stand-in); this pin holds the English only.
        var ex = Assert.ThrowsAny<Exception>(() => ToolRegistry.Load(dir));
        var inner = Assert.IsAssignableFrom<JsonException>(ex.InnerException);

        // The tail is the runtime's own wording, so it is compared through `inner`, never pinned as text.
        Assert.Equal("tools.json is malformed: " + inner.Message, ex.Message);
        Assert.Equal(ex.Message + Suffix, ErrorRemedy.Describe(ex));
    }

    [Fact]
    public void ToolRegistry_read_failure_is_pinned_whole_with_its_inner_message()
    {
        var dir = TestSupport.TempDir("pin-tr-lock-");
        var path = Path.Combine(dir, "tools.json");
        File.WriteAllText(path, "{}");
        using var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        var ex = Assert.ThrowsAny<Exception>(() => ToolRegistry.Load(dir));   // any type, as above
        var inner = Assert.IsAssignableFrom<IOException>(ex.InnerException);

        Assert.Equal("Couldn't read tools.json: " + inner.Message, ex.Message);
        Assert.Contains(path, ex.Message);
        Assert.Equal(ex.Message + Suffix, ErrorRemedy.Describe(ex));   // the inner in-use case is hidden by the wrap: a known bug
    }

    private static readonly IArchiveReader Reader = new SharpCompressArchiveReader();

    [Fact]
    public void ArchiveReader_entry_not_found_is_pinned_whole_and_ErrorRemedy_replaces_it_with_the_missing_sentence()
    {
        var dir = TestSupport.TempDir("pin-ar-miss-");
        var zip = Path.Combine(dir, "pack.zip");
        TestSupport.WriteZip(zip, ("real.pak", "x"));

        using var h = Reader.Open(zip);
        var ex = Assert.ThrowsAny<FileNotFoundException>(() => h.Extract("ghost.pak", Path.Combine(dir, "out.pak"), overwrite: true));

        Assert.Equal("Archive entry not found: ghost.pak", ex.Message);
        Assert.Equal($"a file the launcher expected is missing {Dash} the game or another tool may have moved it. Hit Refresh to re-scan.",
            ErrorRemedy.Describe(ex));
    }

    [Fact]
    public void ArchiveReader_dest_exists_is_pinned_whole()
    {
        var dir = TestSupport.TempDir("pin-ar-exists-");
        var zip = Path.Combine(dir, "pack.zip");
        TestSupport.WriteZip(zip, ("mod.pak", "new"));
        var dest = Path.Combine(dir, "mod.pak");
        File.WriteAllText(dest, "existing");

        using var h = Reader.Open(zip);
        var ex = Assert.ThrowsAny<IOException>(() => h.Extract("mod.pak", dest, overwrite: false));

        Assert.Equal($"The file '{dest}' already exists.", ex.Message);
        Assert.Equal($"The file '{dest}' already exists.{Suffix}", ErrorRemedy.Describe(ex));
    }

    // --- Fragments and single sentences ---------------------------------------------------------------

    [Fact]
    public void The_personal_data_notice_is_pinned_whole_with_a_hyphen_minus()
        => Assert.Equal(
            "It also carries your Steam account id (steam_autocloud.vdf), which is how Steam tracks cloud saves. "
            + "That is fine for moving between your own machines - but it does identify you, so this is not a file to post publicly.",
            PersonalDataScan.MessageFor([new BundleNotice("Saves/steam_autocloud.vdf", "steam-account-id")]));

    [Fact]
    public void The_held_backup_chip_detail_with_one_mod_file_reads_are_waiting_a_known_bug_kept_byte_identical()
    {
        var held = new HeldGame("g", "G", "p", 1, false, ModFileCount: 1, SaveFileCount: 0, null);

        Assert.Equal($"1 mod file from an earlier backup are waiting for this game {Dash} nothing is put back until you say so.",
            CoreText.Format("StateStrip_BackupDetail", PendingRestore.Describe(held)));
    }

    [Fact]
    public void PendingRestore_describe_is_pinned_for_each_part_singular_plural_settings_and_both()
    {
        static string D(int mods, int saves) => PendingRestore.Describe(new HeldGame("g", "G", "p", 1, saves > 0, mods, saves, null));

        Assert.Equal("Settings", D(0, 0));
        Assert.Equal("1 mod file", D(1, 0));
        Assert.Equal("1,000 mod files", D(1000, 0));
        Assert.Equal("1 save file", D(0, 1));
        Assert.Equal("79 save files", D(0, 79));
        Assert.Equal("12 mod files and 79 save files", D(12, 79));
        Assert.Equal("1 mod file and 1 save file", D(1, 1));
    }

    // --- Themes.ContrastReport ------------------------------------------------------------------------

    private static Theme Murk()
    {
        var raw = new RawTheme { Tokens = new(Themes.BuiltinThemes[Themes.DefaultThemeId].Tokens) };
        raw.Tokens["text"] = "#111111";
        raw.Tokens["bg"] = "#111111";   // the same colour twice: a ratio of exactly 1.0
        return Themes.NormalizeTheme("murk", raw)!;
    }

    private const string Contrast = "text on bg is 1.0:1 — below the 4.5:1 readability floor.";

    [Fact]
    public void A_contrast_line_is_pinned_whole()
        => Assert.Contains(Contrast, Themes.ContrastReport(Murk()));

    [Fact]
    public void The_contrast_ratio_stays_1_0_under_a_German_CurrentCulture()
    {
        var was = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            Assert.Contains(Contrast, Themes.ContrastReport(Murk()));
        }
        finally { CultureInfo.CurrentCulture = was; }
    }

    // --- BulkSnapshot ---------------------------------------------------------------------------------

    [Fact]
    public void The_bulk_snapshot_reassurance_is_pinned_whole_with_an_em_dash()
        => Assert.Equal($"Saved your current set as \"Before disable all 2026-08-18 19.42\" {Dash} restore it from Profiles.",
            BulkSnapshot.Reassurance("Before disable all 2026-08-18 19.42"));

    // --- Markers stay English under the pseudo table and a German UI ----------------------------------

    [Fact]
    public void The_bulk_snapshot_name_and_its_matcher_stay_English_under_the_pseudo_table_and_a_German_UI()
    {
        var when = new DateTime(2026, 8, 18, 19, 42, 0);
        Assert.Equal("Before bulk change 2026-08-18 19.42", BulkSnapshot.NameFor("", when));   // control: English

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var name = BulkSnapshot.NameFor("", when);
        Assert.Equal("Before bulk change 2026-08-18 19.42", name);
        Assert.True(BulkSnapshot.IsAutomatic(name));
        Assert.Equal("Before disable all 2026-08-18 19.42", BulkSnapshot.NameFor("disable all", when));
    }

    [Fact]
    public void The_unusable_theme_reasons_stay_English_under_the_pseudo_table_and_a_German_UI()
    {
        var dir = TestSupport.TempDir("pin-themes-");
        File.WriteAllText(Path.Combine(dir, "bad.json"), "not json");
        var noBg = new Dictionary<string, string>(Themes.BuiltinThemes[Themes.DefaultThemeId].Tokens) { ["name"] = "NoBg" };
        noBg.Remove("bg");
        File.WriteAllText(Path.Combine(dir, "nobg.json"), JsonSerializer.Serialize(noBg));

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var load = Themes.LoadUserThemes(dir);

        Assert.Equal(
            [("bad.json", "not theme JSON"), ("nobg.json", "missing required colors: bg")],
            load.Unusable.Select(u => (u.File, u.Reason)).ToArray());
    }
}
