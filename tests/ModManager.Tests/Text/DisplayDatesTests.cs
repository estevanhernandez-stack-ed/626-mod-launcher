using System.Globalization;
using ModManager.Core.Text;
using Xunit;

namespace ModManager.Tests.Text;

public class DisplayDatesTests
{
    private static readonly DateTime Dec15 = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Local);
    private static readonly DateTime Jan5 = new(2027, 1, 5, 10, 0, 0, DateTimeKind.Local);

    [Theory]
    [InlineData("en-US", "Dec 15")]
    [InlineData("de-DE", "15. Dez.")]
    [InlineData("ru-RU", "15 дек.")]
    [InlineData("zh-Hans", "12月15日")]
    public void MonthDay_follows_the_culture(string culture, string expected) =>
        Assert.Equal(expected, DisplayDates.MonthDay(Dec15, CultureInfo.GetCultureInfo(culture)));

    [Theory]
    [InlineData("en-US", "Jan 5, 2027")]
    [InlineData("de-DE", "5. Jan. 2027")]
    // ICU puts a narrow no-break space (U+202F) before "г." under .NET 10; another runtime's ICU may print a plain space.
    [InlineData("ru-RU", "5 янв. 2027\u202Fг.")]
    [InlineData("zh-Hans", "2027年1月5日")]
    public void Date_follows_the_culture_without_the_weekday(string culture, string expected) =>
        Assert.Equal(expected, DisplayDates.Date(Jan5, CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void English_is_unchanged_from_the_old_fixed_formats()
    {
        var en = CultureInfo.GetCultureInfo("en-US");
        Assert.Equal(Dec15.ToString("MMM d", en), DisplayDates.MonthDay(Dec15, en));
        Assert.Equal(Dec15.ToString("MMM d, yyyy", en), DisplayDates.Date(Dec15, en));
    }

    [Fact]
    public void The_invariant_culture_keeps_the_old_formats_with_no_leading_zero()
    {
        Assert.Equal("Jan 5", DisplayDates.MonthDay(Jan5, CultureInfo.InvariantCulture));
        Assert.Equal("Jan 5, 2027", DisplayDates.Date(Jan5, CultureInfo.InvariantCulture));
    }
}
