using ModManager.Core;

namespace ModManager.Tests.Text;

/// <summary>English pins for the joins L6a moved onto <c>CoreText.List</c> and <c>CoreText.Sentences</c>, written
/// against the code before it changed. A join that only a language will notice still reads the same in English.</summary>
public class ListJoinEnglishPinsTests
{
    private static readonly IReadOnlyList<HeldTree> NoHeld = [];
    private static readonly IEnumerable<string> None = [];

    [Fact]
    public void A_held_leftover_follows_a_line_with_or_without_its_own_stop()
    {
        const string held = "Some files are held in disabled-trees/Mod.";

        // No stop of its own: the line takes one.
        Assert.Equal("Also has files in r6/scripts. " + held,
            ModTreesText.For(["r6/scripts"], NoHeld, None).WithHeldLeftover("disabled-trees/Mod").Line);
        Assert.Equal("Also turned off in r6/scripts. " + held,
            ModTreesText.For(None, NoHeld, ["r6/scripts"]).WithHeldLeftover("disabled-trees/Mod").Line);

        // A stop already: nothing is added.
        Assert.Equal("Files in r6/tweaks are still on. " + held,
            ModTreesText.For(None, NoHeld, None, ["r6/tweaks"]).WithHeldLeftover("disabled-trees/Mod").Line);
        Assert.Equal("Also turned off in r6/scripts. Files in r6/tweaks are still on. " + held,
            ModTreesText.For(None, NoHeld, ["r6/scripts"], ["r6/tweaks"]).WithHeldLeftover("disabled-trees/Mod").Line);
        Assert.Equal("Some files are held in q. " + held,
            ModTreesText.For(None, NoHeld, None, heldUnknown: new TreeLeftover("q", Readable: true)).WithHeldLeftover("disabled-trees/Mod").Line);
        Assert.Equal("626 couldn't read q. " + held,
            ModTreesText.For(None, NoHeld, None, heldUnknown: new TreeLeftover("q", Readable: false)).WithHeldLeftover("disabled-trees/Mod").Line);
        Assert.Equal("Some files are held in q. Files in r6/tweaks are still on.",
            ModTreesText.For(None, NoHeld, None, ["r6/tweaks"], new TreeLeftover("q", Readable: true)).Line);
    }
}
