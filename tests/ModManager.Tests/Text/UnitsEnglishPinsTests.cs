using System.Globalization;
using ModManager.Core;
using ModManager.Core.RestorePoints;
using ModManager.Core.Transport;

namespace ModManager.Tests.Text;

/// <summary>The English of the sizes, relative times and shown dates (L6 Task 7), pinned before they move into the table.
/// Tests run under the invariant culture.</summary>
public class UnitsEnglishPinsTests
{
    private static IReadOnlyDictionary<string, string> English()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Catalogs.AppCultures(dir!.FullName)["en-US"];
    }

    // A relative time: the key's family when it has one, else the plain key.
    private static string Ago(string key, long n)
    {
        var en = English();
        var plural = $"{key}_{ModManager.Core.Text.Plurals.Category(CultureInfo.InvariantCulture, n)}";
        var value = en.TryGetValue(plural, out var p) ? p : en[key];
        return string.Format(CultureInfo.InvariantCulture, value, n);
    }

    [Theory]
    [InlineData("Library_RecencyMinutes", 0, "0 min ago")]
    [InlineData("Library_RecencyMinutes", 1, "1 min ago")]
    [InlineData("Library_RecencyMinutes", 2, "2 min ago")]
    [InlineData("Library_RecencyMinutes", 59, "59 min ago")]
    [InlineData("Library_RecencyHours", 1, "1 hr ago")]
    [InlineData("Library_RecencyHours", 2, "2 hr ago")]
    [InlineData("Library_RecencyHours", 23, "23 hr ago")]
    [InlineData("Library_RecencyMonths", 1, "1 mo ago")]
    [InlineData("Library_RecencyMonths", 11, "11 mo ago")]
    [InlineData("Library_RecencyYears", 1, "1 yr ago")]
    [InlineData("Library_RecencyYears", 2, "2 yr ago")]
    public void Relative_times_read_as_before(string key, long n, string expected)
        => Assert.Equal(expected, Ago(key, n));

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1, "1 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1_048_576, "1 MB")]
    [InlineData(26_633_011, "25.4 MB")]
    [InlineData(2_147_483_648, "2 GB")]
    public void Both_size_formatters_agree_at_the_common_scales(long bytes, string expected)
    {
        Assert.Equal(expected, SaveFolderSummary.Human(bytes));
        Assert.Equal(expected, ProfileReportText.Human(bytes));
    }

    [Fact]
    public void A_terabyte_reads_as_TB()
        => Assert.Equal("1 TB", ProfileReportText.Human(1L << 40));

    // DataDirMove.Mb, seen through the refusal sentence: whole megabytes, grouped.
    [Theory]
    [InlineData(524_288L, "0")]                  // 0.5 MB: .NET rounds half to even; the rounding bug is filed apart
    [InlineData(1_048_576L, "1")]
    [InlineData(1_294_336_000L, "1,234")]        // 1234.375 MB
    public void The_refusal_names_whole_megabytes(long bytes, string mb)
    {
        var space = new SpaceCheck.Result(false, bytes, bytes, @"D:\");
        var msg = DataDirMove.SpaceRefusal(bytes, space)!;
        Assert.Equal($@"Moving {mb} MB to D:\ needs {mb} MB free, and there is {mb} MB. Free up some space and try again.", msg);
    }

    [Fact]
    public void The_restore_point_stamp_reads_as_a_shown_date()
    {
        var msg = SafeClearSummary.SuccessMessage(new SafeClearResult(Ok: true, RefusedReason: null, RestorePointTimestamp: "20260820-120000", PerGameSheetPaths: System.Array.Empty<string>(), Warnings: System.Array.Empty<string>()));
        Assert.Contains("Saved a restore point from 08/20/2026 12:00.", msg);
    }
}
