using ModManager.Core;
using ModManager.Core.Activation;

namespace ModManager.Tests.Activation;

public class IconPlayTests
{
    private static IconPlayFacts Facts(
        bool registered = true, bool running = false, bool patchDayAsks = false, bool noModLane = false,
        LaunchMode current = LaunchMode.Modded, LaunchMode requested = LaunchMode.Modded,
        HomePlayKind home = HomePlayKind.Launch, bool banRiskWouldAsk = false, bool hasVanillaTarget = true)
        => new(registered, running, patchDayAsks, noModLane, current, requested, home, banRiskWouldAsk, hasVanillaTarget);

    [Fact] public void A_game_626_no_longer_manages_stops_first() => Assert.Equal(IconPlayKind.UnknownGame, IconPlay.Decide(Facts(registered: false, running: true)));
    [Fact] public void A_running_game_stops_before_Patch_Day() => Assert.Equal(IconPlayKind.GameRunning, IconPlay.Decide(Facts(running: true, patchDayAsks: true)));
    [Fact] public void Patch_Day_asks_before_any_switch() => Assert.Equal(IconPlayKind.AskPatchDay, IconPlay.Decide(Facts(patchDayAsks: true, current: LaunchMode.Vanilla)));

    [Fact]
    public void Turning_mods_on_for_an_unacknowledged_ban_risk_game_opens_the_window()
        => Assert.Equal(IconPlayKind.OpenGameView, IconPlay.Decide(Facts(current: LaunchMode.Vanilla, banRiskWouldAsk: true)));

    [Fact]
    public void The_ban_risk_gate_is_not_asked_when_nothing_turns_on()
        => Assert.Equal(IconPlayKind.Launch, IconPlay.Decide(Facts(banRiskWouldAsk: true)));

    [Fact]
    public void Anything_the_game_view_must_ask_opens_the_window()
        => Assert.Equal(IconPlayKind.OpenGameView, IconPlay.Decide(Facts(requested: LaunchMode.Vanilla, home: HomePlayKind.OpenGameView)));

    [Theory]
    [InlineData(LaunchMode.Modded)]
    [InlineData(LaunchMode.Vanilla)]
    public void The_mode_already_on_disk_just_launches(LaunchMode mode)
        => Assert.Equal(IconPlayKind.Launch, IconPlay.Decide(Facts(current: mode, requested: mode)));

    [Fact]
    public void A_legacy_launch_counts_as_a_launch()
        => Assert.Equal(IconPlayKind.Launch, IconPlay.Decide(Facts(home: HomePlayKind.LaunchLegacy)));

    [Theory]
    [InlineData(LaunchMode.Modded, LaunchMode.Vanilla)]
    [InlineData(LaunchMode.Vanilla, LaunchMode.Modded)]
    public void The_other_mode_switches_then_launches(LaunchMode current, LaunchMode requested)
        => Assert.Equal(IconPlayKind.SwitchAndLaunch, IconPlay.Decide(Facts(current: current, requested: requested)));

    [Fact]
    public void A_game_with_no_mod_lane_never_switches()
        => Assert.Equal(IconPlayKind.Launch, IconPlay.Decide(Facts(noModLane: true, requested: LaunchMode.Vanilla)));

    // A vanilla icon for a game with no vanilla target would step the mods aside and then refuse to launch.
    [Theory]
    [InlineData(LaunchMode.Modded)]
    [InlineData(LaunchMode.Vanilla)]
    public void Vanilla_with_no_way_to_start_moves_nothing(LaunchMode current)
        => Assert.Equal(IconPlayKind.NoVanillaWay, IconPlay.Decide(Facts(current: current, requested: LaunchMode.Vanilla, hasVanillaTarget: false)));

    [Fact]
    public void Modded_never_needs_a_vanilla_target()
        => Assert.Equal(IconPlayKind.SwitchAndLaunch, IconPlay.Decide(Facts(current: LaunchMode.Vanilla, hasVanillaTarget: false)));

    [Fact]
    public void A_game_with_no_mod_lane_plays_its_own_mode_without_a_vanilla_target()
        => Assert.Equal(IconPlayKind.Launch, IconPlay.Decide(Facts(noModLane: true, requested: LaunchMode.Vanilla, hasVanillaTarget: false)));

    [Fact]
    public void A_running_game_still_stops_first()
        => Assert.Equal(IconPlayKind.GameRunning, IconPlay.Decide(Facts(running: true, requested: LaunchMode.Vanilla, hasVanillaTarget: false)));
}
