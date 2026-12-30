using ModManager.Core;

namespace ModManager.Tests;

/// <summary>A user theme's file id. Slugify drops every non-Latin letter and falls back to "game", so before this every
/// theme named in Russian or Chinese saved as game.json and replaced the one before it.</summary>
public class UserThemeIdTests
{
    [Theory]
    [InlineData("Midnight Blue")]
    [InlineData("From avatar")]
    [InlineData("Custom")]
    [InlineData("!!!")]
    public void An_ascii_name_keeps_the_id_it_always_had(string name)
        => Assert.Equal(EnginePresets.Slugify(name), Themes.UserThemeId(name));

    [Fact]
    public void Two_Russian_names_get_two_ids_and_neither_is_game()
    {
        var night = Themes.UserThemeId("Ночь");
        var forest = Themes.UserThemeId("Лес");

        Assert.NotEqual(night, forest);
        Assert.NotEqual("game", night);
        Assert.NotEqual("game", forest);
    }

    [Fact]
    public void A_name_with_no_Latin_letters_reads_theme_and_a_short_hash()
        => Assert.Matches("^theme-[0-9a-f]{8}$", Themes.UserThemeId("夜间模式"));

    [Fact]
    public void A_mixed_name_keeps_its_Latin_part_and_differs_from_another_with_the_same_Latin_part()
    {
        var a = Themes.UserThemeId("Тема 2");
        var b = Themes.UserThemeId("Ночь 2");

        Assert.Matches("^2-[0-9a-f]{8}$", a);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void The_same_name_gets_the_same_id_so_importing_it_again_replaces_it_as_a_Latin_name_does()
    {
        Assert.Equal(Themes.UserThemeId("Ночь"), Themes.UserThemeId("Ночь"));
        Assert.Equal(Themes.UserThemeId("Ночь"), Themes.UserThemeId("  Ночь "));
    }

    [Fact]
    public void The_id_is_lower_case_because_the_loader_lower_cases_file_names()
    {
        var id = Themes.UserThemeId("Ночь");
        Assert.Equal(id.ToLowerInvariant(), id);
    }
}
