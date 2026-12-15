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
        // fr-FR never ships a table (the shipped cultures are de-DE, ru-RU and zh-Hans), so English answers, never the key.
        using var _ = new UiCultureScope("fr-FR");
        Assert.Equal("3 probes", CoreText.Plural("CoreText_ProbeCount", 3));
        Assert.Equal("5 probes", CoreText.Plural("CoreText_ProbeCount", 5));
    }

    [Fact]
    public void A_culture_with_no_table_gets_the_English_sentence()
    {
        using var _ = new UiCultureScope("fr-FR");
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

#if DEBUG
    [Fact]
    public void A_missing_key_throws_in_debug()
        => Assert.Throws<KeyNotFoundException>(() => CoreText.Get("CoreText_NoSuchKey"));
#endif

    [Theory]
    [InlineData("fr-FR", 1, "1 probe")]
    [InlineData("fr-FR", 21, "21 probes")]
    [InlineData("fr-FR", 3, "3 probes")]
    [InlineData("ja-JP", 1, "1 probe")]
    [InlineData("ja-JP", 7, "7 probes")]
    public void With_no_table_for_the_culture_English_rules_pick_the_form(string culture, long n, string expected)
    {
        using var _ = new UiCultureScope(culture);
        Assert.Equal(expected, CoreText.Plural("CoreText_ProbeCount", n));
    }

    [Fact]
    public void A_table_that_claims_the_culture_gets_the_cultures_own_rule()
    {
        using var table = CoreText.UseTable(new RussianProbeTable());
        using var _ = new UiCultureScope("ru-RU");
        Assert.Equal("3 probki", CoreText.Plural("CoreText_ProbeCount", 3));
        // The table claims ru but holds no _many: that one form falls back to English's _other.
        Assert.Equal("5 probes", CoreText.Plural("CoreText_ProbeCount", 5));
    }

    private sealed class RussianProbeTable : ITextTable
    {
        public bool HasCulture(CultureInfo culture) => culture.TwoLetterISOLanguageName == "ru";

        public string? Get(string key, CultureInfo culture) => key switch
        {
            "CoreText_ProbeCount_few" when HasCulture(culture) => "{0} probki",
            "CoreText_ProbeCount_other" => "{0} probes",
            _ => null,
        };
    }

    [Fact]
    public async Task The_test_table_does_not_leak_out_of_its_scope()
    {
        using var _ = new UiCultureScope("fr-FR");
        using var inScope = new ManualResetEventSlim();
        using var read = new ManualResetEventSlim();
        // Started before UseTable, so its execution context never carries the override. It reads while the scope is open.
        var other = Task.Run(() =>
        {
            using var c = new UiCultureScope("fr-FR");
            inScope.Wait();
            var value = CoreText.Get("CoreText_Probe");
            read.Set();
            return value;
        });
        using (CoreText.UseTable(new PseudoTable()))
        {
            Assert.Equal("[Probe sentence for the table.]", CoreText.Get("CoreText_Probe"));
            inScope.Set();
            read.Wait();
            Assert.Equal("Probe sentence for the table.", await other);
        }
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
