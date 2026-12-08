using ModManager.Core;

namespace ModManager.Tests;

public class FirstRunHintsTests
{
    private static readonly IReadOnlySet<string> None = new HashSet<string>();
    private static IReadOnlySet<string> Seen(params string[] ids) => new HashSet<string>(ids);

    private static HintContext MainCtx(bool banRisk = false, string? loader = null, bool justEnabled = false) =>
        new() { ManagedGames = 1, FoundGames = 0, HasBanRiskChip = banRisk, LoaderName = loader, JustEnabled = justEnabled };

    [Fact]
    public void Library_hint_shows_on_a_machine_with_found_games_and_nothing_managed()
    {
        var h = HintPicker.ForLibrary(new HintContext { ManagedGames = 0, FoundGames = 3 }, None);
        Assert.Equal(HintIds.LibraryFoundGames, h?.Id);
        Assert.Equal("626 found these games on your PC. Press Start managing on one to manage its mods.", h!.Text);
        Assert.Equal("adding-a-game.md", h.GuidePage);
    }

    [Fact]
    public void Library_hint_clears_itself_once_a_game_is_managed()
        => Assert.Null(HintPicker.ForLibrary(new HintContext { ManagedGames = 1, FoundGames = 3 }, None));

    [Fact]
    public void Library_hint_never_shows_with_nothing_found()
        => Assert.Null(HintPicker.ForLibrary(new HintContext { ManagedGames = 0, FoundGames = 0 }, None));

    [Fact]
    public void Library_hint_stays_gone_once_seen()
        => Assert.Null(HintPicker.ForLibrary(new HintContext { ManagedGames = 0, FoundGames = 3 }, Seen(HintIds.LibraryFoundGames)));

    [Fact]
    public void Ban_risk_leads_when_every_main_hint_applies()
        => Assert.Equal(HintIds.BanRisk, HintPicker.ForMain(MainCtx(true, "dinput8.dll", true), None)?.Id);

    [Fact]
    public void Dismissing_the_lead_hint_reveals_the_next_one_only()
    {
        var ctx = MainCtx(true, "dinput8.dll", true);
        Assert.Equal(HintIds.Loader, HintPicker.ForMain(ctx, Seen(HintIds.BanRisk))?.Id);
        Assert.Equal(HintIds.FirstEnable, HintPicker.ForMain(ctx, Seen(HintIds.BanRisk, HintIds.Loader))?.Id);
        Assert.Null(HintPicker.ForMain(ctx, Seen(HintIds.BanRisk, HintIds.Loader, HintIds.FirstEnable)));
    }

    [Fact]
    public void Loader_hint_names_the_loader()
    {
        var h = HintPicker.ForMain(MainCtx(loader: "dinput8.dll"), None);
        Assert.Equal("dinput8.dll is the mod loader. Turning it off turns every mod for this game off at once.", h!.Text);
        Assert.Equal("loaders.md", h.GuidePage);
    }

    [Fact]
    public void First_enable_hint_says_nothing_is_deleted()
    {
        var h = HintPicker.ForMain(MainCtx(justEnabled: true), None);
        Assert.Equal("Turned on. Turning it off moves its files to a holding folder; nothing is deleted.", h!.Text);
        Assert.Equal("turning-mods-off.md", h.GuidePage);
    }

    [Fact]
    public void Ban_risk_hint_says_626_asks_first()
    {
        var h = HintPicker.ForMain(MainCtx(banRisk: true), None);
        Assert.Equal("This game has anti-cheat. 626 asks before turning mods on here, and never decides for you.", h!.Text);
        Assert.Equal("ban-risk.md", h.GuidePage);
    }

    [Fact]
    public void No_main_hint_when_nothing_applies()
        => Assert.Null(HintPicker.ForMain(MainCtx(), None));

    [Fact]
    public void Guide_links_build_from_one_base()
    {
        Assert.Equal("https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/docs/guide/ban-risk.md",
            GuideLinks.For("ban-risk.md"));
        Assert.Equal("https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/GETTING-STARTED.md", GuideLinks.Index);
        Assert.Equal(6, GuideLinks.Pages.Count);
    }
}
