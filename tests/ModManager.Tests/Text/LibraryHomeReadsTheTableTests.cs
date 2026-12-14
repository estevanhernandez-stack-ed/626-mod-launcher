using ModManager.Core;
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
        Assert.Equal("[None of your 1 mods are marked MP. Switch the loadout back to All to see them.]",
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

        Assert.Equal("[CurseForge request failed (403)]", e.Message);
        Assert.Equal("CurseForge_RequestFailed", Assert.IsAssignableFrom<ICoreText>(e).TextKey);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, e.StatusCode);
        Assert.Equal("[CurseForge request failed (403)]. [If it keeps happening, try again after a Refresh.]", ErrorRemedy.Describe(e));
        Assert.Equal("CurseForge request failed (403). If it keeps happening, try again after a Refresh.", ErrorRemedy.DescribeEnglish(e));
        Assert.Equal("CurseForge request failed (403)", CoreTextLog.English(e));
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
}
