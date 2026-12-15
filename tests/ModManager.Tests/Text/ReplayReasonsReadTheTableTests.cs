using System.Text.Json;
using ModManager.Core;
using ModManager.Core.Frameworks;
using ModManager.Core.Plugins;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;
using ModManager.Tests.Plugins;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every reason a replay, an overlay or a remainder restore gives a person comes back
/// wrapped in brackets: proof it reads CoreStrings, not a literal. <see cref="RestoreEnglishPinsTests"/> pins the English;
/// this pins where it comes from. Nothing touches the real %LOCALAPPDATA% or %APPDATA%.</summary>
public class ReplayReasonsReadTheTableTests : IDisposable
{
    private const string Ts = "20261002-120000";
    private const string Snap1 = "20261016-130000";
    private const string Cap = "20261016-120000";
    private static readonly DateTime Installed = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly string[] Trees = ["r6/scripts", "r6/tweaks", "bin/x64/plugins/cyber_engine_tweaks/mods"];
    private static readonly string[] Ue4ssFiles = ["dwmapi.dll", "ue4ss/UE4SS.dll"];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "rp-replay-" + Guid.NewGuid().ToString("n"));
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

    // ---- kind restore fixtures ----

    private sealed record Fx(GameEntry Game, RestorePointOrchestrator Orch, FakeProbe Probe, string Win64, string Data);

    private static void RegisterFramework(GameEntry g, string installPath, DateTime stamp)
    {
        var dir = Path.Combine(g.DataDir!, "frameworks", "ue4ss");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "install.json"), JsonSerializer.Serialize(
            new FrameworkInstallManifest("ue4ss", "UE4SS", "team", installPath, Ue4ssFiles, stamp, null),
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }

    private Fx Palworld(string? steamAppId = null)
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
        Put(Path.Combine(data, "classification.json"), "{\"Alpha\":\"gameplay\"}");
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

    // ---- the constants that became properties ----

    [Fact]
    public void The_reason_properties_read_the_table()
    {
        var (table, culture) = Pseudo();
        try
        {
            Assert.Equal("[already on (a different copy), so 626 left it as it is]", RestorePointEngine.AlreadyOnDifferentCopy);
            Assert.Equal("[the data folder holds a different copy than the restore point, so 626 left it as it is]", RestorePointEngine.DifferentCopy);
            Assert.Equal("[this game carries a ban risk, so 626 won't turn mods on without your say-so. Turn them on from the launcher, which asks first.]",
                RestorePointEngine.BanRiskLeftOff);
            Assert.Equal("[kept in your restore point because of ban risk; restore it after turning mods on with the acknowledgment]",
                RestorePointEngine.RemainderKeptForBanRisk);
            Assert.Equal("[this game carries a ban risk, so 626 left its mod loader files as they are. Put them back from the launcher, which asks first.]",
                RestorePointEngine.FrameworksKeptForBanRisk);
        }
        finally { culture.Dispose(); table.Dispose(); }
    }

    [Fact]
    public void The_files_no_mod_claims_family_picks_its_form_from_the_real_count()
    {
        Assert.Equal("1 file(s) no mod claims", CoreText.Plural("Engine_Reason_FilesNoModClaims", 1));
        Assert.Equal("2 file(s) no mod claims", CoreText.Plural("Engine_Reason_FilesNoModClaims", 2));
        Assert.Equal("21 file(s) no mod claims", CoreText.Plural("Engine_Reason_FilesNoModClaims", 21));
        var (table, culture) = Pseudo();
        try
        {
            Assert.Equal("[1 file(s) no mod claims]", CoreText.Plural("Engine_Reason_FilesNoModClaims", 1));
            Assert.Equal("[21 file(s) no mod claims]", CoreText.Plural("Engine_Reason_FilesNoModClaims", 21));
        }
        finally { culture.Dispose(); table.Dispose(); }
    }

    // ---- why a mod is not back on ----

    private static string AlphaLine(string reason) => $"[Pak Game: \"alpha\" is not back on: {reason}]";

    private static string HeldFile(RestorePointManifest m)
        => m.Games.Single().HeldCopies!.Single(h => h.Name == "alpha").Files.Single(f => f.Rel.EndsWith("alpha.pak")).Rel;

    private async Task<(GameEntry G, Provider P, RestorePointOrchestrator Orch, string Held)> ClearedWithHoldingsGone()
    {
        var g = PakGame();
        var p = new Provider([g]);
        var orch = Make(p);
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        Directory.Delete(p.ContextFor(g).DisabledRoot, recursive: true);
        return (g, p, orch, HeldFile(RestorePointManifestStore.Read(RpDir)!));
    }

    [Fact]
    public async Task A_held_copy_naming_a_path_outside_the_data_folder_reads_the_table()
    {
        var (_, _, orch, _) = await ClearedWithHoldingsGone();
        var m = RestorePointManifestStore.Read(RpDir)!;
        var ga = m.Games.Single();
        var bad = new HeldCopy("alpha", [new MovedFile("..\\evil.txt", 1, "00")]);
        RestorePointManifestStore.WriteSealed(RpDir, m with { Games = [ga with { HeldCopies = ga.HeldCopies!.Select(h => h.Name == "alpha" ? bad : h).ToList() }] });

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Contains(AlphaLine("[its copy in the restore point names a path outside the data folder (\"..\\evil.txt\"); nothing was restored for it]"), r.Warnings);
    }

    [Fact]
    public async Task A_held_copy_the_data_folder_differs_from_reads_the_table()
    {
        var g = PakGame();
        var p = new Provider([g]);
        var orch = Make(p);
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);
        var held = Path.Combine(p.ContextFor(g).DisabledRoot, "alpha");
        File.WriteAllText(Path.Combine(held, "alpha.pak"), "ALPHA-V2");
        File.Delete(Path.Combine(held, "meta.json"));

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Equal(AlphaLine("[the data folder holds a different copy than the restore point, so 626 left it as it is]"), Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task An_archived_copy_missing_a_file_reads_the_table()
    {
        var (_, _, orch, held) = await ClearedWithHoldingsGone();
        File.Delete(Path.Combine(RpDir, "games", "pak", "held", held));

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Equal(AlphaLine($"[its copy in the restore point is missing \"{held}\"; nothing was restored for it]"), Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task A_damaged_archived_copy_reads_the_table()
    {
        var (_, _, orch, held) = await ClearedWithHoldingsGone();
        File.WriteAllText(Path.Combine(RpDir, "games", "pak", "held", held), "TAMPERED");

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Equal(AlphaLine($"[its copy in the restore point is damaged (checksum mismatch on \"{held}\"); nothing was restored for it]"), Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task A_put_back_that_fails_embeds_the_failures_own_words_inside_the_sentence()
    {
        var (_, _, orch, _) = await ClearedWithHoldingsGone();
        RestorePointEngine.BeforeHeldPutBackFileForTests = _ => throw new IOException("injected: disk full");
        RestoreResult r;
        try { r = await Under(() => orch.RestoreAsync(Ts, default)); }
        finally { RestorePointEngine.BeforeHeldPutBackFileForTests = null; }

        Assert.Equal(AlphaLine("[its copy couldn't be put back into the data folder (injected: disk full); nothing was restored for it]"), Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task A_copy_that_changes_after_the_check_embeds_a_keyed_failure_inside_the_sentence()
    {
        var (_, _, orch, held) = await ClearedWithHoldingsGone();
        var archived = Path.Combine(RpDir, "games", "pak", "held", held);
        RestorePointEngine.BeforeHeldPutBackFileForTests = dest => { if (dest.EndsWith("alpha.pak")) File.WriteAllText(archived, "XXXXX"); };
        RestoreResult r;
        try { r = await Under(() => orch.RestoreAsync(Ts, default)); }
        finally { RestorePointEngine.BeforeHeldPutBackFileForTests = null; }

        Assert.Equal(AlphaLine($"[its copy couldn't be put back into the data folder ([checksum mismatch after copying \"{held}\" back]); nothing was restored for it]"),
            Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task A_mod_live_under_the_same_name_elsewhere_reads_the_table()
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

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Equal("[Two Game: \"alpha\" is not back on: [already on (a different copy), so 626 left it as it is]]", Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task A_ban_risk_game_leaves_its_mods_off_with_the_table_reason()
    {
        var g = BanRiskMods(1);
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Equal("[Ban Game: \"m1\" is not back on: [this game carries a ban risk, so 626 won't turn mods on without your say-so. "
            + "Turn them on from the launcher, which asks first.]]", Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task On_a_ban_risk_game_the_counted_remainder_reads_the_table_by_name_and_reason()
    {
        var g = BanRiskMods(1);
        Put(Path.Combine(g.GameRoot, "mods", "loose1.txt"), "L1");
        Put(Path.Combine(g.GameRoot, "mods", "loose2.txt"), "L2");
        var orch = Make(new Provider([g]));
        Assert.True((await orch.SafeClearAsync(Vanilla, Ts, default)).Ok);

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Equal("[Ban Game: \"[2 file(s) no mod claims]\" was not put back: [kept in your restore point because of ban risk; "
            + "restore it after turning mods on with the acknowledgment]]", r.Warnings[0]);
    }

    [Fact]
    public async Task A_direct_inject_mod_that_did_not_come_back_on_reads_the_table()
    {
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

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Equal("[DI Game: \"ERSS2 Frame Gen\" is not back on: [it didn't come back on]]", Assert.Single(r.Warnings));
    }

    [Fact]
    public async Task A_mod_with_files_missing_from_the_remainder_reads_the_table()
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

        var r = await Under(() => orch.RestoreAsync(Ts, default));

        Assert.Equal("[MC3: \"Cool\" is not back on: [some of its files didn't come back from the restore point, so 626 left it off]]", r.Warnings[1]);
    }

    // ---- the remainder ----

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

    private static string RemLine(string rel, string reason) => $"[Loose Game: \"{rel}\" was not put back: {reason}]";

    [Fact]
    public async Task A_remainder_path_outside_the_game_folder_reads_the_table()
    {
        var (_, orch) = await ClearedWithLoose("mods\\a.txt");
        Remainder(new MovedFile("..\\x.txt", 1, "00"));
        Assert.Equal(RemLine("..\\x.txt", "[its path is outside the game folder, so it was refused]"),
            Assert.Single((await Under(() => orch.RestoreAsync(Ts, default))).Warnings));
    }

    [Fact]
    public async Task A_remainder_path_outside_the_mod_only_folders_reads_the_table_with_the_path_inside()
    {
        var (_, orch) = await ClearedWithLoose("mods\\a.txt");
        Remainder(new MovedFile("bin\\x.txt", 1, "00"));
        Assert.Equal(RemLine("bin\\x.txt", "[it isn't in a folder 626 knows holds only mods now, so it was left in your restore point at "
                + Path.Combine(RpDir, "games", "loose", "vanilla-remainder", "bin\\x.txt") + "]"),
            Assert.Single((await Under(() => orch.RestoreAsync(Ts, default))).Warnings));
    }

    [Fact]
    public async Task A_file_in_the_remainders_place_reads_the_table()
    {
        var (g, orch) = await ClearedWithLoose("mods\\a.txt");
        Put(Path.Combine(g.GameRoot, "mods", "a.txt"), "SOMETHING ELSE");
        Assert.Equal(RemLine("mods\\a.txt", "[a different file is in its place now, so 626 left that file as it is]"),
            Assert.Single((await Under(() => orch.RestoreAsync(Ts, default))).Warnings));
    }

    [Fact]
    public async Task A_remainder_copy_that_is_missing_reads_the_table()
    {
        var (_, orch) = await ClearedWithLoose("mods\\a.txt");
        File.Delete(Path.Combine(RpDir, "games", "loose", "vanilla-remainder", "mods", "a.txt"));
        Assert.Equal(RemLine("mods\\a.txt", "[it is missing from the restore point]"),
            Assert.Single((await Under(() => orch.RestoreAsync(Ts, default))).Warnings));
    }

    [Fact]
    public async Task A_remainder_copy_that_is_damaged_reads_the_table()
    {
        var (_, orch) = await ClearedWithLoose("mods\\a.txt");
        File.WriteAllText(Path.Combine(RpDir, "games", "loose", "vanilla-remainder", "mods", "a.txt"), "TAMPERED");
        Assert.Equal(RemLine("mods\\a.txt", "[its copy in the restore point is damaged (checksum mismatch)]"),
            Assert.Single((await Under(() => orch.RestoreAsync(Ts, default))).Warnings));
    }

    [Fact]
    public async Task A_remainder_that_cannot_be_written_back_embeds_the_systems_words_inside_the_sentence()
    {
        var (g, orch) = await ClearedWithLoose("mods\\sub\\x.txt");
        var sub = Path.Combine(g.GameRoot, "mods", "sub");
        if (Directory.Exists(sub)) Directory.Delete(sub, recursive: true);
        File.WriteAllText(sub, "a file where the folder should go");
        var os = Assert.ThrowsAny<IOException>(() => Directory.CreateDirectory(sub)).Message;

        Assert.Equal(RemLine("mods\\sub\\x.txt", $"[couldn't be put back ({os})]"),
            Assert.Single((await Under(() => orch.RestoreAsync(Ts, default))).Warnings));
    }

    // ---- the rows no test path reaches without a code change: pinned at the table ----

    [Fact]
    public void The_rows_no_test_path_reaches_read_the_table_and_log_in_english()
    {
        string[] keys = ["Remainder_ChecksumAfterCopy", "Overlay_VerifyFailed", "Engine_ChecksumIntoRestorePoint", "Remainder_Reason_NowALink", "Engine_UncopyableName"];
        object?[][] args = [[], ["x.bin"], ["held\\a.bin"], ["mods\\lnk"], ["held\\readme."]];
        string[] english =
        [
            "checksum mismatch after the copy",
            "Restore verify failed copying \"x.bin\".",
            "checksum mismatch copying \"held\\a.bin\" into the restore point",
            "\"mods\\lnk\" is now a link to somewhere else, so 626 won't write through it",
            "\"held\\readme.\" has a name Windows can only reach exactly, so it can't be copied safely",
        ];
        for (var i = 0; i < keys.Length; i++)
        {
            Assert.Equal(english[i], CoreText.FormatInvariant(keys[i], args[i]));
            var (table, culture) = Pseudo();
            try { Assert.Equal("[" + english[i] + "]", CoreText.Format(keys[i], args[i])); }
            finally { culture.Dispose(); table.Dispose(); }
        }
    }

    // ---- Plugins.txt ----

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

    private static string UnderPseudo(Func<string?> act)
    {
        var (table, culture) = Pseudo();
        try { return act()!; }
        finally { culture.Dispose(); table.Dispose(); }
    }

    [Fact]
    public void A_plugins_list_that_no_longer_matches_reads_the_table()
    {
        using var env = PluginsTxtEnvironment.Use(Path.Combine(_root, "localappdata"));
        var (_, c, ga, dir) = CapturedSkyrim();
        File.WriteAllText(Path.Combine(dir, "plugins-txt", "Plugins.txt"), "tampered");
        Assert.Equal("[Plugins.txt: the restore point's copy doesn't match what was captured, so 626 left the current one.]",
            UnderPseudo(() => RestorePointEngine.RestorePluginsTxt(ga, dir, c)));
    }

    [Fact]
    public void A_missing_plugins_list_reads_the_table()
    {
        using var env = PluginsTxtEnvironment.Use(Path.Combine(_root, "localappdata"));
        var (_, c, ga, dir) = CapturedSkyrim();
        File.Delete(Path.Combine(dir, "plugins-txt", "Plugins.txt"));
        Assert.Equal("[Plugins.txt: the restore point's copy is missing.]", UnderPseudo(() => RestorePointEngine.RestorePluginsTxt(ga, dir, c)));
    }

    [Fact]
    public void A_game_that_left_the_plugins_scope_reads_the_table()
    {
        using var env = PluginsTxtEnvironment.Use(Path.Combine(_root, "localappdata"));
        var (g, c, ga, dir) = CapturedSkyrim();
        File.Delete(Path.Combine(g.GameRoot, "SkyrimSE.exe"));
        Assert.Equal("[Plugins.txt: this game no longer looks like Skyrim Special Edition, Fallout 4 or Starfield, so 626 left Plugins.txt alone.]",
            UnderPseudo(() => RestorePointEngine.RestorePluginsTxt(ga, dir, Scanner.GameContext(g))));
    }

    [Fact]
    public void A_plugins_list_that_cannot_be_written_embeds_the_failures_words_inside_the_sentence()
    {
        using var env = PluginsTxtEnvironment.Use(Path.Combine(_root, "localappdata"));
        var (_, c, ga, dir) = CapturedSkyrim();
        File.WriteAllText(PluginsPath, "# changed\n");
        PluginsTxtFile.BeforeWriteForTests = _ => throw new IOException("injected: disk full");
        try { Assert.Equal("[Plugins.txt: injected: disk full]", UnderPseudo(() => RestorePointEngine.RestorePluginsTxt(ga, dir, c))); }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
    }

    [Fact]
    public void Plugins_turned_on_since_that_cannot_be_added_read_the_table()
    {
        using var env = PluginsTxtEnvironment.Use(Path.Combine(_root, "localappdata"));
        var (g, c, ga, dir) = CapturedSkyrim();
        PluginFixture.Write(Path.Combine(g.GameRoot, "Data", "C.esp"));
        File.WriteAllText(PluginsPath, "# changed\n");
        var writes = 0;
        PluginsTxtFile.BeforeWriteForTests = _ => { if (++writes == 2) throw new IOException("injected: disk full"); };
        try
        {
            Assert.Equal("[Plugins.txt: the captured list is back, but 626 couldn't add the plugins turned on since (injected: disk full)]",
                UnderPseudo(() => RestorePointEngine.RestorePluginsTxt(ga, dir, c)));
        }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
    }

    // ---- the overlay's notes, as the restore prints them ("{Game}: {note}") ----

    private async Task<IReadOnlyList<string>> Notes(Fx fx, string ts)
    {
        var r = await Under(() => fx.Orch.RestoreAsync(ts, default, Snap1));
        Assert.True(r.Ok, r.RefusedReason);
        return r.Warnings.Take(r.Warnings.Count - 1).ToList();
    }

    [Fact]
    public async Task A_ban_risk_game_keeps_its_loader_files_with_the_table_note()
    {
        var fx = Palworld(steamAppId: "4032350");
        var ts = await CapturePatchDay(fx);
        Assert.Equal(["[Palworld: [this game carries a ban risk, so 626 left its mod loader files as they are. Put them back from the launcher, which asks first.]]"],
            await Notes(fx, ts));
    }

    [Fact]
    public async Task Play_vanilla_keeps_the_loader_files_with_the_table_note()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        Put(Path.Combine(fx.Data, "vanilla-stash.json"), "{}");
        Assert.Equal(["[Palworld: [Play vanilla is on for this game (626 stepped some mod loader files aside), so 626 left its mod loader files as they are.]]"],
            await Notes(fx, ts));
    }

    [Fact]
    public async Task A_framework_removed_since_the_snapshot_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        FrameworkRegistry.Uninstall(fx.Data, "ue4ss", fx.Game.GameRoot);
        Assert.Equal(["[Palworld: [UE4SS isn't installed now, so 626 didn't put it back.]]"], await Notes(fx, ts));
    }

    [Fact]
    public async Task A_framework_updated_since_the_snapshot_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        RegisterFramework(fx.Game, fx.Win64, Installed.AddDays(3));
        Assert.Equal(["[Palworld: [UE4SS was installed or updated since the snapshot, so 626 left its files as they are.]]"], await Notes(fx, ts));
    }

    [Fact]
    public async Task A_framework_that_moved_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        var elsewhere = Path.Combine(_root, "elsewhere");
        Directory.CreateDirectory(elsewhere);
        RegisterFramework(fx.Game, elsewhere, Installed);
        Assert.Equal(["[Palworld: [UE4SS now lives somewhere else, so 626 left its files as they are.]]"], await Notes(fx, ts));
    }

    [Fact]
    public async Task A_framework_switched_off_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        FrameworkRegistry.Disable(fx.Data, "ue4ss");
        Assert.Equal(["[Palworld: [UE4SS is switched off, so 626 left its files as they are.]]"], await Notes(fx, ts));
    }

    [Fact]
    public async Task A_keyed_file_replaced_whole_reads_the_table()
    {
        var fx = Palworld();
        var ts = await CapturePatchDay(fx);
        Put(Path.Combine(fx.Data, "classification.json"), "[1,2,3]");
        Assert.Equal(["[Palworld: [classification.json couldn't be merged with the snapshot's copy, so 626 replaced it whole. "
            + "Anything added to it since the snapshot is only in the copy saved before this restore.]]"], await Notes(fx, ts));
    }

    // ---- an overlay that refuses partway ----

    [Fact]
    public async Task An_overlay_refusal_reads_wrapped_for_the_person_and_wholly_english_in_the_log()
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

        // The same failure as the log sees it: a restore that wraps it keeps the English, key and all.
        var (table, culture) = Pseudo();
        try
        {
            var plan = Assert.ThrowsAny<InvalidOperationException>(() => RestorePointEngine.PlanOverlay(
                RestorePointManifestStore.Read(rp)!.Games[0], Path.Combine(rp, "games", "palworld"), Scanner.GameContext(fx.Game)));
            Assert.Equal("[Restore refused: framework file \"../evil.dll\" escapes the install root.]", plan.Message);
            var wrapped = new IOException("the restore failed", plan);
            var log = CoreTextLog.Describe(wrapped);
            Assert.Contains("Restore refused: framework file \"../evil.dll\" escapes the install root. [Overlay_FileEscapesInstallRoot]", log);
            Assert.DoesNotContain("[Restore refused", log);
        }
        finally { culture.Dispose(); table.Dispose(); }
    }

    [Fact]
    public async Task A_held_name_windows_cannot_copy_still_reads_the_table()
    {
        if (!OperatingSystem.IsWindows()) return;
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

        var r = await Under(() => Make(new Provider([g])).SafeClearAsync(Vanilla, Ts, default));

        var w = Assert.Single(r.Warnings);
        // The copy fails in the system's own words before the uncopyable-name gate sees the file: the sentence around
        // it is the table's (Task 2), the gate's own row is pinned at the table below.
        Assert.StartsWith("[[Dot Game: ", w);
        Assert.Contains("readme", w);
    }
}
