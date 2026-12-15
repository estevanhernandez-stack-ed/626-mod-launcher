using System.Text.Json;
using ModManager.Core;
using ModManager.Core.Frameworks;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;
using ModManager.Tests.Plugins;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every sentence restore, kind restore, prune and manifest validation compose comes
/// back wrapped in brackets: proof it reads CoreStrings, not a literal. <see cref="RestoreEnglishPinsTests"/> pins the
/// English; this pins where it comes from. Nothing touches the real %LOCALAPPDATA% or %APPDATA%.</summary>
public class RestoreReadsTheTableTests : IDisposable
{
    private const string Ts = "20261002-120000";
    private const string Snap1 = "20261016-130000";
    private const string Cap = "20261016-120000";
    private static readonly DateTime Installed = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = new(2026, 10, 17, 12, 0, 0, DateTimeKind.Utc);
    private static readonly string[] Trees = ["r6/scripts", "r6/tweaks", "bin/x64/plugins/cyber_engine_tweaks/mods"];
    private static readonly string[] Ue4ssFiles = ["dwmapi.dll", "ue4ss/UE4SS.dll"];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "rp-table-" + Guid.NewGuid().ToString("n"));
    private readonly List<IDisposable> _holds = [];
    public void Dispose()
    {
        Scanner.BeforeRollbackMoveForTests = null;
        foreach (var h in _holds) try { h.Dispose(); } catch { }
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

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
    private sealed class Provider(IEnumerable<GameEntry> games) : IGameProvider
    {
        private readonly List<GameEntry> _games = games.ToList();
        public IReadOnlyList<GameEntry> Games => _games;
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

    private RestorePointOrchestrator Make(Provider p, FakeProbe? probe = null)
        => new(DataRoot, Points, "0.25.0", p, new FakeNexus(), probe ?? new FakeProbe());

    private static readonly SafeClearOptions Vanilla = new() { DefaultEndState = "vanilla" };

    private FileStream Hold(string path, FileShare share, FileAccess access)
    {
        var f = new FileStream(path, FileMode.Open, access, share);
        _holds.Add(f);
        return f;
    }

    private static (IDisposable Table, IDisposable Culture) Pseudo() => (CoreText.UseTable(new PseudoTable()), new UiCultureScope("de-DE"));

    private static async Task<T> Under<T>(Func<Task<T>> act)
    {
        var (table, culture) = Pseudo();
        try { return await act(); }
        finally { culture.Dispose(); table.Dispose(); }
    }

    private GameEntry PakGame()
    {
        var root = Path.Combine(_root, "pakgame");
        Put(Path.Combine(root, "mods", "alpha.pak"), "ALPHA");
        return new GameEntry
        {
            Id = "pak", GameName = "Pak Game", Engine = "minecraft", GameRoot = root, DataDir = DataDir("pak"),
            FileExtensions = ["pak"], GroupingRule = "filename_no_ext", ModLocations = [new ModLocation("mods", "Mods", "mods")],
        };
    }

    private GameEntry Moved(GameEntry g) => new()
    {
        Id = g.Id, GameName = g.GameName, Engine = g.Engine, SteamAppId = g.SteamAppId, GameRoot = Path.Combine(_root, "somewhere-else"),
        DataDir = g.DataDir, FileExtensions = g.FileExtensions, GroupingRule = g.GroupingRule, ModLocations = g.ModLocations,
    };

    private static RestorePointManifest Sealed(bool complete = true, int schema = 1)
        => new(schema, "0.25.0", Ts, complete, true, 0, 0, [], null);

    // ---- manifest validation ----

    [Fact]
    public void Validation_reads_the_table()
    {
        var (table, culture) = Pseudo();
        try
        {
            Assert.Equal("[No manifest found — the restore point is incomplete or missing.]", RestorePointManifestStore.Validate(null, 2).Reason);
            Assert.Equal("[Restore point is incomplete (the Safe Clear didn't finish sealing it).]", RestorePointManifestStore.Validate(Sealed(complete: false), 2).Reason);
            Assert.Equal("[Restore point uses a newer format (schema 99 > supported 2) — update the launcher.]", RestorePointManifestStore.Validate(Sealed(schema: 99), 2).Reason);
        }
        finally { culture.Dispose(); table.Dispose(); }
    }

    // ---- the interrupted-reset messages are properties now ----

    [Fact]
    public void The_interrupted_newer_messages_read_the_table()
    {
        var (table, culture) = Pseudo();
        try
        {
            Assert.StartsWith("[A reset made by a newer version of 626 didn't finish.", RestorePointOrchestrator.InterruptedNewerMessage);
            Assert.StartsWith("[Choose Got it to stop this reminder.", RestorePointOrchestrator.InterruptedNewerAcknowledge);
        }
        finally { culture.Dispose(); table.Dispose(); }
    }

    // ---- Safe Clear restore ----

    [Fact]
    public async Task The_games_moved_refusal_reads_the_table()
    {
        var g = PakGame();
        Assert.True((await Make(new Provider([g])).SafeClearAsync(Vanilla, Ts, default)).Ok);
        var orch = Make(new Provider([Moved(g)]));
        var r = await Under(() => orch.RestoreAsync(Ts, default));
        Assert.Equal("[Some games have moved since this restore point — resolve the conflicts first.]", r.RefusedReason);
    }

    [Fact]
    public async Task The_not_in_registry_warning_reads_the_table()
    {
        var g = PakGame();
        Assert.True((await Make(new Provider([g])).SafeClearAsync(Vanilla, Ts, default)).Ok);
        var orch = Make(new Provider([]));
        var r = await Under(() => orch.RestoreAsync(Ts, default));
        Assert.Equal("[Pak Game: not in the restored registry — skipped.]", Assert.Single(r.Warnings));
    }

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
    [InlineData(1, "[Loose Game: \"mods\\loose1.txt\" was not put back: [it is missing from the restore point]]")]
    [InlineData(2, "[Loose Game: [\"mods\\loose1.txt\", \"mods\\loose2.txt\"] were not put back: [it is missing from the restore point]]")]
    [InlineData(6, "[Loose Game: [[\"mods\\loose1.txt\", [\"mods\\loose2.txt\", [\"mods\\loose3.txt\", [\"mods\\loose4.txt\", \"mods\\loose5.txt\"]]]] [and 1 more]] were not put back: [it is missing from the restore point]]")]
    public async Task The_grouped_not_put_back_line_reads_the_table_at_one_two_and_six_names(int count, string expected)
    {
        var g = LooseFilesGame(count);
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        Directory.Delete(Path.Combine(RpDir, "games", g.Id, RestorePointEngine.RemainderDirName), recursive: true);

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Equal(expected, Assert.Single(r.Warnings));
    }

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

    [Theory]
    [InlineData(1, "\"m1\" is")]
    [InlineData(2, "[\"m2\", \"m1\"] are")]
    public async Task The_grouped_not_back_on_line_reads_the_table_for_one_and_two_names(int count, string shown)
    {
        var g = BanRiskMods(count);
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        var line = Assert.Single(r.Warnings);
        Assert.StartsWith($"[Ban Game: {shown} not back on: ", line);
        Assert.EndsWith("]", line);
    }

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

    [WindowsFact]
    public async Task The_recovered_warning_reads_the_table()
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
        try
        {
            using var held = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None);
            Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        }
        finally { Scanner.BeforeRollbackMoveForTests = null; }

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Equal("[Tree Game: \"CoolMod\" had stopped partway through turning off; it is back on now.]", Assert.Single(r.Warnings));
    }

    // ---- kind restore ----

    private sealed record Fx(GameEntry Game, RestorePointOrchestrator Orch, FakeProbe Probe, string Win64, string Data);

    private static void RegisterFramework(GameEntry g, string installPath, DateTime stamp)
    {
        var dir = Path.Combine(g.DataDir!, "frameworks", "ue4ss");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "install.json"), JsonSerializer.Serialize(
            new FrameworkInstallManifest("ue4ss", "UE4SS", "team", installPath, Ue4ssFiles, stamp, null),
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }

    private Fx Palworld()
    {
        var root = Path.Combine(_root, "Palworld");
        var win64 = Path.Combine(root, "Pal", "Binaries", "Win64");
        Put(Path.Combine(win64, "Palworld-Win64-Shipping.exe"), "EXE");
        Put(Path.Combine(win64, "dwmapi.dll"), "PROXY-V1");
        Put(Path.Combine(win64, "ue4ss", "UE4SS.dll"), "UE4SS-V1");
        var data = DataDir("palworld");
        var g = new GameEntry
        {
            Id = "palworld", GameName = "Palworld", Engine = "ue-pak", GameRoot = root, DataDir = data,
            FileExtensions = ["pak"], GroupingRule = "filename_no_ext",
            ModLocations = [new ModLocation("mods", "Mods", "Pal/Content/Paks/~mods")],
        };
        Directory.CreateDirectory(Path.Combine(root, "Pal", "Content", "Paks", "~mods"));
        RegisterFramework(g, win64, Installed);
        var probe = new FakeProbe();
        return new Fx(g, new RestorePointOrchestrator(DataRoot, Points, "0.25.0", new Provider([g]), new FakeNexus(), probe), probe, win64, data);
    }

    private async Task<string> CapturePatchDay(Fx fx)
    {
        var cap = await fx.Orch.CaptureGameOnlyAsync(fx.Game.Id, RestorePointKinds.PatchDay, Cap, default);
        Assert.True(cap.Ok, cap.RefusedReason);
        Put(Path.Combine(fx.Win64, "dwmapi.dll"), "PROXY-V2");
        return cap.RestorePointTimestamp!;
    }

    private static string Undo => $"{Snap1}-palworld";

    private async Task<string> Refusal(Fx fx, string ts)
    {
        var r = await Under(() => fx.Orch.RestoreAsync(ts, default, Snap1));
        Assert.False(r.Ok);
        return r.RefusedReason!;
    }

    [Fact]
    public async Task A_kind_restore_reads_the_table_for_validation()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var m = RestorePointManifestStore.Read(Path.Combine(Points, ts))!;
        RestorePointManifestStore.WriteSealed(Path.Combine(Points, ts), m with { SchemaVersion = 99 });
        Assert.Equal("[Restore point uses a newer format (schema 99 > supported 2) — update the launcher.]", await Refusal(fx, ts));
    }

    [Fact]
    public async Task The_plain_name_refusal_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        Directory.CreateDirectory(Path.Combine(Points, "sub", "x"));
        File.Copy(Path.Combine(Points, ts, RestorePointManifestStore.FileName), Path.Combine(Points, "sub", "x", RestorePointManifestStore.FileName));
        Assert.Equal("[Couldn't restore: the restore point's name isn't a plain name.]", await Refusal(fx, "sub/x"));
    }

    [Fact]
    public async Task An_unfinished_reset_refusal_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        File.WriteAllText(Path.Combine(DataRoot, SafeClearLock.FileName), "20261001-000000");
        Assert.Equal("[A reset didn't finish. Deal with it first, then 626 can restore this snapshot.]", await Refusal(fx, ts));
    }

    [Fact]
    public async Task The_not_a_single_game_refusal_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var m = RestorePointManifestStore.Read(Path.Combine(Points, ts))!;
        RestorePointManifestStore.WriteSealed(Path.Combine(Points, ts), m with { Games = [m.Games[0], m.Games[0] with { Id = "other" }] });
        Assert.Equal("[This snapshot isn't of a single game, so 626 can't restore it.]", await Refusal(fx, ts));
    }

    [Fact]
    public async Task The_files_missing_refusal_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        Directory.Delete(Path.Combine(Points, ts, "games", "palworld"), recursive: true);
        Assert.Equal("[This snapshot's files are missing, so nothing was restored.]", await Refusal(fx, ts));
    }

    [Fact]
    public async Task The_game_moved_refusal_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var orch = new RestorePointOrchestrator(DataRoot, Points, "0.25.0", new Provider([Moved(fx.Game)]), new FakeNexus(), fx.Probe);
        var r = await Under(() => orch.RestoreAsync(ts, default, Snap1));
        Assert.Equal("[Palworld has moved since this snapshot, so 626 didn't restore it.]", r.RefusedReason);
    }

    [Fact]
    public async Task The_not_in_library_refusal_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var orch = new RestorePointOrchestrator(DataRoot, Points, "0.25.0", new Provider([]), new FakeNexus(), fx.Probe);
        var r = await Under(() => orch.RestoreAsync(ts, default, Snap1));
        Assert.Equal("[Palworld isn't in your library any more, so 626 can't restore its snapshot.]", r.RefusedReason);
    }

    [Fact]
    public async Task The_probe_failure_refusal_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        fx.Probe.Throws = new InvalidOperationException("no");
        Assert.Equal("[Couldn't verify whether Palworld is running. Close it and try again.]", await Refusal(fx, ts));
    }

    [Fact]
    public async Task The_running_game_refusal_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        fx.Probe.Running = true;
        Assert.Equal("[Close Palworld before restoring its snapshot.]", await Refusal(fx, ts));
    }

    [Fact]
    public async Task The_cant_restore_safely_refusal_reads_the_table_with_the_inner_failure_inside()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var rp = Path.Combine(Points, ts);
        var m = RestorePointManifestStore.Read(rp)!;
        var ga = m.Games[0];
        var fw = ga.Frameworks[0] with { InstalledFiles = ga.Frameworks[0].InstalledFiles.Append("../evil.dll").ToList() };
        RestorePointManifestStore.WriteSealed(rp, m with { Games = [ga with { Frameworks = [fw] }] });

        var reason = await Refusal(fx, ts);

        Assert.Equal("[This snapshot can't be restored safely: [Restore refused: framework file \"../evil.dll\" escapes the install root.] Nothing was changed.]", reason);
    }

    [Fact]
    public async Task The_snapshot_first_refusal_reads_the_table_around_the_capture_refusal()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        fx.Orch.SpaceCheckForTests = (path, payload) => SpaceCheck.Evaluate(Path.GetPathRoot(Path.GetFullPath(path))!, payload, availableBytes: 0);

        var reason = await Refusal(fx, ts);

        Assert.StartsWith("[Couldn't save your current setup first, so nothing was restored. ", reason);
        Assert.EndsWith("]", reason);
        Assert.Contains("Not enough free space", reason);
    }

    [Fact]
    public async Task The_note_failed_refusal_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        Directory.CreateDirectory(RestoreJournal.PathFor(DataRoot));
        Put(Path.Combine(RestoreJournal.PathFor(DataRoot), "x"), "x");

        var reason = await Refusal(fx, ts);

        Assert.StartsWith("[Couldn't note the restore first, so nothing was restored. ", reason);
        Assert.EndsWith($" Your setup from before is saved as {Undo}.]", reason);
    }

    [Fact]
    public async Task The_finish_failed_refusal_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        fx.Orch.BeforeOverlayForTests = () => Hold(Path.Combine(fx.Win64, "dwmapi.dll"), FileShare.None, FileAccess.Read);

        var reason = await Refusal(fx, ts);

        Assert.StartsWith("[626 couldn't finish the restore: ", reason);
        Assert.EndsWith($" Your setup from before it is saved as {Undo}; restore that to go back to where you were.]", reason);
    }

    [Fact]
    public async Task A_finished_kind_restore_reads_the_table_for_its_note_lines()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        FrameworkRegistry.Disable(fx.Data, "ue4ss");

        var r = await Under(() => fx.Orch.RestoreAsync(ts, default, Snap1));

        Assert.True(r.Ok, r.RefusedReason);
        Assert.Equal($"[Your setup from before this restore is saved as {Undo}. Restore it to go back.]", r.Warnings[^1]);
        Assert.All(r.Warnings.Take(r.Warnings.Count - 1), w => Assert.StartsWith("[Palworld: ", w));
        Assert.True(r.Warnings.Count >= 2);
    }

    // ---- prune ----

    private async Task<string> SeedUndo(Fx fx, int days)
    {
        var r = await fx.Orch.CaptureGameOnlyAsync(fx.Game.Id, RestorePointKinds.BeforeRestore, Now.AddDays(-days).ToString("yyyyMMdd-HHmmss"), default);
        Assert.True(r.Ok, r.RefusedReason);
        return r.RestorePointTimestamp!;
    }

    [Theory]
    [InlineData(3, "[Removed 1 older undo snapshot for Palworld (kept the newest 3).]")]
    [InlineData(4, "[Removed 2 older undo snapshots for Palworld (kept the newest 3).]")]
    public async Task The_removed_older_snapshots_note_reads_the_table_in_both_forms(int seeded, string expected)
    {
        var fx = Palworld();
        fx.Orch.UtcNowForTests = () => Now;
        for (var i = 0; i < seeded; i++) await SeedUndo(fx, 2 + i);
        var ts = await CapturePatchDay(fx);

        var r = await Under(() => fx.Orch.RestoreAsync(ts, default, "20261017-110000"));

        Assert.True(r.Ok, r.RefusedReason);
        Assert.Contains(expected, r.Warnings);
    }

    [Fact]
    public async Task The_stuck_snapshots_note_reads_the_table_in_both_forms()
    {
        var fx = Palworld();
        fx.Orch.UtcNowForTests = () => Now;
        await SeedUndo(fx, 2); await SeedUndo(fx, 3);
        var stuckA = await SeedUndo(fx, 4);
        var stuckB = await SeedUndo(fx, 5);
        var ts = await CapturePatchDay(fx);
        Hold(Path.Combine(Points, stuckA, RestorePointOrchestrator.CaptureClaimFile), FileShare.None, FileAccess.Read);
        Hold(Path.Combine(Points, stuckB, RestorePointOrchestrator.CaptureClaimFile), FileShare.None, FileAccess.Read);

        var r = await Under(() => fx.Orch.RestoreAsync(ts, default, "20261017-110000"));

        Assert.Contains($"[Couldn't fully remove 2 older undo snapshots for Palworld: {PseudoText.Plain(stuckB, stuckA)}. 626 will try again later.]", r.Warnings);
    }

    [Fact]
    public async Task The_stuck_snapshot_note_reads_the_table_in_the_singular()
    {
        var fx = Palworld();
        fx.Orch.UtcNowForTests = () => Now;
        await SeedUndo(fx, 2); await SeedUndo(fx, 3);
        var stuck = await SeedUndo(fx, 4);
        var ts = await CapturePatchDay(fx);
        Hold(Path.Combine(Points, stuck, RestorePointOrchestrator.CaptureClaimFile), FileShare.None, FileAccess.Read);

        var r = await Under(() => fx.Orch.RestoreAsync(ts, default, "20261017-110000"));

        Assert.Contains($"[Couldn't fully remove 1 older undo snapshot for Palworld: {stuck}. 626 will try again later.]", r.Warnings);
    }

    [Fact]
    public void The_interrupted_restore_message_and_acknowledge_note_read_the_table()
    {
        var started = new DateTime(2026, 10, 16, 13, 0, 0, DateTimeKind.Utc);
        var r = new InterruptedRestore(Cap, Snap1 + "-palworld", "palworld", "Palworld", started);
        var (table, culture) = Pseudo();
        string message, note;
        try { message = RestoreJournal.Message(r); note = RestoreJournal.AcknowledgeNote; }
        finally { culture.Dispose(); table.Dispose(); }

        var when = started.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture);
        Assert.Equal($"[626 was closed in the middle of restoring Palworld's snapshot from {when}. Some files may be from the snapshot and some from before. "
            + $"To undo it, restore \"{Snap1}-palworld\" in Settings, under Restore points.]", message);
        Assert.Equal("[Choose Got it to stop this reminder. Only the reminder goes: the snapshot stays where it is, and nothing is restored for you.]", note);
    }

    [Fact]
    public async Task A_vanilla_switch_that_cannot_put_everything_back_reads_the_table_with_the_failure_embedded()
    {
        var ops = new VanillaLaunchOps
        {
            ActiveModRows = () => [new StashedModRow { Name = "A", Location = "mods" }, new StashedModRow { Name = "B", Location = "mods" }],
            ActiveFrameworks = () => ["ue4ss"],
            ActiveDirectInjectProxies = () => [],
            DisableModRow = (_, _) => Task.FromResult(true),
            EnableModRow = (_, _) => throw new IOException("injected: cannot move back"),
            DisableFramework = _ => throw new IOException("injected: loader locked"),
            EnableFramework = _ => { },
            DisableDirectInjectProxy = _ => { },
            EnableDirectInjectProxy = _ => { },
        };

        var r = await Under(() => VanillaLaunch.StepAsideAsync(DataDir("vl"), ops));

        Assert.False(r.Success);
        Assert.Equal("[injected: loader locked These didn't go back and are still set aside: [B, A].]", r.Error);
    }
}
