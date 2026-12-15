using ModManager.Core;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every sentence Safe Clear's pre-flight, warnings and summary compose comes back
/// wrapped in brackets: proof it reads CoreStrings, not a literal. <see cref="RestoreEnglishPinsTests"/> pins the
/// English; this pins where it comes from. Nothing touches the real %LOCALAPPDATA% or %APPDATA%.</summary>
public class SafeClearReadsTheTableTests : IDisposable
{
    private const string Ts = "20261002-120000";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sc-table-" + Guid.NewGuid().ToString("n"));
    public void Dispose()
    {
        RestorePointEngine.BeforeRemainderMoveForTests = null;
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string DataRoot => Path.Combine(_root, "appdata");
    private string Points => Path.Combine(DataRoot, "restore-points");

    private sealed class FakeNexus : INexusGate { public bool IsConnected => true; public void DeleteStoredKey() { } }
    private sealed class FakeProbe : IGameRunningProbe
    {
        public bool Running { get; set; }
        public Exception? Throws { get; set; }
        public bool AnyRunning(GameEntry g) => Throws is not null ? throw Throws : Running;
    }
    private sealed class Provider(IEnumerable<GameEntry> games) : IGameProvider
    {
        private readonly List<GameEntry> _games = games.ToList();
        public IReadOnlyList<GameEntry> Games => _games;
        public GameContext ContextFor(GameEntry g) => Scanner.GameContext(g);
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

    private static char UnmappedLetter()
        => Enumerable.Range('D', 'Z' - 'D' + 1).Select(c => (char)c).FirstOrDefault(c => !Directory.Exists($"{c}:\\"));

    private GameEntry PakGame()
    {
        var root = Path.Combine(_root, "pakgame");
        Put(Path.Combine(root, "mods", "alpha.pak"), "ALPHA");
        Put(Path.Combine(root, "mods", "offmod.pak"), "OFF");
        return new GameEntry
        {
            Id = "pak", GameName = "Pak Game", Engine = "minecraft", GameRoot = root, DataDir = DataDir("pak"),
            FileExtensions = ["pak"], GroupingRule = "filename_no_ext",
            ModLocations = [new ModLocation("mods", "Mods", "mods")],
        };
    }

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

    private static (IDisposable Table, IDisposable Culture) Pseudo() => (CoreText.UseTable(new PseudoTable()), new UiCultureScope("de-DE"));

    private async Task<SafeClearResult> Clear(RestorePointOrchestrator orch)
    {
        var (table, culture) = Pseudo();
        try { return await orch.SafeClearAsync(Vanilla, Ts, default); }
        finally { culture.Dispose(); table.Dispose(); }
    }

    [Fact]
    public async Task The_probe_failure_refusal_reads_the_table()
    {
        var r = await Clear(Make(new Provider([PakGame()]), new FakeProbe { Throws = new InvalidOperationException("no") }));
        Assert.Equal("[Couldn't verify whether Pak Game is running — close it and try again.]", r.RefusedReason);
    }

    [Fact]
    public async Task The_running_game_refusal_reads_the_table()
    {
        var r = await Clear(Make(new Provider([PakGame()]), new FakeProbe { Running = true }));
        Assert.Equal("[Close Pak Game before resetting the launcher.]", r.RefusedReason);
    }

    [Fact]
    public async Task The_unreachable_drive_refusal_reads_the_table()
    {
        var letter = UnmappedLetter();
        if (letter == default) return;
        var ghost = new GameEntry
        {
            Id = "ghost", GameName = "Ghost Game", GameRoot = $"{letter}:\\Games\\Ghost", DataDir = $"{letter}:\\data\\ghost",
            ModLocations = [new ModLocation("mods", "mods", "mods")], FileExtensions = ["pak"], GroupingRule = "filename_no_ext",
        };
        var r = await Clear(Make(new Provider([ghost])));
        Assert.Equal("[Ghost Game's drive is unavailable — reconnect it and try again.]", r.RefusedReason);
    }

    [Fact]
    public async Task The_not_enough_space_refusal_reads_the_table()
    {
        var letter = UnmappedLetter();
        if (letter == default) return;
        var r = await Clear(Make(new Provider([PakGame()]), pointsRoot: $"{letter}:\\restore-points"));
        Assert.StartsWith("[Not enough free space: need ~", r.RefusedReason);
        Assert.EndsWith($" GB on {letter}:\\.]", r.RefusedReason);
    }

    [Fact]
    public async Task A_still_active_warning_reads_the_table_and_prints_the_skips_own_sentence()
    {
        var g = SoloWithEarlierCopy();
        var r = await Clear(Make(new Provider([g])));
        var skip = Assert.Single(RestorePointManifestStore.Read(Path.Combine(Points, Ts))!.Games.Single().TurnOffSkipped!);
        var (table, culture) = Pseudo();
        try
        {
            // The warning shows the skip's stored sentence through ShowOr: its key when it has one, its English when not.
            var shown = skip.Text?.ShowOr(skip.Reason) ?? skip.Reason;
            Assert.Equal($"[Solo Game: \"alpha\" is still active: {shown}]", Assert.Single(r.Warnings));
        }
        finally { culture.Dispose(); table.Dispose(); }
    }

    [Fact]
    public async Task The_record_not_updated_warning_reads_the_table()
    {
        var g = SoloWithEarlierCopy();
        var orch = Make(new Provider([g]));
        orch.BeforeManifestRewriteForTests = () => throw new IOException("injected: manifest locked");
        var r = await Clear(orch);
        Assert.Contains("[Solo Game: the restore point's record couldn't be updated (injected: manifest locked).]", r.Warnings);
    }

    [Fact]
    public async Task The_copied_record_not_saved_warning_reads_the_table_in_two_sentences()
    {
        var g = PakGame();
        var orch = Make(new Provider([g]));
        var calls = 0;
        orch.BeforeManifestRewriteForTests = () => { if (++calls == 1) throw new IOException("injected: manifest locked"); };
        var r = await Clear(orch);
        Assert.Contains("[[Pak Game: the restore point's record of the copied mods couldn't be saved (injected: manifest locked).] "
            + $"[They are still held in {g.DataDir}; keep that folder until you restore.]]", r.Warnings);
    }

    [Fact]
    public async Task The_remainder_record_not_saved_warning_reads_the_table()
    {
        var g = PakGame();
        var orch = Make(new Provider([g]));
        var calls = 0;
        orch.BeforeManifestRewriteForTests = () => { if (++calls == 2) throw new IOException("injected: manifest locked"); };
        var r = await Clear(orch);
        Assert.Contains("[Pak Game: the restore point's record of the files left in the mod folders couldn't be saved "
            + "(injected: manifest locked), so 626 left them in place.]", r.Warnings);
    }

    [WindowsFact]
    public async Task The_copy_failed_warning_reads_the_table_in_two_sentences()
    {
        var root = Path.Combine(_root, "dotgame");
        var mods = Path.Combine(root, "mods");
        Directory.CreateDirectory(Path.Combine(mods, "Cool"));
        File.WriteAllText(Path.Combine(mods, "Cool", "data.bin"), "DATA");
        File.WriteAllText(@"\\?\" + Path.Combine(mods, "Cool", "readme."), "DOT");
        var g = new GameEntry
        {
            Id = "dot", GameName = "Dot Game", Engine = "minecraft", GameRoot = root, DataDir = DataDir("dot"),
            FileExtensions = ["bin"], ModLocations = [new ModLocation("mods", "Mods", "mods") { Form = "folders" }],
        };
        var r = await Clear(Make(new Provider([g])));
        var w = Assert.Single(r.Warnings);
        Assert.StartsWith("[[Dot Game: the turned-off mods couldn't be copied into the restore point (", w);
        Assert.EndsWith($").] [They are still held in {g.DataDir}; keep that folder until you restore.]]", w);
    }

    [Fact]
    public async Task The_files_stayed_warning_reads_the_table_and_prints_the_stored_reason()
    {
        var g = PakGame();
        Put(Path.Combine(g.GameRoot, "mods", "loose.txt"), "LOOSE");
        RestorePointEngine.BeforeRemainderMoveForTests = src => { if (src.EndsWith("loose.txt")) File.Delete(src); };
        var r = await Clear(Make(new Provider([g])));
        Assert.Contains(r.Warnings, w => w.StartsWith("[Pak Game: 1 file(s) in the mod folders couldn't be moved and are still in place, e.g. mods\\loose.txt (")
            && w.EndsWith(").]"));
    }

    [Fact]
    public void The_files_stayed_family_picks_its_form_from_the_real_count()
    {
        Assert.Equal("Pak Game: 1 file(s) in the mod folders couldn't be moved and are still in place, e.g. a.lua (why).",
            CoreText.Plural("SafeClear_FilesStayed", 1, "Pak Game", "a.lua", "why"));
        Assert.Equal("Pak Game: 3 file(s) in the mod folders couldn't be moved and are still in place, e.g. a.lua (why).",
            CoreText.Plural("SafeClear_FilesStayed", 3, "Pak Game", "a.lua", "why"));
    }

    [Fact]
    public void The_two_warnings_no_test_can_reach_say_what_they_said_before()
    {
        Assert.Equal("Pak Game: 626 couldn't read the mod folders to clear what's left in them (boom). Nothing more was moved.",
            CoreText.Format("SafeClear_RemainderUnreadable", "Pak Game", "boom"));
        Assert.Equal("Pak Game: the restore point's record couldn't be updated (boom).",
            CoreText.Format("SafeClear_RecordNotUpdated", "Pak Game", "boom"));
    }

    private static SafeClearResult Cleared(string? stamp, params string[] warnings) => new(true, null, stamp, [], warnings);
    private static RestoreResult Restored(params string[] warnings)
        => new(true, null, [], warnings);

    [Fact]
    public void The_summary_reads_the_table_branch_by_branch()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[[[Reset complete.] [Saved a restore point from 2026-05-30 14:32. Find it in Settings → Restore points.]] [Note: [First. Second.]]]",
            SafeClearSummary.SuccessMessage(Cleared("20260530-143200", "First.", " ", "Second.")));
        Assert.Equal("[[Reset complete.] [No restore point was created.]]", SafeClearSummary.SuccessMessage(Cleared(null)));
        Assert.Equal("[[Reset complete.] [Saved a restore point. Find it in Settings → Restore points.]]",
            SafeClearSummary.SuccessMessage(Cleared("not-a-stamp")));
    }

    [Fact]
    public void The_restore_notes_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[Your setup is restored. A few things need a look:]\n\n[- First.]\n[- Second.]",
            SafeClearSummary.RestoreNotes(Restored("First.", " ", "Second.")));
    }
}
