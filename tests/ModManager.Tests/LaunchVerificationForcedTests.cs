using ModManager.Core;

namespace ModManager.Tests;

/// <summary>
/// The test switch behind the What broke smoke: a debug build can force every checked loader to read as not run, because
/// a real "did not run" needs anti-cheat refusing the proxy (see docs/smoke-tests/pending.md). The App only reads the
/// switch in DEBUG; this is the pure rewrite it applies.
/// </summary>
public class LaunchVerificationForcedTests
{
    private static readonly LoaderOutcome[] Ran = { new("UE4SS", LoadVerdict.Ran, "UE4SS is loaded in the game (dwmapi.dll).") };

    [Fact]
    public void Didnotrun_turns_every_checked_loader_into_did_not_run_and_says_it_was_forced()
    {
        var forced = LaunchVerification.Forced(Ran, "didnotrun");

        var only = Assert.Single(forced);
        Assert.Equal("UE4SS", only.Name);
        Assert.Equal(LoadVerdict.DidNotRun, only.Verdict);
        Assert.Contains("forced", only.Detail);
    }

    [Fact]
    public void The_value_is_read_case_insensitively_and_trimmed()
        => Assert.Equal(LoadVerdict.DidNotRun, LaunchVerification.Forced(Ran, "  DidNotRun ")[0].Verdict);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ran")]
    [InlineData("yes")]
    public void Anything_else_leaves_the_outcomes_alone(string? value)
        => Assert.Same(Ran, LaunchVerification.Forced(Ran, value));

    [Fact]
    public void Nothing_checked_stays_nothing_checked()
        => Assert.Empty(LaunchVerification.Forced(Array.Empty<LoaderOutcome>(), "didnotrun"));
}
