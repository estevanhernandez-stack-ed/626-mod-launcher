using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class CoreTextListTests
{
    [Fact] public void None_is_empty() => Assert.Equal("", CoreText.List([]));
    [Fact] public void One_is_the_item() => Assert.Equal("a", CoreText.List(["a"]));
    [Fact] public void Two_use_the_pair_form() => Assert.Equal("a and b", CoreText.List(["a", "b"]));
    [Fact] public void Three_match_the_old_JoinAnd() => Assert.Equal("a, b and c", CoreText.List(["a", "b", "c"]));
    [Fact] public void Four_chain_the_middle() => Assert.Equal("a, b, c and d", CoreText.List(["a", "b", "c", "d"]));
    [Fact] public void Or_lists_say_or() => Assert.Equal("a, b or c", CoreText.List(["a", "b", "c"], ListKind.Or));
    [Fact] public void Plain_lists_only_separate() => Assert.Equal("a, b, c", CoreText.List(["a", "b", "c"], ListKind.Plain));
    [Fact] public void The_invariant_list_is_English_in_any_culture()
    {
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("a, b and c", CoreText.ListInvariant(["a", "b", "c"]));
    }

    [Fact]
    public void It_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var s = CoreText.List(["a", "b", "c"]);
        Assert.StartsWith("[", s);   // the start form came from the table
        Assert.Contains("[b", s);    // the end form came from the table
    }

    [Fact] public void Sentences_join_with_a_space_in_English() => Assert.Equal("A. B.", CoreText.Sentences("A.", "B."));
    [Fact] public void Sentences_skip_empty_parts() => Assert.Equal("A. C.", CoreText.Sentences("A.", "", "C.", ""));

    [Fact]
    public void Sentences_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[A. B.]", CoreText.Sentences("A.", "B."));
        Assert.Equal("A. B.", CoreText.SentencesInvariant("A.", "B."));
    }
}
