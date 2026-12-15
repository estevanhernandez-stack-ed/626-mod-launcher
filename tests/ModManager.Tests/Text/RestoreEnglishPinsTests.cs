using System.Security.Cryptography;
using System.Text.Json;
using ModManager.Core;
using ModManager.Core.Frameworks;
using ModManager.Core.Plugins;
using ModManager.Core.RestorePoints;
using ModManager.Tests.Plugins;

namespace ModManager.Tests.Text;

/// <summary>
/// Every sentence Safe Clear, restore, kind restore, prune, manifest validation, the restore journal and the
/// vanilla launch SHOW a person, pinned in today's English before L2 PR 3b moves them into CoreStrings.resx.
/// Whole-string Equal on each; none may change to pass. The capture refusals are PR 3a's
/// (CaptureRefusalEnglishPinsTests) and the sheet is OffBoardingSheetEnglishTests'; neither is repeated here.
/// "Removed N older undo snapshot(s)" is already pinned whole by RestorePointOrchestratorPruneTests.
///
/// <para>The groups follow the plan's later tasks so each task's reviewer finds its pins: 2 (Safe Clear pre-flight,
/// warnings, summary), 3 (restore, kind restore, prune, manifest validation), 4 (replay, overlay and remainder
/// reasons) and 5 (the journal and the vanilla launch).</para>
///
/// <para>Where a sentence embeds an operating-system message the test either throws a plain IOException with a fixed
/// message through an existing seam, or reproduces the OS wording with the same call on the same machine, so the
/// template is pinned and the OS words are whatever the OS says. Everything lives under a temp folder removed in
/// Dispose; nothing touches the real %LOCALAPPDATA% or %APPDATA%.</para>
///
/// <para>Not reachable without a src change, and so not pinned here: Orch "couldn't read the mod folders to clear
/// what's left in them" (PlanVanillaRemainder swallows every read failure before it could throw), Remainder
/// "checksum mismatch after the copy" (the archived copy is hashed twice with nothing between), Overlay "Restore
/// verify failed copying" (a size or hash change between copy and check), the settled-record write failing in
/// Orch "the restore point's record couldn't be updated" after a sweep, and the two refusals the App always
/// replaces with its own sentence (Orch "Some games have moved since this restore point", "{Game} has moved since
/// this snapshot": reachable, and pinned, but never shown).</para>
/// </summary>
public class RestoreEnglishPinsTests : IDisposable
{
    private const string Ts = "20261002-120000";
    private const string Snap1 = "20261016-130000";
    private const string Cap = "20261016-120000";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "rp-english-pins-" + Guid.NewGuid().ToString("n"));
    public void Dispose()
    {
        RestorePointEngine.BeforeRemainderMoveForTests = null;
        RestorePointEngine.AfterRemainderMoveForTests = null;
        RestorePointEngine.BeforeHeldPutBackFileForTests = null;
        Scanner.BeforeRollbackMoveForTests = null;
        foreach (var h in _holds) try { h.Dispose(); } catch { }
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private readonly List<IDisposable> _holds = [];
    private string DataRoot => Path.Combine(_root, "appdata");
    private string Points => Path.Combine(DataRoot, "restore-points");
    private string RpDir => Path.Combine(Points, Ts);

    private sealed class FakeNexus : INexusGate { public bool IsConnected => true; public void DeleteStoredKey() { } }
    private sealed class FakeProbe : IGameRunningProbe
    {
        public bool Running { get; set; }
        public Exception? Throws { get; set; }
        public bool AnyRunning(GameEntry g) => Throws is not null ? throw Throws : Running;
    }
    private static readonly string[] Trees = ["r6/scripts", "r6/tweaks", "bin/x64/plugins/cyber_engine_tweaks/mods"];

    private sealed class Provider(IEnumerable<GameEntry> games) : IGameProvider
    {
        private readonly List<GameEntry> _games = games.ToList();
        public IReadOnlyList<GameEntry> Games => _games;
        // The Cyberpunk-shaped fixture's custom engine gets its extra trees from no manifest.
        public GameContext ContextFor(GameEntry g) => g.Id == "tree" ? Scanner.GameContext(g, extraModTrees: Trees) : Scanner.GameContext(g);
        public void Reload() { }
    }

    private static void Put(string abs, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
        File.WriteAllText(abs, content);
    }

    private string DataDir(string id)
    {
        var d = Path.Combine(DataRoot, "_626mods", id);
        Directory.CreateDirectory(d);
        return d;
    }

    private RestorePointOrchestrator Make(Provider p, FakeProbe? probe = null, string? pointsRoot = null)
        => new(DataRoot, pointsRoot ?? Points, "0.25.0", p, new FakeNexus(), probe ?? new FakeProbe());

    private static readonly SafeClearOptions Vanilla = new() { DefaultEndState = "vanilla" };

    private FileStream Hold(string path, FileShare share = FileShare.None, FileAccess access = FileAccess.ReadWrite)
    {
        var f = new FileStream(path, FileMode.Open, access, share);
        _holds.Add(f);
        return f;
    }

    // A drive letter nothing is mapped to, or '\0' when this machine maps them all (the test then proves nothing).
    private static char UnmappedLetter()
        => Enumerable.Range('D', 'Z' - 'D' + 1).Select(c => (char)c).FirstOrDefault(c => !Directory.Exists($"{c}:\\"));

    // A pak game: "alpha" on, "offmod" already off, "owned" in a Vortex-owned folder.
    private GameEntry PakGame(string steamAppId = "")
    {
        var root = Path.Combine(_root, "pakgame");
        Put(Path.Combine(root, "mods", "alpha.pak"), "ALPHA");
        Put(Path.Combine(root, "mods", "offmod.pak"), "OFF");
        return new GameEntry
        {
            Id = "pak", GameName = "Pak Game", Engine = "minecraft", GameRoot = root, DataDir = DataDir("pak"), SteamAppId = steamAppId,
            FileExtensions = ["pak"], GroupingRule = "filename_no_ext",
            ModLocations = [new ModLocation("mods", "Mods", "mods")],
        };
    }

    // =====================================================================================================
    // Task 2: Safe Clear's pre-flight
    // =====================================================================================================

    [Fact]
    public async Task A_probe_that_cannot_tell_whether_the_game_runs_refuses_the_clear()
    {
        var g = PakGame();
        var r = await Make(new Provider([g]), new FakeProbe { Throws = new InvalidOperationException("no") })
            .SafeClearAsync(Vanilla, Ts, default);
        Assert.False(r.Ok);
        Assert.Equal("Couldn't verify whether Pak Game is running — close it and try again.", r.RefusedReason);
    }

    [Fact]
    public async Task A_running_game_refuses_the_clear_by_name()
    {
        var g = PakGame();
        var r = await Make(new Provider([g]), new FakeProbe { Running = true }).SafeClearAsync(Vanilla, Ts, default);
        Assert.False(r.Ok);
        Assert.Equal("Close Pak Game before resetting the launcher.", r.RefusedReason);
    }

    [Fact]
    public async Task A_game_on_an_unreachable_drive_refuses_the_clear_by_name()
    {
        var letter = UnmappedLetter();
        if (letter == default) return;
        var ghost = new GameEntry
        {
            Id = "ghost", GameName = "Ghost Game", GameRoot = $"{letter}:\\Games\\Ghost", DataDir = $"{letter}:\\data\\ghost",
            ModLocations = [new ModLocation("mods", "mods", "mods")], FileExtensions = ["pak"], GroupingRule = "filename_no_ext",
        };
        var r = await Make(new Provider([ghost])).SafeClearAsync(Vanilla, Ts, default);
        Assert.False(r.Ok);
        Assert.Equal("Ghost Game's drive is unavailable — reconnect it and try again.", r.RefusedReason);
    }

    [Fact]
    public async Task A_restore_point_volume_whose_free_space_cannot_be_read_says_how_much_it_needs()
    {
        // SafeClearAsync has no space seam, so the volume is one DriveInfo can't read: AvailableBytes is -1 and the
        // sentence prints it through Gb() as "-0.0". That is today's English for the unknown-space branch.
        var letter = UnmappedLetter();
        if (letter == default) return;
        var g = PakGame();
        var r = await Make(new Provider([g]), pointsRoot: $"{letter}:\\restore-points").SafeClearAsync(Vanilla, Ts, default);
        Assert.False(r.Ok);
        Assert.Equal($"Not enough free space: need ~1.0 GB, have -0.0 GB on {letter}:\\.", r.RefusedReason);
    }

    // =====================================================================================================
    // Task 2: Safe Clear's warnings (the "Note: " list under the summary)
    // =====================================================================================================

    // One mod, "alpha", live, with an earlier turned-off copy of it already held: turning it off refuses, and it stays active.
    private GameEntry SoloWithEarlierCopy()
    {
        var root = Path.Combine(_root, "sologame");
        Put(Path.Combine(root, "mods", "alpha.pak"), "ALPHA");
        var g = new GameEntry
        {
            Id = "solo", GameName = "Solo Game", Engine = "minecraft", GameRoot = root, DataDir = DataDir("solo"),
            FileExtensions = ["pak"], GroupingRule = "filename_no_ext",
            ModLocations = [new ModLocation("mods", "Mods", "mods")],
        };
        Put(Path.Combine(Scanner.GameContext(g).DisabledRoot, "alpha", "alpha.pak"), "EARLIER");
        return g;
    }

    [Fact]
    public async Task A_mod_that_would_not_turn_off_is_named_with_the_reason_the_manifest_holds()
    {
        var g = SoloWithEarlierCopy();
        var held = Path.Combine(Scanner.GameContext(g).DisabledRoot, "alpha");
        var r = await Make(new Provider([g])).SafeClearAsync(Vanilla, Ts, default);

        Assert.True(r.Ok);
        const string tail = ", and the mod list only shows the copy that is live. Nothing was moved. Move or remove one of the two copies first.";
        var reason = $"Couldn't turn \"alpha\" off: an earlier turned-off copy of it is already held in {held}{tail}";
        Assert.Equal(reason, Assert.Single(RestorePointManifestStore.Read(RpDir)!.Games.Single().TurnOffSkipped!).Reason);
        Assert.Equal($"Solo Game: \"alpha\" is still active: {reason}", Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task Every_mod_refused_and_the_record_unwritable_says_the_record_could_not_be_updated()
    {
        var g = SoloWithEarlierCopy();
        var orch = Make(new Provider([g]));
        orch.BeforeManifestRewriteForTests = () => throw new IOException("injected: manifest locked");

        var r = await orch.SafeClearAsync(Vanilla, Ts, default);

        Assert.True(r.Ok);
        Assert.Contains("Solo Game: the restore point's record couldn't be updated (injected: manifest locked).", r.Warnings);
    }

    [Fact]
    public async Task Copied_mods_whose_record_cannot_be_saved_say_where_they_are_still_held()
    {
        var g = PakGame();
        var orch = Make(new Provider([g]));
        var calls = 0;
        orch.BeforeManifestRewriteForTests = () => { if (++calls == 1) throw new IOException("injected: manifest locked"); };

        var r = await orch.SafeClearAsync(Vanilla, Ts, default);

        Assert.True(r.Ok);
        Assert.Contains($"Pak Game: the restore point's record of the copied mods couldn't be saved (injected: manifest locked). "
            + $"They are still held in {g.DataDir}; keep that folder until you restore.", r.Warnings);
    }

    [Fact]
    public async Task A_remainder_record_that_cannot_be_saved_says_the_files_were_left_in_place()
    {
        var g = PakGame();
        var orch = Make(new Provider([g]));
        var calls = 0;
        orch.BeforeManifestRewriteForTests = () => { if (++calls == 2) throw new IOException("injected: manifest locked"); };

        var r = await orch.SafeClearAsync(Vanilla, Ts, default);

        Assert.True(r.Ok);
        Assert.Contains("Pak Game: the restore point's record of the files left in the mod folders couldn't be saved "
            + "(injected: manifest locked), so 626 left them in place.", r.Warnings);
    }

    [WindowsFact]
    public async Task A_held_name_windows_cannot_copy_says_the_mods_are_still_held()
    {
        var root = Path.Combine(_root, "dotgame");
        var mods = Path.Combine(root, "mods");
        Directory.CreateDirectory(Path.Combine(mods, "Cool"));
        File.WriteAllText(Path.Combine(mods, "Cool", "data.bin"), "DATA");
        File.WriteAllText(@"\\?\" + Path.Combine(mods, "Cool", "readme."), "DOT");   // only reachable by its exact name
        var g = new GameEntry
        {
            Id = "dot", GameName = "Dot Game", Engine = "minecraft", GameRoot = root, DataDir = DataDir("dot"),
            FileExtensions = ["bin"], ModLocations = [new ModLocation("mods", "Mods", "mods") { Form = "folders" }],
        };

        var r = await Make(new Provider([g])).SafeClearAsync(Vanilla, Ts, default);

        Assert.True(r.Ok);
        // The parenthesis carries the system's own words for the failed copy; the template around it is the pin.
        var w = Assert.Single(r.Warnings);
        const string head = "Dot Game: the turned-off mods couldn't be copied into the restore point (";
        var tail = $"). They are still held in {g.DataDir}; keep that folder until you restore.";
        Assert.StartsWith(head, w);
        Assert.EndsWith(tail, w);
        Assert.Contains("readme", w[head.Length..^tail.Length]);
    }

    [Fact]
    public async Task Files_that_could_not_be_moved_are_counted_and_one_is_named_with_its_reason()
    {
        // A loose file no mod row claims, deleted between the plan and the move: it "stayed", gone before 626 could move it.
        var g = PakGame();
        Put(Path.Combine(g.GameRoot, "mods", "loose.txt"), "LOOSE");
        RestorePointEngine.BeforeRemainderMoveForTests = src => { if (src.EndsWith("loose.txt")) File.Delete(src); };
        SafeClearResult r;
        try { r = await Make(new Provider([g])).SafeClearAsync(Vanilla, Ts, default); }
        finally { RestorePointEngine.BeforeRemainderMoveForTests = null; }

        Assert.True(r.Ok);
        Assert.Contains("Pak Game: 1 file in the mod folders couldn't be moved and is still in place, "
            + "e.g. mods\\loose.txt (it was gone before 626 could move it).", r.Warnings);
    }

    [Fact]
    public async Task A_file_that_changed_while_moving_is_named_with_that_reason()
    {
        var g = PakGame();
        Put(Path.Combine(g.GameRoot, "mods", "loose.txt"), "LOOSE");
        RestorePointEngine.AfterRemainderMoveForTests = dest => { if (dest.EndsWith("loose.txt")) File.WriteAllText(dest, "CHANGED"); };
        SafeClearResult r;
        try { r = await Make(new Provider([g])).SafeClearAsync(Vanilla, Ts, default); }
        finally { RestorePointEngine.AfterRemainderMoveForTests = null; }

        Assert.True(r.Ok);
        Assert.Contains("Pak Game: 1 file in the mod folders couldn't be moved and is still in place, "
            + "e.g. mods\\loose.txt (it changed while 626 was moving it, so it was left in place).", r.Warnings);
    }

    // =====================================================================================================
    // Task 2: the summary, in each shape
    // =====================================================================================================

    private static SafeClearResult Cleared(string? stamp, params string[] warnings)
        => new(true, null, stamp, [], warnings);

    [Fact]
    public void The_summary_with_a_restore_point_names_its_date_and_where_to_find_it()
        => Assert.Equal("Reset complete. Saved a restore point from 05/30/2026 14:32. Find it in Settings → Restore points.",
            SafeClearSummary.SuccessMessage(Cleared("20260530-143200")));

    [Fact]
    public void The_summary_with_no_restore_point_says_so()
        => Assert.Equal("Reset complete. No restore point was created.", SafeClearSummary.SuccessMessage(Cleared(null)));

    [Fact]
    public void The_summary_with_a_stamp_it_cannot_read_confirms_a_restore_point_without_the_date()
        => Assert.Equal("Reset complete. Saved a restore point. Find it in Settings → Restore points.",
            SafeClearSummary.SuccessMessage(Cleared("not-a-stamp")));

    [Fact]
    public void The_summary_lists_warnings_after_the_note_marker_on_one_line_and_skips_blank_ones()
        => Assert.Equal("Reset complete. Saved a restore point from 05/30/2026 14:32. Find it in Settings → Restore points. "
                + "Note: First warning. Second warning.",
            SafeClearSummary.SuccessMessage(Cleared("20260530-143200", "First warning.", "  ", "Second warning.")));

    [Fact]
    public void The_summary_with_warnings_and_no_restore_point_keeps_the_order()
        => Assert.Equal("Reset complete. No restore point was created. Note: Only warning.",
            SafeClearSummary.SuccessMessage(Cleared(null, "Only warning.")));

    private static RestoreResult Restored(bool ok, params string[] warnings) => new(ok, null, [], warnings);

    [Fact]
    public void A_restore_with_one_thing_to_look_at_says_the_setup_is_back_and_bullets_it()
        => Assert.Equal("Your setup is restored. A few things need a look:\n\n- Pak Game: \"alpha\" is not back on: it didn't come back on.",
            SafeClearSummary.RestoreNotes(Restored(true, "Pak Game: \"alpha\" is not back on: it didn't come back on.")));

    [Fact]
    public void A_restore_with_two_things_to_look_at_bullets_each_on_its_own_line_and_drops_blank_ones()
        => Assert.Equal("Your setup is restored. A few things need a look:\n\n- First.\n- Second.",
            SafeClearSummary.RestoreNotes(Restored(true, "First.", " ", "Second.")));

    [Fact]
    public void A_restore_with_nothing_to_say_or_a_refused_one_has_no_notes()
    {
        Assert.Null(SafeClearSummary.RestoreNotes(Restored(true)));
        Assert.Null(SafeClearSummary.RestoreNotes(Restored(false, "x")));
    }

    // =====================================================================================================
    // Task 3: manifest validation, and the refusals of a Safe Clear restore
    // =====================================================================================================

    // The same game id, now registered at another folder.
    private GameEntry Moved(GameEntry g) => new()
    {
        Id = g.Id, GameName = g.GameName, Engine = g.Engine, SteamAppId = g.SteamAppId, GameRoot = Path.Combine(_root, "somewhere-else"),
        DataDir = g.DataDir, FileExtensions = g.FileExtensions, GroupingRule = g.GroupingRule, ModLocations = g.ModLocations,
    };

    private static RestorePointManifest Sealed(bool complete = true, int schema = 1, string? kind = null, params GameArchive[] games)
        => new(schema, "0.25.0", Ts, complete, true, 0, 0, games, kind);

    [Fact]
    public void Validation_says_a_missing_manifest_means_an_incomplete_or_missing_point()
        => Assert.Equal("No manifest found — the restore point is incomplete or missing.",
            RestorePointManifestStore.Validate(null, 2).Reason);

    [Fact]
    public void Validation_says_an_unsealed_point_did_not_finish_sealing()
        => Assert.Equal("Restore point is incomplete (the Safe Clear didn't finish sealing it).",
            RestorePointManifestStore.Validate(Sealed(complete: false), 2).Reason);

    [Fact]
    public void Validation_says_a_newer_format_needs_an_update_and_names_both_numbers()
        => Assert.Equal("Restore point uses a newer format (schema 99 > supported 2) — update the launcher.",
            RestorePointManifestStore.Validate(Sealed(schema: 99), 2).Reason);

    [Fact]
    public async Task Restoring_a_point_that_is_not_there_gives_the_validation_sentence()
    {
        var r = await Make(new Provider([PakGame()])).RestoreAsync("20260101-000000", default);
        Assert.False(r.Ok);
        Assert.Equal("No manifest found — the restore point is incomplete or missing.", r.RefusedReason);
    }

    [Fact]
    public async Task Restoring_a_game_that_moved_says_to_resolve_the_conflicts_first()
    {
        // The App always replaces this with its own sentence (MainWindow), so a person never reads it; it is pinned
        // because the Core string stays English on purpose.
        var g = PakGame();
        Assert.True((await Make(new Provider([g])).SafeClearAsync(Vanilla, Ts, default)).Ok);

        var r = await Make(new Provider([Moved(g)])).RestoreAsync(Ts, default);

        Assert.False(r.Ok);
        Assert.Equal("Some games have moved since this restore point — resolve the conflicts first.", r.RefusedReason);
        Assert.Single(r.Conflicts);
    }

    [Fact]
    public async Task A_game_missing_from_the_restored_registry_is_skipped_by_name()
    {
        var g = PakGame();
        Assert.True((await Make(new Provider([g])).SafeClearAsync(Vanilla, Ts, default)).Ok);

        var r = await Make(new Provider([])).RestoreAsync(Ts, default);

        Assert.True(r.Ok);
        Assert.Equal("Pak Game: not in the restored registry — skipped.", Assert.Single(r.Warnings));
    }

    // =====================================================================================================
    // Task 3: the interrupted-reset messages
    // =====================================================================================================

    [Fact]
    public void A_reset_made_by_a_newer_626_says_it_cannot_be_read_here_and_nothing_was_discarded()
        => Assert.Equal("A reset made by a newer version of 626 didn't finish. Its restore point is complete, but this version "
            + "can't read it. Update 626 to restore it. Nothing has been discarded.", RestorePointOrchestrator.InterruptedNewerMessage);

    [Fact]
    public void Acknowledging_a_reset_from_a_newer_626_says_only_the_reminder_goes()
        => Assert.Equal("Choose Got it to stop this reminder. Only the reminder goes: the restore point stays where it is, "
            + "and the newer version of 626 can still restore it.", RestorePointOrchestrator.InterruptedNewerAcknowledge);

    // =====================================================================================================
    // Task 3: the grouped "not put back" and "not back on" lines, at 1, 2, 5 and 6 names
    // =====================================================================================================

    // A game whose mods folder holds `count` loose files no mod row claims: vanilla sweeps them into the restore point.
    private GameEntry LooseFilesGame(int count)
    {
        var root = Path.Combine(_root, "loosegame");
        for (var i = 1; i <= count; i++) Put(Path.Combine(root, "mods", $"loose{i}.txt"), "LOOSE" + i);
        return new GameEntry
        {
            Id = "loose", GameName = "Loose Game", Engine = "minecraft", GameRoot = root, DataDir = DataDir("loose"),
            FileExtensions = ["jar"], ModLocations = [new ModLocation("mods", "Mods", "mods")],
        };
    }

    [Theory]
    [InlineData(1, "\"mods\\loose1.txt\" was not put back")]
    [InlineData(2, "\"mods\\loose1.txt\", \"mods\\loose2.txt\" were not put back")]
    [InlineData(5, "\"mods\\loose1.txt\", \"mods\\loose2.txt\", \"mods\\loose3.txt\", \"mods\\loose4.txt\", \"mods\\loose5.txt\" were not put back")]
    [InlineData(6, "\"mods\\loose1.txt\", \"mods\\loose2.txt\", \"mods\\loose3.txt\", \"mods\\loose4.txt\", \"mods\\loose5.txt\" and 1 more were not put back")]
    public async Task Remainder_files_that_did_not_come_back_for_one_reason_read_as_one_line(int count, string shown)
    {
        var g = LooseFilesGame(count);
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        Directory.Delete(Path.Combine(RpDir, "games", g.Id, RestorePointEngine.RemainderDirName), recursive: true);   // every copy gone

        var r = await orch.RestoreAsync(Ts, default);

        Assert.True(r.Ok);
        Assert.Equal($"Loose Game: {shown}: it is missing from the restore point", Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task Many_more_than_six_say_how_many_more()
    {
        var g = LooseFilesGame(8);
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        Directory.Delete(Path.Combine(RpDir, "games", g.Id, RestorePointEngine.RemainderDirName), recursive: true);

        var r = await orch.RestoreAsync(Ts, default);

        Assert.Equal("Loose Game: \"mods\\loose1.txt\", \"mods\\loose2.txt\", \"mods\\loose3.txt\", \"mods\\loose4.txt\", "
            + "\"mods\\loose5.txt\" and 3 more were not put back: it is missing from the restore point", Assert.Single(r.Warnings));
    }

    // A ban-risk game with `count` mods: the clear holds them all, and an unacknowledged restore leaves them held.
    private GameEntry BanRiskMods(int count)
    {
        var root = Path.Combine(_root, "bangame");
        for (var i = 1; i <= count; i++) Put(Path.Combine(root, "mods", $"m{i}.pak"), "M" + i);
        return new GameEntry
        {
            Id = "ban", GameName = "Ban Game", Engine = "minecraft", SteamAppId = "4032350", GameRoot = root, DataDir = DataDir("ban"),
            FileExtensions = ["pak"], GroupingRule = "filename_no_ext", ModLocations = [new ModLocation("mods", "Mods", "mods")],
        };
    }

    private const string BanRiskReason = "this game carries a ban risk, so 626 won't turn mods on without your say-so. Turn them on from the launcher, which asks first.";

    [Fact]
    public void The_ban_risk_reasons_are_pinned_as_the_constants_hold_them()
    {
        Assert.Equal(BanRiskReason, RestorePointEngine.BanRiskLeftOff);
        Assert.Equal("kept in your restore point because of ban risk; restore it after turning mods on with the acknowledgment",
            RestorePointEngine.RemainderKeptForBanRisk);
        Assert.Equal("this game carries a ban risk, so 626 left its mod loader files as they are. Put them back from the launcher, which asks first.",
            RestorePointEngine.FrameworksKeptForBanRisk);
        Assert.Equal("already on (a different copy), so 626 left it as it is.", RestorePointEngine.AlreadyOnDifferentCopy);
        Assert.Equal("the data folder holds a different copy than the restore point, so 626 left it as it is.", RestorePointEngine.DifferentCopy);
    }

    [Theory]
    [InlineData(1, "\"m1\" is")]
    [InlineData(2, "\"m2\", \"m1\" are")]
    [InlineData(5, "\"m5\", \"m4\", \"m3\", \"m2\", \"m1\" are")]
    [InlineData(6, "\"m6\", \"m5\", \"m4\", \"m3\", \"m2\", \"m1\" are")]
    public async Task Mods_left_off_for_one_reason_read_as_one_line_with_is_or_are(int count, string shown)
    {
        var g = BanRiskMods(count);
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);

        var r = await orch.RestoreAsync(Ts, default);

        Assert.True(r.Ok);
        Assert.Equal($"Ban Game: {shown} not back on: {BanRiskReason}", Assert.Single(r.Warnings));
    }

    // =====================================================================================================
    // Task 3: kind restore (the Patch Day snapshot, restored over the live game)
    // =====================================================================================================

    private static readonly DateTime Installed = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

    private sealed record Fx(GameEntry Game, RestorePointOrchestrator Orch, FakeProbe Probe, string Root, string Win64, string Data);

    private static readonly string[] Ue4ssFiles = ["dwmapi.dll", "ue4ss/UE4SS.dll"];

    private static void RegisterFramework(GameEntry g, string installPath, DateTime stamp)
    {
        var dir = Path.Combine(g.DataDir!, "frameworks", "ue4ss");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "install.json"), JsonSerializer.Serialize(
            new FrameworkInstallManifest("ue4ss", "UE4SS", "team", installPath, Ue4ssFiles, stamp, null),
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }

    // A UE4SS game with its framework registered, and a metadata.json to merge.
    private Fx Palworld(string? steamAppId = null, IEnumerable<GameEntry>? alsoRegistered = null)
    {
        var root = Path.Combine(_root, "Palworld");
        var win64 = Path.Combine(root, "Pal", "Binaries", "Win64");
        Put(Path.Combine(win64, "Palworld-Win64-Shipping.exe"), "EXE");
        Put(Path.Combine(win64, "dwmapi.dll"), "PROXY-V1");
        Put(Path.Combine(win64, "ue4ss", "UE4SS.dll"), "UE4SS-V1");
        var data = DataDir("palworld");
        var g = new GameEntry
        {
            Id = "palworld", GameName = "Palworld", Engine = "ue-pak", GameRoot = root, DataDir = data, SteamAppId = steamAppId,
            FileExtensions = ["pak"], GroupingRule = "filename_no_ext",
            ModLocations = [new ModLocation("mods", "Mods", "Pal/Content/Paks/~mods")],
        };
        Directory.CreateDirectory(Path.Combine(root, "Pal", "Content", "Paks", "~mods"));
        RegisterFramework(g, win64, Installed);
        Put(Path.Combine(data, "metadata.json"), "{\"v\":{\"nexusModId\":1}}");
        var probe = new FakeProbe();
        var orch = new RestorePointOrchestrator(DataRoot, Points, "0.25.0", new Provider([g, .. alsoRegistered ?? []]), new FakeNexus(), probe);
        return new Fx(g, orch, probe, root, win64, data);
    }

    private async Task<string> CapturePatchDay(Fx fx)
    {
        var cap = await fx.Orch.CaptureGameOnlyAsync(fx.Game.Id, RestorePointKinds.PatchDay, Cap, default);
        Assert.True(cap.Ok, cap.RefusedReason);
        Put(Path.Combine(fx.Win64, "dwmapi.dll"), "PROXY-V2");   // the player carries on, so the restore has something to do
        return cap.RestorePointTimestamp!;
    }

    private static string Undo => $"{Snap1}-palworld";

    private async Task<string> Refusal(Fx fx, string ts, Func<Fx, Task>? beforeRestore = null)
    {
        var r = await fx.Orch.RestoreAsync(ts, default, Snap1);
        Assert.False(r.Ok);
        return r.RefusedReason!;
    }

    [Fact]
    public async Task A_kind_restore_gives_the_manifest_validation_sentences_too()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var m = RestorePointManifestStore.Read(Path.Combine(Points, ts))!;
        RestorePointManifestStore.WriteSealed(Path.Combine(Points, ts), m with { SchemaVersion = 99 });
        Assert.Equal("Restore point uses a newer format (schema 99 > supported 2) — update the launcher.", await Refusal(fx, ts));
        RestorePointManifestStore.WriteSealed(Path.Combine(Points, ts), m with { Complete = false });
        Assert.Equal("Restore point is incomplete (the Safe Clear didn't finish sealing it).", await Refusal(fx, ts));
    }

    [Fact]
    public async Task A_restore_point_whose_name_is_not_a_plain_name_is_refused()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        Directory.CreateDirectory(Path.Combine(Points, "sub", "x"));
        File.Copy(Path.Combine(Points, ts, RestorePointManifestStore.FileName), Path.Combine(Points, "sub", "x", RestorePointManifestStore.FileName));
        Assert.Equal("Couldn't restore: the restore point's name isn't a plain name.", await Refusal(fx, "sub/x"));
    }

    [Fact]
    public async Task An_unfinished_reset_refuses_a_kind_restore()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        File.WriteAllText(Path.Combine(DataRoot, SafeClearLock.FileName), "20261001-000000");
        Assert.Equal("A reset didn't finish. Deal with it first, then 626 can restore this snapshot.", await Refusal(fx, ts));
    }

    [Fact]
    public async Task A_snapshot_of_two_games_is_refused_as_not_a_single_game()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var m = RestorePointManifestStore.Read(Path.Combine(Points, ts))!;
        RestorePointManifestStore.WriteSealed(Path.Combine(Points, ts), m with { Games = [m.Games[0], m.Games[0] with { Id = "other" }] });
        Assert.Equal("This snapshot isn't of a single game, so 626 can't restore it.", await Refusal(fx, ts));
    }

    [Fact]
    public async Task A_snapshot_whose_files_are_gone_is_refused()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        Directory.Delete(Path.Combine(Points, ts, "games", "palworld"), recursive: true);
        Assert.Equal("This snapshot's files are missing, so nothing was restored.", await Refusal(fx, ts));
    }

    [Fact]
    public async Task A_game_that_moved_since_the_snapshot_is_refused_by_name()
    {
        // Like the Safe Clear conflict line, the App replaces this with its own sentence; it is pinned all the same.
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var elsewhere = Moved(fx.Game);
        var orch = new RestorePointOrchestrator(DataRoot, Points, "0.25.0", new Provider([elsewhere]), new FakeNexus(), fx.Probe);
        var r = await orch.RestoreAsync(ts, default, Snap1);
        Assert.False(r.Ok);
        Assert.Equal("Palworld has moved since this snapshot, so 626 didn't restore it.", r.RefusedReason);
    }

    [Fact]
    public async Task A_game_no_longer_in_the_library_is_refused_by_name()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var orch = new RestorePointOrchestrator(DataRoot, Points, "0.25.0", new Provider([]), new FakeNexus(), fx.Probe);
        var r = await orch.RestoreAsync(ts, default, Snap1);
        Assert.False(r.Ok);
        Assert.Equal("Palworld isn't in your library any more, so 626 can't restore its snapshot.", r.RefusedReason);
    }

    [Fact]
    public async Task A_probe_that_cannot_tell_whether_the_game_runs_refuses_the_kind_restore()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        fx.Probe.Throws = new InvalidOperationException("no");
        Assert.Equal("Couldn't verify whether Palworld is running. Close it and try again.", await Refusal(fx, ts));
    }

    [Fact]
    public async Task A_running_game_refuses_the_kind_restore_by_name()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        fx.Probe.Running = true;
        Assert.Equal("Close Palworld before restoring its snapshot.", await Refusal(fx, ts));
    }

    [Fact]
    public async Task A_snapshot_that_cannot_be_applied_safely_is_refused_before_anything_is_taken()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var rp = Path.Combine(Points, ts);
        var m = RestorePointManifestStore.Read(rp)!;
        var ga = m.Games[0];
        var fw = ga.Frameworks[0] with { InstalledFiles = ga.Frameworks[0].InstalledFiles.Append("../evil.dll").ToList() };
        RestorePointManifestStore.WriteSealed(rp, m with { Games = [ga with { Frameworks = [fw] }] });

        Assert.Equal("This snapshot can't be restored safely: Restore refused: framework file \"../evil.dll\" escapes the install root. "
            + "Nothing was changed.", await Refusal(fx, ts));
    }

    [Fact]
    public async Task A_current_setup_that_cannot_be_saved_first_carries_the_capture_refusal()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        fx.Orch.SpaceCheckForTests = (path, payload) => SpaceCheck.Evaluate(Path.GetPathRoot(Path.GetFullPath(path))!, payload, availableBytes: 0);
        var volume = Path.GetPathRoot(Path.GetFullPath(Points))!;
        Assert.Equal($"Couldn't save your current setup first, so nothing was restored. Not enough free space: need ~1.0 GB, have 0.0 GB on {volume}.",
            await Refusal(fx, ts));
    }

    [Fact]
    public async Task A_restore_that_cannot_note_itself_first_says_so_and_names_the_way_back()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        // A folder squatting on the record's path: the atomic move cannot replace it.
        Directory.CreateDirectory(RestoreJournal.PathFor(DataRoot));
        Put(Path.Combine(RestoreJournal.PathFor(DataRoot), "x"), "x");
        // The system's words for the same failure, from the same call on this machine.
        var os = Assert.ThrowsAny<Exception>(() => RestoreJournal.Write(DataRoot, new InterruptedRestore(ts, Undo, "palworld", "Palworld", DateTime.UtcNow))).Message;

        Assert.Equal($"Couldn't note the restore first, so nothing was restored. {os} Your setup from before is saved as {Undo}.",
            await Refusal(fx, ts));
    }

    [Fact]
    public async Task A_restore_that_fails_partway_names_the_way_back_and_keeps_the_record()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        fx.Orch.BeforeOverlayForTests = () => Hold(Path.Combine(fx.Win64, "dwmapi.dll"), FileShare.None, FileAccess.Read);   // the swap can't land

        var reason = await Refusal(fx, ts);

        // The system's words for the same swap, from the same call on this machine (the file is still held).
        var scratch = Path.Combine(_root, "swap.tmp");
        Put(scratch, "NEW");
        var os = Assert.ThrowsAny<Exception>(() => File.Move(scratch, Path.Combine(fx.Win64, "dwmapi.dll"), overwrite: true)).Message;
        Assert.Equal($"626 couldn't finish the restore: {os} Your setup from before it is saved as {Undo}; restore that to go back to where you were.", reason);
        Assert.True(File.Exists(RestoreJournal.PathFor(DataRoot)));
    }

    [Fact]
    public async Task A_finished_kind_restore_names_the_way_back_in_its_last_note()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var r = await fx.Orch.RestoreAsync(ts, default, Snap1);
        Assert.True(r.Ok, r.RefusedReason);
        Assert.Equal([$"Your setup from before this restore is saved as {Undo}. Restore it to go back."], r.Warnings);
    }

    // ---- the overlay's notes, as the restore prints them ("{Game}: {note}") ----

    private async Task<IReadOnlyList<string>> Notes(Fx fx, string ts)
    {
        var r = await fx.Orch.RestoreAsync(ts, default, Snap1);
        Assert.True(r.Ok, r.RefusedReason);
        Assert.Equal($"Your setup from before this restore is saved as {Undo}. Restore it to go back.", r.Warnings[^1]);
        return r.Warnings.Take(r.Warnings.Count - 1).ToList();
    }

    [Fact]
    public async Task A_ban_risk_game_keeps_its_mod_loader_files_and_says_to_put_them_back_from_the_launcher()
    {
        var fx = Palworld(steamAppId: "4032350");
        var ts = await CapturePatchDay(fx);
        Assert.Equal(["Palworld: this game carries a ban risk, so 626 left its mod loader files as they are. Put them back from the launcher, which asks first."],
            await Notes(fx, ts));
    }

    [Fact]
    public async Task Play_vanilla_keeps_the_mod_loader_files_where_they_are()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        Put(Path.Combine(fx.Data, "vanilla-stash.json"), "{}");
        Assert.Equal(["Palworld: Play vanilla is on for this game (626 stepped some mod loader files aside), so 626 left its mod loader files as they are."],
            await Notes(fx, ts));
    }

    [Fact]
    public async Task A_framework_removed_since_the_snapshot_is_not_put_back()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        FrameworkRegistry.Uninstall(fx.Data, "ue4ss", fx.Root);
        Assert.Equal(["Palworld: UE4SS isn't installed now, so 626 didn't put it back."], await Notes(fx, ts));
    }

    [Fact]
    public async Task A_framework_updated_since_the_snapshot_keeps_its_files()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        RegisterFramework(fx.Game, fx.Win64, Installed.AddDays(3));
        Assert.Equal(["Palworld: UE4SS was installed or updated since the snapshot, so 626 left its files as they are."], await Notes(fx, ts));
    }

    [Fact]
    public async Task A_framework_that_moved_keeps_its_files()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var elsewhere = Path.Combine(_root, "elsewhere");
        Directory.CreateDirectory(elsewhere);
        RegisterFramework(fx.Game, elsewhere, Installed);
        Assert.Equal(["Palworld: UE4SS now lives somewhere else, so 626 left its files as they are."], await Notes(fx, ts));
    }

    [Fact]
    public async Task A_framework_switched_off_keeps_its_files()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        FrameworkRegistry.Disable(fx.Data, "ue4ss");
        Assert.Equal(["Palworld: UE4SS is switched off, so 626 left its files as they are."], await Notes(fx, ts));
    }

    [Fact]
    public async Task A_keyed_file_that_cannot_be_merged_is_replaced_whole_and_the_restore_says_so()
    {
        var fx = Palworld();
        Put(Path.Combine(fx.Data, "classification.json"), "{\"Alpha\":\"gameplay\"}");
        var ts = await CapturePatchDay(fx);
        Put(Path.Combine(fx.Data, "classification.json"), "[1,2,3]");   // no longer a keyed map
        Assert.Equal(["Palworld: classification.json couldn't be merged with the snapshot's copy, so 626 replaced it whole. "
            + "Anything added to it since the snapshot is only in the copy saved before this restore."], await Notes(fx, ts));
    }

    // ---- the prune's second note ----

    private static readonly DateTime Now = new(2026, 10, 17, 12, 0, 0, DateTimeKind.Utc);

    private async Task<string> SeedUndo(Fx fx, int days)
    {
        var r = await fx.Orch.CaptureGameOnlyAsync(fx.Game.Id, RestorePointKinds.BeforeRestore, Now.AddDays(-days).ToString("yyyyMMdd-HHmmss"), default);
        Assert.True(r.Ok, r.RefusedReason);
        return r.RestorePointTimestamp!;
    }

    [Fact]
    public async Task One_undo_snapshot_that_would_not_go_reads_as_the_singular_and_promises_a_retry()
    {
        var fx = Palworld();
        fx.Orch.UtcNowForTests = () => Now;
        await SeedUndo(fx, 2); await SeedUndo(fx, 3);
        var stuck = await SeedUndo(fx, 4);
        var ts = await CapturePatchDay(fx);
        Hold(Path.Combine(Points, stuck, RestorePointOrchestrator.CaptureClaimFile), FileShare.None, FileAccess.Read);

        var r = await fx.Orch.RestoreAsync(ts, default, "20261017-110000");

        Assert.True(r.Ok, r.RefusedReason);
        Assert.Contains($"Couldn't fully remove 1 older undo snapshot for Palworld: {stuck}. 626 will try again later.", r.Warnings);
    }

    [Fact]
    public async Task Two_undo_snapshots_that_would_not_go_read_as_a_list_and_the_plural()
    {
        var fx = Palworld();
        fx.Orch.UtcNowForTests = () => Now;
        await SeedUndo(fx, 2); await SeedUndo(fx, 3);
        var stuckA = await SeedUndo(fx, 4);
        var stuckB = await SeedUndo(fx, 5);
        var ts = await CapturePatchDay(fx);
        Hold(Path.Combine(Points, stuckA, RestorePointOrchestrator.CaptureClaimFile), FileShare.None, FileAccess.Read);
        Hold(Path.Combine(Points, stuckB, RestorePointOrchestrator.CaptureClaimFile), FileShare.None, FileAccess.Read);

        var r = await fx.Orch.RestoreAsync(ts, default, "20261017-110000");

        Assert.True(r.Ok, r.RefusedReason);
        Assert.Contains($"Couldn't fully remove 2 older undo snapshots for Palworld: {stuckB}, {stuckA}. 626 will try again later.", r.Warnings);   // oldest first
    }

    // =====================================================================================================
    // Task 4: why a mod is not back on, as the orchestrator prints it ("{Game}: "x" is not back on: {reason}")
    // =====================================================================================================

    private static string HeldFile(RestorePointManifest m)
        => m.Games.Single().HeldCopies!.Single(h => h.Name == "alpha").Files.Single(f => f.Rel.EndsWith("alpha.pak")).Rel;

    // Vanilla clear of the pak game, then the data folder's holdings go, so Restore must put the archived copies back.
    private async Task<(GameEntry G, Provider P, RestorePointOrchestrator Orch, string Held)> ClearedWithHoldingsGone()
    {
        var g = PakGame();
        var p = new Provider([g]);
        var orch = Make(p);
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        Directory.Delete(p.ContextFor(g).DisabledRoot, recursive: true);
        return (g, p, orch, HeldFile(RestorePointManifestStore.Read(RpDir)!));
    }

    private static string AlphaLine(string reason) => $"Pak Game: \"alpha\" is not back on: {reason}";

    [Fact]
    public async Task A_mod_live_under_the_same_name_in_another_folder_is_left_as_it_is()
    {
        var g = new GameEntry
        {
            Id = "two", GameName = "Two Game", Engine = "minecraft", GameRoot = Path.Combine(_root, "twogame"), DataDir = DataDir("two"),
            FileExtensions = ["pak"], GroupingRule = "filename_no_ext",
            ModLocations = [new ModLocation("mods", "Mods", "mods"), new ModLocation("mods2", "Mods 2", "mods2")],
        };
        Put(Path.Combine(g.GameRoot, "mods", "alpha.pak"), "ALPHA");
        Directory.CreateDirectory(Path.Combine(g.GameRoot, "mods2"));
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        Put(Path.Combine(g.GameRoot, "mods2", "alpha.pak"), "ALPHA-ELSEWHERE");

        var r = await orch.RestoreAsync(Ts, default);

        Assert.True(r.Ok);
        Assert.Equal("Two Game: \"alpha\" is not back on: already on (a different copy), so 626 left it as it is.", Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task A_held_copy_that_names_a_path_outside_the_data_folder_is_refused_for_that_mod()
    {
        var (g, _, orch, held) = await ClearedWithHoldingsGone();
        var m = RestorePointManifestStore.Read(RpDir)!;
        var ga = m.Games.Single();
        var bad = new HeldCopy("alpha", [new MovedFile("..\\evil.txt", 1, "00")]);
        RestorePointManifestStore.WriteSealed(RpDir, m with { Games = [ga with { HeldCopies = ga.HeldCopies!.Select(h => h.Name == "alpha" ? bad : h).ToList() }] });

        var r = await orch.RestoreAsync(Ts, default);

        Assert.Contains(AlphaLine("its copy in the restore point names a path outside the data folder (\"..\\evil.txt\"); nothing was restored for it."), r.Warnings);
    }

    [Fact]
    public async Task A_held_copy_that_the_data_folder_differs_from_is_left_as_it_is()
    {
        var g = PakGame();
        var p = new Provider([g]);
        var orch = Make(p);
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        var held = Path.Combine(p.ContextFor(g).DisabledRoot, "alpha");
        File.WriteAllText(Path.Combine(held, "alpha.pak"), "ALPHA-V2");   // present, but not what the record says
        File.Delete(Path.Combine(held, "meta.json"));                     // and something is missing, so the archive is consulted

        var r = await orch.RestoreAsync(Ts, default);

        Assert.Contains(AlphaLine("the data folder holds a different copy than the restore point, so 626 left it as it is."), r.Warnings);
    }

    [Fact]
    public async Task An_archived_copy_that_is_missing_a_file_is_refused_by_that_file()
    {
        var (g, _, orch, held) = await ClearedWithHoldingsGone();
        File.Delete(Path.Combine(RpDir, "games", "pak", "held", held));

        var r = await orch.RestoreAsync(Ts, default);

        Assert.Contains(AlphaLine($"its copy in the restore point is missing \"{held}\"; nothing was restored for it."), r.Warnings);
    }

    [Fact]
    public async Task A_damaged_archived_copy_is_refused_by_that_file()
    {
        var (g, _, orch, held) = await ClearedWithHoldingsGone();
        File.WriteAllText(Path.Combine(RpDir, "games", "pak", "held", held), "TAMPERED");

        var r = await orch.RestoreAsync(Ts, default);

        Assert.Contains(AlphaLine($"its copy in the restore point is damaged (checksum mismatch on \"{held}\"); nothing was restored for it."), r.Warnings);
    }

    [Fact]
    public async Task A_put_back_that_fails_carries_the_failures_own_words()
    {
        var (g, _, orch, held) = await ClearedWithHoldingsGone();
        RestorePointEngine.BeforeHeldPutBackFileForTests = _ => throw new IOException("injected: disk full");
        RestoreResult r;
        try { r = await orch.RestoreAsync(Ts, default); }
        finally { RestorePointEngine.BeforeHeldPutBackFileForTests = null; }

        // Both held mods hit the same failure, so they read as one line.
        Assert.Contains("Pak Game: \"offmod\", \"alpha\" are not back on: its copy couldn't be put back into the data folder (injected: disk full); nothing was restored for it.", r.Warnings);
    }

    [Fact]
    public async Task A_copy_that_changes_between_the_check_and_the_copy_fails_its_checksum_after_copying()
    {
        var (g, _, orch, held) = await ClearedWithHoldingsGone();
        var archived = Path.Combine(RpDir, "games", "pak", "held", held);
        // Same length, different bytes, swapped in after the archive was checked and before it is copied.
        RestorePointEngine.BeforeHeldPutBackFileForTests = dest => { if (dest.EndsWith("alpha.pak")) File.WriteAllText(archived, "XXXXX"); };
        RestoreResult r;
        try { r = await orch.RestoreAsync(Ts, default); }
        finally { RestorePointEngine.BeforeHeldPutBackFileForTests = null; }

        Assert.Contains(AlphaLine($"its copy couldn't be put back into the data folder (checksum mismatch after copying \"{held}\" back); nothing was restored for it."),
            r.Warnings);
    }

    [Fact]
    public async Task A_direct_inject_mod_whose_holding_is_gone_says_it_did_not_come_back_on()
    {
        // No lane but the scanner reports why a toggle did nothing: a direct-inject enable of a name the holding
        // no longer has is a safe no-op, so the restore finds it still off with no reason recorded. The record's
        // held copies go too, so nothing puts the holding back first.
        var gameRoot = Path.Combine(_root, "digame");
        Put(Path.Combine(gameRoot, "Game", "erss-fg.dll"), "FG");
        var g = new GameEntry
        {
            Id = "di", GameName = "DI Game", Engine = "fromsoft", GameRoot = gameRoot, DataDir = DataDir("di"),
            ModLocations = [new ModLocation("mods", "mods", "mods")], FileExtensions = ["pak"], GroupingRule = "filename_no_ext",
        };
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        Directory.Delete(DirectInjectListing.Holding(g), recursive: true);
        var m = RestorePointManifestStore.Read(RpDir)!;
        RestorePointManifestStore.WriteSealed(RpDir, m with { Games = [m.Games.Single() with { HeldCopies = [] }] });

        var r = await orch.RestoreAsync(Ts, default);

        Assert.True(r.Ok);
        Assert.Equal("DI Game: \"ERSS2 Frame Gen\" is not back on: it didn't come back on.", Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task A_mod_with_files_missing_from_the_remainder_is_left_off_and_the_files_are_named()
    {
        var root = Path.Combine(_root, "mc3");
        Put(Path.Combine(root, "mods", "Cool", "main.bin"), "COOL");
        var g = new GameEntry
        {
            Id = "mc3", GameName = "MC3", Engine = "minecraft", GameRoot = root, DataDir = DataDir("mc3"),
            FileExtensions = ["bin"], ModLocations = [new ModLocation("mods", "Mods", "mods") { Form = "folders" }],
        };
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        var m = RestorePointManifestStore.Read(RpDir)!;
        RestorePointManifestStore.WriteSealed(RpDir, m with
        {
            Games = [m.Games[0] with { VanillaRemainder = [new MovedFile(Path.Combine("mods", "Cool", "extra.txt"), 1, "00")] }],
        });

        var r = await orch.RestoreAsync(Ts, default);

        Assert.Equal(["MC3: \"mods\\Cool\\extra.txt\" was not put back: it is missing from the restore point",
            "MC3: \"Cool\" is not back on: some of its files didn't come back from the restore point, so 626 left it off."], r.Warnings);
    }

    // =====================================================================================================
    // Task 4: the remainder, when it does not come back
    // =====================================================================================================

    // A game whose mods folder holds loose files; vanilla sweeps them into the restore point. Returns the orchestrator
    // after the clear. The manifest's remainder list is then edited by the test, or the live folders are.
    private async Task<(GameEntry G, RestorePointOrchestrator Orch)> ClearedWithLoose(params string[] rels)
    {
        var root = Path.Combine(_root, "loosegame");
        foreach (var rel in rels) Put(Path.Combine(root, rel), "BODY:" + rel);
        var g = new GameEntry
        {
            Id = "loose", GameName = "Loose Game", Engine = "minecraft", GameRoot = root, DataDir = DataDir("loose"),
            FileExtensions = ["jar"], ModLocations = [new ModLocation("mods", "Mods", "mods")],
        };
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        return (g, orch);
    }

    private void Remainder(params MovedFile[] files)
    {
        var m = RestorePointManifestStore.Read(RpDir)!;
        RestorePointManifestStore.WriteSealed(RpDir, m with { Games = [m.Games[0] with { VanillaRemainder = files }] });
    }

    [Fact]
    public async Task A_remainder_path_that_escapes_the_game_folder_is_refused()
    {
        var (_, orch) = await ClearedWithLoose("mods\\a.txt");
        Remainder(new MovedFile("..\\x.txt", 1, "00"));
        Assert.Equal("Loose Game: \"..\\x.txt\" was not put back: its path is outside the game folder, so it was refused",
            Assert.Single((await orch.RestoreAsync(Ts, default)).Warnings));
    }

    [Fact]
    public async Task A_remainder_path_outside_the_mod_only_folders_stays_in_the_restore_point()
    {
        var (_, orch) = await ClearedWithLoose("mods\\a.txt");
        Remainder(new MovedFile("bin\\x.txt", 1, "00"));
        Assert.Equal($"Loose Game: \"bin\\x.txt\" was not put back: it isn't in a folder 626 knows holds only mods now, so it was left in your restore point at "
            + Path.Combine(RpDir, "games", "loose", "vanilla-remainder", "bin\\x.txt"),
            Assert.Single((await orch.RestoreAsync(Ts, default)).Warnings));
    }

    [Fact]
    public async Task A_file_in_the_remainders_place_is_left_as_it_is()
    {
        var (g, orch) = await ClearedWithLoose("mods\\a.txt");
        Put(Path.Combine(g.GameRoot, "mods", "a.txt"), "SOMETHING ELSE");
        Assert.Equal("Loose Game: \"mods\\a.txt\" was not put back: a different file is in its place now, so 626 left that file as it is",
            Assert.Single((await orch.RestoreAsync(Ts, default)).Warnings));
    }

    [Fact]
    public async Task A_remainder_copy_that_is_missing_says_so()
    {
        var (g, orch) = await ClearedWithLoose("mods\\a.txt");
        File.Delete(Path.Combine(RpDir, "games", "loose", "vanilla-remainder", "mods", "a.txt"));
        Assert.Equal("Loose Game: \"mods\\a.txt\" was not put back: it is missing from the restore point",
            Assert.Single((await orch.RestoreAsync(Ts, default)).Warnings));
    }

    [Fact]
    public async Task A_remainder_copy_that_is_damaged_says_so()
    {
        var (g, orch) = await ClearedWithLoose("mods\\a.txt");
        File.WriteAllText(Path.Combine(RpDir, "games", "loose", "vanilla-remainder", "mods", "a.txt"), "TAMPERED");
        Assert.Equal("Loose Game: \"mods\\a.txt\" was not put back: its copy in the restore point is damaged (checksum mismatch)",
            Assert.Single((await orch.RestoreAsync(Ts, default)).Warnings));
    }

    [Fact]
    public async Task A_remainder_that_cannot_be_written_back_carries_the_systems_own_words()
    {
        var (g, orch) = await ClearedWithLoose("mods\\sub\\x.txt");
        var sub = Path.Combine(g.GameRoot, "mods", "sub");
        if (Directory.Exists(sub)) Directory.Delete(sub, recursive: true);
        File.WriteAllText(sub, "a file where the folder should go");
        // The system's words for the same step, from the same call on this machine.
        var os = Assert.ThrowsAny<IOException>(() => Directory.CreateDirectory(sub)).Message;

        Assert.Equal($"Loose Game: \"mods\\sub\\x.txt\" was not put back: couldn't be put back ({os})",
            Assert.Single((await orch.RestoreAsync(Ts, default)).Warnings));
    }

    [WindowsFact]
    public async Task A_link_planted_on_the_way_to_a_remainder_file_is_named()
    {
        var (g, orch) = await ClearedWithLoose("mods\\a.txt");
        var target = Path.Combine(_root, "elsewhere");
        Directory.CreateDirectory(target);
        var link = Path.Combine(g.GameRoot, "mods", "lnk");
        var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        using (var proc = System.Diagnostics.Process.Start(psi)!) proc.WaitForExit(10000);
        Assert.True(Directory.Exists(link), "mklink /J failed");
        try
        {
            Remainder(new MovedFile("mods\\lnk\\x.txt", 1, "00"));
            Assert.Equal("Loose Game: \"mods\\lnk\\x.txt\" was not put back: \"mods\\lnk\" is now a link to somewhere else, so 626 won't write through it",
                Assert.Single((await orch.RestoreAsync(Ts, default)).Warnings));
        }
        finally { Directory.Delete(link); }
    }

    [Fact]
    public async Task On_a_ban_risk_game_the_remainder_stays_in_the_restore_point_and_is_counted()
    {
        var g = BanRiskMods(1);
        Put(Path.Combine(g.GameRoot, "mods", "loose1.txt"), "L1");
        Put(Path.Combine(g.GameRoot, "mods", "loose2.txt"), "L2");
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);

        var r = await orch.RestoreAsync(Ts, default);

        Assert.Equal(["Ban Game: \"2 files no mod claims\" was not put back: kept in your restore point because of ban risk; "
                + "restore it after turning mods on with the acknowledgment",
            $"Ban Game: \"m1\" is not back on: {BanRiskReason}"], r.Warnings);
    }

    // =====================================================================================================
    // Task 4: the Plugins.txt reasons (each carries its own "Plugins.txt: " prefix)
    // =====================================================================================================

    private string PluginsPath => Path.Combine(_root, "localappdata", "Skyrim Special Edition", "Plugins.txt");

    private (GameEntry G, GameContext C, GameArchive Ga, string Dir) CapturedSkyrim()
    {
        var gameRoot = Path.Combine(_root, "skyrim");
        Directory.CreateDirectory(Path.Combine(gameRoot, "Data"));
        File.WriteAllText(Path.Combine(gameRoot, "SkyrimSE.exe"), "exe");
        PluginFixture.Write(Path.Combine(gameRoot, "Data", "A.esp"));
        Directory.CreateDirectory(Path.GetDirectoryName(PluginsPath)!);
        File.WriteAllBytes(PluginsPath, System.Text.Encoding.Latin1.GetBytes("# h\r\n*A.esp\r\n"));
        var g = new GameEntry
        {
            Id = "sse", GameName = "Skyrim Test", Engine = "bethesda", GameRoot = gameRoot, DataDir = DataDir("sse"),
            FileExtensions = ["esp", "esl", "esm", "bsa"], GroupingRule = "filename_no_ext",
            ModLocations = [new ModLocation("mods", "Data", "Data")],
        };
        var c = Scanner.GameContext(g);
        var dir = Path.Combine(_root, "rp-sse", "games", g.Id);
        var ga = RestorePointEngine.CaptureGame(new GameCaptureInput(g, c, "modsActive"), dir);
        Assert.NotNull(ga.PluginsTxt);
        return (g, c, ga, dir);
    }

    [Fact]
    public void A_captured_plugins_list_that_no_longer_matches_is_refused_in_full()
    {
        using var env = PluginsTxtEnvironment.Use(Path.Combine(_root, "localappdata"));
        var (_, c, ga, dir) = CapturedSkyrim();
        File.WriteAllText(Path.Combine(dir, "plugins-txt", "Plugins.txt"), "tampered");
        Assert.Equal("Plugins.txt: the restore point's copy doesn't match what was captured, so 626 left the current one.",
            RestorePointEngine.RestorePluginsTxt(ga, dir, c));
    }

    [Fact]
    public void A_plugins_list_that_cannot_be_written_carries_the_failures_own_words()
    {
        using var env = PluginsTxtEnvironment.Use(Path.Combine(_root, "localappdata"));
        var (_, c, ga, dir) = CapturedSkyrim();
        File.WriteAllText(PluginsPath, "# changed\n");   // a restore writes only when the live file differs
        PluginsTxtFile.BeforeWriteForTests = _ => throw new IOException("injected: disk full");
        try { Assert.Equal("Plugins.txt: injected: disk full", RestorePointEngine.RestorePluginsTxt(ga, dir, c)); }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
    }

    [Fact]
    public void Plugins_turned_on_since_that_cannot_be_added_leave_the_captured_list_and_say_so()
    {
        using var env = PluginsTxtEnvironment.Use(Path.Combine(_root, "localappdata"));
        var (g, c, ga, dir) = CapturedSkyrim();
        PluginFixture.Write(Path.Combine(g.GameRoot, "Data", "C.esp"));   // turned on since the capture
        File.WriteAllText(PluginsPath, "# changed\n");
        var writes = 0;
        PluginsTxtFile.BeforeWriteForTests = _ => { if (++writes == 2) throw new IOException("injected: disk full"); };
        try
        {
            Assert.Equal("Plugins.txt: the captured list is back, but 626 couldn't add the plugins turned on since (injected: disk full).",
                RestorePointEngine.RestorePluginsTxt(ga, dir, c));
        }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
    }

    [Fact]
    public async Task A_missing_plugins_list_is_a_remainder_line_that_repeats_the_prefix()
    {
        using var env = PluginsTxtEnvironment.Use(Path.Combine(_root, "localappdata"));
        var (g, _, _, _) = CapturedSkyrim();
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(new SafeClearOptions { DefaultEndState = "modsActive" }, Ts, default)).Ok);
        File.Delete(Path.Combine(RpDir, "games", "sse", "plugins-txt", "Plugins.txt"));

        var r = await orch.RestoreAsync(Ts, default);

        Assert.Equal("Skyrim Test: \"Plugins.txt\" was not put back: Plugins.txt: the restore point's copy is missing.", Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task A_game_that_left_the_plugins_scope_is_a_remainder_line_too()
    {
        using var env = PluginsTxtEnvironment.Use(Path.Combine(_root, "localappdata"));
        var (g, _, _, _) = CapturedSkyrim();
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(new SafeClearOptions { DefaultEndState = "modsActive" }, Ts, default)).Ok);
        File.Delete(Path.Combine(g.GameRoot, "SkyrimSE.exe"));

        var r = await orch.RestoreAsync(Ts, default);

        Assert.Equal("Skyrim Test: \"Plugins.txt\" was not put back: Plugins.txt: this game no longer looks like Skyrim Special Edition, "
            + "Fallout 4 or Starfield, so 626 left Plugins.txt alone.", Assert.Single(r.Warnings));
    }

    // =====================================================================================================
    // Task 4: the throws that only reach the error log (no person reads them; English on purpose)
    // =====================================================================================================

    [Fact]
    public async Task The_restores_log_lines_are_english_and_keep_their_exact_types()
    {
        var g = PakGame();
        var p = new Provider([g]);
        var orch = Make(p);
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        var ga = RestorePointManifestStore.Read(RpDir)!.Games[0];
        var dir = Path.Combine(RpDir, "games", g.Id);
        var c = p.ContextFor(g);

        var escapes = Assert.ThrowsAny<InvalidOperationException>(
            () => RestorePointEngine.ReplayGame(ga with { MovedFiles = [new MovedFile("..\\x.txt", 1, "00")] }, dir, c));
        Assert.Equal("Restore refused: \"..\\x.txt\" escapes the game folder.", escapes.Message);

        var vanillaMoved = Path.Combine(dir, "vanilla-moved");
        Put(Path.Combine(vanillaMoved, "tampered.bin"), "BODY");
        var mismatch = Assert.ThrowsAny<InvalidOperationException>(
            () => RestorePointEngine.ReplayGame(ga with { MovedFiles = [new MovedFile("tampered.bin", 4, "00")] }, dir, c));
        Assert.Equal("Restore checksum mismatch on \"tampered.bin\".", mismatch.Message);

        var fw = new FrameworkArchive("ue4ss", "UE4SS", "team", g.GameRoot, ["..\\evil.dll"], "fw", Installed);
        Directory.CreateDirectory(Path.Combine(dir, "fw"));
        var fwEscapes = Assert.ThrowsAny<InvalidOperationException>(
            () => RestorePointEngine.ReplayGame(ga with { Frameworks = [fw] }, dir, c));
        Assert.Equal("Restore refused: framework file \"..\\evil.dll\" escapes the install root.", fwEscapes.Message);
    }

    [Fact]
    public async Task An_overlay_that_names_a_file_outside_the_install_root_throws_that_sentence()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var ga = RestorePointManifestStore.Read(Path.Combine(Points, ts))!.Games[0];
        var fw = ga.Frameworks[0] with { InstalledFiles = ga.Frameworks[0].InstalledFiles.Append("../evil.dll").ToList() };
        var ex = Assert.ThrowsAny<InvalidOperationException>(
            () => RestorePointEngine.PlanOverlay(ga with { Frameworks = [fw] }, Path.Combine(Points, ts, "games", "palworld"),
                Scanner.GameContext(fx.Game)));
        Assert.Equal("Restore refused: framework file \"../evil.dll\" escapes the install root.", ex.Message);
    }

    // =====================================================================================================
    // Task 4: a mod a clear stranded
    // =====================================================================================================

    // The Cyberpunk-shaped game: a mod with extra-tree entries, plus a CET mod whose file a held lock keeps in place.
    private GameEntry TreeGame()
    {
        var root = Path.Combine(_root, "treegame");
        Put(Path.Combine(root, "archive", "pc", "mod", "CoolMod.archive"), "MAIN");
        Put(Path.Combine(root, "r6", "scripts", "CoolMod", "main.reds"), "SCRIPTS");
        Put(Path.Combine(root, "r6", "tweaks", "CoolMod.yaml"), "TWEAK");
        Put(Path.Combine(root, "bin", "x64", "plugins", "cyber_engine_tweaks", "mods", "CoolMod", "init.lua"), "CET");
        return new GameEntry
        {
            Id = "tree", GameName = "Tree Game", Engine = "custom", SteamAppId = "1091500", GameRoot = root, DataDir = DataDir("tree"),
            FileExtensions = ["archive"], ModLocations = [new ModLocation("mods", "Mods", "archive/pc/mod")],
        };
    }

    // Needs a share-mode lock to make the move fail; Linux doesn't enforce FileShare.None.
    [WindowsFact]
    public async Task A_mod_a_clear_left_stranded_is_turned_back_on_and_the_restore_says_so()
    {
        var g = TreeGame();
        var p = new Provider([g]);
        var orch = Make(p);
        var locked = Path.Combine(g.GameRoot, "bin", "x64", "plugins", "cyber_engine_tweaks", "mods", "CoolMod", "init.lua");
        var heldScripts = Path.Combine(p.ContextFor(g).DataDir, "disabled-trees", "CoolMod", "r6", "scripts", "CoolMod");
        Scanner.BeforeRollbackMoveForTests = from =>
        {
            if (string.Equals(from, heldScripts, StringComparison.OrdinalIgnoreCase)) throw new IOException("injected: cannot move back");
        };
        SafeClearResult cleared;
        try
        {
            using var held = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None);
            cleared = await orch.SafeClearAsync(Vanilla, Ts, default);
        }
        finally { Scanner.BeforeRollbackMoveForTests = null; }
        Assert.True(cleared.Ok);
        Assert.Contains(RestorePointManifestStore.Read(RpDir)!.Games[0].TurnOffSkipped!, s => s.Name == "CoolMod");

        var r = await orch.RestoreAsync(Ts, default);

        Assert.True(r.Ok);
        Assert.Equal("Tree Game: \"CoolMod\" had stopped partway through turning off; it is back on now.", Assert.Single(r.Warnings));
    }

    // =====================================================================================================
    // Task 5: the interrupted-restore journal
    // =====================================================================================================

    [Fact]
    public void The_journal_message_names_the_game_the_time_and_the_way_back()
    {
        var was = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            var started = new DateTime(2026, 10, 16, 13, 5, 0, DateTimeKind.Local);   // local already: ToLocalTime() leaves it
            var message = RestoreJournal.Message(new InterruptedRestore("20261016-120000", "20261016-130000-palworld", "palworld", "Palworld", started));
            Assert.Equal("626 was closed in the middle of restoring Palworld's snapshot from 10/16/2026 13:05. "
                + "Some files may be from the snapshot and some from before. "
                + "To undo it, restore \"20261016-130000-palworld\" in Settings, under Restore points.", message);
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = was; }
    }

    [Fact]
    public void The_journal_acknowledgment_says_only_the_reminder_goes()
        => Assert.Equal("Choose Got it to stop this reminder. Only the reminder goes: the snapshot stays where it is, "
            + "and nothing is restored for you.", RestoreJournal.AcknowledgeNote);

    // =====================================================================================================
    // Task 5: switching to vanilla fails
    // =====================================================================================================

    private static VanillaLaunchOps VanillaOps(Func<string, string, Task>? disableRow = null, Func<string, string, Task>? enableRow = null,
        Action<string>? disableFramework = null, Func<IReadOnlyList<StashedModRow>>? rows = null, Func<IReadOnlyList<string>>? frameworks = null) => new()
    {
        ActiveModRows = rows ?? (() => []),
        ActiveFrameworks = frameworks ?? (() => []),
        ActiveDirectInjectProxies = () => [],
        DisableModRow = async (n, l) => { if (disableRow is not null) await disableRow(n, l); return true; },
        EnableModRow = enableRow ?? ((_, _) => Task.CompletedTask),
        DisableFramework = disableFramework ?? (_ => { }),
        EnableFramework = _ => { },
        DisableDirectInjectProxy = _ => { },
        EnableDirectInjectProxy = _ => { },
    };

    [Fact]
    public async Task A_vanilla_switch_that_fails_and_puts_everything_back_says_only_why()
    {
        var data = DataDir("vl1");
        var ops = VanillaOps(rows: () => [new StashedModRow { Name = "A", Location = "mods" }], frameworks: () => ["ue4ss"],
            disableFramework: _ => throw new IOException("injected: loader locked"));

        var r = await VanillaLaunch.StepAsideAsync(data, ops);

        Assert.False(r.Success);
        Assert.Equal("injected: loader locked", r.Error);
    }

    [Fact]
    public async Task A_vanilla_switch_that_cannot_put_everything_back_names_what_is_still_set_aside()
    {
        var data = DataDir("vl2");
        var ops = VanillaOps(rows: () => [new StashedModRow { Name = "A", Location = "mods" }, new StashedModRow { Name = "B", Location = "mods" }],
            frameworks: () => ["ue4ss"], disableFramework: _ => throw new IOException("injected: loader locked"),
            enableRow: (n, _) => n == "B" ? Task.CompletedTask : throw new IOException("injected: cannot move back"));

        var r = await VanillaLaunch.StepAsideAsync(data, ops);

        Assert.False(r.Success);
        Assert.Equal("injected: loader locked These didn't go back and are still set aside: A.", r.Error);
    }

    [Fact]
    public async Task Two_that_cannot_be_put_back_are_listed_in_the_order_they_were_tried()
    {
        var data = DataDir("vl3");
        var ops = VanillaOps(rows: () => [new StashedModRow { Name = "A", Location = "mods" }, new StashedModRow { Name = "B", Location = "mods" }],
            frameworks: () => ["ue4ss"], disableFramework: _ => throw new IOException("injected: loader locked"),
            enableRow: (_, _) => throw new IOException("injected: cannot move back"));

        var r = await VanillaLaunch.StepAsideAsync(data, ops);

        Assert.Equal("injected: loader locked These didn't go back and are still set aside: B, A.", r.Error);
    }

    [Fact]
    public async Task Rows_that_will_not_come_back_from_vanilla_are_named_one_by_one()
    {
        var data = DataDir("vl4");
        VanillaStashStore.Save(data, new VanillaStash { ModRows = [new StashedModRow { Name = "A", Location = "mods" }, new StashedModRow { Name = "B", Location = "mods" }] });
        var ops = VanillaOps(enableRow: (n, _) => throw new IOException(n == "A" ? "injected: A is locked." : "injected: B is locked"));

        var r = await VanillaLaunch.RestoreAsync(data, ops);

        Assert.False(r.Success);
        Assert.Equal("B: injected: B is locked. A: injected: A is locked.", r.Error);
    }
}
