namespace ModManager.Core;

/// <summary>One toggle going back to the last known good setup would make.</summary>
public sealed record WhatChangedStep(string Name, string Location, bool Enable);

/// <summary>What broke, as the agent reads it: the evidence the app's strip shows, in one read.</summary>
/// <param name="GameExeUtc">The game executable's last write, or null when no executable was found (then no failure can
/// be tied to an update, and the diff can't say the game updated).</param>
/// <param name="KnownGoodStampedUtc">When mods last loaded cleanly (every loader ran on a modded launch), or null.</param>
/// <param name="Since">What changed since then, or null with no known good setup.</param>
/// <param name="GoBack">The toggles going back would make, in the order it makes them. Removed mods are not in it.</param>
/// <param name="BrokenOnUpdate">Live DLL mods whose own logs say they failed after the game's last update.</param>
/// <param name="BrokenSummary">The BROKE ON UPDATE chip's sentence, or null when none did.</param>
public sealed record WhatChangedReport(
    DateTime? GameExeUtc,
    DateTime? KnownGoodStampedUtc,
    KnownGoodDiff? Since,
    IReadOnlyList<WhatChangedStep> GoBack,
    IReadOnlyList<BrokenMod> BrokenOnUpdate,
    string? BrokenSummary);

/// <summary>
/// "What broke", third slice: the since-last-good diff and the broken-on-update logs for the agent, read through the same
/// Core calls the app's reload makes (<see cref="StaleLoaders.Find(GameContext)"/> for the executable date,
/// <see cref="ModListing.Resolve"/>, <see cref="KnownGood"/>, <see cref="BrokenModLogs"/>), so the agent and the strip can't
/// disagree. Read-only, and best effort: a torn known-good file reads as none.
///
/// <para>One difference from the app on purpose: the app offers LAST GOOD only after a modded launch this session where a
/// loader didn't run, a fact that lives in the running app. The report always gives the plan, and says nothing about
/// whether the offer is showing.</para>
/// </summary>
public static class WhatChanged
{
    public static WhatChangedReport Of(GameEntry game)
    {
        var ctx = Scanner.GameContext(game);
        var stale = StaleLoaders.Find(ctx);
        DateTime? exeUtc = stale.ExeUtcIfFound;

        var mods = ModListing.Resolve(game);
        KnownGoodSetup? then = null;
        try { then = KnownGood.Load(ctx.DataDir); } catch { /* torn: none */ }
        var since = then is null ? null : KnownGood.Since(then, mods, exeUtc);
        var goBack = then is null
            ? (IReadOnlyList<WhatChangedStep>)Array.Empty<WhatChangedStep>()
            : KnownGood.BackPlan(then, mods).Select(p => new WhatChangedStep(p.Mod.Name, p.Mod.Location ?? "", p.Enable)).ToList();

        var broken = DirectInjectListing.Applies(game)
            ? BrokenModLogs.Find(DirectInjectListing.PlayFolder(game.GameRoot), exeUtc)
            : Array.Empty<BrokenMod>();

        return new WhatChangedReport(exeUtc, then?.StampedUtc, since, goBack, broken, BrokenModLogs.Summary(broken, exeUtc));
    }
}
