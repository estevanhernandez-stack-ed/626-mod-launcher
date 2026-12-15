using System.Globalization;
using System.IO.Compression;
using ModManager.Core;
using ModManager.Core.Text;
using ModManager.Core.Transport;

namespace ModManager.Tests.Text;

/// <summary>The profile report's headline, per-game detail and the personal-data notice read the table. Under the pseudo
/// table each sentence comes back bracketed whole; the counted file phrase is its own bracketed key inside the bracketed
/// head, and the " " and "  ·  " joins stay in code, outside the brackets.</summary>
public class TransportReadsTheTableTests
{
    private const string Dot = "·";

    private static ProfileGame G(string id, int saves = 0, long saveBytes = 0, int data = 0)
        => new()
        {
            Game = new BundleGame(id, "1", id),
            SaveIncluded = saves > 0,
            SaveFileCount = saves,
            SaveBytes = saveBytes,
            DataFileCount = data,
        };

    private static ProfileReport Report(string createdUtc, string[] hereIds, params ProfileGame[] games)
        => ProfileInspector.Inspect(
            new ProfileArchiveManifest { CreatedUtc = createdUtc, Games = games },
            hereIds.ToDictionary(i => i, _ => (IReadOnlyCollection<string>)Array.Empty<string>()));

    private static ProfileGameReport Detail(ProfileGame game, bool here = true, params string[] missing)
        => new(game, here, missing.Select(m => new BundleMod(m, "1", null, true)).ToList());

    private static ProfileGame WithMods(ProfileGame g, int n)
        => g with { Mods = Enumerable.Range(0, n).Select(i => new BundleMod("m" + i, "1", null, true)).ToList() };

    private static string Headline(string createdUtc, string[] hereIds, params ProfileGame[] games)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        return Report(createdUtc, hereIds, games).Headline;
    }

    [Fact]
    public void No_games_reads_the_table_whole()
        => Assert.Equal("[This archive has no games in it.]", Headline("", []));

    [Fact]
    public void One_game_one_file_all_here_brackets_the_head_with_the_file_phrase_inside_and_the_tail_apart()
        => Assert.Equal(PseudoText.Sentences("[1 game, [1 file] ([512 B]).]", "[You already have all of them.]"),
            Headline("", ["a"], G("a", saves: 1, saveBytes: 512)));

    [Fact]
    public void Two_games_a_thousand_files_none_here()
        => Assert.Equal(PseudoText.Sentences("[2 games, [1,000 files] ([2 KB]).]", "[None of them are set up on this machine yet.]"),
            Headline("", [], G("a", saves: 600, saveBytes: 1024), G("b", saves: 400, saveBytes: 1024)));

    [Fact]
    public void A_backup_date_reads_the_made_head()
    {
        var made = ProfileReportText.WhenMade("2026-08-20T12:00:00.0000000Z");
        Assert.NotEmpty(made);
        Assert.Equal(PseudoText.Sentences($"[1 game, [1 file] ([512 B]), backed up {made}.]", "[You already have all of them.]"),
            Headline("2026-08-20T12:00:00.0000000Z", ["a"], G("a", saves: 1, saveBytes: 512)));
        Assert.Equal(PseudoText.Sentences($"[2 games, [3 files] ([1.5 KB]), backed up {made}.]", "[1 of them is set up here; [1 is waiting on the game.]]"),
            Headline("2026-08-20T12:00:00.0000000Z", ["a"], G("a", saves: 1, saveBytes: 512), G("b", saves: 2, saveBytes: 1024)));
    }

    [Theory]
    [InlineData(1, 1, "[2 games, [2 files] ([1 KB]).]", "[1 of them is set up here; [1 is waiting on the game.]]")]
    [InlineData(1, 2, "[3 games, [3 files] ([1.5 KB]).]", "[1 of them is set up here; [2 are waiting on the game.]]")]
    [InlineData(2, 1, "[3 games, [3 files] ([1.5 KB]).]", "[2 of them are set up here; [1 is waiting on the game.]]")]
    public void Mixed_here_and_waiting_reads_one_whole_key_with_the_waiting_phrase_inside(int here, int waiting, string head, string tail)
    {
        var games = Enumerable.Range(0, here + waiting).Select(i => G("g" + i, saves: 1, saveBytes: 512)).ToArray();
        var ids = games.Take(here).Select(g => g.Game.Id).ToArray();

        Assert.Equal(PseudoText.Sentences(head, tail), Headline("", ids, games));
    }

    private static string DetailPseudo(ProfileGameReport g)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        return ProfileReportText.DetailFor(g);
    }

    [Fact]
    public void Detail_saves_mods_and_settings_read_one_key_each_joined_in_code()
        => Assert.Equal(PseudoText.Details("[79 save files ([2 KB])]", "[2 mods]", "[settings]"),
            DetailPseudo(Detail(WithMods(G("a", saves: 79, saveBytes: 2048, data: 1), 2))));

    [Fact]
    public void Detail_one_save_file_and_one_mod_and_a_thousand_saves()
    {
        Assert.Equal(PseudoText.Details("[1 save file ([512 B])]", "[1 mod]"), DetailPseudo(Detail(WithMods(G("a", saves: 1, saveBytes: 512), 1))));
        Assert.Equal("[1,000 save files ([2 KB])]", DetailPseudo(Detail(G("a", saves: 1000, saveBytes: 2048))));
    }

    [Fact]
    public void Detail_nothing_and_not_set_up_here()
    {
        Assert.Equal("[nothing]", DetailPseudo(Detail(G("a"))));
        Assert.Equal(PseudoText.Details("[nothing]", "[not set up here yet]"), DetailPseudo(Detail(G("a"), here: false)));
    }

    [Fact]
    public void Detail_missing_mods_read_the_plural_family()
    {
        Assert.Equal(PseudoText.Details("[1 mod]", "[1 mod not installed here]"), DetailPseudo(Detail(WithMods(G("a"), 1), true, "m0")));
        Assert.Equal(PseudoText.Details("[2 mods]", "[2 mods not installed here]"), DetailPseudo(Detail(WithMods(G("a"), 2), true, "m0", "m1")));
    }

    [Fact]
    public void The_personal_data_notice_reads_the_table_whole()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(
            "[It also carries your Steam account id (steam_autocloud.vdf), which is how Steam tracks cloud saves. "
            + "That is fine for moving between your own machines - but it does identify you, so this is not a file to post publicly.]",
            PersonalDataScan.MessageFor([new BundleNotice("Saves/steam_autocloud.vdf", "steam-account-id")]));
    }

    // --- RestoreResult.Summary -------------------------------------------------------------------------

    private const string Dash = "\u2014";

    private static RestoreOutcome Did(string id, int files, long bytes, int relocated = 0)
        => new(id, RestoreParts.Saves, files, bytes, false) { RelocatedModFiles = relocated };

    private static string SummaryPseudo(params RestoreOutcome[] games)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        return new RestoreResult { Games = games }.Summary;
    }

    private static RestoreOutcome SkipOf(string id, RestoreParts parts, int files, string? reason)
        => new(id, parts, files, 0, false, reason);

    [Fact]
    public void Summary_nothing_selected_and_nothing_restored_read_whole_keys()
    {
        Assert.Equal("[Nothing was selected, so nothing changed.]", SummaryPseudo());
        Assert.Equal(PseudoText.Sentences("[Nothing was restored.]", $"[1 skipped: [elden-ring {Dash} the game is running].]"),
            SummaryPseudo(SkipOf("elden-ring", RestoreParts.None, 0, "the game is running")));
    }

    [Fact]
    public void Summary_restored_one_and_two_games_bracket_the_head_with_the_file_phrase_inside()
    {
        Assert.Equal($"[Restored 1 game {Dash} [1 file] ([512 B]).]", SummaryPseudo(Did("palworld", 1, 512)));
        Assert.Equal($"[Restored 2 games {Dash} [1,000 files] ([2 KB]).]", SummaryPseudo(Did("a", 500, 1024), Did("b", 500, 1024)));
    }

    [Fact]
    public void Summary_relocated_reads_the_plural_family_joined_with_a_space_in_code()
    {
        Assert.Equal(PseudoText.Sentences($"[Restored 1 game {Dash} [3 files] ([1.5 KB]).]", "[1 mod file came from a different folder than this machine uses, and went to the main mod folder.]"),
            SummaryPseudo(Did("a", 3, 1536, relocated: 1)));
        Assert.Equal(PseudoText.Sentences($"[Restored 1 game {Dash} [3 files] ([1.5 KB]).]", "[2 mod files came from a different folder than this machine uses, and went to the main mod folder.]"),
            SummaryPseudo(Did("a", 3, 1536, relocated: 2)));
    }

    [Fact]
    public void Summary_skipped_list_brackets_the_list_and_each_item_and_joins_with_a_semicolon_in_code()
        => Assert.Equal(
            PseudoText.Sentences($"[Restored 1 game {Dash} [1 file] ([512 B]).]", "[3 skipped: " + PseudoText.Clauses(
                $"[elden-ring {Dash} this backup does not contain that game]",
                $"[windrose {Dash} this backup holds nothing for the parts you chose]", $"[palworld2 {Dash} the game is running]") + ".]"),
            SummaryPseudo(Did("palworld", 1, 512),
                SkipOf("elden-ring", RestoreParts.None, 0, "this backup does not contain that game"),
                SkipOf("windrose", RestoreParts.None, 0, "this backup holds nothing for the parts you chose"),
                SkipOf("palworld2", RestoreParts.None, 0, "the game is running")));

    // The reasons are resolved when the outcome is built: a real Restore run under the pseudo table.
    private static string ZipWith(string ext, string manifestJson)
    {
        var path = Path.Combine(TestSupport.TempDir("trt-zip-"), "x" + ext);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using var w = new StreamWriter(zip.CreateEntry(ext == SaveBundle.Extension ? SaveBundle.ManifestEntry : ProfileArchive.ManifestEntry).Open());
        w.Write(manifestJson);
        return path;
    }

    private static string Junk(string ext)
    {
        var path = Path.Combine(TestSupport.TempDir("trt-junk-"), "junk" + ext);
        File.WriteAllText(path, "not a zip");
        return path;
    }

    [Fact]
    public void Restore_resolves_the_skip_reasons_through_the_table_when_the_outcome_is_built()
    {
        var archive = ZipWith(ProfileArchive.Extension,
            """{"archiveVersion":2,"games":[{"game":{"id":"palworld"}},{"game":{"id":"windrose"}}]}""");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var result = ProfileRestore.Restore(archive,
        [
            new RestoreRequest("elden-ring", RestoreParts.Saves),
            new RestoreRequest("palworld", RestoreParts.Saves),
            new RestoreRequest("windrose", RestoreParts.Saves, SaveDir: TestSupport.TempDir("trt-save-")),
        ], id => id == "palworld");

        Assert.Equal("[this backup does not contain that game]", result.Games[0].Skipped);
        Assert.Equal("[the game is running]", result.Games[1].Skipped);
        Assert.Equal("[this backup holds nothing for the parts you chose]", result.Games[2].Skipped);
        Assert.Equal(
            PseudoText.Sentences("[Nothing was restored.]", "[3 skipped: " + PseudoText.Clauses(
                $"[elden-ring {Dash} [this backup does not contain that game]]", $"[palworld {Dash} [the game is running]]",
                $"[windrose {Dash} [this backup holds nothing for the parts you chose]]") + ".]"),
            result.Summary);
    }

    // --- Thrown sentences ---------------------------------------------------------------------------------

    private const string Suffix = "[If it keeps happening, try again after a Refresh.]";

    private static void AssertThrownPseudo(Func<object?> act, string english)
    {
        InvalidOperationException ex;
        using (var table = CoreText.UseTable(new PseudoTable()))
        using (var _ = new UiCultureScope("de-DE"))
        {
            ex = Assert.ThrowsAny<InvalidOperationException>(act);
            Assert.IsAssignableFrom<ICoreText>(ex);
            Assert.Equal("[" + english + "]", ex.Message);
            Assert.Equal("[[" + english + "] " + Suffix + "]", ErrorRemedy.Describe(ex));
            Assert.Equal(english, CoreTextLog.English(ex));
        }
        // Back in plain English: the stored parts still read English.
        Assert.Equal(english, ((ICoreText)ex).EnglishMessage);
    }

    [Fact]
    public void ProfileRestore_refusals_read_the_table()
    {
        AssertThrownPseudo(
            () => ProfileRestore.Restore(Junk(ProfileArchive.Extension), [], _ => false),
            "That file is not a 626 backup, or its description could not be read. Nothing was changed.");
        AssertThrownPseudo(
            () => ProfileRestore.Restore(ZipWith(ProfileArchive.Extension, """{"archiveVersion":99,"games":[]}"""), [], _ => false),
            $"This backup was made by a newer version of the launcher (format 99). Update, then try again {Dash} nothing was changed.");
    }

    [Fact]
    public void SaveBundle_refusals_read_the_table()
    {
        AssertThrownPseudo(
            () => SaveBundle.Restore(Junk(SaveBundle.Extension), TestSupport.TempDir("trt-d1-"), TestSupport.TempDir("trt-s1-"), "palworld"),
            "That file is not a save bundle, or its description could not be read. Nothing was changed.");
        AssertThrownPseudo(
            () => SaveBundle.Restore(ZipWith(SaveBundle.Extension, """{"bundleVersion":99,"game":{"id":"palworld"}}"""),
                TestSupport.TempDir("trt-d2-"), TestSupport.TempDir("trt-s2-"), "palworld"),
            "This bundle was made by a newer version of the launcher (format 99). Update, then try again - nothing was changed.");
        AssertThrownPseudo(
            () => SaveBundle.Restore(ZipWith(SaveBundle.Extension, """{"bundleVersion":1,"game":{"id":"palworld","name":"Palworld"}}"""),
                TestSupport.TempDir("trt-d3-"), TestSupport.TempDir("trt-s3-"), "elden-ring"),
            "That bundle is a save for Palworld. Restoring it here would replace a different game's save.");
    }

    [Fact]
    public void PendingRestore_hold_refusals_read_the_table()
    {
        AssertThrownPseudo(
            () => PendingRestore.Hold(Junk(ProfileArchive.Extension), "palworld", TestSupport.TempDir("trt-h1-")),
            "That file is not a 626 backup, or its description could not be read. Nothing was held.");
        AssertThrownPseudo(
            () => PendingRestore.Hold(
                ZipWith(ProfileArchive.Extension, """{"archiveVersion":1,"games":[{"game":{"id":"palworld"}}]}"""),
                "elden-ring", TestSupport.TempDir("trt-h2-")),
            "This backup does not contain elden-ring, so there is nothing to hold.");
    }

    [Fact]
    public void SafeExtractPath_refusal_reads_the_table()
        => AssertThrownPseudo(
            () => SafeExtractPath.ResolveOrThrow(TestSupport.TempDir("trt-sep-"), "../../escaped.txt"),
            "This archive tries to write outside the folder it was given (../../escaped.txt). Refused.");

    // --- PendingRestore.StripDetail ---------------------------------------------------------------------------

    private static string StripPseudo(int mods, int saves)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        return PendingRestore.StripDetail(new HeldGame("g", "G", "p", 1, saves > 0, mods, saves, null));
    }

    [Fact]
    public void PendingRestore_strip_detail_reads_one_whole_key_per_shape()
    {
        Assert.Equal("[Settings from an earlier backup are waiting for this game \u2014 nothing is put back until you say so.]", StripPseudo(0, 0));
        Assert.Equal("[1 mod file from an earlier backup is waiting for this game \u2014 nothing is put back until you say so.]", StripPseudo(1, 0));
        Assert.Equal("[1,000 mod files from an earlier backup are waiting for this game \u2014 nothing is put back until you say so.]", StripPseudo(1000, 0));
        Assert.Equal("[1 save file from an earlier backup is waiting for this game \u2014 nothing is put back until you say so.]", StripPseudo(0, 1));
        Assert.Equal("[79 save files from an earlier backup are waiting for this game \u2014 nothing is put back until you say so.]", StripPseudo(0, 79));
        Assert.Equal("[[12 mod files] and [79 save files] from an earlier backup are waiting for this game \u2014 nothing is put back until you say so.]", StripPseudo(12, 79));
    }

    // --- Themes, BulkSnapshot, ToolRegistry, ArchiveReader --------------------------------------------

    private static Theme Murk()
    {
        var raw = new RawTheme { Tokens = new(Themes.BuiltinThemes[Themes.DefaultThemeId].Tokens) };
        raw.Tokens["text"] = "#111111";
        raw.Tokens["bg"] = "#111111";   // the same colour twice: a ratio of exactly 1.0
        return Themes.NormalizeTheme("murk", raw)!;
    }

    [Fact]
    public void The_contrast_line_reads_the_table_and_the_ratio_stays_1_0_under_de_DE()
    {
        var was = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            using var table = CoreText.UseTable(new PseudoTable());
        using var ui = new UiCultureScope("de-DE");
            Assert.Contains("[text on bg is 1.0:1 \u2014 below the 4.5:1 readability floor.]", Themes.ContrastReport(Murk()));
        }
        finally { CultureInfo.CurrentCulture = was; }
    }

    [Fact]
    public void The_bulk_snapshot_reassurance_reads_the_table_with_the_profile_name_inside()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var ui = new UiCultureScope("de-DE");
        Assert.Equal("[Saved your current set as \"Before bulk change 1\" \u2014 restore it from Profiles.]",
            BulkSnapshot.Reassurance("Before bulk change 1"));
    }

    [Fact]
    public void ToolRegistry_malformed_reads_the_table_keeps_the_inner_and_is_a_CoreInvalidDataException()
    {
        var dir = TestSupport.TempDir("trt-tr-bad-");
        File.WriteAllText(Path.Combine(dir, "tools.json"), "not json");

        CoreInvalidDataException ex;
        using (CoreText.UseTable(new PseudoTable()))
        using (new UiCultureScope("de-DE"))
            ex = Assert.ThrowsAny<CoreInvalidDataException>(() => ModManager.Core.Tools.ToolRegistry.Load(dir));
        var inner = Assert.IsAssignableFrom<System.Text.Json.JsonException>(ex.InnerException);

        Assert.Equal("[tools.json is malformed: " + inner.Message + "]", ex.Message);
        Assert.Equal("tools.json is malformed: " + inner.Message, CoreTextLog.English(ex));
    }

    [Fact]
    public void ToolRegistry_read_failure_reads_the_table_keeps_the_inner_and_is_a_CoreInvalidDataException()
    {
        var dir = TestSupport.TempDir("trt-tr-lock-");
        var path = Path.Combine(dir, "tools.json");
        File.WriteAllText(path, "{}");
        using var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        CoreInvalidDataException ex;
        using (CoreText.UseTable(new PseudoTable()))
        using (new UiCultureScope("de-DE"))
            ex = Assert.ThrowsAny<CoreInvalidDataException>(() => ModManager.Core.Tools.ToolRegistry.Load(dir));
        var inner = Assert.IsAssignableFrom<IOException>(ex.InnerException);

        Assert.Equal("[Couldn't read tools.json: " + inner.Message + "]", ex.Message);
        Assert.Equal("Couldn't read tools.json: " + inner.Message, CoreTextLog.English(ex));
        // The English for the error log takes the default arm too: the inner "being used by another process" must not
        // turn it into the in-use sentence while the screen says try again.
        Assert.Equal("Couldn't read tools.json: " + inner.Message + " If it keeps happening, try again after a Refresh.",
            ErrorRemedy.DescribeEnglish(ex));
    }

    [Fact]
    public void ArchiveReader_entry_not_found_reads_the_table_and_keeps_its_type_and_file_name()
    {
        var dir = TestSupport.TempDir("trt-ar-miss-");
        var zip = Path.Combine(dir, "pack.zip");
        TestSupport.WriteZip(zip, ("real.pak", "x"));
        using var h = new SharpCompressArchiveReader().Open(zip);

        using var table = CoreText.UseTable(new PseudoTable());
        using var ui = new UiCultureScope("de-DE");
        var ex = Assert.ThrowsAny<FileNotFoundException>(() => h.Extract("ghost.pak", Path.Combine(dir, "out.pak"), overwrite: true));

        Assert.Equal("[Archive entry not found: ghost.pak.]", ex.Message);
        Assert.Equal("ghost.pak", ex.FileName);
        Assert.Equal("Archive entry not found: ghost.pak.", CoreTextLog.English(ex));
    }

    [Fact]
    public void ArchiveReader_dest_exists_reads_the_table_and_keeps_its_type()
    {
        var dir = TestSupport.TempDir("trt-ar-exists-");
        var zip = Path.Combine(dir, "pack.zip");
        TestSupport.WriteZip(zip, ("mod.pak", "new"));
        var dest = Path.Combine(dir, "mod.pak");
        File.WriteAllText(dest, "existing");
        using var h = new SharpCompressArchiveReader().Open(zip);

        using var table = CoreText.UseTable(new PseudoTable());
        using var ui = new UiCultureScope("de-DE");
        var ex = Assert.ThrowsAny<IOException>(() => h.Extract("mod.pak", dest, overwrite: false));

        Assert.Equal($"[The file '{dest}' already exists.]", ex.Message);
        Assert.Equal($"The file '{dest}' already exists.", CoreTextLog.English(ex));
    }
}
