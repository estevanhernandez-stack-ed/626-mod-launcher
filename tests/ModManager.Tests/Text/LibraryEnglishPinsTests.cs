using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>
/// Pins the English of the library home (L5, item 9) that the conversion ledger cannot hold: the plural families and the
/// branch that folded two sentences into one family. Each form is checked against the interpolation it replaced, for 0, 1, 2
/// and 21.
/// </summary>
public class LibraryEnglishPinsTests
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

    private static string Get(string key, params object[] args)
        => string.Format(CultureInfo.InvariantCulture, English()[key], args);

    public static IEnumerable<object[]> Counts() => [[0], [1], [2], [21]];

    [Theory, MemberData(nameof(Counts))]
    public void The_update_badge_reads_as_before(int n)
        => Assert.Equal(n == 1 ? "1 UPDATE" : $"{n} UPDATES", Plural("Library_UpdateBadge", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_update_badge_tooltip_reads_as_before(int n)
        => Assert.Equal(n == 1
                ? "1 mod has an update available. Open the game to review it."
                : $"{n} mods have updates available. Open the game to review them.",
            Plural("Library_UpdateBadgeTip", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_updates_entry_reads_as_before(int n)
        => Assert.Equal(n == 1 ? "1 update" : $"{n} updates", Plural("Library_UpdatesEntry", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_updates_entry_tooltip_reads_as_before(int n)
        => Assert.Equal(n == 1
                ? "1 mod across your library has a newer version. Open the list to see which."
                : $"{n} mods across your library have newer versions. Open the list to see which.",
            Plural("Library_UpdatesEntryTip", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_check_notice_reads_as_before(int n)
        => Assert.Equal(n == 1
                ? "626 found 1 thing to fix in your library."
                : $"626 found {n} things to fix in your library.",
            Plural("Library_CheckNotice", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_quiet_fix_line_reads_as_before(int n)
    {
        // The row view-model returns "" for 0 before it asks the table; 0 is kept here to pin the "other" form.
        const string sentence = "Reforged launches through the Xbox app.";
        var names = "A, B";
        var expected = n == 1 ? $"626 corrected 1 game: {sentence}" : $"626 corrected {n} games: {names}.";
        Assert.Equal(expected, n == 1 ? Get("Library_CheckFixedSingle", sentence) : Plural("Library_CheckFixed", n, names));
    }

    [Theory, MemberData(nameof(Counts))]
    public void The_mod_state_reads_as_before(int mods)
    {
        // The row view-model says "No mods" for 0 and asks the table for the rest.
        if (mods == 0) return;
        Assert.Equal($"{mods} mod{(mods == 1 ? "" : "s")} · 3 on", Plural("Library_ModState", mods, 3));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(21)]
    [InlineData(29)]
    public void The_days_ago_reads_as_before(int days)
        => Assert.Equal($"{days} day{(days == 1 ? "" : "s")} ago", Plural("Library_RecencyDays", days));
}
