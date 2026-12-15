using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;
using ModManager.Core.Persistence;
using ModManager.Core.Stores;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every sentence the browse door, the empty list, the framework offer, the hints
/// and the library check say comes back wrapped: proof it reads CoreStrings, not a literal. Data the caller passes in
/// (a game name, "MP") is not wrapped on its own, only the sentence around it. PR 8b adds a section per task.</summary>
public class LibraryHomeReadsTheTableTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-lhtable-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    // ---------- ModBrowseRules ----------

    [Fact]
    public void ModBrowse_every_branch_and_both_labels_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal("[Find mods (in-app)]", ModBrowseRules.InAppLabel);
        Assert.Equal("[Find mods in browser]", ModBrowseRules.BrowserLabel);

        var none = ModBrowseRules.For(connected: true, catalogCapable: true, hasDomain: false);
        Assert.Equal("[Find mods (in-app)]", none.Label);
        Assert.Equal("", none.Detail);

        var signIn = ModBrowseRules.For(connected: false, catalogCapable: true, hasDomain: true);
        Assert.Equal("[Find mods (in-app)]", signIn.Label);
        Assert.Equal("[Sign in to Nexus to browse this game's mods without leaving the launcher.]", signIn.Detail);

        var plugin = ModBrowseRules.For(connected: true, catalogCapable: false, hasDomain: true);
        Assert.Equal("[In-app browsing needs the Nexus plugin. Install it from Settings.]", plugin.Detail);

        var ok = ModBrowseRules.For(connected: true, catalogCapable: true, hasDomain: true);
        Assert.Equal("[Browse this game's Nexus mods in the launcher — sorted, filterable, and marked with what you already have.]",
            ok.Detail);
    }

    // ---------- ModListEmptyState ----------

    [Fact]
    public void ModList_every_branch_reads_the_table_and_the_mode_stays_unbracketed()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal("[The launcher doesn't turn mods on or off for this game yet. It tracks the game and warns about its anti-cheat. "
            + "Mod tools for this game replace EA's anti-cheat launcher, which the launcher won't do.]", ModListEmptyState.NoModLane);
        Assert.Equal(ModListEmptyState.NoModLane, ModListEmptyState.MessageFor(true, 0, 0, null, null, noModLane: true));

        Assert.Equal("[No game registered yet. Add one with + Game.]", ModListEmptyState.MessageFor(false, 0, 0, null, null));
        Assert.Equal("[No mods here yet. Drop a mod archive on this window, or use + Add mods.]",
            ModListEmptyState.MessageFor(true, 0, 0, null, null));
        Assert.Equal("[No MP mods match \"zzz\". Clear the search, or switch the loadout back to All.]",
            ModListEmptyState.MessageFor(true, 4, 0, "zzz", "mp"));
        Assert.Equal("[No mods match \"zzz\".]", ModListEmptyState.MessageFor(true, 4, 0, "zzz", null));
        Assert.Equal("[None of your 27 mods are marked SP. Switch the loadout back to All to see them.]",
            ModListEmptyState.MessageFor(true, 27, 0, null, "sp"));
        Assert.Equal("[None of your 1 mod is marked MP. Switch the loadout back to All to see it.]",
            ModListEmptyState.MessageFor(true, 1, 0, null, "mp"));
        Assert.Equal("[Nothing to show here.]", ModListEmptyState.MessageFor(true, 3, 0, null, "all"));
    }

    [Fact]
    public async Task A_toggle_on_a_game_with_no_mod_lane_throws_a_keyed_sentence()
    {
        var root = Path.Combine(_root, "Madden NFL 27");
        Directory.CreateDirectory(root);
        var entry = EnginePresets.BuildGameEntry(new GameInput { Id = "madden-nfl-27", Name = "Madden NFL 27", Engine = "frostbite", GameRoot = root }, null);
        entry.DataDir = Path.Combine(_root, "data");
        var ctx = Scanner.GameContext(entry);

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var e = await Assert.ThrowsAnyAsync<InvalidOperationException>(() =>
            ModToggle.SetEnabledAsync(ctx, new Mod { Name = "anything", Location = "mods" }, false));

        Assert.StartsWith("[The launcher doesn't turn mods on or off", e.Message);
        Assert.EndsWith("which the launcher won't do.]", e.Message);
        Assert.StartsWith("The launcher doesn't turn mods on or off", CoreTextLog.English(e));
        Assert.Equal("ModList_NoModLane", Assert.IsAssignableFrom<ICoreText>(e).TextKey);
    }

    // ---------- FrameworkOfferRules ----------

    [Fact]
    public void FrameworkOffer_named_branches_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var hard = FrameworkOfferRules.For("UE4SS", "https://example.com/x", soft: false);
        Assert.Equal("[UE4SS is not installed]", hard.Title);
        Assert.Equal("[Mods that need UE4SS will not load until it is installed.]", hard.Consequence);
        Assert.Equal("[I already have the file]", hard.InstallLabel);
        Assert.Equal("[Get it]", hard.GetLabel);

        var soft = FrameworkOfferRules.For("UE4SS", null, soft: true);
        Assert.Equal("[This mod may need UE4SS. If it does, it will not load until UE4SS is installed.]", soft.Consequence);
        Assert.Null(soft.GetLabel);
    }

    [Fact]
    public void FrameworkOffer_nameless_branches_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var hard = FrameworkOfferRules.For("  ", null, soft: false);
        Assert.Equal("[this framework is not installed]", hard.Title);
        Assert.Equal("[Mods that need this framework will not load until it is installed.]", hard.Consequence);

        var soft = FrameworkOfferRules.For("", null, soft: true);
        Assert.Equal("[this framework is not installed]", soft.Title);
        Assert.Equal("[This mod may need this framework. If it does, it will not load until this framework is installed.]", soft.Consequence);
    }

    // ---------- hints ----------

    private static HintContext HintCtx(bool banRisk = false, bool asks = false, string? loader = null, bool justEnabled = false) => new()
    {
        ManagedGames = 1, HasBanRiskChip = banRisk, BanRiskAsksFirst = asks, LoaderName = loader, JustEnabled = justEnabled,
    };

    [Fact]
    public void Hints_every_sentence_reads_the_table_and_ids_and_pages_stay_put()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var none = new HashSet<string>();

        var lib = HintPicker.ForLibrary(new HintContext { ManagedGames = 0, FoundGames = 3 }, none)!;
        Assert.Equal("[626 found these games on your PC. Press Start managing on one to manage its mods.]", lib.Text);
        Assert.Equal(("library-found-games", "adding-a-game.md"), (lib.Id, lib.GuidePage));

        var asks = HintPicker.ForMain(HintCtx(banRisk: true, asks: true), none)!;
        Assert.Equal("[Modding this game for online play can get your account banned. 626 asks before turning mods on here.]", asks.Text);
        Assert.Equal(("ban-risk", "ban-risk.md"), (asks.Id, asks.GuidePage));

        var offline = HintPicker.ForMain(HintCtx(banRisk: true, asks: false), none)!;
        Assert.Equal("[Modding this game for online play can get your account banned. Play offline, or use Play vanilla before you go online.]", offline.Text);
        Assert.Equal(("ban-risk", "ban-risk.md"), (offline.Id, offline.GuidePage));

        var loader = HintPicker.ForMain(HintCtx(loader: "dinput8.dll"), none)!;
        Assert.Equal("[dinput8.dll is the mod loader. Turning it off turns every mod for this game off at once.]", loader.Text);
        Assert.Equal(("loader", "loaders.md"), (loader.Id, loader.GuidePage));

        var first = HintPicker.ForMain(HintCtx(justEnabled: true), none)!;
        Assert.Equal("[Turned on. Turning it off sets it aside; nothing is deleted.]", first.Text);
        Assert.Equal(("first-enable", "turning-mods-off.md"), (first.Id, first.GuidePage));
    }

    // ---------- CurseForge ----------

    [Fact]
    public async Task CurseForge_a_403_reads_the_table_and_logs_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var http = new HttpClient(new StatusHandler(System.Net.HttpStatusCode.Forbidden));
        var e = await Assert.ThrowsAnyAsync<HttpRequestException>(() =>
            new CurseForgeClient(http, new CurseForgeOptions { ApiKey = "K" }).GetModAsync(1));

        Assert.Equal("[CurseForge request failed (403).]", e.Message);
        Assert.Equal("CurseForge_RequestFailed", Assert.IsAssignableFrom<ICoreText>(e).TextKey);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, e.StatusCode);
        Assert.Equal("[[CurseForge request failed (403).] [If it keeps happening, try again after a Refresh.]]", ErrorRemedy.Describe(e));
        Assert.Equal("CurseForge request failed (403). If it keeps happening, try again after a Refresh.", ErrorRemedy.DescribeEnglish(e));
        Assert.Equal("CurseForge request failed (403).", CoreTextLog.English(e));
    }

    private sealed class StatusHandler(System.Net.HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("{}") });
    }

    // ---------- the App's drag caption ----------

    [Fact]
    public void AppReadsTheNoModLaneCaptionWhenShown()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.App"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var cs = File.ReadAllText(Path.Combine(dir!.FullName, "src", "ModManager.App", "MainWindow.xaml.cs"));

        Assert.Contains("private static string NoModLaneDragCaption =>", cs);
        Assert.DoesNotContain("static readonly string NoModLaneDragCaption", cs);
    }

    // ---------- LibraryChecker ----------

    private const string MsConfig =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Game configVersion=\"1\">\n"
        + "  <Identity Name=\"BethesdaSoftworks.SkyrimSE-PC\" Publisher=\"CN=21E520D9-F467-4438-A16E-79ADDBE4ECB1\" Version=\"1.7.104.0\" />\n"
        + "  <StoreId>9P03JGQ4S1GC</StoreId>\n"
        + "  <ExecutableList>\n    <Executable Name=\"SkyrimSELauncher.exe\" Id=\"Game\" />\n  </ExecutableList>\n</Game>\n";

    private string Dir(params string[] parts)
    {
        var p = Path.Combine(new[] { _root }.Concat(parts).ToArray());
        Directory.CreateDirectory(p);
        return p;
    }

    private static GameRegistry Reg(params GameEntry[] games) => new() { Games = games.ToList() };

    private static LibraryFinding Only(GameRegistry r, IReadOnlyList<GameManifestEntry>? manifest = null, params InstalledGame[] installed)
        => Assert.Single(LibraryChecker.Find(r, manifest ?? Array.Empty<GameManifestEntry>(), installed));

    [Fact]
    public void LibraryCheck_store_mismatch_relink_and_launch_stale_read_the_table()
    {
        var gp = Dir("gp");
        File.WriteAllText(Path.Combine(gp, "SkyrimSE.exe"), "exe");
        File.WriteAllText(Path.Combine(gp, "MicrosoftGame.config"), MsConfig);
        var mismatch = new GameEntry
        {
            Id = "skyrim-se", GameName = "Skyrim Special Edition", Engine = "bethesda", GameRoot = gp,
            SteamAppId = "489830", LaunchUrl = "steam://rungameid/489830",
            LaunchTargets = new[] { new LaunchTarget("Play", "steam", "steam://rungameid/489830") { IsDefault = true } },
        };
        var relink = new GameEntry
        {
            Id = "skyrim-se", GameName = "Skyrim Special Edition", Engine = "bethesda", GameRoot = Dir("plain"),
            SteamAppId = "489830", ManifestId = "old-skyrim",
        };
        var manifest = new[] { new GameManifestEntry { Id = "skyrim-se", Name = "SKYRIM-SE", Stores = new StoreIds { SteamAppId = "489830" } } };
        var staleRoot = Dir("stale");
        var stale = GameRegistration.Redetected(new GameEntry { Id = "elden-ring", GameName = "ELDEN RING", Engine = "custom", GameRoot = staleRoot });
        File.WriteAllText(Path.Combine(Dir("stale", "ModEngine"), ModEngine2.LauncherExe), "exe");

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var a = Only(Reg(mismatch));
        Assert.Equal("[Skyrim Special Edition is a Game Pass copy, but 626 has it down as a Steam game.]", a.Problem);
        Assert.Equal("[Launch it through the Xbox app and drop the Steam id.]", a.Fix);

        var b = Assert.Single(LibraryChecker.Find(Reg(relink), manifest, Array.Empty<InstalledGame>()),
            x => x.Kind == LibraryFindingKinds.ManifestRelink);
        Assert.Equal("[Skyrim Special Edition points at a game definition (old-skyrim) that no longer exists.]", b.Problem);
        Assert.Equal("[Link it to SKYRIM-SE, the definition that claims its store id.]", b.Fix);

        var c = Only(Reg(stale));
        Assert.Equal("[626 found a different way to launch ELDEN RING than the one it has saved.]", c.Problem);
        Assert.Equal("[Use what's on disk now, the same as Re-scan.]", c.Fix);
    }

    private LibraryFinding Moved(string name, string steamId, int dataFiles, bool blocked = false)
    {
        var slug = name.Replace(' ', '-') + "-" + dataFiles + (blocked ? "b" : "");
        var oldRoot = Path.Combine(Dir("old-" + slug), name);
        var newRoot = Dir("lib-" + slug, name);
        var stored = new GameEntry { Id = slug, GameName = name, Engine = "custom", GameRoot = oldRoot, SteamAppId = steamId };
        for (var i = 0; i < dataFiles; i++)
            TestSupport.Write(Path.Combine(Scanner.DataDirForGame(stored), "disabled", $"Held{i}.dll"), "held");
        if (blocked)
        {
            var proposed = stored.CloneShallow();
            proposed.GameRoot = newRoot;
            TestSupport.Write(Path.Combine(Scanner.DataDirForGame(proposed), "occupied.txt"), "x");
        }
        return Only(Reg(stored), null, new InstalledGame("steam", steamId, name, newRoot));
    }

    [Theory]
    [InlineData("ELDEN RING", "1245620", 0, "ELDEN RING's", "")]
    [InlineData("ELDEN RING", "1245620", 1, "ELDEN RING's", "[Its launcher data (1 file) moves with it.]")]
    [InlineData("ELDEN RING", "1245620", 2, "ELDEN RING's", "[Its launcher data (2 files) moves with it.]")]
    [InlineData("Monster Hunter Wilds", "2246340", 0, "Monster Hunter Wilds's", "")]
    [InlineData("Monster Hunter Wilds", "2246340", 1, "Monster Hunter Wilds's", "[Its launcher data (1 file) moves with it.]")]
    [InlineData("Monster Hunter Wilds", "2246340", 2, "Monster Hunter Wilds's", "[Its launcher data (2 files) moves with it.]")]
    public void LibraryCheck_moved_reads_the_table_for_each_name_and_count(string name, string steamId, int files, string possessive, string dataTail)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var f = Moved(name, steamId, files);
        var slug = name.Replace(' ', '-') + "-" + files;
        var oldRoot = Path.Combine(_root, "old-" + slug, name);
        var newRoot = Path.Combine(_root, "lib-" + slug, name);
        Assert.Equal($"[{possessive} folder is gone from {oldRoot}, but it is installed at {newRoot}.]", f.Problem);
        Assert.Equal(PseudoText.Sentences($"[Point it at {newRoot}.]", dataTail), f.Fix);
    }

    [Theory]
    [InlineData("ELDEN RING", "1245620", "ELDEN RING's")]
    [InlineData("Monster Hunter Wilds", "2246340", "Monster Hunter Wilds's")]
    public void LibraryCheck_blocked_move_brackets_the_blocker_inside_the_blocked_sentence(string name, string steamId, string possessive)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var f = Moved(name, steamId, 1, blocked: true);
        var slug = name.Replace(' ', '-') + "-1b";
        var oldRoot = Path.Combine(_root, "old-" + slug, name);
        var newRoot = Path.Combine(_root, "lib-" + slug, name);
        Assert.Equal(
            PseudoText.Sentences($"[{possessive} folder is gone from {oldRoot}, but it is installed at {newRoot}.]",
                "[626 can't point it there yet: [There is already launcher data in that location. Move or remove it first "
                + "\u2014 merging two data folders would leave no way to tell the two games' files apart.]]"),
            f.Problem);
        Assert.Null(f.Fix);
    }

    [Theory]
    [InlineData("Hades II", "1145350", "Hades II's")]
    [InlineData("Monster Hunter Wilds", "2246340", "Monster Hunter Wilds's")]
    public void LibraryCheck_missing_reads_the_table_for_each_name(string name, string steamId, string possessive)
    {
        var root = Path.Combine(Dir("gone-" + steamId), name);
        var game = new GameEntry { Id = "g" + steamId, GameName = name, Engine = "custom", GameRoot = root, SteamAppId = steamId };
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var f = Only(Reg(game));

        Assert.Equal($"[626 can't find {possessive} folder at {root}.]", f.Problem);
        Assert.Null(f.Fix);
    }

    [Fact]
    public void LibraryCheck_fingerprint_is_the_same_under_the_pseudo_table()
    {
        var gp = Dir("fp-gp");
        File.WriteAllText(Path.Combine(gp, "SkyrimSE.exe"), "exe");
        File.WriteAllText(Path.Combine(gp, "MicrosoftGame.config"), MsConfig);
        GameRegistry Make() => Reg(new GameEntry
        {
            Id = "skyrim-se", GameName = "Skyrim Special Edition", Engine = "bethesda", GameRoot = gp,
            SteamAppId = "489830", LaunchUrl = "steam://rungameid/489830",
            LaunchTargets = new[] { new LaunchTarget("Play", "steam", "steam://rungameid/489830") { IsDefault = true } },
        });
        var gone = new GameEntry { Id = "gone", GameName = "Hades II", Engine = "custom", GameRoot = Path.Combine(Dir("fp-gone"), "Hades II"), SteamAppId = "1145350" };

        var plain = Only(Make());
        var plainGone = Only(Reg(gone));
        var plainProblem = plain.Problem; // a finding composes when read, so read the English before the scope
        var plainGoneProblem = plainGone.Problem;
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var pseudo = Only(Make());
        var pseudoGone = Only(Reg(gone));

        Assert.NotEqual(plainProblem, pseudo.Problem);
        Assert.Equal(plain.Fingerprint, pseudo.Fingerprint);
        Assert.Equal(plain.Kind, pseudo.Kind);
        Assert.NotEqual(plainGoneProblem, pseudoGone.Problem);
        Assert.Equal(plainGone.Fingerprint, pseudoGone.Fingerprint);
    }

    // ---------- LibraryCheckApply.Undo ----------

    private static readonly DateTime T0 = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    private static GameEntry Elden() => new()
    {
        Id = "elden-ring", GameName = "ELDEN RING", Engine = "custom", GameRoot = @"C:\Games\ER", SteamAppId = "1245620",
    };

    private static LibraryFinding Mismatch(GameEntry stored)
    {
        var p = stored.CloneShallow();
        p.SteamAppId = null;
        p.StoreSource = "ea";
        return new LibraryFinding(stored.Id, LibraryFindingKinds.StoreMismatch, FindingText.Of("LibraryCheck_StoreMismatch", "G"), FindingText.Of("LibraryCheck_StoreMismatchFix"), LibraryFindingTier.Quiet, p, "fp1");
    }

    private string DataRoot() => Dir("appdata-" + Guid.NewGuid().ToString("N"));

    private static void Seed(string dataRoot, params GameEntry[] games)
        => RegistryStore.Save(dataRoot, new GameRegistry { Games = games.ToList() });

    [Fact]
    public void LibraryCheck_every_undo_message_reads_the_table()
    {
        var dr = DataRoot();
        var e = Elden(); Seed(dr, e);
        var rec = LibraryCheckApply.Apply(dr, Mismatch(e), T0)!;
        var movedFrom = Elden();
        var moved = movedFrom.CloneShallow();
        moved.GameRoot = @"D:\Games\ER";
        var movedRec = LibraryCheckApply.RecordMoved(dr, movedFrom, moved, T0);

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal("[626 has no record of that fix, so there is nothing to undo.]", LibraryCheckApply.Undo(dr, "no-such-id").Message);
        Assert.Equal("[That fix moved the game's data on disk, so it can't be undone here. Game setup can point the game back.]",
            LibraryCheckApply.Undo(dr, movedRec.Id).Message);

        RegistryStore.Update(dr, r => r.Games[0].StoreSource = "gog");
        Assert.Equal("[Someone changed ELDEN RING after 626 fixed it, so 626 left it alone.]", LibraryCheckApply.Undo(dr, rec.Id).Message);

        RegistryStore.Update(dr, r => r.Games[0].StoreSource = "ea");
        Assert.Equal("[Put ELDEN RING back the way it was.]", LibraryCheckApply.Undo(dr, rec.Id).Message);

        var dr2 = DataRoot();
        var e2 = Elden(); Seed(dr2, e2);
        var rec2 = LibraryCheckApply.Apply(dr2, Mismatch(e2), T0)!;
        Seed(dr2);
        Assert.Equal("[That game isn't in the library any more, so there is nothing to undo.]", LibraryCheckApply.Undo(dr2, rec2.Id).Message);
    }
}
