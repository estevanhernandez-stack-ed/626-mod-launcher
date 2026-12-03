using ModManager.Core;

namespace ModManager.Tests;

/// <summary>
/// "What broke", second slice: after a modded launch where a loader did not run, offer to go back to the last setup
/// where every loader ran. The plan is a list of ordinary toggles (the loadout path), so it is reversible the same way
/// a row is: turning something off moves it to holding, nothing is deleted.
/// </summary>
public class KnownGoodGoBackTests
{
    private static readonly DateTime Stamped = new(2026, 11, 8, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Exe = new(2026, 11, 4, 20, 0, 0, DateTimeKind.Utc);

    private static Mod M(string name, bool on, string location = "mods", bool isBase = false,
        bool isLoader = false, bool readOnly = false)
        => new() { Name = name, Enabled = on, Location = location, IsBase = isBase, IsLoader = isLoader, ReadOnly = readOnly };

    private static KnownGoodSetup Good(params Mod[] mods) => KnownGood.Snapshot(mods, Exe, Stamped);

    [Fact]
    public void Going_back_turns_off_what_was_turned_on_and_on_what_was_turned_off_disables_first()
    {
        var then = Good(M("Keep", true), M("Off Now", true), M("Was Off", false));
        var now = new[] { M("Keep", true), M("Off Now", false), M("Was Off", true), M("Brand New", true) };

        var plan = KnownGood.BackPlan(then, now);

        Assert.Equal(new[] { ("Brand New", false), ("Was Off", false), ("Off Now", true) },
            plan.Select(p => (p.Mod.Name, p.Enable)).ToArray());
    }

    [Fact]
    public void Nothing_changed_is_an_empty_plan()
        => Assert.Empty(KnownGood.BackPlan(Good(M("A", true), M("B", false)), new[] { M("A", true), M("B", false) }));

    [Fact]
    public void A_mod_is_matched_by_location_and_name_not_name_alone()
    {
        // "Same" in another folder is another mod: it was never on, so going back turns it off and leaves the original.
        var then = Good(M("Same", true, location: "mods"));
        var now = new[] { M("Same", true, location: "mods"), M("Same", true, location: "LogicMods") };

        var step = Assert.Single(KnownGood.BackPlan(then, now));
        Assert.Equal("LogicMods", step.Mod.Location);
        Assert.False(step.Enable);
    }

    [Fact]
    public void Loaders_the_games_own_files_and_other_tools_mods_are_never_in_the_plan()
    {
        // The same rules a loadout follows: a loader keeps its own warning, the game's files are never turned off, a
        // folder another tool owns is not 626's to change.
        var then = Good(M("Mod", true));
        var now = new[]
        {
            M("Mod", true),
            M("dinput8.dll", true, location: ProxyLoaderRows.LocationTag),
            M("UE4SS", true, isLoader: true),
            M("regulation.bin", true, location: "direct-inject", isBase: true),
            M("Vortex Mod", true, readOnly: true),
        };

        Assert.Empty(KnownGood.BackPlan(then, now));
    }

    [Fact]
    public void A_removed_mod_cannot_come_back_this_way_and_is_not_in_the_plan()
    {
        var then = Good(M("Gone", true), M("Keep", true));
        Assert.Empty(KnownGood.BackPlan(then, new[] { M("Keep", true) }));
    }

    [Fact]
    public void No_offer_without_a_known_good_setup_or_when_going_back_changes_nothing()
    {
        Assert.Null(KnownGood.Offer(null, new[] { M("A", true) }, Exe));
        Assert.Null(KnownGood.Offer(Good(M("A", true)), new[] { M("A", true) }, Exe));
        // Only a removal: nothing to toggle, so nothing to offer.
        Assert.Null(KnownGood.Offer(Good(M("A", true), M("Gone", true)), new[] { M("A", true) }, Exe));
    }

    [Fact]
    public void The_offer_says_what_changed_and_names_the_day_it_goes_back_to()
    {
        var offer = KnownGood.Offer(Good(M("A", true)), new[] { M("A", true), M("B", true) }, Exe);

        Assert.NotNull(offer);
        Assert.Equal("A mod loader didn't run on your last launch. Since mods last loaded cleanly on Nov 8: you turned on B.",
            offer!.Detail);
        Assert.Equal("Go back to the Nov 8 setup", offer.ActionLabel);
    }

    [Fact]
    public void After_a_game_update_the_offer_says_going_back_may_not_be_enough()
    {
        var offer = KnownGood.Offer(Good(M("A", true)), new[] { M("A", true), M("B", true) }, Exe.AddDays(3));

        Assert.EndsWith("The game updated since, so going back may not be enough on its own.", offer!.Detail);
    }

    [Fact]
    public void A_removed_mod_is_named_as_not_coming_back()
    {
        var offer = KnownGood.Offer(Good(M("A", true), M("Gone", true)), new[] { M("A", true), M("B", true) }, Exe);

        Assert.EndsWith("Gone was removed, so going back can't bring it back.", offer!.Detail);
    }

    [Fact]
    public void The_strip_shows_the_offer_as_a_last_good_chip_with_its_action()
    {
        var offer = new KnownGoodOffer("Detail sentence.", "Go back to the Nov 8 setup");
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions { LastGood = offer }));

        Assert.Equal("last-good", chip.Id);
        Assert.Equal("LAST GOOD", chip.Label);
        Assert.Equal("Detail sentence.", chip.Detail);
        Assert.Equal("Go back to the Nov 8 setup", chip.ActionLabel);
        Assert.True(chip.Dismissible);
    }

    [Fact]
    public void Not_while_the_mods_are_set_aside_on_purpose()
    {
        var offer = new KnownGoodOffer("Detail sentence.", "Go back");
        Assert.Empty(GameStateStrip.For(new GameStateConditions { LastGood = offer, SteppedAside = true }));
    }
}
