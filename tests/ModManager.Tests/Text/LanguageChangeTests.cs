using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class LanguageChangeTests
{
    private static readonly string[] All = ["en-US", "de-DE", "ru-RU", "zh-Hans"];
    private static readonly string[] EnglishWindows = ["en-US"];

    [Fact]
    public void A_new_language_is_a_switch()
    {
        var d = LanguageChange.Decide("de-DE", "en-US", busy: false, EnglishWindows, All);
        Assert.Equal(new LanguageChangeDecision(LanguageChangeKind.Switch, "de-DE"), d);
    }

    [Fact]
    public void Busy_wins_over_a_real_change()
        => Assert.Equal(LanguageChangeKind.Busy, LanguageChange.Decide("de-DE", "en-US", busy: true, EnglishWindows, All).Kind);

    [Fact]
    public void Follow_Windows_on_an_English_Windows_from_English_only_writes()
    {
        var d = LanguageChange.Decide(null, "en-US", busy: false, EnglishWindows, All);
        Assert.Equal(new LanguageChangeDecision(LanguageChangeKind.WriteOnly, "en-US"), d);
    }

    [Fact]
    public void Follow_Windows_on_a_German_Windows_from_English_switches()
        => Assert.Equal(new LanguageChangeDecision(LanguageChangeKind.Switch, "de-DE"),
            LanguageChange.Decide(null, "en-US", busy: false, ["de-DE", "en-US"], All));

    [Fact]
    public void An_unlisted_setting_resolves_past_itself()
        => Assert.Equal("en-US", UiLanguage.Resolve("fr-FR", EnglishWindows, All));

    [Fact]
    public void An_unlisted_setting_shows_follow_windows()
        => Assert.Equal("", LanguageChange.PickerSelection("fr-FR", All));

    [Theory]
    [InlineData(null, "")]
    [InlineData("de-DE", "de-DE")]
    [InlineData("ru", "ru-RU")]
    public void The_picker_shows_the_list_entry_a_setting_picks(string? setting, string expected)
        => Assert.Equal(expected, LanguageChange.PickerSelection(setting, All));
}
