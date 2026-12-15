using System.Text.Json;
using ModManager.Core;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Patch Day's stored restore-point error keeps English in <c>restorePointError</c> and its key beside it in
/// <c>restorePointErrorText</c>, whatever language the refusal was composed in. The capture refusals read the table
/// (proved under the pseudo table), the strip shows the stored key in the UI language, and ErrorRemedy's English twin
/// says what its localized original says.</summary>
public class PatchDayErrorStaysEnglishTests : IDisposable
{
    private static readonly JsonSerializerOptions Opts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pd-error-" + Guid.NewGuid().ToString("n"));
    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    private sealed class FakeNexus : INexusGate { public bool IsConnected => true; public void DeleteStoredKey() { } }
    private sealed class FakeProbe : IGameRunningProbe { public bool AnyRunning(GameEntry g) => false; }
    private sealed class FakeProvider(IEnumerable<GameEntry> games) : IGameProvider
    {
        private readonly List<GameEntry> _games = games.ToList();
        public IReadOnlyList<GameEntry> Games => _games;
        public GameContext ContextFor(GameEntry g) => Scanner.GameContext(g);
        public void Reload() { }
    }

    private const string Ts = "20261016-120000";

    private (RestorePointOrchestrator Orch, string RpRoot) Fixture()
    {
        var dataRoot = Path.Combine(_root, "appdata");
        Directory.CreateDirectory(dataRoot);
        var root = Path.Combine(_root, "game-t");
        Directory.CreateDirectory(Path.Combine(root, "mods"));
        var data = Path.Combine(dataRoot, "_626mods", "t");
        Directory.CreateDirectory(data);
        var g = new GameEntry
        {
            Id = "t", GameName = "T", GameRoot = root, DataDir = data,
            ModLocations = new[] { new ModLocation("mods", "mods", "mods") },
            FileExtensions = new[] { "pak" }, GroupingRule = "filename_no_ext",
        };
        File.WriteAllText(Path.Combine(root, "mods", "live.pak"), "LIVE");
        var rpRoot = Path.Combine(dataRoot, "restore-points");
        return (new RestorePointOrchestrator(dataRoot, rpRoot, "0.25.0", new FakeProvider([g]), new FakeNexus(), new FakeProbe()), rpRoot);
    }

    private static PatchDayRecord Rec() => new() { BuildId = "2", DetectedUtc = new DateTime(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc) };

    private static string Detail(PatchDayRecord rec)
        => GameStateStrip.PatchDayChip(
            new PatchDayVerdict(PatchDayState.Patched, false, rec, null, null, new DateTime(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc), false),
            "Elden Ring", TimeZoneInfo.Utc).Detail;

    private const string ResetEnglish = "A reset didn't finish. Deal with it first, then 626 can save a restore point.";

    [Fact]
    public async Task A_refusal_under_another_language_stores_English_and_its_key_and_the_strip_reads_the_key()
    {
        var (orch, _) = Fixture();
        File.WriteAllText(Path.Combine(_root, "appdata", SafeClearLock.FileName), "20261016-110000");

        PatchDayRecord stored;
        using (CoreText.UseTable(new PseudoTable()))
        using (new UiCultureScope("de-DE"))
        {
            var r = await orch.CaptureGameOnlyAsync("t", RestorePointKinds.PatchDay, Ts, default);
            Assert.False(r.Ok);
            Assert.Equal("[" + ResetEnglish + "]", r.RefusedReason);               // shown in the UI language
            Assert.Equal(ResetEnglish, r.RefusedEnglish);                           // stored in English
            Assert.Equal("RestorePoint_ResetUnfinished", r.RefusedText!.Key);
            stored = PatchDay.WithRestorePointError(Rec(), r.RefusedEnglish!, r.RefusedText);

            // On disk: English in restorePointError, the key beside it.
            var json = JsonSerializer.Serialize(stored, Opts);
            Assert.Contains("\"restorePointError\":\"A reset didn", json);
            Assert.Contains("\"restorePointErrorText\":{\"key\":\"RestorePoint_ResetUnfinished\"}", json);
            stored = JsonSerializer.Deserialize<PatchDayRecord>(json, Opts)!;

            // The strip reads the key in the UI language.
            Assert.EndsWith("[Couldn't save a restore point: [" + ResetEnglish + "].]]", Detail(stored));
        }

        // Back in invariant: today's English, byte for byte.
        Assert.EndsWith(" Couldn't save a restore point: A reset didn't finish. Deal with it first, then 626 can save a restore point.",
            Detail(stored));
    }

    [Fact]
    public void An_older_record_with_no_key_shows_its_stored_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var rec = Rec() with { RestorePointError = "disk full" };
        Assert.EndsWith("[Couldn't save a restore point: disk full.]]", Detail(rec));
    }

    [Fact]
    public async Task A_refusal_that_embeds_an_os_message_stores_that_message_in_English()
    {
        var (orch, rpRoot) = Fixture();
        var rp = Path.Combine(rpRoot, Ts + "-t");
        orch.SpaceCheckForTests = (path, payload) =>
        {
            Directory.CreateDirectory(rpRoot);
            File.WriteAllText(rp, "a file where the folder should go");
            return SpaceCheck.Evaluate(Path.GetPathRoot(Path.GetFullPath(path))!, payload, availableBytes: long.MaxValue / 2);
        };

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var r = await orch.CaptureGameOnlyAsync("t", RestorePointKinds.PatchDay, Ts, default);
        var os = Assert.Throws<IOException>(() => Directory.CreateDirectory(rp)).Message;

        Assert.Equal($"[Couldn't save a restore point for T: {os}]", r.RefusedReason);
        Assert.Equal($"Couldn't save a restore point for T: {os}", r.RefusedEnglish);
        Assert.Equal("RestorePoint_CouldntSave", r.RefusedText!.Key);
        Assert.Equal(new[] { "T", os }, r.RefusedText.Args);
    }

    [Fact]
    public async Task The_space_refusal_stores_its_figures_in_English_formats()
    {
        var (orch, rpRoot) = Fixture();
        orch.SpaceCheckForTests = (path, payload) => SpaceCheck.Evaluate(Path.GetPathRoot(Path.GetFullPath(path))!, payload, availableBytes: 0);
        var volume = Path.GetPathRoot(Path.GetFullPath(rpRoot))!;

        var old = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            var r = await orch.CaptureGameOnlyAsync("t", RestorePointKinds.PatchDay, Ts, default);
            Assert.Equal($"Not enough free space: need ~1.0 GB, have 0.0 GB on {volume}.", r.RefusedEnglish);
            Assert.Equal(new[] { "1.0", "0.0", volume }, r.RefusedText!.Args);
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = old; }
    }

    [Fact]
    public void The_populated_archive_throw_reads_the_table()
    {
        var dir = Path.Combine(_root, "archive");
        Directory.CreateDirectory(Path.Combine(dir, "data"));
        var g = new GameEntry { Id = "t", GameName = "T", GameRoot = _root, DataDir = Path.Combine(_root, "d") };
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var ex = Assert.ThrowsAny<InvalidOperationException>(
            () => RestorePointEngine.CaptureGame(new GameCaptureInput(g, Scanner.GameContext(g), "modsActive"), dir));
        Assert.Equal($"[Restore-point archive dir already populated: \"{dir}\". Capture requires a fresh directory.]", ex.Message);
        // Keyed, so the error log and anything stored from it stay English under any UI language.
        Assert.Equal($"Restore-point archive dir already populated: \"{dir}\". Capture requires a fresh directory.", CoreTextLog.English(ex));
    }

    [Fact]
    public void The_snapshot_not_written_fallback_is_a_key_with_its_English()
    {
        var t = PatchDay.SnapshotNotWritten;
        Assert.Equal("the snapshot could not be written", t.English());
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[the snapshot could not be written]", t.ShowOr("stored"));
    }

    // ---- ErrorRemedy.DescribeEnglish ----------------------------------------------------------------------------

    public static IEnumerable<object[]> Failures()
    {
        yield return new object[] { new IOException("x", unchecked((int)0x80070020)) };                       // sharing violation
        yield return new object[] { new IOException("The process is being used by another process") };
        yield return new object[] { new IOException("x", unchecked((int)0x80070070)) };                       // disk full
        yield return new object[] { new IOException("There is not enough space on the disk.") };
        yield return new object[] { new UnauthorizedAccessException("denied") };
        yield return new object[] { new FileNotFoundException("gone") };
        yield return new object[] { new DirectoryNotFoundException("gone") };
        yield return new object[] { new InvalidOperationException("Something odd") };                         // no final period
        yield return new object[] { new InvalidOperationException("Something odd!") };                        // already ends a sentence
        yield return new object[] { new ModManager.Core.Plugins.PluginsTxtException("PluginsTxt_CloseGame", []) };
        yield return new object[] { new BaseGameFileException("eldenring.exe", remove: false) };
        yield return new object[] { new BaseGameFileException("eldenring.exe", remove: true) };
        yield return new object[] { new OlderBuildOriginalException("Older build.") };
        yield return new object[] { new HeldFolderLeftException([("Mod", "C:\\held")], [], null) };
        yield return new object[] { new HeldCopyCollisionException("RestorePoint_NameNotPlain", []) };
        yield return new object[] { new CoreInvalidOperationException("RestorePoint_GameNotFound", ["nope"]) };   // a keyed message in the generic branch
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void DescribeEnglish_says_what_Describe_says_under_the_invariant_culture(Exception e)
    {
        Assert.Equal(ErrorRemedy.Describe(e), ErrorRemedy.DescribeEnglish(e));
        Assert.Equal(ErrorRemedy.Describe(e, "Couldn't toggle X"), ErrorRemedy.DescribeEnglish(e, "Couldn't toggle X"));
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void DescribeEnglish_stays_English_under_the_pseudo_table_and_another_culture(Exception e)
    {
        var english = ErrorRemedy.DescribeEnglish(e, "Couldn't toggle X");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(english, ErrorRemedy.DescribeEnglish(e, "Couldn't toggle X"));
        Assert.DoesNotContain("[", ErrorRemedy.DescribeEnglish(e));
    }
}
