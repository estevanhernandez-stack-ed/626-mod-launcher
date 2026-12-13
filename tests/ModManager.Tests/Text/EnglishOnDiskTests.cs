using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModManager.Core;
using ModManager.Core.Agent;
using ModManager.Core.Persistence;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;
using ModManager.Mcp;
using ModManager.Mcp.Tools;

namespace ModManager.Tests.Text;

/// <summary>L2 PR 2a, Task 8: whatever Core or the agent tool writes to disk is English, however the refusal was read.
/// Every test runs under de-DE with the pseudo table, so a record that took the localized message comes back wrapped
/// in brackets. Storing kind and data instead of English is PR 3.</summary>
[Collection("McpDataRoot")]
public class EnglishOnDiskTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-english-disk-");
    private readonly string _savedDataRoot = McpConfig.DataRoot;
    private readonly IDisposable _table = CoreText.UseTable(new PseudoTable());
    private readonly UiCultureScope _culture = new("de-DE");

    public EnglishOnDiskTests() => McpConfig.DataRoot = Path.Combine(_root, "appdata");

    public void Dispose()
    {
        _culture.Dispose();
        _table.Dispose();
        McpConfig.DataRoot = _savedDataRoot;
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private static JsonElement Json(object result) => JsonSerializer.SerializeToElement(result);

    private static void AssertEnglishOnDisk(string expectedContains, string recorded)
    {
        Assert.Contains(expectedContains, recorded);
        Assert.DoesNotContain("[", recorded);
    }

    private void Put(string abs, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
        File.WriteAllText(abs, content);
    }

    // ---------- the manifest ----------

    [Fact]
    public void A_remainder_file_that_could_not_be_moved_is_recorded_in_English()
    {
        var root = Path.Combine(_root, "mc");
        Put(Path.Combine(root, "mods", "a.txt"), "A");
        var g = new GameEntry
        {
            Id = "mc", GameName = "MC", Engine = "minecraft", GameRoot = root, DataDir = Path.Combine(_root, "data-mc"),
            FileExtensions = new[] { "jar" }, ModLocations = new[] { new ModLocation("mods", "Mods", "mods") },
        };
        Directory.CreateDirectory(g.DataDir!);
        var c = Scanner.GameContext(g);
        var plan = RestorePointEngine.PlanVanillaRemainder(c, Array.Empty<ClearSkip>());
        Assert.Single(plan.Files);

        // The move fails with a keyed error after the file has gone nowhere: neither live nor archived, so it is recorded.
        RestorePointEngine.AfterRemainderMoveForTests = dest =>
        {
            File.Delete(dest);
            throw new CoreIOException("CoreText_ProbeError", ["a.txt"]);
        };
        IReadOnlyList<InPlaceNote> stayed;
        try { stayed = RestorePointEngine.SweepRemainder(c, plan.Files, Path.Combine(_root, "arch")); }
        finally { RestorePointEngine.AfterRemainderMoveForTests = null; }

        var note = Assert.Single(stayed);
        Assert.Equal("couldn't be moved (Couldn't probe a.txt.)", note.Reason);
        AssertEnglishOnDisk("Couldn't probe a.txt.", note.Reason);
    }

    [Fact]
    public void A_refused_turn_off_is_recorded_in_English()
    {
        var skip = RestorePointEngine.TurnOffSkip("bravo", new CoreInvalidOperationException("CoreText_ProbeError", ["bravo"]));

        Assert.Equal("bravo", skip.Name);
        Assert.Equal("Couldn't probe bravo.", skip.Reason);
        // The refusal itself still reads in the person's language.
        Assert.StartsWith("[", new CoreInvalidOperationException("CoreText_ProbeError", ["bravo"]).Message);
    }

    [Fact]
    public void A_turn_off_refused_with_a_plain_message_keeps_that_message()
        => Assert.Equal("plain", RestorePointEngine.TurnOffSkip("x", new IOException("plain")).Reason);

    // ---------- the error log ----------

    [Fact]
    public void A_refusal_the_run_rethrows_keeps_its_key_and_logs_English()
    {
        var g = new GameEntry
        {
            Id = "di", GameName = "DI", Engine = "fromsoft", GameRoot = Path.Combine(_root, "di"), DataDir = Path.Combine(_root, "data-di"),
        };
        Directory.CreateDirectory(g.GameRoot);
        var ctx = Scanner.GameContext(g);
        var row = new Mod { Name = "Loose Thing", Location = "mods", Enabled = true, Files = new List<string>() };

        var e = Assert.ThrowsAny<InvalidOperationException>(() => ModUninstall.RunAll(ctx, new[] { row }));

        var keyed = Assert.IsAssignableFrom<ICoreText>(e);
        Assert.Equal("ModUninstall_LooseFiles", keyed.TextKey);
        Assert.StartsWith("[", e.Message);
        Assert.StartsWith("\"Loose Thing\" is loose files in the game folder", CoreTextLog.English(e));
        Assert.DoesNotContain("[\"Loose", CoreTextLog.Describe(e));
        Assert.Contains("[ModUninstall_LooseFiles]", CoreTextLog.Describe(e));
    }

    [Fact]
    public void An_uninstall_refusal_carries_its_English()
    {
        var why = ModUninstall.Refusal(ListingMechanism.ModEngine2,
            new Mod { Name = "Vortex Thing", Location = "mods", ReadOnly = true, Files = new List<string>() })!;

        Assert.StartsWith("[", why.Message);
        Assert.Equal("\"Vortex Thing\" is managed by another tool. Uninstall it there.", why.EnglishMessage);
    }

    // ---------- the agent audit ----------

    private string DirectInjectGame()
    {
        var root = Path.Combine(_root, "ELDEN RING");
        var play = Path.Combine(root, "Game");
        Directory.CreateDirectory(Path.Combine(play, "reshade-shaders"));
        File.WriteAllText(Path.Combine(play, "reshade-shaders", "shader.fx"), "fx");
        File.WriteAllText(Path.Combine(play, "ReShadePreset.ini"), "preset");
        File.WriteAllText(Path.Combine(play, "eldenring.exe"), "game");
        var g = new GameEntry { Id = "er", GameName = "ER", Engine = "fromsoft", GameRoot = root, DataDir = Path.Combine(_root, "data-er") };
        RegistryStore.Save(McpConfig.DataRoot, Registry.UpsertGame(Registry.EmptyRegistry(), g));
        return g.DataDir!;
    }

    [Fact]
    public void An_uninstall_refusal_is_audited_in_English_and_told_in_the_callers_language()
    {
        var dataDir = DirectInjectGame();

        var r = Json(GameWriteTools.UninstallMod("er", "ReShade", confirm: true));

        Assert.StartsWith("[", r.GetProperty("detail").GetString());
        var entry = Assert.Single(AgentAudit.Read(dataDir));
        AssertEnglishOnDisk("is loose files in the game folder, which 626 never deletes", entry.Detail);
    }

    [Fact]
    public async Task A_held_folder_left_behind_is_audited_in_English()
    {
        var root = Path.Combine(_root, "Cyberpunk 2077");
        Put(Path.Combine(root, "archive", "pc", "mod", "CoolMod.archive"), "MAIN");
        Put(Path.Combine(root, "r6", "scripts", "CoolMod", "main.reds"), "SCRIPTS");
        Put(Path.Combine(root, "r6", "tweaks", "CoolMod.yaml"), "TWEAK");
        var g = new GameEntry
        {
            Id = "cyberpunk-2077", GameName = "Cyberpunk 2077", Engine = "custom", GameRoot = root, DataDir = Path.Combine(_root, "data-cp"),
            ModLocations = new List<ModLocation> { new("mods", "Mods", "archive/pc/mod") },
            FileExtensions = new List<string> { "archive" },
        };
        RegistryStore.Save(McpConfig.DataRoot, Registry.UpsertGame(Registry.EmptyRegistry(), g));
        var ctx = Scanner.GameContext(g);
        await Scanner.DisableModAsync("CoolMod", ctx);
        var heldDir = Path.Combine(ctx.DataDir, "disabled-trees", "CoolMod");

        JsonElement r;
        ModUninstall.DeleteHeldForTests = _ => { };   // a delete that does nothing: the folder is left
        try { r = Json(GameWriteTools.UninstallMod("cyberpunk-2077", "CoolMod", confirm: true)); }
        finally { ModUninstall.DeleteHeldForTests = null; }

        Assert.False(r.GetProperty("ok").GetBoolean(), r.GetRawText());
        Assert.StartsWith("[", r.GetProperty("detail").GetString());
        var entry = AgentAudit.Read(g.DataDir!).Last();
        Assert.Equal("error", entry.Result);
        AssertEnglishOnDisk($"CoolMod was uninstalled, but 626 couldn't delete everything it was holding for it in {heldDir}.", entry.Detail);
    }

    [Fact]
    public async Task A_toggle_refused_over_a_game_file_is_audited_in_English()
    {
        const string reg = "regulation.bin";
        const string rowName = "Modded regulation.bin";
        const string appId = "2999991";
        var steamApps = Path.Combine(_root, "lib", "steamapps");
        var gameRoot = Path.Combine(steamApps, "common", "TEST GAME");
        var play = Path.Combine(gameRoot, "Game");
        Directory.CreateDirectory(play);
        File.WriteAllBytes(Path.Combine(play, reg), [1, 1, 2, 3, 5, 8]);
        File.WriteAllText(Path.Combine(play, "game.exe"), "game");
        File.WriteAllText(Path.Combine(steamApps, $"appmanifest_{appId}.acf"),
            $"\"AppState\"\n{{\n\t\"appid\"\t\t\"{appId}\"\n\t\"installdir\"\t\t\"TEST GAME\"\n\t\"buildid\"\t\t\"100\"\n}}\n");
        var g = new GameEntry { Id = "er-collide", GameName = "ER", Engine = "fromsoft", GameRoot = gameRoot, DataDir = Path.Combine(_root, "data"), SteamAppId = appId };
        RegistryStore.Save(McpConfig.DataRoot, Registry.UpsertGame(Registry.EmptyRegistry(), g));

        // An older turn-off left the slot empty, then the game's own file came back that 626 never kept.
        var staging = Path.Combine(_root, "drop");
        Directory.CreateDirectory(staging);
        File.WriteAllBytes(Path.Combine(staging, reg), [9, 9, 9, 9]);
        var plan = DirectInject.Plan(play, new[] { Path.Combine(staging, reg) });
        DirectInject.Execute(play, DirectInject.ReplacedRoot(play), plan, new HashSet<string>(new[] { reg }));
        ModToggle.SetDirectInjectEnabled(g, rowName, enabled: false);
        var batch = Directory.GetDirectories(DirectInject.ReplacedRoot(play)).Single();
        File.Move(Path.Combine(play, reg), Path.Combine(batch, reg));
        var heldDir = Path.Combine(DirectInjectListing.Holding(g), EnginePresets.Slugify(rowName));
        var meta = Path.Combine(heldDir, "__626mod.json");
        var node = JsonNode.Parse(File.ReadAllText(meta))!.AsObject();
        node.Remove("restored");
        File.WriteAllText(meta, node.ToJsonString());
        File.WriteAllBytes(Path.Combine(play, reg), [4, 4, 4]);

        var r = Json(await WriteTools.SetModEnabled("er-collide", rowName, enabled: true));

        Assert.Equal("error", r.GetProperty("refusal").GetString());
        Assert.StartsWith("[", r.GetProperty("detail").GetString());
        var entry = Assert.Single(AgentAudit.Read(g.DataDir!));
        AssertEnglishOnDisk($"Couldn't turn \"{rowName}\" back on: {reg} in the game folder is the game's own file", entry.Detail);
    }

    private const string World = "5391A30D5D70487C9486B8E60428ED3B";

    [Fact]
    public void A_world_already_installed_is_audited_in_English()
    {
        var profiles = Path.Combine(_root, "SaveGames");
        var prof = Path.Combine(profiles, "76561198000000000");
        Directory.CreateDirectory(Path.Combine(prof, "RocksDB", "0.10.0", "Worlds"));
        Directory.CreateDirectory(Path.Combine(prof, "RocksDB_v2"));
        var g = new GameEntry
        {
            Id = "windrose", GameName = "Test", Engine = "ue-pak", GameRoot = Path.Combine(_root, "game-windrose"),
            DataDir = Path.Combine(_root, "data-windrose"), SaveDir = profiles,
        };
        Directory.CreateDirectory(g.GameRoot);
        RegistryStore.Save(McpConfig.DataRoot, Registry.UpsertGame(RegistryStore.Load(McpConfig.DataRoot), g));
        var zip = Path.Combine(_root, "Downloads", "Island.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(zip)!);
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        using (var w = new StreamWriter(z.CreateEntry($"Worlds/{World}/level.db").Open())) w.Write("ORIGINAL");

        Assert.True(Json(SaveModTools.InstallSaveMod(g.Id, zip)).GetProperty("ok").GetBoolean());
        var r = Json(SaveModTools.InstallSaveMod(g.Id, zip));

        Assert.Equal("already_installed", r.GetProperty("refusal").GetString());
        Assert.StartsWith("[", r.GetProperty("detail").GetString());
        var entry = AgentAudit.Read(g.DataDir!).Last();
        Assert.Equal("already_installed", entry.Result);
        AssertEnglishOnDisk($"World {World} is already installed.", entry.Detail);
    }

    // ---------- the manifest, through the scanner lane (L2 PR 2b, Task 9) ----------

    private sealed class FakeNexus : INexusGate
    {
        public bool IsConnected => true;
        public void DeleteStoredKey() { }
    }

    private sealed class FakeProbe : IGameRunningProbe { public bool AnyRunning(GameEntry g) => false; }

    private sealed class OneGame(GameEntry g) : IGameProvider
    {
        public IReadOnlyList<GameEntry> Games { get; } = [g];
        public GameContext ContextFor(GameEntry x) => Scanner.GameContext(x);
        public void Reload() { }
    }

    [Fact]
    public async Task A_scanner_turn_off_that_failed_is_written_to_the_manifest_in_English()
    {
        const string ts = "20261213-120000";
        var gameRoot = Path.Combine(_root, "pakgame");
        Put(Path.Combine(gameRoot, "mods", "alpha.pak"), "ALPHA");
        var g = new GameEntry
        {
            Id = "pak", GameName = "Pak Game", Engine = "minecraft", GameRoot = gameRoot, DataDir = Path.Combine(_root, "data-pak"),
            FileExtensions = ["pak"], GroupingRule = "filename_no_ext",
            ModLocations = [new ModLocation("mods", "Mods", "mods")],
        };
        Directory.CreateDirectory(g.DataDir!);
        var dataRoot = Path.Combine(_root, "rp-data");
        var orch = new RestorePointOrchestrator(dataRoot, Path.Combine(dataRoot, "restore-points"), "0.5.0",
            new OneGame(g), new FakeNexus(), new FakeProbe());

        SafeClearResult r;
        // Held open without sharing: the scanner's move of alpha.pak fails with the operating system's own IOException.
        using (new FileStream(Path.Combine(gameRoot, "mods", "alpha.pak"), FileMode.Open, FileAccess.Read, FileShare.None))
            r = await orch.SafeClearAsync(new SafeClearOptions { DefaultEndState = "vanilla" }, ts, default);
        Assert.True(r.Ok, r.RefusedReason);

        var m = RestorePointManifestStore.Read(Path.Combine(dataRoot, "restore-points", ts))!;
        var skip = Assert.Single(Assert.Single(m.Games).TurnOffSkipped!);
        Assert.Equal("alpha", skip.Name);
        Assert.StartsWith("Couldn't disable \"alpha\" (", skip.Reason);
        Assert.DoesNotContain("[", skip.Reason);
        Assert.DoesNotContain("Couldn't disable", skip.Reason.Substring("Couldn't disable".Length));
    }

    [Fact]
    public void A_scanner_failure_wrapping_a_keyed_inner_is_written_in_English_all_the_way_down()
    {
        var inner = new CoreIOException("CoreText_ProbeError", ["a.pak"]);
        var outer = new CoreInvalidOperationException("Scanner_DisableFailed", ["alpha", CoreTextArg.MessageOf(inner)], inner);

        Assert.StartsWith("[", outer.Message);
        var skip = RestorePointEngine.TurnOffSkip("alpha", outer);

        Assert.Equal("Couldn't disable \"alpha\" (Couldn't probe a.pak.)", skip.Reason);
        Assert.DoesNotContain("[", skip.Reason);
    }
}
