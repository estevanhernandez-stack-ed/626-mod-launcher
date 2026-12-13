using ModManager.Core.RestorePoints;
using ModManager.Core.Text;

namespace ModManager.Tests.RestorePoints;

public class InPlaceKindsTests
{
    [Fact]
    public void An_old_note_runs_the_English_matchers()
    {
        Assert.True(InPlaceKinds.LeavesItOn(new InPlaceNote("a", RestorePointEngine.ReplacedGameFileNote)));
        Assert.True(InPlaceKinds.LeavesItOn(new InPlaceNote("a", RestorePointEngine.BasePakRowNote)));
        Assert.True(InPlaceKinds.LeavesItOn(new InPlaceNote("a", RestorePointEngine.BaseFileRowNote)));
        Assert.True(InPlaceKinds.LeavesItOn(new InPlaceNote("a", "x" + RestorePointEngine.UnprovenGameFileSuffix)));
        Assert.True(InPlaceKinds.LeavesItOn(new InPlaceNote("a", RestorePointEngine.CantTellRowPrefix + "x")));
        Assert.False(InPlaceKinds.LeavesItOn(new InPlaceNote("a", RestorePointEngine.LeftAlonePrefix + "x")));
    }

    [Fact]
    public void An_old_note_reads_its_left_alone_sentence_from_the_English()
    {
        var text = InPlaceKinds.LeftAloneWhy(new InPlaceNote("a", RestorePointEngine.LeftAlonePrefix + "in another tool's folder"), out var why);
        Assert.Null(text);
        Assert.Equal("in another tool's folder", why);
        InPlaceKinds.LeftAloneWhy(new InPlaceNote("a", RestorePointEngine.ReplacedGameFileNote), out var none);
        Assert.Null(none);
    }

    [Fact]
    public void A_note_with_a_key_this_build_does_not_classify_is_neither()
    {
        var n = new InPlaceNote("a", RestorePointEngine.ReplacedGameFileNote, StoredText.Of("No_Such_Key"));
        Assert.False(InPlaceKinds.LeavesItOn(n));
        Assert.Null(InPlaceKinds.LeftAloneWhy(n, out var why));
        Assert.Null(why);
    }
}
