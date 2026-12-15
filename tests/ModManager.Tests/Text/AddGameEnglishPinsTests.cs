using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>
/// Pins the English of the add-a-game dialog (L5, item 11) that the conversion ledger cannot hold: the Add button's
/// count family, whose singular has no hole in the source.
/// </summary>
public class AddGameEnglishPinsTests
{
    private static IReadOnlyDictionary<string, string> English()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Catalogs.AppCultures(dir!.FullName)["en-US"];
    }

    [Theory]
    [InlineData(1, "Add 1 game")]
    [InlineData(2, "Add 2 games")]
    [InlineData(21, "Add 21 games")]
    public void The_add_button_reads_as_before(int n, string expected)
    {
        var category = Plurals.Category(CultureInfo.InvariantCulture, n);
        Assert.Equal(expected, string.Format(CultureInfo.InvariantCulture, English()[$"AddGame_AddGames_{category}"], n));
    }
}
