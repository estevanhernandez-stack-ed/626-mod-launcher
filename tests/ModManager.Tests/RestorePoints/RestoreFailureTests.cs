using ModManager.Core;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;
using ModManager.Tests.Text;

namespace ModManager.Tests.RestorePoints;

/// <summary>The Safe Clear undo (the non-kind branch of RestoreAsync) returns its failure instead of throwing, so
/// the person sees a sentence, not a frozen window and a line in app-errors.log; and a recovery that worked takes
/// safe-clear.lock with it. Nothing touches the real %LOCALAPPDATA% or %APPDATA%.</summary>
public class RestoreFailureTests : IDisposable
{
    private const string Ts = "20261002-120000";
    private const string Other = "20261002-130000";
    private static readonly SafeClearOptions Vanilla = new() { DefaultEndState = "vanilla" };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "rp-failure-" + Guid.NewGuid().ToString("n"));
    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    private string DataRoot => Path.Combine(_root, "appdata");
    private string Points => Path.Combine(DataRoot, "restore-points");
    private string RpDir => Path.Combine(Points, Ts);
    private string LockPath => Path.Combine(DataRoot, SafeClearLock.FileName);

    private sealed class FakeNexus : INexusGate { public bool IsConnected => true; public void DeleteStoredKey() { } }
    private sealed class FakeProbe : IGameRunningProbe { public bool AnyRunning(GameEntry g) => false; }
    private sealed class Provider(IEnumerable<GameEntry> games) : IGameProvider
    {
        private readonly List<GameEntry> _games = games.ToList();
        public IReadOnlyList<GameEntry> Games => _games;
        public GameContext ContextFor(GameEntry g) => Scanner.GameContext(g);
        public int Reloads;
        public void Reload() => Reloads++;
    }

    private static void Put(string abs, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
        File.WriteAllText(abs, content);
    }

    private GameEntry PakGame()
    {
        var root = Path.Combine(_root, "pakgame");
        Put(Path.Combine(root, "mods", "alpha.pak"), "ALPHA");
        var data = Path.Combine(DataRoot, "_626mods", "pak");
        Directory.CreateDirectory(data);
        return new GameEntry
        {
            Id = "pak", GameName = "Pak Game", Engine = "minecraft", GameRoot = root, DataDir = data,
            FileExtensions = ["pak"], GroupingRule = "filename_no_ext", ModLocations = [new ModLocation("mods", "Mods", "mods")],
        };
    }

    private RestorePointOrchestrator Make(Provider p)
        => new(DataRoot, Points, "0.25.0", p, new FakeNexus(), new FakeProbe());

    // A vanilla Safe Clear of a pak game; games.json holds ORIGINAL when it is taken and CHANGED afterwards.
    private async Task<(RestorePointOrchestrator Orch, Provider P, GameEntry G)> Cleared(string ts = Ts)
    {
        var g = PakGame();
        var p = new Provider([g]);
        var orch = Make(p);
        Put(Path.Combine(DataRoot, "games.json"), "ORIGINAL");
        Assert.True((await orch.SafeClearAsync(Vanilla, ts, default)).Ok);
        Put(Path.Combine(DataRoot, "games.json"), "CHANGED");
        return (orch, p, g);
    }

    // The archived point names a moved file the archive holds with different bytes than its sha: the 805 case.
    private void TamperChecksum(string ts = Ts)
    {
        var dir = Path.Combine(Points, ts);
        var ga = RestorePointManifestStore.Read(dir)!.Games[0] with { MovedFiles = [new MovedFile("tampered.bin", 4, "00")] };
        Put(Path.Combine(dir, "games", ga.Id, "vanilla-moved", "tampered.bin"), "BODY");
        var m = RestorePointManifestStore.Read(dir)!;
        RestorePointManifestStore.WriteSealed(dir, m with { Games = [ga] });
    }

    private void TamperEscape(string ts = Ts)
    {
        var dir = Path.Combine(Points, ts);
        var ga = RestorePointManifestStore.Read(dir)!.Games[0] with { MovedFiles = [new MovedFile("..\\x.txt", 1, "00")] };
        var m = RestorePointManifestStore.Read(dir)!;
        RestorePointManifestStore.WriteSealed(dir, m with { Games = [ga] });
    }

    private const string Tail = " Some of it may already be back. Nothing in the restore point was changed, so you can try restoring it again.";

    [Fact]
    public async Task A_checksum_mismatch_is_returned_not_thrown()
    {
        var (orch, _, _) = await Cleared();
        TamperChecksum();

        var r = await orch.RestoreAsync(Ts, default);

        Assert.False(r.Ok);
        Assert.Equal("626 couldn't finish restoring your setup: Restore checksum mismatch on \"tampered.bin\"." + Tail, r.RefusedReason);
        Assert.Equal("ORIGINAL", File.ReadAllText(Path.Combine(DataRoot, "games.json")));   // the top-level state is back
        Assert.True(File.Exists(Path.Combine(DataRoot, RestoreMarkers.LastClearFile)));      // the undo marker stays
    }

    [Fact]
    public async Task An_escaping_moved_file_is_returned_not_thrown()
    {
        var (orch, _, _) = await Cleared();
        TamperEscape();

        var r = await orch.RestoreAsync(Ts, default);

        Assert.False(r.Ok);
        Assert.Equal("626 couldn't finish restoring your setup: Restore refused: \"..\\x.txt\" escapes the game folder." + Tail, r.RefusedReason);
        Assert.True(File.Exists(Path.Combine(DataRoot, RestoreMarkers.LastClearFile)));
    }

    [Fact]
    public async Task A_cancelled_restore_still_throws_cancellation()
    {
        var (orch, _, _) = await Cleared();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => orch.RestoreAsync(Ts, cts.Token));
    }

    [Fact]
    public async Task The_failure_sentence_and_its_inner_reason_come_out_in_brackets_under_the_pseudo_table()
    {
        var (orch, _, _) = await Cleared();
        TamperChecksum();
        using var table = CoreText.UseTable(new PseudoTable());
        using var culture = new UiCultureScope("de-DE");

        var r = await orch.RestoreAsync(Ts, default);

        Assert.Equal("[626 couldn't finish restoring your setup: [Restore checksum mismatch on \"tampered.bin\".]" + Tail + "]", r.RefusedReason);
    }

    [Fact]
    public void The_replay_throws_read_the_table_and_log_in_english()
    {
        string[] keys = ["Engine_Replay_EscapesGameFolder", "Engine_Replay_FrameworkEscapesRoot", "Engine_Replay_ChecksumMismatch",
            "Engine_Replay_VerifyFailed", "Engine_Replay_FrameworkVerifyFailed"];
        string[] english =
        [
            "Restore refused: \"a\" escapes the game folder.",
            "Restore refused: framework file \"a\" escapes the install root.",
            "Restore checksum mismatch on \"a\".",
            "Restore verify failed copying \"a\".",
            "Restore verify failed copying framework file \"a\".",
        ];
        for (var i = 0; i < keys.Length; i++)
        {
            Assert.Equal(english[i], CoreText.FormatInvariant(keys[i], ["a"]));
            using var table = CoreText.UseTable(new PseudoTable());
            using var culture = new UiCultureScope("de-DE");
            Assert.Equal("[" + english[i] + "]", CoreText.Format(keys[i], ["a"]));
        }
    }

    [Fact]
    public async Task A_failed_restore_carries_an_english_line_for_the_error_log()
    {
        var (orch, _, _) = await Cleared();
        TamperChecksum();
        using var table = CoreText.UseTable(new PseudoTable());
        using var culture = new UiCultureScope("de-DE");

        var r = await orch.RestoreAsync(Ts, default);

        Assert.False(r.Ok);
        Assert.NotNull(r.LogDetail);
        Assert.Contains("Restore checksum mismatch on \"tampered.bin\".", r.LogDetail);
        Assert.Contains("[Engine_Replay_ChecksumMismatch]", r.LogDetail);   // Describe's key tag
        Assert.DoesNotContain("[Restore checksum", r.LogDetail);            // English, not the pseudo table's wrap
    }

    [Fact]
    public async Task A_failure_after_games_json_is_back_still_reloads_the_registry()
    {
        Put(Path.Combine(DataRoot, "themes", "dark.json"), "{}");
        var (orch, p, _) = await Cleared();
        Put(Path.Combine(DataRoot, "themes"), "a file where the themes folder goes");   // the folder copy fails
        p.Reloads = 0;

        var r = await orch.RestoreAsync(Ts, default);

        Assert.False(r.Ok);
        Assert.Equal("ORIGINAL", File.ReadAllText(Path.Combine(DataRoot, "games.json")));
        Assert.Equal(1, p.Reloads);
    }

    // ---- the lock ----

    [Fact]
    public async Task A_successful_restore_of_the_point_the_lock_names_removes_the_lock()
    {
        var (orch, _, _) = await Cleared();
        File.WriteAllText(LockPath, Ts);
        Assert.NotNull(orch.DetectInterruptedClear());

        var r = await orch.RestoreAsync(Ts, default);

        Assert.True(r.Ok, r.RefusedReason);
        Assert.Null(orch.DetectInterruptedClear());
        Assert.False(File.Exists(LockPath));
    }

    [Fact]
    public async Task A_successful_restore_of_a_different_point_leaves_the_lock()
    {
        var (orch, _, _) = await Cleared();
        File.WriteAllText(LockPath, Other);

        var r = await orch.RestoreAsync(Ts, default);

        Assert.True(r.Ok, r.RefusedReason);
        Assert.Equal(Other, File.ReadAllText(LockPath).Trim());
    }

    [Fact]
    public async Task A_failed_restore_of_the_point_the_lock_names_leaves_the_lock()
    {
        var (orch, _, _) = await Cleared();
        TamperChecksum();
        File.WriteAllText(LockPath, Ts);

        var r = await orch.RestoreAsync(Ts, default);

        Assert.False(r.Ok);
        Assert.Equal(Ts, File.ReadAllText(LockPath).Trim());
    }
}
