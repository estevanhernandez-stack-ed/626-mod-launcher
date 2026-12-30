namespace ModManager.Core.Activation;

public enum IconPlayKind
{
    /// <summary>Show the window: the icon names a game 626 no longer manages. Nothing moves.</summary>
    UnknownGame,
    /// <summary>Show the window: the game is running. Nothing moves.</summary>
    GameRunning,
    /// <summary>Open the game view to ask Patch Day's question, as the home's Play does.</summary>
    AskPatchDay,
    /// <summary>Open the game view and run its Play in the requested mode: a gate there asks the person.</summary>
    OpenGameView,
    /// <summary>The game is already in the requested mode and nothing asks: launch with no window.</summary>
    Launch,
    /// <summary>Switch to the requested mode and launch with no window: nothing asks.</summary>
    SwitchAndLaunch,
}

/// <summary>What the App read before anything moves. <see cref="HomeVerdict"/> is <see cref="HomePlay.Decide"/> run
/// for the REQUESTED mode, so it already covers a required launcher, Steam not running and the save offer.
/// <see cref="BanRiskWouldAsk"/> is <c>BanRiskRules.ShouldGateEnable(level, acked)</c> for the game.</summary>
public sealed record IconPlayFacts(
    bool Registered, bool Running, bool PatchDayAsks, bool HasNoModLane,
    LaunchMode Current, LaunchMode Requested, HomePlayKind HomeVerdict, bool BanRiskWouldAsk);

/// <summary>The order a desktop icon's Play request runs in (spec 2026-12-29, section 2). Pure. Every gate is decided
/// here, before any file moves, so the hidden path never meets a question: anything that would ask opens the window.</summary>
public static class IconPlay
{
    public static IconPlayKind Decide(IconPlayFacts f)
    {
        if (!f.Registered) return IconPlayKind.UnknownGame;
        if (f.Running) return IconPlayKind.GameRunning;
        if (f.PatchDayAsks) return IconPlayKind.AskPatchDay;
        var requested = f.HasNoModLane ? f.Current : f.Requested;
        var turnsModsOn = requested == LaunchMode.Modded && f.Current == LaunchMode.Vanilla;
        if (turnsModsOn && f.BanRiskWouldAsk) return IconPlayKind.OpenGameView;
        if (f.HomeVerdict == HomePlayKind.OpenGameView) return IconPlayKind.OpenGameView;
        return requested == f.Current ? IconPlayKind.Launch : IconPlayKind.SwitchAndLaunch;
    }
}
