using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class UiLanguageListTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Theory]
    [InlineData("en-US", "English")]
    [InlineData("de-DE", "Deutsch")]
    [InlineData("ru-RU", "Русский")]
    [InlineData("zh-Hans", "简体中文")]
    public void Each_table_culture_is_named_in_its_own_language(string tag, string name)
        => Assert.Equal(name, UiLanguage.NativeName(tag));

    [Fact]
    public void Every_culture_with_an_App_table_has_its_own_name()
    {
        foreach (var culture in Catalogs.AppCultures(RepoRoot()).Keys)
            Assert.True(UiLanguage.HasOwnName(culture), $"{culture} has no entry in UiLanguage.NativeName");
    }

    [Fact]
    public void The_table_list_puts_English_first_then_the_rest_in_order_and_skips_what_is_not_a_culture()
        => Assert.Equal(["en-US", "de-DE", "ru-RU", "zh-Hans"],
            UiLanguage.TableCultures(["zh-Hans", "de-DE", "runtimes", "ru-RU", "xx", ""]));

    [Fact]
    public void The_App_and_Core_tables_name_the_same_cultures()
    {
        var root = RepoRoot();
        Assert.Equal(Catalogs.AppCultures(root).Keys.Order(StringComparer.Ordinal),
                     Catalogs.CoreCultures(root).Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_build_output_lists_every_culture_with_a_table()
    {
        // The test project references Core, so its output holds the same satellite folders the App's does.
        var expected = UiLanguage.TableCultures(Catalogs.CoreCultures(RepoRoot()).Keys);
        Assert.Equal(expected, UiLanguage.TableCulturesIn(AppContext.BaseDirectory));
    }

    [Fact]
    public void A_folder_that_cannot_be_read_gives_the_shipped_list()
        => Assert.Equal(UiLanguage.Shipped, UiLanguage.TableCulturesIn(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));

    [Theory]
    [InlineData("de", "de-DE")]
    [InlineData("de-AT", "de-DE")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("zh-TW", null)]
    [InlineData("fr-FR", null)]
    [InlineData(null, null)]
    public void Listed_matches_a_tag_to_its_list_entry(string? tag, string? expected)
        => Assert.Equal(expected, UiLanguage.Listed(tag, ["en-US", "de-DE", "ru-RU", "zh-Hans"]));
}
