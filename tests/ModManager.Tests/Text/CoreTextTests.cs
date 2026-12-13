using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class CoreTextTests
{
    [Fact]
    public void Get_reads_the_neutral_table()
        => Assert.Equal("Probe sentence for the table.", CoreText.Get("CoreText_Probe"));

    [Fact]
    public void Format_fills_the_arguments()
        => Assert.Equal("Probe with Alpha and 3.", CoreText.Format("CoreText_ProbeFormat", "Alpha", 3));

    [Theory]
    [InlineData(1, "1 probe")]
    [InlineData(0, "0 probes")]
    [InlineData(2, "2 probes")]
    [InlineData(21, "21 probes")]
    public void Plural_picks_the_English_form(long n, string expected)
        => Assert.Equal(expected, CoreText.Plural("CoreText_ProbeCount", n));

    [Fact]
    public void A_culture_with_no_table_gets_the_English_plural()
    {
        // Russian asks for _few at 3. No Russian table exists, so the English _other answers, never the key.
        using var _ = new UiCultureScope("ru-RU");
        Assert.Equal("3 probes", CoreText.Plural("CoreText_ProbeCount", 3));
        Assert.Equal("5 probes", CoreText.Plural("CoreText_ProbeCount", 5));
    }

    [Fact]
    public void A_culture_with_no_table_gets_the_English_sentence()
    {
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("Probe sentence for the table.", CoreText.Get("CoreText_Probe"));
    }

    [Fact]
    public void FormatInvariant_is_English_whatever_the_culture()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[Probe with Alpha and 3.]", CoreText.Format("CoreText_ProbeFormat", "Alpha", 3));
        Assert.Equal("Probe with Alpha and 3.", CoreText.FormatInvariant("CoreText_ProbeFormat", "Alpha", 3));
    }

    [Fact]
    public void A_missing_key_throws_in_debug()
        => Assert.Throws<KeyNotFoundException>(() => CoreText.Get("CoreText_NoSuchKey"));

    [Fact]
    public async Task The_test_table_does_not_leak_out_of_its_scope()
    {
        using var _ = new UiCultureScope("de-DE");
        var other = Task.Run(() =>
        {
            using var c = new UiCultureScope("de-DE");
            Thread.Sleep(50);
            return CoreText.Get("CoreText_Probe");
        });
        using (CoreText.UseTable(new PseudoTable()))
            Assert.Equal("[Probe sentence for the table.]", CoreText.Get("CoreText_Probe"));
        Assert.Equal("Probe sentence for the table.", await other);
        Assert.Equal("Probe sentence for the table.", CoreText.Get("CoreText_Probe"));
    }

    [Theory]
    [InlineData("en-US", 1, "one")]
    [InlineData("en-US", 0, "other")]
    [InlineData("de-DE", 1, "one")]
    [InlineData("de-DE", 2, "other")]
    [InlineData("ru-RU", 1, "one")]
    [InlineData("ru-RU", 21, "one")]
    [InlineData("ru-RU", 11, "many")]
    [InlineData("ru-RU", 3, "few")]
    [InlineData("ru-RU", 14, "many")]
    [InlineData("ru-RU", 5, "many")]
    [InlineData("zh-Hans", 1, "other")]
    [InlineData("zh-Hans", 7, "other")]
    public void Plurals_follow_CLDR_for_the_wave_one_languages(string culture, long n, string expected)
        => Assert.Equal(expected, Plurals.Category(new CultureInfo(culture), n));
}
