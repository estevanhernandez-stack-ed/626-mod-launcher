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
    [Fact] public void Clauses_separate_with_semicolons() => Assert.Equal("a; b; c", CoreText.List(["a", "b", "c"], ListKind.Clauses));
    [Fact] public void Plain_lists_only_separate() => Assert.Equal("a, b, c", CoreText.List(["a", "b", "c"], ListKind.Plain));
    [Fact]
    public void The_invariant_list_is_English_in_any_culture()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("a, b and c", CoreText.ListInvariant(["a", "b", "c"]));
        Assert.Equal("a, b or c", CoreText.ListInvariant(["a", "b", "c"], ListKind.Or));
        Assert.Equal("a; b; c", CoreText.ListInvariant(["a", "b", "c"], ListKind.Clauses));
    }

    [Theory]
    [InlineData(ListKind.And, "[a and b]", "[a, [b and c]]", "[a, [b, [c and d]]]")]
    [InlineData(ListKind.Or, "[a or b]", "[a, [b or c]]", "[a, [b, [c or d]]]")]
    [InlineData(ListKind.Plain, "[a, b]", "[a, [b, c]]", "[a, [b, [c, d]]]")]
    [InlineData(ListKind.Clauses, "[a; b]", "[a; [b; c]]", "[a; [b; [c; d]]]")]
    public void Every_form_reads_the_table(ListKind kind, string two, string three, string four)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(two, CoreText.List(["a", "b"], kind));
        Assert.Equal(three, CoreText.List(["a", "b", "c"], kind));
        Assert.Equal(four, CoreText.List(["a", "b", "c", "d"], kind));
    }

    [Theory]
    [InlineData(ListKind.Or)]
    [InlineData(ListKind.Plain)]
    [InlineData(ListKind.Clauses)]
    public void Short_lists_of_every_kind(ListKind kind)
    {
        Assert.Equal("", CoreText.List([], kind));
        Assert.Equal("a", CoreText.List(["a"], kind));
        Assert.Equal(kind == ListKind.Or ? "a or b" : kind == ListKind.Clauses ? "a; b" : "a, b", CoreText.List(["a", "b"], kind));
    }

    [Fact] public void A_null_items_throws() => Assert.Throws<ArgumentNullException>(() => CoreText.List(null!));
    [Fact] public void A_null_item_throws() => Assert.Throws<ArgumentException>(() => CoreText.List(["a", null!]));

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

    [Fact] public void Sentences_of_nothing_are_empty() => Assert.Equal("", CoreText.Sentences("", ""));
    [Fact] public void Sentences_fold_three_parts() => Assert.Equal("A. B. C.", CoreText.Sentences("A.", "B.", "C."));
    [Fact] public void A_null_sentence_part_counts_as_empty() => Assert.Equal("A. C.", CoreText.Sentences("A.", null!, "C."));

    [Fact]
    public void Sentences_fold_three_parts_through_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[[A. B.] C.]", CoreText.Sentences("A.", "B.", "C."));
    }

    [Fact]
    public void The_invariant_sentences_are_English_in_any_culture()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("A. B. C.", CoreText.SentencesInvariant("A.", "B.", "C."));
    }
}
