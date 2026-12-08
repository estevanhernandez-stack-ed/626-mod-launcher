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
        // True on every lane: a folder mod moves to holding, a Mod Engine 2 mod is switched off in its config.
        Assert.Equal("Turned on. Turning it off sets it aside; nothing is deleted.", h!.Text);
        Assert.Equal("turning-mods-off.md", h.GuidePage);
    }

    [Fact]
    public void Ban_risk_hint_promises_the_ask_only_where_626_asks()
    {
        // High risk: the enable gate asks before the first turn-on, so the hint may say so.
        var high = HintPicker.ForMain(MainCtx(banRisk: true) with { BanRiskAsksFirst = true }, None);
        Assert.Equal("Modding this game for online play can get your account banned. 626 asks before turning mods on here.", high!.Text);
        Assert.Equal("ban-risk.md", high.GuidePage);

        // Medium risk shows the same chip but nothing asks (GameBanRisk.ShouldGateEnable is High-only), so a
        // promised ask would be a lie in the one sentence that can cost someone an account. Never "anti-cheat"
        // either: the manifest knows the risk, not the mechanism (Palworld has none).
        var medium = HintPicker.ForMain(MainCtx(banRisk: true), None);
        Assert.Equal("Modding this game for online play can get your account banned. Play offline, or use Play vanilla before you go online.", medium!.Text);
        Assert.DoesNotContain("asks", medium.Text);
        Assert.DoesNotContain("anti-cheat", medium.Text + high.Text);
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
