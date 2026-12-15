using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>
/// Pins the English of the game setup dialog (L5, item 10) that the conversion ledger cannot hold: the mod count family
/// (whose singular has no hole in the source) and the location branches, each checked against the string it replaced.
/// </summary>
public class GameSetupEnglishPinsTests
{
    private static IReadOnlyDictionary<string, string> English()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Catalogs.AppCultures(dir!.FullName)["en-US"];
    }

    private static string Format(string key, params object[] args)
        => string.Format(CultureInfo.InvariantCulture, English()[key], args);

    public static IEnumerable<object[]> Counts() => [[1], [2], [21]];

    /// <summary>Zero has its own key ("None."), so the family is read for 1 and up.</summary>
    [Theory, MemberData(nameof(Counts))]
    public void The_mods_found_line_reads_as_before(int n)
    {
        var category = Plurals.Category(CultureInfo.InvariantCulture, n);
        Assert.Equal(n == 1 ? "1 mod." : $"{n} mods.", Format($"GameSetup_ModCount_{category}", n));
        Assert.Equal("None.", English()["GameSetup_ModsNone"]);
    }

    [Theory]
    [InlineData(false, null, true, "p (added by the launcher, not declared)")]
    [InlineData(false, null, false, "p (added by the launcher, not declared) (this folder doesn't exist)")]
    [InlineData(true, "old", true, "p (corrected from old by the game's definition)")]
    [InlineData(true, "old", false, "p (corrected from old by the game's definition) (this folder doesn't exist)")]
    [InlineData(true, null, false, "p (this folder doesn't exist)")]
    public void A_declared_location_reads_as_before(bool declared, string? was, bool exists, string expected)
    {
        var key = !declared
            ? (exists ? "GameSetup_LocationAdded" : "GameSetup_LocationAddedMissing")
            : was is not null
                ? (exists ? "GameSetup_LocationCorrected" : "GameSetup_LocationCorrectedMissing")
                : "GameSetup_LocationMissing";
        Assert.Equal(expected, Format(key, "p", was ?? ""));
    }
}
