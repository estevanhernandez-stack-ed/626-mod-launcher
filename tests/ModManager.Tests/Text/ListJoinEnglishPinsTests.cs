using ModManager.Core;
using ModManager.Core.Text;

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

    /// <summary>The App's list joins ran <c>string.Join(", ", x)</c> in dialogs and view-models no headless test reaches.
    /// This pins the helper those sites now call to the join they replaced, for 0, 1, 2 and 3 items.</summary>
    [Theory]
    [InlineData()]
    [InlineData("a")]
    [InlineData("a", "b")]
    [InlineData("a", "b", "c")]
    public void A_plain_list_is_the_comma_join_it_replaced(params string[] items)
        => Assert.Equal(string.Join(", ", items), CoreText.List(items, ListKind.Plain));

    /// <summary>Whole sentences the App joined with a space.</summary>
    [Theory]
    [InlineData("A.")]
    [InlineData("A.", "B.")]
    [InlineData("A.", "B.", "C.")]
    public void Sentences_are_the_space_join_they_replaced(params string[] parts)
        => Assert.Equal(string.Join(" ", parts), CoreText.Sentences(parts));

    /// <summary>The saves dialog's "a or b" label list. One and two labels read as before. Three read "a, b or c" where
    /// the fold of "{0} or {1}" read "a or b or c": the one deliberate English change of this task.</summary>
    [Theory]
    [InlineData("a", "a")]
    [InlineData("a or b", "a", "b")]
    [InlineData("a, b or c", "a", "b", "c")]
    public void The_or_list_reads_as_the_saves_dialog_says_it(string expected, params string[] labels)
        => Assert.Equal(expected, CoreText.List(labels, ListKind.Or));
}
