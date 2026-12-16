using ModManager.App.Services;

namespace ModManager.Tests.Text;

/// <summary>Bloom's attachment list is append-only; a language switch drops the old window's entries (before the mark)
/// and a failed new window's (from the mark). L8a, Task 9 review M2/M3.</summary>
public class MarkedListTests
{
    [Fact]
    public void Before_drops_the_entries_made_before_the_mark_and_keeps_the_rest_in_order()
    {
        var list = new List<string> { "old1", "old2", "new1", "new2" };
        Assert.Equal(["old1", "old2"], MarkedList.RemoveBefore(list, 2));
        Assert.Equal(["new1", "new2"], list);
    }

    [Fact]
    public void From_drops_the_entries_made_at_or_after_the_mark()
    {
        var list = new List<string> { "old1", "old2", "failed1" };
        Assert.Equal(["failed1"], MarkedList.RemoveFrom(list, 2));
        Assert.Equal(["old1", "old2"], list);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(5)]
    public void A_mark_out_of_range_is_clamped_and_never_throws(int mark)
    {
        var before = new List<int> { 1, 2, 3 };
        var from = new List<int> { 1, 2, 3 };
        var removedBefore = MarkedList.RemoveBefore(before, mark);
        var removedFrom = MarkedList.RemoveFrom(from, mark);
        Assert.Equal(3, before.Count + removedBefore.Count);
        Assert.Equal(3, from.Count + removedFrom.Count);
        if (mark <= 0) { Assert.Empty(removedBefore); Assert.Empty(from); }
        else { Assert.Empty(before); Assert.Empty(removedFrom); }
    }
}
