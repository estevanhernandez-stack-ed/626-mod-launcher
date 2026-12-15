using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>A message thrown before a language switch reads in the new language when shown after it (L8a).</summary>
public class ShownMessageTests
{
    [Fact]
    public void A_keyed_exception_reads_in_the_language_it_is_shown_in()
    {
        var e = new CoreInvalidOperationException("LibraryCheck_LaunchStale", ["ELDEN RING"]); // made in English
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"), CoreTextLog.Shown(e));
        Assert.NotEqual(e.Message, CoreTextLog.Shown(e));
    }

    [Fact]
    public void A_keyed_plural_picks_the_form_of_the_language_it_is_shown_in()
    {
        var e = CoreInvalidOperationException.Plural("LibraryCheck_MovedData", 3, []); // English stores the "other" form
        using var _ = new UiCultureScope("ru-RU");
        Assert.Equal(CoreText.Plural("LibraryCheck_MovedData", 3), CoreTextLog.Shown(e)); // Russian's "few" form
    }

    [Fact]
    public void A_plain_exception_gives_its_message()
        => Assert.Equal("disk on fire", CoreTextLog.Shown(new IOException("disk on fire")));

    [Fact]
    public void The_remedy_line_reads_in_the_language_it_is_shown_in()
    {
        var e = new CoreInvalidOperationException("LibraryCheck_LaunchStale", ["ELDEN RING"]);
        using var _ = new UiCultureScope("de-DE");
        Assert.Contains(CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"), ErrorRemedy.Describe(e));
    }

    [Fact]
    public void An_embedded_message_reads_in_the_language_it_is_shown_in()
    {
        var inner = new CoreInvalidOperationException("LibraryCheck_LaunchStale", ["ELDEN RING"]);
        using var _ = new UiCultureScope("de-DE");
        Assert.Contains(CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"),
            CoreText.Format("LibraryCheck_Relink", "Game", CoreTextArg.MessageOf(inner)));
    }
}
