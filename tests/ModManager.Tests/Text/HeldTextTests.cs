using ModManager.App.Text;
using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Each kind of status site says its text again under a new table (L8a). The pseudo table stands in for the new
/// language; it brackets only under a non-invariant UI culture, so each switch also sets one.</summary>
public class HeldTextTests
{
    private static (IDisposable Table, IDisposable Culture) Switch() => (CoreText.UseTable(new PseudoTable()), new UiCultureScope("de-DE"));

    [Fact]
    public void A_table_sentence_recomposes()
    {
        var held = HeldText.From(() => CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"));
        var (table, culture) = Switch();
        using (table) using (culture)
        {
            var again = held.Recompose();
            Assert.NotNull(again);
            Assert.Equal(CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"), again!.Text);
            Assert.NotEqual(held.Text, again.Text);
        }
    }

    [Fact]
    public void An_error_line_recomposes()
    {
        var e = new CoreInvalidOperationException("LibraryCheck_LaunchStale", ["ELDEN RING"]);
        var held = HeldText.From(() => ErrorRemedy.Describe(e));
        var (table, culture) = Switch();
        using (table) using (culture)
        {
            Assert.Equal(ErrorRemedy.Describe(e), held.Recompose()!.Text);
            Assert.StartsWith("[", held.Recompose()!.Text);
        }
    }

    [Fact]
    public void A_Core_composition_recomposes()
    {
        var held = HeldText.From(() => BulkSnapshot.Reassurance("Before update"));
        var (table, culture) = Switch();
        using (table) using (culture)
        {
            Assert.Equal(BulkSnapshot.Reassurance("Before update"), held.Recompose()!.Text);
            Assert.NotEqual(held.Text, held.Recompose()!.Text);
        }
    }

    [Fact]
    public void A_read_back_recomposes_both_parts()
    {
        var earlier = HeldText.From(() => CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"));
        var later = HeldText.From(() => CoreText.Sentences(earlier.Compose(), CoreText.Get("ErrorRemedy_TryAgainSuffix")));
        var (table, culture) = Switch();
        using (table) using (culture)
        {
            Assert.Equal(PseudoText.Sentences(CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"), CoreText.Get("ErrorRemedy_TryAgainSuffix")),
                later.Recompose()!.Text);
        }
    }

    [Fact]
    public void A_fixed_text_cannot_be_said_again()
    {
        var held = HeldText.Fixed("Nothing was moved.");
        Assert.True(held.IsFixed);
        Assert.Null(held.Recompose());
        Assert.Equal("Nothing was moved.", held.Compose());
    }

    [Fact]
    public void A_composer_that_throws_on_the_second_call_gives_no_recompose_and_keeps_its_text()
    {
        var calls = 0;
        var held = HeldText.From(() => ++calls == 1 ? "first" : throw new InvalidOperationException());
        Assert.Null(held.Recompose());
        Assert.Equal("first", held.Compose());
    }

    [Fact]
    public void A_line_over_a_fixed_part_is_fixed_as_a_whole()
    {
        var earlier = HeldText.Fixed("Nothing was moved.");
        var later = HeldText.Over(() => CoreText.Sentences(earlier.Compose(), CoreText.Get("ErrorRemedy_TryAgainSuffix")), earlier);
        Assert.True(later.IsFixed);
        Assert.Null(later.Recompose());
        Assert.Equal(CoreText.Sentences("Nothing was moved.", CoreText.Get("ErrorRemedy_TryAgainSuffix")), later.Text);
    }

    [Fact]
    public void A_line_over_composed_parts_recomposes_and_an_empty_part_is_not_fixed()
    {
        var earlier = HeldText.From(() => CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"));
        var later = HeldText.Over(() => CoreText.Sentences(earlier.Compose(), CoreText.Get("ErrorRemedy_TryAgainSuffix")), earlier, null, HeldText.Empty);
        Assert.False(later.IsFixed);
        var (table, culture) = Switch();
        using (table) using (culture)
            Assert.StartsWith("[", later.Recompose()!.Text);
    }

    [Fact]
    public void A_composer_that_fails_is_logged_once_and_never_throws()
    {
        var logged = new List<Exception>();
        var was = HeldText.FailureLog;
        HeldText.FailureLog = logged.Add;
        try
        {
            var calls = 0;
            var held = HeldText.From(() => ++calls == 1 ? "first" : throw new InvalidOperationException("boom"));
            Assert.Null(held.Recompose());
            Assert.Equal("first", held.Compose());
            Assert.Equal("first", held.Compose());
            Assert.Single(logged);
        }
        finally { HeldText.FailureLog = was; }
    }
}
