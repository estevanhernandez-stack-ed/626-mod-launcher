using System.Text.Json;
using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Persistence;

namespace ModManager.Tests.LibraryCheck;

public class LibraryCheckApplyTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-libapply-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private static readonly DateTime T0 = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    private static GameEntry Entry(string id = "elden-ring") => new()
    {
        Id = id, GameName = "ELDEN RING", Engine = "custom", GameRoot = @"C:\Games\ER",
        SteamAppId = "1245620", EaContentId = null, StoreSource = null,
    };

    private void Seed(params GameEntry[] games) => RegistryStore.Save(_root, new GameRegistry { Games = games.ToList() });

    private static LibraryFinding Mismatch(GameEntry stored)
    {
        var p = stored.CloneShallow();
        p.SteamAppId = null;
        p.StoreSource = "ea";
        return new LibraryFinding(stored.Id, LibraryFindingKinds.StoreMismatch, FindingText.Of("LibraryCheck_StoreMismatch", "G"), FindingText.Of("LibraryCheck_StoreMismatchFix"), LibraryFindingTier.Quiet, p, "fp1");
    }

    private GameEntry Stored(string id = "elden-ring") => RegistryStore.Load(_root).Games.Single(g => g.Id == id);

    [Fact]
    public void FieldChanges_names_only_the_differing_properties_in_camelCase()
    {
        var a = Entry();
        var b = a.CloneShallow();
        b.SteamAppId = null; b.StoreSource = "ea";
        var changes = LibraryCheckApply.FieldChanges(a, b);
        Assert.Equal(new[] { "steamAppId", "storeSource" }, changes.Select(c => c.Field).OrderBy(x => x).ToArray());
        var steam = changes.Single(c => c.Field == "steamAppId");
        Assert.Equal("1245620", steam.Before.GetString());
        Assert.Equal(JsonValueKind.Null, steam.After.ValueKind);
    }

    [Fact]
    public void Apply_writes_only_the_named_fields_and_keeps_a_concurrent_change()
    {
        var e = Entry();
        Seed(e);
        var finding = Mismatch(e);
        // someone else changes an unrelated field between Find and Apply
        RegistryStore.Update(_root, r => r.Games[0].GameName = "Renamed");

        var rec = LibraryCheckApply.Apply(_root, finding, T0);

        Assert.NotNull(rec);
        var s = Stored();
        Assert.Null(s.SteamAppId);
        Assert.Equal("ea", s.StoreSource);
        Assert.Equal("Renamed", s.GameName);
        Assert.Equal(new[] { "steamAppId", "storeSource" }, rec!.Changes.Select(c => c.Field).OrderBy(x => x).ToArray());
        Assert.Single(LibraryCheckLog.Read(_root).Applied);
    }

    [Fact]
    public void Launch_stale_apply_touches_only_what_rescan_sets_and_keeps_a_rename_made_since()
    {
        var e = Entry();
        Seed(e);
        var p = e.CloneShallow();
        p.LaunchTargets = new List<LaunchTarget> { new("Play (Mod Engine 2)", "exe", @"C:\Games\ER\ModEngine\me2.exe") };
        var finding = new LibraryFinding(e.Id, LibraryFindingKinds.LaunchStale, FindingText.Of("LibraryCheck_LaunchStale", "G"), FindingText.Of("LibraryCheck_LaunchStaleFix"), LibraryFindingTier.Offered, p, "fp");
        // the person renames the game between Find and Apply; the stale proposal still carries the old name
        RegistryStore.Update(_root, r => r.Games[0].GameName = "Renamed");

        var rec = LibraryCheckApply.Apply(_root, finding, T0);

        var s = Stored();
        Assert.Equal("Renamed", s.GameName);
        Assert.Single(s.LaunchTargets);
        Assert.Equal(new[] { "launchTargets" }, rec!.Changes.Select(c => c.Field).ToArray());
    }

    [Fact]
    public void Apply_returns_null_when_the_game_is_gone()
    {
        var e = Entry();
        Seed(e);
        var finding = Mismatch(e);
        Seed();
        Assert.Null(LibraryCheckApply.Apply(_root, finding, T0));
        Assert.Empty(LibraryCheckLog.Read(_root).Applied);
    }

    [Fact]
    public void Apply_refuses_moved_and_a_finding_with_no_proposed()
    {
        var e = Entry(); Seed(e);
        var moved = new LibraryFinding(e.Id, LibraryFindingKinds.Moved, FindingText.Of("LibraryCheck_Moved", "G", "a", "b"), FindingText.Of("LibraryCheck_MovedFix", "b"), LibraryFindingTier.Offered, e.CloneShallow(), "x");
        Assert.Throws<ArgumentException>(() => LibraryCheckApply.Apply(_root, moved, T0));
        var none = new LibraryFinding(e.Id, LibraryFindingKinds.Missing, FindingText.Of("LibraryCheck_Missing", "G", "a"), null, LibraryFindingTier.Offered, null, "x");
        Assert.Throws<ArgumentException>(() => LibraryCheckApply.Apply(_root, none, T0));
    }

    [Fact]
    public void Undo_restores_the_before_values_and_removes_the_record()
    {
        var e = Entry(); Seed(e);
        var rec = LibraryCheckApply.Apply(_root, Mismatch(e), T0)!;

        var outcome = LibraryCheckApply.Undo(_root, rec.Id);

        Assert.Equal(LibraryCheckUndoStatus.Ok, outcome.Status);
        var s = Stored();
        Assert.Equal("1245620", s.SteamAppId);
        Assert.Null(s.StoreSource);
        Assert.Empty(LibraryCheckLog.Read(_root).Applied);
    }

    [Fact]
    public void Undo_refuses_after_the_field_was_edited_since_and_writes_nothing()
    {
        var e = Entry(); Seed(e);
        var rec = LibraryCheckApply.Apply(_root, Mismatch(e), T0)!;
        RegistryStore.Update(_root, r => r.Games[0].StoreSource = "gog");

        var outcome = LibraryCheckApply.Undo(_root, rec.Id);

        Assert.Equal(LibraryCheckUndoStatus.Refused, outcome.Status);
        Assert.Equal("Someone changed ELDEN RING after 626 fixed it, so 626 left it alone.", outcome.Message);
        var s = Stored();
        Assert.Null(s.SteamAppId);
        Assert.Equal("gog", s.StoreSource);
        Assert.Single(LibraryCheckLog.Read(_root).Applied);
    }

    [Fact]
    public void Undo_twice_second_is_not_found()
    {
        var e = Entry(); Seed(e);
        var rec = LibraryCheckApply.Apply(_root, Mismatch(e), T0)!;
        Assert.Equal(LibraryCheckUndoStatus.Ok, LibraryCheckApply.Undo(_root, rec.Id).Status);
        Assert.Equal(LibraryCheckUndoStatus.NotFound, LibraryCheckApply.Undo(_root, rec.Id).Status);
    }

    [Fact]
    public void Moved_records_are_logged_but_undo_refuses_them()
    {
        var stored = Entry(); Seed(stored);
        var proposed = stored.CloneShallow();
        proposed.GameRoot = @"D:\Games\ER";
        var rec = LibraryCheckApply.RecordMoved(_root, stored, proposed, T0);
        Assert.Equal(LibraryFindingKinds.Moved, rec.Kind);
        Assert.Contains(rec.Changes, c => c.Field == "gameRoot");

        var outcome = LibraryCheckApply.Undo(_root, rec.Id);
        Assert.Equal(LibraryCheckUndoStatus.Refused, outcome.Status);
        Assert.Contains("Game setup", outcome.Message);
        Assert.Equal(@"C:\Games\ER", Stored().GameRoot);
    }

    [Fact]
    public void Skip_holds_on_the_same_fingerprint_and_lapses_on_a_changed_one()
    {
        var e = Entry(); Seed(e);
        var f = Mismatch(e);
        LibraryCheckApply.Skip(_root, f, T0);
        var log = LibraryCheckLog.Read(_root);
        Assert.True(LibraryCheckApply.IsSkipped(log, f));
        Assert.False(LibraryCheckApply.IsSkipped(log, f with { Fingerprint = "fp2" }));
        Assert.False(LibraryCheckApply.IsSkipped(log, f with { Kind = LibraryFindingKinds.LaunchStale }));
        Assert.False(LibraryCheckApply.IsSkipped(log, f with { GameId = "other" }));
    }

    [Fact]
    public void A_three_fix_pass_makes_one_backup()
    {
        var games = new[] { Entry("a"), Entry("b"), Entry("c") };
        Seed(games);
        var pass = new LibraryCheckPass(_root, T0);
        foreach (var g in games) LibraryCheckApply.Apply(_root, Mismatch(g), T0, pass);
        Assert.Single(Directory.GetFiles(_root, "games.json.bak-library-check-*"));
        Assert.True(File.Exists(Path.Combine(_root, "games.json.bak-library-check-20261210T120000Z")));
    }

    [Fact]
    public void Seven_passes_keep_the_newest_five_backups()
    {
        Seed(Entry());
        for (var i = 0; i < 7; i++)
            new LibraryCheckPass(_root, T0.AddMinutes(i)).EnsureBackup();
        var names = Directory.GetFiles(_root, "games.json.bak-library-check-*").Select(Path.GetFileName).OrderBy(x => x).ToArray();
        Assert.Equal(5, names.Length);
        Assert.Equal("games.json.bak-library-check-20261210T120200Z", names[0]);
        Assert.Equal("games.json.bak-library-check-20261210T120600Z", names[4]);
    }

    [Fact]
    public void Other_backups_are_never_pruned()
    {
        Seed(Entry());
        File.WriteAllText(Path.Combine(_root, "games.json.bak-other-1"), "x");
        for (var i = 0; i < 7; i++) new LibraryCheckPass(_root, T0.AddMinutes(i)).EnsureBackup();
        Assert.True(File.Exists(Path.Combine(_root, "games.json.bak-other-1")));
    }

    [Fact]
    public void The_log_round_trips_as_camelCase()
    {
        var e = Entry(); Seed(e);
        var f = Mismatch(e);
        LibraryCheckApply.Apply(_root, f, T0);
        LibraryCheckApply.Skip(_root, f with { Kind = LibraryFindingKinds.LaunchStale }, T0);
        LibraryCheckApply.MarkRun(_root, T0);

        var json = File.ReadAllText(Path.Combine(_root, "library-check.json"));
        foreach (var k in new[] { "applied", "gameId", "changes", "field", "before", "after", "skipped", "fingerprint", "lastRunUtc", "kind", "utc", "id" })
            Assert.Contains($"\"{k}\"", json);
        foreach (var k in new[] { "Applied", "GameId", "Changes", "Field", "Before", "After", "Skipped", "Fingerprint", "LastRunUtc" })
            Assert.DoesNotContain($"\"{k}\"", json);

        var log = LibraryCheckLog.Read(_root);
        Assert.Single(log.Applied);
        Assert.Single(log.Skipped);
        Assert.Equal(T0, log.LastRunUtc);
        Assert.Equal("1245620", log.Applied[0].Changes.Single(c => c.Field == "steamAppId").Before.GetString());
    }

    [Fact]
    public void A_torn_or_missing_log_reads_as_empty()
    {
        var log = LibraryCheckLog.Read(_root);
        Assert.Empty(log.Applied); Assert.Empty(log.Skipped); Assert.Null(log.LastRunUtc);
        File.WriteAllText(Path.Combine(_root, "library-check.json"), "{ \"applied\": [ {");
        log = LibraryCheckLog.Read(_root);
        Assert.Empty(log.Applied); Assert.Null(log.LastRunUtc);
    }

    [Fact]
    public void ShouldRun_is_false_inside_24h_true_after_and_true_when_forced()
    {
        LibraryCheckApply.MarkRun(_root, T0);
        var log = LibraryCheckLog.Read(_root);
        Assert.False(LibraryCheckApply.ShouldRun(log, T0.AddHours(23), false));
        Assert.True(LibraryCheckApply.ShouldRun(log, T0.AddHours(25), false));
        Assert.True(LibraryCheckApply.ShouldRun(log, T0.AddHours(1), true));
        Assert.True(LibraryCheckApply.ShouldRun(new LibraryCheckLog(), T0, false));
    }
}
