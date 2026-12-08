namespace ModManager.Core;

// Onboarding, taught in place (docs/superpowers/specs/2026-12-07-onboarding-design.md). The copy lives
// here, beside ModListEmptyState, because it is the same habit: say what is true at the moment it
// matters. One slot per surface, one hint at a time, each dismissed for good.

/// <summary>Stable hint keys. Persisted in <c>hintsSeen</c> and used as automation fact ids
/// (<c>Hint.&lt;id&gt;</c>), so they never change and are never display copy.</summary>
public static class HintIds
{
    public const string LibraryFoundGames = "library-found-games";
    public const string BanRisk = "ban-risk";
    public const string Loader = "loader";
    public const string FirstEnable = "first-enable";
}

/// <param name="Id">One of <see cref="HintIds"/>.</param>
/// <param name="Text">The sentence the slot shows.</param>
/// <param name="GuidePage">A file name under <c>docs/guide/</c>, or null when the hint needs no page.</param>
public sealed record FirstRunHint(string Id, string Text, string? GuidePage);

/// <summary>Plain facts the view models already hold. Nothing here is UI.</summary>
public sealed record HintContext
{
    public int ManagedGames { get; init; }
    public int FoundGames { get; init; }
    public bool HasBanRiskChip { get; init; }
    /// <summary>True only where the enable gate actually asks first (<see cref="GameBanRisk.High"/>; see
    /// <see cref="BanRiskRules.ShouldGateEnable"/>). The chip shows from Medium up, so the hint may
    /// promise an ask only when this is set.</summary>
    public bool BanRiskAsksFirst { get; init; }
    public string? LoaderName { get; init; }
    public bool JustEnabled { get; init; }
}

public static class HintPicker
{
    /// <summary>The Library slot. Clears itself once a game is managed, dismissed or not: a hint that
    /// keeps explaining what you already did is noise.</summary>
    public static FirstRunHint? ForLibrary(HintContext ctx, IReadOnlySet<string> seen)
    {
        if (ctx.FoundGames <= 0 || ctx.ManagedGames > 0 || seen.Contains(HintIds.LibraryFoundGames)) return null;
        return new FirstRunHint(HintIds.LibraryFoundGames,
            "626 found these games on your PC. Press Start managing on one to manage its mods.", "adding-a-game.md");
    }

    /// <summary>The main-window slot. The first unseen hint that applies, in the order that matters
    /// most to a first-timer: being told about anti-cheat, then the switch that turns everything off,
    /// then the reassurance that nothing was deleted.</summary>
    public static FirstRunHint? ForMain(HintContext ctx, IReadOnlySet<string> seen)
    {
        // The risk, never the mechanism: the manifest knows a game is risky to mod online, not whether it runs
        // anti-cheat (Palworld does not). And the ask is promised only where the gate asks (High).
        if (ctx.HasBanRiskChip && !seen.Contains(HintIds.BanRisk))
            return new FirstRunHint(HintIds.BanRisk, ctx.BanRiskAsksFirst
                ? "Modding this game for online play can get your account banned. 626 asks before turning mods on here."
                : "Modding this game for online play can get your account banned. Play offline, or use Play vanilla before you go online.",
                "ban-risk.md");
        if (!string.IsNullOrWhiteSpace(ctx.LoaderName) && !seen.Contains(HintIds.Loader))
            return new FirstRunHint(HintIds.Loader,
                $"{ctx.LoaderName} is the mod loader. Turning it off turns every mod for this game off at once.", "loaders.md");
        if (ctx.JustEnabled && !seen.Contains(HintIds.FirstEnable))
            return new FirstRunHint(HintIds.FirstEnable,
                "Turned on. Turning it off sets it aside; nothing is deleted.", "turning-mods-off.md");
        return null;
    }
}

/// <summary>Where the guide lives. Moving it to 626labs.dev changes <see cref="Base"/> and
/// <see cref="Index"/> and nothing else.</summary>
public static class GuideLinks
{
    public const string Base = "https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/docs/guide/";
    public const string Index = "https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/GETTING-STARTED.md";

    /// <summary>Every page the app may link. A test checks each one exists in the repo.</summary>
    public static IReadOnlyList<string> Pages { get; } = new[]
    {
        "adding-a-game.md", "your-first-mod.md", "turning-mods-off.md",
        "getting-your-files-back.md", "ban-risk.md", "loaders.md",
    };

    public static string For(string page) => Base + page;
}
