using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every sentence the setup preview and the data-folder move show comes back wrapped:
/// proof it reads CoreStrings, not a literal. Paths, ids and engine values are data and are never wrapped.</summary>
public class RegistrationReadsTheTableTests
{
    private const string Dash = "\u2014";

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

    // ---- RegistrationChange ---------------------------------------------------------------------

    [Fact]
    public void The_id_change_blocker_reads_the_table()
    {
        var stored = Stored(TestSupport.TempDir("regtbl-"));
        var proposed = Copy(stored);
        proposed.Id = "renamed";
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(new[]
        {
            "[A game's id cannot change once it is registered " + Dash + " it is how the launcher finds this game's "
            + "disabled mods, profiles, and installed tools. Rename the game instead; the id stays as it is.]",
        }, RegistrationChange.Plan(stored, proposed).Blockers);
    }

    [Fact]
    public void The_blank_game_folder_blocker_reads_the_table()
    {
        var stored = Stored(TestSupport.TempDir("regtbl-"));
        var proposed = Copy(stored);
        proposed.GameRoot = "";
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(new[]
        {
            "[A game folder is required " + Dash + " the launcher keeps this game's disabled mods and installed tools next to it.]",
        }, RegistrationChange.Plan(stored, proposed).Blockers);
    }

    [Fact]
    public void The_missing_folder_blocker_reads_the_table_and_keeps_the_path_as_data()
    {
        var stored = Stored(TestSupport.TempDir("regtbl-"));
        var proposed = Copy(stored);
        proposed.GameRoot = Path.Combine(TestSupport.TempDir("regtbl-new-"), "not-there");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(new[] { $"[There is no folder at {proposed.GameRoot}.]" },
            RegistrationChange.Plan(stored, proposed).Blockers);
    }

    [Fact]
    public void The_blank_mod_folder_blocker_reads_the_table()
    {
        var stored = Stored(TestSupport.TempDir("regtbl-"));
        var proposed = Copy(stored);
        proposed.ModLocations = RegistrationChange.EditLocation(stored.ModLocations, 0, "   ");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(new[]
        {
            "[A mod folder can't be blank. Type the folder your mods go in, relative to the game folder "
            + Dash + " or \".\" if they sit in the game folder itself.]",
        }, RegistrationChange.Plan(stored, proposed).Blockers);
    }

    [Fact]
    public void The_engine_change_note_reads_the_table_and_keeps_the_engine_values_as_data()
    {
        var stored = Stored(TestSupport.TempDir("regtbl-"));
        var proposed = Copy(stored);
        proposed.Engine = "custom";
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(new[]
        {
            "[Changing the engine from 'fromsoft' to 'custom' changes which defaults this game is compared against, "
            + "so it can change whether future definition updates reach it.]",
        }, RegistrationChange.Plan(stored, proposed).Notes);
    }

    [Fact]
    public void The_engine_change_note_with_no_stored_engine_still_prints_empty_quotes()
    {
        var stored = Stored(TestSupport.TempDir("regtbl-"));
        stored.Engine = null;
        var proposed = Copy(stored);
        proposed.Engine = "custom";
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(new[]
        {
            "[Changing the engine from '' to 'custom' changes which defaults this game is compared against, "
            + "so it can change whether future definition updates reach it.]",
        }, RegistrationChange.Plan(stored, proposed).Notes);
    }

    [Fact]
    public void The_game_folder_note_reads_the_table()
    {
        var stored = Stored(TestSupport.TempDir("regtbl-"));
        var proposed = Copy(stored);
        proposed.GameRoot = TestSupport.TempDir("regtbl-new-");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(new[]
        {
            "[Changing the game folder does not re-check how this game launches. Use Re-detect afterwards if the Launch button stops working.]",
        }, RegistrationChange.Plan(stored, proposed).Notes);
    }

    // ---- DataDirMove ----------------------------------------------------------------------------

    private static string Src(params string[] names)
    {
        var d = TestSupport.TempDir("ddmtbl-src-");
        foreach (var n in names) TestSupport.Write(Path.Combine(d, n), n);
        return d;
    }

    [Fact]
    public void The_already_launcher_data_refusal_reads_the_table()
    {
        var from = Src("a.txt");
        var to = TestSupport.TempDir("ddmtbl-to-");
        TestSupport.Write(Path.Combine(to, "occupied.txt"), "x");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            "[There is already launcher data in that location. Move or remove it first " + Dash
            + " merging two data folders would leave no way to tell the two games' files apart.]",
            DataDirMove.Plan(from, to).Refusal);
    }

    [Fact]
    public void The_blocker_survives_inside_the_library_checks_English_head()
    {
        var oldRoot = Path.Combine(TestSupport.TempDir("regtbl-lc-old-"), "ELDEN RING");
        var newRoot = Path.Combine(TestSupport.TempDir("regtbl-lc-lib-"), "ELDEN RING");
        Directory.CreateDirectory(newRoot);
        var stored = new GameEntry { Id = "elden-ring", GameName = "ELDEN RING", Engine = "custom", GameRoot = oldRoot, SteamAppId = "1245620" };
        TestSupport.Write(Path.Combine(Scanner.DataDirForGame(stored), "disabled", "Held.dll"), "held");
        var proposed = stored.CloneShallow();
        proposed.GameRoot = newRoot;
        TestSupport.Write(Path.Combine(Scanner.DataDirForGame(proposed), "occupied.txt"), "x");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var f = Assert.Single(LibraryChecker.Find(
            new GameRegistry { Games = new List<GameEntry> { stored } }, Array.Empty<GameManifestEntry>(),
            new[] { new InstalledGame("steam", "1245620", "ELDEN RING", newRoot) }));

        // LibraryChecker's own head and join stay English until PR 8; only the blocker reads the table.
        Assert.Equal(
            $"ELDEN RING's folder is gone from {oldRoot}, but it is installed at {newRoot}. "
            + "626 can't point it there yet: [There is already launcher data in that location. Move or remove it first "
            + Dash + " merging two data folders would leave no way to tell the two games' files apart.]",
            f.Problem);
    }

    [Fact]
    public void The_space_refusal_reads_the_table_and_formats_the_sizes_in_code()
    {
        var payload = 40L << 30;
        var space = SpaceCheck.Evaluate(@"D:\", payload, 2L << 30);
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            @"[Moving 40,960 MB to D:\ needs 45,056 MB free, and there is 2,048 MB. Free up some space and try again.]",
            DataDirMove.SpaceRefusal(payload, space));
    }

    [Fact]
    public void The_in_use_sentence_reads_the_table()
    {
        var from = Src("a.txt", "locked.txt");
        var to = Path.Combine(TestSupport.TempDir("ddmtbl-to-"), "moved");
        var forced = DataDirMove.Plan(from, to) with { Kind = DataDirMoveKind.CopyVerifyDelete };
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        DataDirMoveResult result;
        using (File.Open(Path.Combine(from, "locked.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
            result = DataDirMove.Execute(forced);

        Assert.Equal(
            "[One of these files is in use, so nothing was moved. Close the game and any tool that has its folder open, then try again.]",
            result.Error);
    }

    private sealed class AfterLastCopy(Action change) : IProgress<(int Copied, int Total)>
    {
        public void Report((int Copied, int Total) value) { if (value.Copied == value.Total) change(); }
    }

    private static string MismatchError(Action<string> changeSource, params string[] names)
    {
        var from = Src(names);
        var to = TestSupport.TempDir("ddmtbl-to-");
        var plan = DataDirMove.Plan(from, to);
        Assert.Equal(DataDirMoveKind.CopyVerifyDelete, plan.Kind);
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var result = DataDirMove.Execute(plan, new AfterLastCopy(() => changeSource(from)));

        Assert.False(result.Moved);
        return result.Error!;
    }

    [Fact]
    public void A_file_missing_from_the_copy_reads_the_table()
        => Assert.Equal(
            "[The copy did not match the original: late.txt is missing.]",
            MismatchError(src => File.WriteAllText(Path.Combine(src, "late.txt"), "late"), "a.txt", "b.txt"));

    [Fact]
    public void A_file_of_a_different_size_reads_the_table()
        => Assert.Equal(
            "[The copy did not match the original: a.txt is a different size.]",
            MismatchError(src => File.AppendAllText(Path.Combine(src, "a.txt"), "more"), "a.txt"));

    [Fact]
    public void A_copy_with_extra_files_reads_the_table()
        => Assert.Equal(
            "[The copy did not match the original: the copy has extra files.]",
            MismatchError(src => File.Delete(Path.Combine(src, "a.txt")), "a.txt", "b.txt"));

    // ---- DataDirMoveJournal ---------------------------------------------------------------------

    private static DataDirMoveRecord Record() => new("cp2077", @"D:\old", @"E:\new",
        new GameEntry { Id = "cp2077", GameName = "Cyberpunk 2077", Engine = "custom", DataDir = @"E:\new" }, DateTime.UtcNow);

    [Fact]
    public void The_needs_you_message_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            @"[A change to Cyberpunk 2077's folders was interrupted, and its launcher data is in both D:\old and E:\new. "
            + @"The game still uses D:\old. Nothing was moved or deleted; if E:\new is the copy you want, "
            + "open the game's setup and point it there.]",
            DataDirMoveJournal.NeedsYouMessage(Record(), "Cyberpunk 2077"));
    }

    [Fact]
    public void The_finished_message_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            @"[Finished an interrupted change to Cyberpunk 2077: its launcher data is in E:\new.]",
            DataDirMoveJournal.FinishedMessage(Record(), "Cyberpunk 2077"));
    }

    // ---- RegistrationRepairText -----------------------------------------------------------------

    private const string ClobberedHead =
        "[Your settings were saved and then changed back by something else running at the same time. ";

    [Fact]
    public void Saved_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal("[Saved.]", RegistrationRepairText.Saved);
    }

    [Fact]
    public void The_old_folder_remains_sentence_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            @"[Saved. The old launcher data folder at D:\old could not be removed and may be partly deleted; "
            + @"this game now reads its data from E:\new, which was verified complete, so check the old folder before you remove it.]",
            RegistrationRepairText.SavedOldFolderRemains(@"D:\old", @"E:\new"));
    }

    [Fact]
    public void The_save_failed_sentence_reads_the_table_when_the_old_folder_survived()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            @"[Your settings could not be saved, so nothing about this game changed, and its launcher data is still at D:\old "
            + @"where this game expects to find it. The copy at E:\new is the one that was verified complete, so compare the two "
            + "before you remove either.]",
            RegistrationRepairText.SaveFailedAfterMove(@"D:\old", @"E:\new", sourceSurvived: true));
    }

    [Fact]
    public void The_save_failed_sentence_reads_the_table_when_the_data_could_not_move_back()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            @"[Your settings could not be saved, and the launcher data could not be moved back. It is at E:\new; this game still expects it at D:\old.]",
            RegistrationRepairText.SaveFailedAfterMove(@"D:\old", @"E:\new", sourceSurvived: false));
    }

    [Fact]
    public void Clobbered_with_nothing_moved_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            ClobberedHead + @"This game now reads as being at C:\g\old with its launcher data at C:\d\old; you asked for C:\g\new and C:\d\new. "
            + "Nothing was moved. Open the setup again and re-apply the change.]",
            RegistrationRepairText.Clobbered(@"C:\g\old", @"C:\d\old", @"C:\g\new", @"C:\d\new", null, null, sourceSurvived: false));
    }

    [Fact]
    public void Clobbered_after_a_move_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            ClobberedHead + @"This game now reads as being at C:\g\old with its launcher data at C:\d\old; you asked for C:\g\new and C:\d\new. "
            + @"This game's launcher data has already been moved to E:\new, so open the setup again and re-apply the change before using this game.]",
            RegistrationRepairText.Clobbered(@"C:\g\old", @"C:\d\old", @"C:\g\new", @"C:\d\new", @"D:\old", @"E:\new", sourceSurvived: false));
    }

    [Fact]
    public void Clobbered_after_a_move_that_left_the_old_folder_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            ClobberedHead + @"This game now reads as being at C:\g\old with its launcher data at C:\d\old; you asked for C:\g\new and C:\d\new. "
            + @"This game's launcher data has already been moved to E:\new, so open the setup again and re-apply the change before using this game."
            + @" The old folder at D:\old could not be removed and may be partly deleted; the copy at E:\new is the one that was verified complete.]",
            RegistrationRepairText.Clobbered(@"C:\g\old", @"C:\d\old", @"C:\g\new", @"C:\d\new", @"D:\old", @"E:\new", sourceSurvived: true));
    }

    [Fact]
    public void Clobbered_reads_not_set_from_the_table_inside_the_sentence()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            ClobberedHead + @"This game now reads as being at [not set] with its launcher data at [not set]; you asked for [not set] and C:\d\new. "
            + "Nothing was moved. Open the setup again and re-apply the change.]",
            RegistrationRepairText.Clobbered(null, "   ", "", @"C:\d\new", null, null, sourceSurvived: false));
    }

    [Fact]
    public void Clobbered_with_a_surviving_source_and_no_movedFrom_drops_the_tail_and_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(
            ClobberedHead + @"This game now reads as being at C:\g\old with its launcher data at C:\d\old; you asked for C:\g\new and C:\d\new. "
            + @"This game's launcher data has already been moved to E:\new, so open the setup again and re-apply the change before using this game.]",
            RegistrationRepairText.Clobbered(@"C:\g\old", @"C:\d\old", @"C:\g\new", @"C:\d\new", null, @"E:\new", sourceSurvived: true));
    }
}
