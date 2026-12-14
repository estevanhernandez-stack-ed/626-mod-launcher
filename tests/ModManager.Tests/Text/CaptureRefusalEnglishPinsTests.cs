using ModManager.Core;
using ModManager.Core.RestorePoints;

namespace ModManager.Tests.Text;

/// <summary>
/// Every refusal of the capture-only restore point (RestorePointOrchestrator.CaptureGameOnlyAsync), and the one
/// throw in RestorePointEngine.CaptureGame, pinned in today's English before L2 PR 3a moves them into
/// CoreStrings.resx. Whole-string Equal on each. Where a refusal embeds an operating-system message the test
/// reproduces that message with the same call on the same machine, so the template is pinned and the OS wording is
/// whatever the OS says. Everything lives under a temp folder removed in finally; nothing touches the real
/// %LOCALAPPDATA% or %APPDATA%.
///
/// Not reachable: "its id can't be used in a name" (the name is timestamp + "-" + id, and both are checked as
/// plain names first; joining two plain names with a hyphen can't make a name that isn't plain).
/// </summary>
public class CaptureRefusalEnglishPinsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rp-refusal-pins-" + Guid.NewGuid().ToString("n"));
    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    private sealed class FakeNexus : INexusGate
    {
        public bool IsConnected => true;
        public void DeleteStoredKey() { }
    }
    private sealed class FakeProbe : IGameRunningProbe { public bool AnyRunning(GameEntry g) => false; }
    private sealed class FakeProvider(IEnumerable<GameEntry> games) : IGameProvider
    {
        private readonly List<GameEntry> _games = games.ToList();
        public IReadOnlyList<GameEntry> Games => _games;
        public GameContext ContextFor(GameEntry g) => Scanner.GameContext(g);
        public void Reload() { }
    }

    private const string Ts = "20261016-120000";

    private GameEntry Game(string id, string name, string? gameRoot = null, string? dataDir = null)
    {
        var root = gameRoot ?? Path.Combine(_root, "game-" + id);
        Directory.CreateDirectory(Path.Combine(root, "mods"));
        var data = dataDir ?? Path.Combine(_root, "appdata", "_626mods", id);
        Directory.CreateDirectory(data);
        return new GameEntry
        {
            Id = id, GameName = name, GameRoot = root, DataDir = data,
            ModLocations = new[] { new ModLocation("mods", "mods", "mods") },
            FileExtensions = new[] { "pak" }, GroupingRule = "filename_no_ext",
        };
    }

    private (RestorePointOrchestrator Orch, GameEntry Game, string DataRoot, string RpRoot) Fixture()
    {
        var dataRoot = Path.Combine(_root, "appdata");
        Directory.CreateDirectory(dataRoot);
        var g = Game("t", "T");
        File.WriteAllText(Path.Combine(g.GameRoot, "mods", "live.pak"), "LIVE");
        var rpRoot = Path.Combine(dataRoot, "restore-points");
        var orch = new RestorePointOrchestrator(dataRoot, rpRoot, "0.25.0", new FakeProvider([g]), new FakeNexus(), new FakeProbe());
        return (orch, g, dataRoot, rpRoot);
    }

    private static SpaceCheck.Result Plenty(string path, long payload)
        => SpaceCheck.Evaluate(Path.GetPathRoot(Path.GetFullPath(path))!, payload, availableBytes: long.MaxValue / 2);

    private static async Task<string> Refusal(RestorePointOrchestrator orch, string gameId, string ts = Ts)
    {
        var r = await orch.CaptureGameOnlyAsync(gameId, RestorePointKinds.PatchDay, ts, default);
        Assert.False(r.Ok);
        Assert.Null(r.RestorePointTimestamp);
        return r.RefusedReason!;
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("..")]
    [InlineData("a/b")]
    public async Task A_timestamp_that_is_not_a_plain_name_says_so(string ts)
    {
        var (orch, _, _, _) = Fixture();
        Assert.Equal("Couldn't save a restore point: the restore point's name isn't a plain name.", await Refusal(orch, "t", ts));
    }

    [Theory]
    [InlineData("a/b", "Couldn't find the game \"a/b\" to save a restore point.")]
    [InlineData("..", "Couldn't find the game \"..\" to save a restore point.")]
    [InlineData("nope", "Couldn't find the game \"nope\" to save a restore point.")]
    public async Task An_unusable_or_unknown_game_id_is_named(string id, string expected)
    {
        var (orch, _, _, _) = Fixture();
        Assert.Equal(expected, await Refusal(orch, id));
    }

    [Fact]
    public async Task An_unfinished_reset_refuses_the_capture()
    {
        var (orch, _, dataRoot, _) = Fixture();
        File.WriteAllText(Path.Combine(dataRoot, SafeClearLock.FileName), "20261016-110000");
        Assert.Equal("A reset didn't finish. Deal with it first, then 626 can save a restore point.", await Refusal(orch, "t"));
    }

    [Fact]
    public async Task A_game_on_an_unreachable_drive_is_refused_by_name()
    {
        var letter = Enumerable.Range('D', 'Z' - 'D' + 1).Select(c => (char)c).FirstOrDefault(c => !Directory.Exists($"{c}:\\"));
        if (letter == default) return;   // every drive letter is mapped on this machine: nothing to prove
        var dataRoot = Path.Combine(_root, "appdata");
        Directory.CreateDirectory(dataRoot);
        var ghost = new GameEntry
        {
            Id = "ghost", GameName = "Ghost Game", GameRoot = $"{letter}:\\Games\\Ghost", DataDir = $"{letter}:\\data\\ghost",
            ModLocations = new[] { new ModLocation("mods", "mods", "mods") },
            FileExtensions = new[] { "pak" }, GroupingRule = "filename_no_ext",
        };
        var orch = new RestorePointOrchestrator(dataRoot, Path.Combine(dataRoot, "restore-points"), "0.25.0",
            new FakeProvider([ghost]), new FakeNexus(), new FakeProbe());
        Assert.Equal("Ghost Game's drive is unavailable, so 626 couldn't save a restore point.", await Refusal(orch, "ghost"));
    }

    [Fact]
    public async Task A_restore_point_that_already_exists_is_named_and_survives()
    {
        var (orch, _, _, rpRoot) = Fixture();
        Directory.CreateDirectory(Path.Combine(rpRoot, Ts + "-t"));
        Assert.Equal($"A restore point named {Ts}-t already exists, so 626 didn't save another.", await Refusal(orch, "t"));
        Assert.True(Directory.Exists(Path.Combine(rpRoot, Ts + "-t")));
    }

    [Fact]
    public async Task A_claim_lost_to_another_capture_says_the_point_already_exists()
    {
        var (orch, _, _, rpRoot) = Fixture();
        orch.SpaceCheckForTests = (path, payload) =>
        {
            var rp = Path.Combine(rpRoot, Ts + "-t");
            Directory.CreateDirectory(rp);
            File.WriteAllText(Path.Combine(rp, RestorePointOrchestrator.CaptureClaimFile), "someone else");
            return Plenty(path, payload);
        };
        Assert.Equal($"A restore point named {Ts}-t already exists, so 626 didn't save another.", await Refusal(orch, "t"));
        Assert.Equal("someone else", File.ReadAllText(Path.Combine(rpRoot, Ts + "-t", RestorePointOrchestrator.CaptureClaimFile)));
    }

    [Fact]
    public async Task Too_little_free_space_names_the_need_the_have_and_the_volume()
    {
        var (orch, _, _, rpRoot) = Fixture();
        orch.SpaceCheckForTests = (path, payload) => SpaceCheck.Evaluate(Path.GetPathRoot(Path.GetFullPath(path))!, payload, availableBytes: 0);
        var volume = Path.GetPathRoot(Path.GetFullPath(rpRoot))!;
        Assert.Equal($"Not enough free space: need ~1.0 GB, have 0.0 GB on {volume}.", await Refusal(orch, "t"));
    }

    [Fact]
    public async Task A_folder_that_cannot_be_made_carries_the_systems_own_words()
    {
        var (orch, _, _, rpRoot) = Fixture();
        var rp = Path.Combine(rpRoot, Ts + "-t");
        orch.SpaceCheckForTests = (path, payload) =>
        {
            Directory.CreateDirectory(rpRoot);
            File.WriteAllText(rp, "a file where the folder should go");   // not a folder: Directory.CreateDirectory throws
            return Plenty(path, payload);
        };
        var actual = await Refusal(orch, "t");
        var os = Assert.Throws<IOException>(() => Directory.CreateDirectory(rp)).Message;
        Assert.Equal($"Couldn't save a restore point for T: {os}", actual);
    }

    [Fact]
    public async Task A_claim_that_cannot_be_written_carries_the_systems_own_words()
    {
        var (orch, _, _, rpRoot) = Fixture();
        var rp = Path.Combine(rpRoot, Ts + "-t");
        var claim = Path.Combine(rp, RestorePointOrchestrator.CaptureClaimFile);
        orch.SpaceCheckForTests = (path, payload) =>
        {
            Directory.CreateDirectory(claim);   // a folder where the claim file goes: CreateNew throws, and no file exists
            return Plenty(path, payload);
        };
        var actual = await Refusal(orch, "t");
        Assert.False(Directory.Exists(rp));   // the half-made point is removed
        Directory.CreateDirectory(claim);     // put the same obstacle back to read the system's words for it
        var os = Assert.ThrowsAny<Exception>(() => { using var f = new FileStream(claim, FileMode.CreateNew, FileAccess.Write, FileShare.None); }).Message;
        Assert.Equal($"Couldn't save a restore point for T: {os}", actual);
    }

    [Fact]
    public async Task A_capture_that_dies_partway_carries_the_systems_own_words()
    {
        var (orch, game, _, rpRoot) = Fixture();
        var locked = Path.Combine(game.DataDir!, "locked.bin");
        File.WriteAllText(locked, "X");
        string actual;
        using (new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            actual = await Refusal(orch, "t");
        // The OS message names the locked file's path and wording; pin the template around it.
        const string head = "Couldn't save a restore point for T: ";
        Assert.StartsWith(head, actual);
        Assert.Contains("locked.bin", actual[head.Length..]);
        Assert.False(Directory.Exists(Path.Combine(rpRoot, Ts + "-t")));
    }

    [Fact]
    public void Capturing_into_a_folder_that_already_has_data_throws_the_populated_message()
    {
        var (_, game, _, _) = Fixture();
        var dir = Path.Combine(_root, "archive");
        Directory.CreateDirectory(Path.Combine(dir, "data"));
        var ex = Assert.ThrowsAny<InvalidOperationException>(
            () => RestorePointEngine.CaptureGame(new GameCaptureInput(game, Scanner.GameContext(game), "modsActive"), dir));
        Assert.Equal($"Restore-point archive dir already populated: \"{dir}\". Capture requires a fresh directory.", ex.Message);
    }

    // ---- the strip splice -----------------------------------------------------------------------------------------

    private static readonly DateTime ExeNoon = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Noon = new(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc);

    private static string Detail(string? error)
        => GameStateStrip.PatchDayChip(
            new PatchDayVerdict(PatchDayState.Patched, false,
                new PatchDayRecord { BuildId = "2", DetectedUtc = Noon, Choice = PatchDayChoice.None, RestorePointError = error },
                null, null, ExeNoon, false),
            "Elden Ring", TimeZoneInfo.Utc).Detail;

    [Fact]
    public void The_strip_splices_a_refusal_with_its_period_trimmed()
    {
        Assert.Equal(
            "Elden Ring updated on Nov 4. Your mod loader is from before that update and probably won't load yet. "
            + "If you launch from Steam, your mods load as they are. "
            + "Couldn't save a restore point: A reset didn't finish. Deal with it first, then 626 can save a restore point.",
            Detail("A reset didn't finish. Deal with it first, then 626 can save a restore point."));
    }

    [Theory]
    [InlineData("Couldn't save a restore point: the restore point's name isn't a plain name.")]
    [InlineData("Couldn't find the game \"nope\" to save a restore point.")]
    [InlineData("T's drive is unavailable, so 626 couldn't save a restore point.")]
    [InlineData("A restore point named 20261016-120000-t already exists, so 626 didn't save another.")]
    [InlineData("Not enough free space: need ~1.0 GB, have 0.0 GB on C:\\.")]
    [InlineData("Couldn't save a restore point for T: Disk full.")]
    public void The_strip_wraps_every_capture_refusal_in_the_same_sentence(string refusal)
    {
        var detail = Detail(refusal);
        Assert.EndsWith($" Couldn't save a restore point: {refusal.TrimEnd('.')}.", detail);
    }
}
