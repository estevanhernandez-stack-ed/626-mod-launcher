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
