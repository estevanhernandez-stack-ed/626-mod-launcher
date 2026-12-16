using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Globalization;

public class UiLanguageTests
{
    private static readonly string[] Wave = ["en-US", "de-DE", "zh-Hans"];
    private static readonly string[] NoWindows = [];

    [Theory]
    [InlineData("de-DE", "de-DE")]      // exact
    [InlineData("DE-de", "de-DE")]      // case does not matter
    [InlineData("de-AT", "de-DE")]      // parent match
    [InlineData("de", "de-DE")]         // bare language
    [InlineData("en-GB", "en-US")]
    [InlineData("zh-CN", "zh-Hans")]    // zh-CN -> zh-Hans
    [InlineData(" de-DE ", "de-DE")]    // stray spaces from a hand edit
    public void A_setting_that_names_a_shipped_language_wins(string setting, string expected)
        => Assert.Equal(expected, UiLanguage.Resolve(setting, ["en-US"], Wave));

    [Fact]
    public void Traditional_Chinese_never_resolves_to_Simplified()
        => Assert.Equal("en-US", UiLanguage.Resolve("zh-TW", NoWindows, Wave));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("fr-FR")]        // a real language that is not shipped
    [InlineData("xx-YY")]        // ICU makes this up instead of throwing
    [InlineData("xx-garbage")]
    [InlineData("!!")]
    public void A_setting_that_names_nothing_shipped_falls_through_to_Windows(string? setting)
        => Assert.Equal("de-DE", UiLanguage.Resolve(setting, ["fr-FR", "de-CH"], Wave));

    [Fact]
    public void An_underscore_setting_is_accepted_by_ICU_and_wins()
        => Assert.Equal("de-DE", UiLanguage.Resolve("de_DE", ["fr-FR"], Wave));

    [Fact]
    public void Simplified_never_resolves_to_a_shipped_Traditional_and_back()
    {
        Assert.Equal("en-US", UiLanguage.Resolve("zh-Hant", NoWindows, Wave));
        Assert.Equal("en-US", UiLanguage.Resolve("zh-Hans", NoWindows, ["en-US", "zh-Hant"]));
    }

    [Fact]
    public void A_very_long_setting_is_ignored()
        => Assert.Equal("en-US", UiLanguage.Resolve(new string('a', 500), NoWindows, Wave));

    [Fact]
    public void Nothing_matching_anywhere_is_English()
        => Assert.Equal("en-US", UiLanguage.Resolve("fr-FR", ["ja-JP", "xx-YY"], Wave));

    [Fact]
    public void The_shipped_list_is_English_German_Russian_and_Simplified_Chinese()
        => Assert.Equal(["en-US", "de-DE", "ru-RU", "zh-Hans"], UiLanguage.Shipped);

    [Theory]
    [InlineData("en-US", "en-US")]
    [InlineData("de-DE", "de-DE")]
    [InlineData("ru-RU", "ru-RU")]
    [InlineData("zh-Hans", "zh-CN")]
    public void WinUI_reads_each_language_from_its_own_folder_name(string tag, string folder)
        => Assert.Equal(folder, UiLanguage.WinUiFolder(tag));

    [Fact]
    public void Every_shipped_language_uses_the_Gregorian_calendar()
    {
        // L3a ruling 3: file-name dates are digits in a Gregorian calendar. A shipped language with another default
        // calendar would change what they write; this is the guard.
        foreach (var tag in UiLanguage.Shipped)
            Assert.IsType<GregorianCalendar>(CultureInfo.GetCultureInfo(tag).Calendar);
    }
}

[Collection("ProcessCulture")]
public class UiLanguageApplyTests
{
    [Fact]
    public void Apply_sets_both_cultures_on_this_thread_and_for_new_threads()
    {
        var was = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture,
            CultureInfo.DefaultThreadCurrentCulture, CultureInfo.DefaultThreadCurrentUICulture);
        try
        {
            var c = UiLanguage.Apply("en-US");
            Assert.Equal("en-US", c.Name);
            Assert.Equal("en-US", CultureInfo.CurrentCulture.Name);
            Assert.Equal("en-US", CultureInfo.CurrentUICulture.Name);
            Assert.Equal("en-US", CultureInfo.DefaultThreadCurrentCulture?.Name);
            Assert.Equal("en-US", CultureInfo.DefaultThreadCurrentUICulture?.Name);
        }
        finally
        {
            CultureInfo.CurrentCulture = was.Item1;
            CultureInfo.CurrentUICulture = was.Item2;
            CultureInfo.DefaultThreadCurrentCulture = was.Item3;
            CultureInfo.DefaultThreadCurrentUICulture = was.Item4;
        }
    }
}
