using ModManager.Core.Text;
using Xunit;

namespace ModManager.Tests.Text;

public class UiLanguageOverrideTests
{
    [Fact]
    public void A_predefined_tag_gives_its_canonical_name()
        => Assert.Equal("de-DE", UiLanguage.ParseOverride("de-DE"));

    [Fact]
    public void Casing_is_canonicalized()
        => Assert.Equal("zh-Hans", UiLanguage.ParseOverride("zh-hans"));

    [Fact]
    public void An_unknown_tag_gives_null()
        => Assert.Null(UiLanguage.ParseOverride("xx-NOPE"));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Empty_whitespace_and_null_give_null(string? value)
        => Assert.Null(UiLanguage.ParseOverride(value));
}
