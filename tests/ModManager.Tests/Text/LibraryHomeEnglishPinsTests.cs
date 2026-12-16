using System.Net;
using System.Text;
using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;
using ModManager.Core.Persistence;
using ModManager.Core.Stores;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The browse, empty state, framework offer, hint, library check and CurseForge sentences, pinned whole in
/// English before PR 8b moves any of them into the table. Tests run under the invariant culture
/// (CultureTestEnvironment), so the English table and these literals are the same. The em-dash is U+2014, copied from
/// SayWhatYouCanDo.cs. Two sentences are bugs whose bytes are pinned as they are: "None of your 1 mods" and the
/// lowercase "this framework is not installed". The second half pins what stays English under the pseudo table with
/// de-DE: ModOnlyFolders' reasons and the hint ids and guide pages.</summary>
public class LibraryHomeEnglishPinsTests : IDisposable
{
    private const string Dash = "—";   // em-dash

    private readonly string _root = TestSupport.TempDir("mmb-lhpins-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    // ---------- ModBrowseRules ----------

    [Fact]
    public void ModBrowse_the_two_labels_whole()
    {
        Assert.Equal("Find mods (in-app)", ModBrowseRules.InAppLabel);
        Assert.Equal("Find mods in browser", ModBrowseRules.BrowserLabel);
    }

    [Fact]
    public void ModBrowse_no_nexus_page_hides_the_control_and_says_nothing()
    {
        var a = ModBrowseRules.For(connected: true, catalogCapable: true, hasDomain: false);
        Assert.False(a.Show);
        Assert.Equal("Find mods (in-app)", a.Label);
        Assert.Equal("", a.Detail);
    }

    [Fact]
    public void ModBrowse_not_signed_in_names_the_sign_in()
    {
        var a = ModBrowseRules.For(connected: false, catalogCapable: true, hasDomain: true);
        Assert.Equal("Find mods (in-app)", a.Label);
        Assert.Equal("Sign in to Nexus to browse this game's mods without leaving the launcher.", a.Detail);
        Assert.Equal(BrowseRemedy.ConnectNexus, a.Remedy);
    }

    [Fact]
    public void ModBrowse_no_plugin_names_settings()
    {
        var a = ModBrowseRules.For(connected: true, catalogCapable: false, hasDomain: true);
        Assert.Equal("In-app browsing needs the Nexus plugin. Install it from Settings.", a.Detail);
        Assert.Equal(BrowseRemedy.InstallPlugin, a.Remedy);
    }

    [Fact]
    public void ModBrowse_available_says_what_it_does_with_an_em_dash()
    {
        var a = ModBrowseRules.For(connected: true, catalogCapable: true, hasDomain: true);
        Assert.Equal(
            "Browse this game's Nexus mods in the launcher " + Dash + " sorted, filterable, and marked with what you already have.",
            a.Detail);
        Assert.True(a.CanBrowse);
    }

    // ---------- ModListEmptyState ----------

    private const string NoLane =
        "The launcher doesn't turn mods on or off for this game yet. It tracks the game and warns about its anti-cheat. "
        + "Mod tools for this game replace EA's anti-cheat launcher, which the launcher won't do.";

    [Fact]
    public void ModList_no_game()
        => Assert.Equal("No game registered yet. Add one with + Game.",
            ModListEmptyState.MessageFor(hasGame: false, 0, 0, null, null));

    [Fact]
    public void ModList_something_to_show_says_nothing()
        => Assert.Null(ModListEmptyState.MessageFor(hasGame: true, 5, 2, null, null));

    [Fact]
    public void ModList_no_mod_lane_whole()
    {
        Assert.Equal(NoLane, ModListEmptyState.NoModLane);
        Assert.Equal(NoLane, ModListEmptyState.MessageFor(true, 0, 0, null, null, noModLane: true));
    }

    [Fact]
    public void ModList_no_mods_yet()
        => Assert.Equal("No mods here yet. Drop a mod archive on this window, or use + Add mods.",
            ModListEmptyState.MessageFor(true, 0, 0, null, null));

    [Fact]
    public void ModList_a_search_with_a_mode()
        => Assert.Equal("No MP mods match \"zzz\". Clear the search, or switch the loadout back to All.",
            ModListEmptyState.MessageFor(true, 4, 0, "zzz", "mp"));

    [Fact]
    public void ModList_a_search_with_the_sp_mode()
        => Assert.Equal("No SP mods match \"zzz\". Clear the search, or switch the loadout back to All.",
            ModListEmptyState.MessageFor(true, 4, 0, " zzz ", "SP"));

    [Fact]
    public void ModList_a_search_alone()
        => Assert.Equal("No mods match \"zzz\".", ModListEmptyState.MessageFor(true, 4, 0, "zzz", null));

    [Fact]
    public void ModList_none_marked_with_27_mods()
        => Assert.Equal("None of your 27 mods are marked MP. Switch the loadout back to All to see them.",
            ModListEmptyState.MessageFor(true, 27, 0, null, "mp"));

    // One mod reads in the singular (L6 Task 5): "1 mod is", "see it".
    [Fact]
    public void ModList_none_marked_with_1_mod_reads_in_the_singular()
        => Assert.Equal("None of your 1 mod is marked MP. Switch the loadout back to All to see it.",
            ModListEmptyState.MessageFor(true, 1, 0, null, "mp"));

    [Fact]
    public void ModList_none_marked_for_sp()
        => Assert.Equal("None of your 3 mods are marked SP. Switch the loadout back to All to see them.",
            ModListEmptyState.MessageFor(true, 3, 0, "", "sp"));

    [Fact]
    public void ModList_nothing_to_show_here()
        => Assert.Equal("Nothing to show here.", ModListEmptyState.MessageFor(true, 3, 0, null, "all"));

    // ---------- ModToggle on a game with no mod lane (NoModLaneTests fixture) ----------

    private GameEntry Frostbite()
    {
        var root = Path.Combine(_root, "Madden NFL 27");
        Directory.CreateDirectory(root);
        var e = EnginePresets.BuildGameEntry(new GameInput { Id = "madden-nfl-27", Name = "Madden NFL 27", Engine = "frostbite", GameRoot = root }, null);
        e.DataDir = Path.Combine(_root, "data");
        return e;
    }

    [Fact]
    public async Task ModToggle_on_a_game_with_no_lane_throws_the_sentence_whole()
    {
        var ctx = Scanner.GameContext(Frostbite());
        var e = await Assert.ThrowsAnyAsync<InvalidOperationException>(() =>
            ModToggle.SetEnabledAsync(ctx, new Mod { Name = "anything", Location = "mods" }, false));
        Assert.Equal(NoLane, e.Message);
        Assert.Equal(NoLane, CoreTextLog.English(e));
    }

    // ---------- FrameworkOfferRules ----------

    [Fact]
    public void FrameworkOffer_hard_named_with_a_url()
    {
        var o = FrameworkOfferRules.For("UE4SS", "https://example.com/ue4ss", soft: false);
        Assert.Equal("UE4SS is not installed", o.Title);
        Assert.Equal("Mods that need UE4SS will not load until it is installed.", o.Consequence);
        Assert.True(o.CanInstallHere);
        Assert.Equal("I already have the file", o.InstallLabel);
        Assert.Equal("Get it", o.GetLabel);
    }

    [Fact]
    public void FrameworkOffer_soft_named_with_a_url()
    {
        var o = FrameworkOfferRules.For("UE4SS", "https://example.com/ue4ss", soft: true);
        Assert.Equal("UE4SS is not installed", o.Title);
        Assert.Equal("This mod may need UE4SS. If it does, it will not load until UE4SS is installed.", o.Consequence);
        Assert.Equal("I already have the file", o.InstallLabel);
        Assert.Equal("Get it", o.GetLabel);
    }

    [Fact]
    public void FrameworkOffer_named_without_a_url_has_no_get_label()
    {
        Assert.Null(FrameworkOfferRules.For("UE4SS", null, soft: false).GetLabel);
        Assert.Null(FrameworkOfferRules.For("UE4SS", "not a url", soft: true).GetLabel);
    }

    // Bug kept on purpose: the nameless title starts in lowercase.
    [Fact]
    public void FrameworkOffer_hard_nameless_keeps_its_lowercase_title()
    {
        var o = FrameworkOfferRules.For("  ", "https://example.com/x", soft: false);
        Assert.Equal("this framework is not installed", o.Title);
        Assert.Equal("Mods that need this framework will not load until it is installed.", o.Consequence);
        Assert.Equal("I already have the file", o.InstallLabel);
        Assert.Equal("Get it", o.GetLabel);
    }

    [Fact]
    public void FrameworkOffer_soft_nameless_without_a_url()
    {
        var o = FrameworkOfferRules.For("", null, soft: true);
        Assert.Equal("this framework is not installed", o.Title);
        Assert.Equal("This mod may need this framework. If it does, it will not load until this framework is installed.", o.Consequence);
        Assert.Equal("I already have the file", o.InstallLabel);
        Assert.Null(o.GetLabel);
    }

    // ---------- LibraryChecker.Find ----------

    private const string Config =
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
    public void LibraryCheck_store_mismatch_problem_and_fix()
    {
        var gp = Dir("gp");
        File.WriteAllText(Path.Combine(gp, "SkyrimSE.exe"), "exe");
        File.WriteAllText(Path.Combine(gp, "MicrosoftGame.config"), Config);
        var game = new GameEntry
        {
            Id = "skyrim-se", GameName = "Skyrim Special Edition", Engine = "bethesda", GameRoot = gp,
            SteamAppId = "489830", LaunchUrl = "steam://rungameid/489830",
            LaunchTargets = new[] { new LaunchTarget("Play", "steam", "steam://rungameid/489830") { IsDefault = true } },
        };

        var f = Only(Reg(game));

        Assert.Equal(LibraryFindingKinds.StoreMismatch, f.Kind);
        Assert.Equal("Skyrim Special Edition is a Game Pass copy, but 626 has it down as a Steam game.", f.Problem);
        Assert.Equal("Launch it through the Xbox app and drop the Steam id.", f.Fix);
    }

    [Fact]
    public void LibraryCheck_relink_problem_and_fix()
    {
        var game = new GameEntry
        {
            Id = "skyrim-se", GameName = "Skyrim Special Edition", Engine = "bethesda", GameRoot = Dir("plain"),
            SteamAppId = "489830", ManifestId = "old-skyrim",
        };
        var manifest = new[] { new GameManifestEntry { Id = "skyrim-se", Name = "SKYRIM-SE", Stores = new StoreIds { SteamAppId = "489830" } } };

        // A hand-built entry has no saved launch targets, so launch-stale fires too; this test is about the relink.
        var f = Assert.Single(LibraryChecker.Find(Reg(game), manifest, Array.Empty<InstalledGame>()),
            x => x.Kind == LibraryFindingKinds.ManifestRelink);

        Assert.Equal(LibraryFindingKinds.ManifestRelink, f.Kind);
        Assert.Equal("Skyrim Special Edition points at a game definition (old-skyrim) that no longer exists.", f.Problem);
        Assert.Equal("Link it to SKYRIM-SE, the definition that claims its store id.", f.Fix);
    }

    [Fact]
    public void LibraryCheck_launch_stale_problem_and_fix()
    {
        var root = Dir("stale");
        var stored = GameRegistration.Redetected(new GameEntry { Id = "elden-ring", GameName = "ELDEN RING", Engine = "custom", GameRoot = root });
        File.WriteAllText(Path.Combine(Dir("stale", "ModEngine"), ModEngine2.LauncherExe), "exe");

        var f = Only(Reg(stored));

        Assert.Equal(LibraryFindingKinds.LaunchStale, f.Kind);
        Assert.Equal("626 found a different way to launch ELDEN RING than the one it has saved.", f.Problem);
        Assert.Equal("Use what's on disk now, the same as Re-scan.", f.Fix);
    }

    // A moved game: the old folder is gone, the store lists the game elsewhere. dataFiles files sit in the launcher
    // data folder, blocked puts a file in the folder the data would move to.
    private (LibraryFinding, string oldRoot, string newRoot) Moved(string name, string steamId, int dataFiles, bool blocked = false)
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
        var f = Only(Reg(stored), null, new InstalledGame("steam", steamId, name, newRoot));
        return (f, oldRoot, newRoot);
    }

    [Fact]
    public void LibraryCheck_moved_without_an_s_no_data_files()
    {
        var (f, oldRoot, newRoot) = Moved("ELDEN RING", "1245620", 0);
        Assert.Equal(LibraryFindingKinds.Moved, f.Kind);
        Assert.Equal($"ELDEN RING's folder is gone from {oldRoot}, but it is installed at {newRoot}.", f.Problem);
        Assert.Equal($"Point it at {newRoot}.", f.Fix);
    }

    [Fact]
    public void LibraryCheck_moved_without_an_s_one_data_file()
    {
        var (f, oldRoot, newRoot) = Moved("ELDEN RING", "1245620", 1);
        Assert.Equal($"ELDEN RING's folder is gone from {oldRoot}, but it is installed at {newRoot}.", f.Problem);
        Assert.Equal($"Point it at {newRoot}. Its launcher data (1 file) moves with it.", f.Fix);
    }

    [Fact]
    public void LibraryCheck_moved_without_an_s_two_data_files()
    {
        var (f, oldRoot, newRoot) = Moved("ELDEN RING", "1245620", 2);
        Assert.Equal($"ELDEN RING's folder is gone from {oldRoot}, but it is installed at {newRoot}.", f.Problem);
        Assert.Equal($"Point it at {newRoot}. Its launcher data (2 files) moves with it.", f.Fix);
    }

    [Fact]
    public void LibraryCheck_moved_with_an_s_no_data_files()
    {
        var (f, oldRoot, newRoot) = Moved("Monster Hunter Wilds", "2246340", 0);
        Assert.Equal($"Monster Hunter Wilds's folder is gone from {oldRoot}, but it is installed at {newRoot}.", f.Problem);
        Assert.Equal($"Point it at {newRoot}.", f.Fix);
    }

    [Fact]
    public void LibraryCheck_moved_with_an_s_one_data_file()
    {
        var (f, oldRoot, newRoot) = Moved("Monster Hunter Wilds", "2246340", 1);
        Assert.Equal($"Monster Hunter Wilds's folder is gone from {oldRoot}, but it is installed at {newRoot}.", f.Problem);
        Assert.Equal($"Point it at {newRoot}. Its launcher data (1 file) moves with it.", f.Fix);
    }

    [Fact]
    public void LibraryCheck_moved_with_an_s_two_data_files()
    {
        var (f, oldRoot, newRoot) = Moved("Monster Hunter Wilds", "2246340", 2);
        Assert.Equal($"Monster Hunter Wilds's folder is gone from {oldRoot}, but it is installed at {newRoot}.", f.Problem);
        Assert.Equal($"Point it at {newRoot}. Its launcher data (2 files) moves with it.", f.Fix);
    }

    private const string Blocker =
        "There is already launcher data in that location. Move or remove it first " + Dash
        + " merging two data folders would leave no way to tell the two games' files apart.";

    [Fact]
    public void LibraryCheck_moved_blocked_without_an_s_has_no_fix()
    {
        var (f, oldRoot, newRoot) = Moved("ELDEN RING", "1245620", 1, blocked: true);
        Assert.Equal(
            $"ELDEN RING's folder is gone from {oldRoot}, but it is installed at {newRoot}. 626 can't point it there yet: {Blocker}",
            f.Problem);
        Assert.Null(f.Fix);
    }

    [Fact]
    public void LibraryCheck_moved_blocked_with_an_s_has_no_fix()
    {
        var (f, oldRoot, newRoot) = Moved("Monster Hunter Wilds", "2246340", 1, blocked: true);
        Assert.Equal(
            $"Monster Hunter Wilds's folder is gone from {oldRoot}, but it is installed at {newRoot}. 626 can't point it there yet: {Blocker}",
            f.Problem);
        Assert.Null(f.Fix);
    }

    private LibraryFinding Missing(string name, string steamId)
    {
        var root = Path.Combine(Dir("gone-" + steamId), name);   // the parent exists, the game folder does not
        var game = new GameEntry { Id = "g" + steamId, GameName = name, Engine = "custom", GameRoot = root, SteamAppId = steamId };
        var f = Only(Reg(game));
        Assert.Equal(LibraryFindingKinds.Missing, f.Kind);
        Assert.Null(f.Fix);
        return f;
    }

    [Fact]
    public void LibraryCheck_missing_without_an_s()
    {
        var f = Missing("Hades II", "1145350");
        Assert.Equal($"626 can't find Hades II's folder at {Path.Combine(_root, "gone-1145350", "Hades II")}.", f.Problem);
    }

    [Fact]
    public void LibraryCheck_missing_with_an_s()
    {
        var f = Missing("Monster Hunter Wilds", "2246340");
        Assert.Equal($"626 can't find Monster Hunter Wilds's folder at {Path.Combine(_root, "gone-2246340", "Monster Hunter Wilds")}.", f.Problem);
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
    public void Undo_with_no_record_says_there_is_nothing_to_undo()
    {
        var dr = DataRoot();
        var o = LibraryCheckApply.Undo(dr, "no-such-id");
        Assert.Equal(LibraryCheckUndoStatus.NotFound, o.Status);
        Assert.Equal("626 has no record of that fix, so there is nothing to undo.", o.Message);
    }

    [Fact]
    public void Undo_of_a_move_is_refused_and_names_game_setup()
    {
        var dr = DataRoot();
        var stored = Elden(); Seed(dr, stored);
        var proposed = stored.CloneShallow();
        proposed.GameRoot = @"D:\Games\ER";
        var rec = LibraryCheckApply.RecordMoved(dr, stored, proposed, T0);

        var o = LibraryCheckApply.Undo(dr, rec.Id);

        Assert.Equal(LibraryCheckUndoStatus.Refused, o.Status);
        Assert.Equal("That fix moved the game's data on disk, so it can't be undone here. Game setup can point the game back.", o.Message);
    }

    [Fact]
    public void Undo_of_a_game_that_left_the_library()
    {
        var dr = DataRoot();
        var e = Elden(); Seed(dr, e);
        var rec = LibraryCheckApply.Apply(dr, Mismatch(e), T0)!;
        Seed(dr);   // the game is gone

        var o = LibraryCheckApply.Undo(dr, rec.Id);

        Assert.Equal(LibraryCheckUndoStatus.NotFound, o.Status);
        Assert.Equal("That game isn't in the library any more, so there is nothing to undo.", o.Message);
    }

    [Fact]
    public void Undo_after_someone_edited_the_game_is_refused()
    {
        var dr = DataRoot();
        var e = Elden(); Seed(dr, e);
        var rec = LibraryCheckApply.Apply(dr, Mismatch(e), T0)!;
        RegistryStore.Update(dr, r => r.Games[0].StoreSource = "gog");

        var o = LibraryCheckApply.Undo(dr, rec.Id);

        Assert.Equal(LibraryCheckUndoStatus.Refused, o.Status);
        Assert.Equal("Someone changed ELDEN RING after 626 fixed it, so 626 left it alone.", o.Message);
    }

    [Fact]
    public void Undo_that_works_says_the_game_is_back_the_way_it_was()
    {
        var dr = DataRoot();
        var e = Elden(); Seed(dr, e);
        var rec = LibraryCheckApply.Apply(dr, Mismatch(e), T0)!;

        var o = LibraryCheckApply.Undo(dr, rec.Id);

        Assert.Equal(LibraryCheckUndoStatus.Ok, o.Status);
        Assert.Equal("Put ELDEN RING back the way it was.", o.Message);
    }

    // ---------- CurseForgeClient ----------

    private sealed class StubHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("{}", Encoding.UTF8, "application/json") });
    }

    private static Task<HttpRequestException> Forbidden()
        => Assert.ThrowsAnyAsync<HttpRequestException>(() =>
            new CurseForgeClient(new HttpClient(new StubHandler(HttpStatusCode.Forbidden)), new CurseForgeOptions { ApiKey = "K" }).GetModAsync(1));

    [Fact]
    public async Task CurseForge_a_403_message_whole()
        => Assert.Equal("CurseForge request failed (403).", (await Forbidden()).Message);

    [Fact]
    public async Task CurseForge_a_403_through_ErrorRemedy_whole()
    {
        var e = await Forbidden();
        const string english = "CurseForge request failed (403). If it keeps happening, try again after a Refresh.";
        Assert.Equal(english, ErrorRemedy.Describe(e));
        Assert.Equal(english, ErrorRemedy.DescribeEnglish(e));
        Assert.Equal("CurseForge request failed (403).", CoreTextLog.English(e));
    }

    // ---------- FirstRunHints, English whole ----------

    [Fact]
    public void Hints_every_sentence_whole()
    {
        var none = new HashSet<string>();
        Assert.Equal("626 found these games on your PC. Press Start managing on one to manage its mods.",
            HintPicker.ForLibrary(new HintContext { ManagedGames = 0, FoundGames = 3 }, none)!.Text);
        Assert.Equal("Modding this game for online play can get your account banned. 626 asks before turning mods on here.",
            HintPicker.ForMain(Ctx(banRisk: true, asks: true), none)!.Text);
        Assert.Equal("Modding this game for online play can get your account banned. Play offline, or use Play vanilla before you go online.",
            HintPicker.ForMain(Ctx(banRisk: true, asks: false), none)!.Text);
        Assert.Equal("dinput8.dll is the mod loader. Turning it off turns every mod for this game off at once.",
            HintPicker.ForMain(Ctx(loader: "dinput8.dll"), none)!.Text);
        Assert.Equal("Turned on. Turning it off sets it aside; nothing is deleted.",
            HintPicker.ForMain(Ctx(justEnabled: true), none)!.Text);
    }

    private static HintContext Ctx(bool banRisk = false, bool asks = false, string? loader = null, bool justEnabled = false) => new()
    {
        ManagedGames = 1, HasBanRiskChip = banRisk, BanRiskAsksFirst = asks, LoaderName = loader, JustEnabled = justEnabled,
    };

    // ---------- stays English under the pseudo table and de-DE ----------

    [Fact]
    public void Hints_ids_and_guide_pages_do_not_change_under_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var none = new HashSet<string>();

        var lib = HintPicker.ForLibrary(new HintContext { ManagedGames = 0, FoundGames = 3 }, none)!;
        Assert.Equal("library-found-games", lib.Id);
        Assert.Equal("adding-a-game.md", lib.GuidePage);

        var risk = HintPicker.ForMain(Ctx(banRisk: true, asks: true), none)!;
        Assert.Equal("ban-risk", risk.Id);
        Assert.Equal("ban-risk.md", risk.GuidePage);
        var riskOffline = HintPicker.ForMain(Ctx(banRisk: true, asks: false), none)!;
        Assert.Equal("ban-risk", riskOffline.Id);
        Assert.Equal("ban-risk.md", riskOffline.GuidePage);

        var loader = HintPicker.ForMain(Ctx(loader: "dinput8.dll"), none)!;
        Assert.Equal("loader", loader.Id);
        Assert.Equal("loaders.md", loader.GuidePage);

        var first = HintPicker.ForMain(Ctx(justEnabled: true), none)!;
        Assert.Equal("first-enable", first.Id);
        Assert.Equal("turning-mods-off.md", first.GuidePage);
    }

    private GameContext ModOnlyContext(GameEntry g)
    {
        g.DataDir = Dir("modonly-data-" + g.Id);
        return Scanner.GameContext(g);
    }

    [Fact]
    public void ModOnly_reasons_stay_English_under_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        // The engine's own shape: Minecraft's mods folder.
        var mc = Dir("mc");
        Directory.CreateDirectory(Path.Combine(mc, "mods"));
        var mcCtx = ModOnlyContext(new GameEntry
        {
            Id = "mc", GameName = "MC", Engine = "minecraft", GameRoot = mc,
            ModLocations = new[] { new ModLocation("mods", "Mods", "mods") },
        });
        Assert.Equal("the minecraft mod folder", ModOnlyFolders.WhyModOnly(mcCtx, mcCtx.Locations[0]));

        // The launcher's own UE4SS mods folder, found by the location's name.
        var ue = Dir("ue");
        Directory.CreateDirectory(Path.Combine(ue, "Game", "Binaries", "Win64", "ue4ss", "Mods"));
        var ueCtx = ModOnlyContext(new GameEntry
        {
            Id = "ue", GameName = "UE", Engine = "ue-pak", GameRoot = ue,
            ModLocations = new[] { new ModLocation(ModOnlyFolders.Ue4ssAutoLocationName, "UE4SS", "Game/Binaries/Win64/ue4ss/Mods") },
        });
        Assert.Equal("the launcher's UE4SS mods folder", ModOnlyFolders.WhyModOnly(ueCtx, ueCtx.Locations[0]));

        // A flag in the game's definition (SafeClearAllowlistTests.Cyberpunks_mod_folder_is_mod_only_because_its_definition_says_so).
        var cp = Dir("cp");
        Directory.CreateDirectory(Path.Combine(cp, "archive", "pc", "mod"));
        var cpCtx = ModOnlyContext(new GameEntry
        {
            Id = "cyberpunk-2077", GameName = "Cyberpunk 2077", Engine = "custom", SteamAppId = "1091500", GameRoot = cp,
            FileExtensions = new[] { "archive" },
            ModLocations = new[] { new ModLocation("mods", "Mods", "archive/pc/mod") },
        });
        Assert.Equal("marked mod-only by the game's definition", ModOnlyFolders.WhyModOnly(cpCtx, cpCtx.Locations[0]));
    }

    [Fact]
    public void ModOnly_flag_problems_stay_English_under_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal("it names no modPath", ModOnlyFolders.ModOnlyFlagProblem(null));
        Assert.Equal("its modPath is the game root", ModOnlyFolders.ModOnlyFlagProblem("."));
        Assert.Equal("its modPath 'Data' is a folder where games keep their own content", ModOnlyFolders.ModOnlyFlagProblem("Data"));
        Assert.Equal("its modPath 'Game/Content/Paks' is a Content/Paks folder, where the base paks live",
            ModOnlyFolders.ModOnlyFlagProblem("Game/Content/Paks"));
        Assert.Null(ModOnlyFolders.ModOnlyFlagProblem("archive/pc/mod"));
    }
}
