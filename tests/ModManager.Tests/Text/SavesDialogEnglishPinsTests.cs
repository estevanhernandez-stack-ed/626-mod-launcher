using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>
/// Pins the English of the saves dialog (L5, item 12) that the conversion ledger cannot hold: the counted phrases that
/// the old code built with a "s" suffix, at counts 0, 1, 2 and 21, and the sentences that take them as holes.
/// </summary>
public class SavesDialogEnglishPinsTests
{
    private static IReadOnlyDictionary<string, string> English()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Catalogs.AppCultures(dir!.FullName)["en-US"];
    }

    private static string Plural(string key, int n)
    {
        var category = Plurals.Category(CultureInfo.InvariantCulture, n);
        return string.Format(CultureInfo.InvariantCulture, English()[$"{key}_{category}"], n);
    }

    [Theory]
    [InlineData(0, "0 files", "0 mods")]
    [InlineData(1, "1 file", "1 mod")]
    [InlineData(2, "2 files", "2 mods")]
    [InlineData(21, "21 files", "21 mods")]
    public void The_counted_phrases_read_as_before(int n, string files, string mods)
    {
        Assert.Equal(files, Plural("Saves_FileCount", n));
        Assert.Equal(mods, Plural("Saves_ModCount", n));
    }

    [Theory]
    [InlineData(1, "1 sign-in file was left out - those are account tokens, not save data.")]
    [InlineData(2, "2 sign-in files were left out - those are account tokens, not save data.")]
    [InlineData(21, "21 sign-in files were left out - those are account tokens, not save data.")]
    public void The_left_out_sentence_agrees_with_its_count(int n, string expected)
        => Assert.Equal(expected, Plural("Saves_SignInLeftOut", n));

    [Theory]
    [InlineData(1, "1 is not installed here - the save will still load, but parts of it may not behave until you add them.")]
    [InlineData(2, "2 are not installed here - the save will still load, but parts of it may not behave until you add them.")]
    [InlineData(21, "21 are not installed here - the save will still load, but parts of it may not behave until you add them.")]
    public void The_missing_mods_sentence_agrees_with_its_count(int n, string expected)
        => Assert.Equal(expected, Plural("Saves_ModsNotInstalled", n));

    [Fact]
    public void The_packed_and_share_sentences_read_as_before()
    {
        var en = English();
        Assert.Equal("Packed 1 file (12 KB) and 2 mods.",
            string.Format(CultureInfo.InvariantCulture, en["Saves_Packed"], "1 file", "12 KB", "2 mods"));
        Assert.Equal("Packed Home to share - 3 files (1 MB). Your character was left out (1 file), so whoever loads this starts in your world as themselves.",
            string.Format(CultureInfo.InvariantCulture, en["Saves_SharePacked"], "Home", "3 files", "1 MB", "1 file"));
    }
}
