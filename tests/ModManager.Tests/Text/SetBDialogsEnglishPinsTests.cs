using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>
/// Pins the English of the set B surfaces (L5, item 6) that the conversion ledger cannot hold: the plural families, and
/// the branch pairs whose arguments differ from the interpolation they replaced. Each form is checked against that
/// interpolation, for 0, 1, 2 and 21.
/// </summary>
public class SetBDialogsEnglishPinsTests
{
    private static IReadOnlyDictionary<string, string> English()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Catalogs.AppCultures(dir!.FullName)["en-US"];
    }

    private static string Plural(string key, long n, params object[] args)
    {
        var value = English()[$"{key}_{Plurals.Category(CultureInfo.InvariantCulture, n)}"];
        return string.Format(CultureInfo.InvariantCulture, value, [n, .. args]);
    }

    private static string Text(string key, params object[] args)
        => string.Format(CultureInfo.InvariantCulture, English()[key], args);

    public static IEnumerable<object[]> Counts() => [[0], [1], [2], [21]];

    [Theory, MemberData(nameof(Counts))]
    public void A_save_counts_its_characters_as_before(int n)
        => Assert.Equal(n == 1 ? "1 character" : $"{n} characters", Plural("SaveOffer_Characters", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_save_offer_detail_picks_come_or_comes_as_before(int characters)
    {
        const string label = "Reforged";
        var who = "Tarnished";
        var expected = $"Copy your {label} save over? {who} {(characters > 1 ? "come" : "comes")} with it. Your {label} save stays as it is.";
        var key = characters > 1 ? "SaveOffer_DetailMany" : "SaveOffer_DetailOne";
        Assert.Equal(expected, Text(key, label, who, label));
    }

    [Theory, MemberData(nameof(Counts))]
    public void The_updates_row_count_reads_as_before(int n)
        => Assert.Equal(n == 1 ? "1 UPDATE" : $"{n} UPDATES", Plural("UpdatesView_RowCount", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_updates_total_reads_as_before(int n)
        => Assert.Equal(n == 1 ? "1 update" : $"{n:N0} updates", Plural("UpdatesView_Count", n));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(21)]
    public void The_unchecked_note_reads_as_before(int n)
        => Assert.Equal(n == 1
                ? "1 game has never been checked, so it isn't listed here. Open it and hit Refresh to find out."
                : $"{n} games have never been checked, so they aren't listed here. Open one and hit Refresh to find out.",
            Plural("UpdatesView_Unchecked", n));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(21)]
    public void The_empty_body_with_unchecked_games_reads_as_before(int n)
        => Assert.Equal(
            $"Every game 626 has checked is on its latest known version. {n} "
            + $"{(n == 1 ? "game has" : "games have")} never been checked — open one and hit Refresh to include it.",
            Plural("UpdatesView_EmptyUnchecked", n));
}
