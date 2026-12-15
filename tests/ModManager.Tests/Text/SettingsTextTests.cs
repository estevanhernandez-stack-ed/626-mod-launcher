using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>
/// Pins the English of the plural families in the first half of SettingsDialog.xaml.cs (the archive, restore and hold
/// text). A family whose original read <c>{n} game{(n == 1 ? "" : "s")}</c> cannot be ledgered by hole position, so each
/// form is checked against the original interpolation, for 0, 1, 2 and 21.
/// </summary>
public class SettingsTextTests
{
    private static IReadOnlyDictionary<string, string> English()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Catalogs.AppCultures(dir!.FullName)["en-US"];
    }

    /// <summary>What Loc.Plural does in English: the form the count picks, formatted with the count first.</summary>
    private static string Plural(string key, long n, params object[] args)
    {
        var value = English()[$"{key}_{Plurals.Category(CultureInfo.InvariantCulture, n)}"];
        return string.Format(CultureInfo.InvariantCulture, value, [n, .. args]);
    }

    public static IEnumerable<object[]> Counts() => [[0], [1], [2], [21]];

    [Theory, MemberData(nameof(Counts))]
    public void Backed_up_reads_as_before(int n)
        => Assert.Equal(
            $"Backed up {n} game{(n == 1 ? "" : "s")} - 1,234 files, 3.5 MB.",
            Plural("Settings_ArchiveBackedUp", n, Plural("Settings_FileCount", 1234), "3.5 MB"));

    /// <summary>The English singular is a known wart ("1 files"), kept on purpose; an L6 carry.</summary>
    [Theory, MemberData(nameof(Counts))]
    public void File_count_reads_as_before(int x)
        => Assert.Equal($"{x:N0} files", Plural("Settings_FileCount", x));

    [Theory, MemberData(nameof(Counts))]
    public void Sign_in_files_left_out_reads_as_before(int n)
        => Assert.Equal(
            $"{n} sign-in file{(n == 1 ? " was" : "s were")} left out.",
            Plural("Settings_ArchiveSignInLeftOut", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_left_out_phrases_read_as_before(int c)
    {
        Assert.Equal($"{c} sign-in file{(c == 1 ? "" : "s")} (account tokens, not save data)", Plural("Settings_ArchiveLeftCredential", c));
        Assert.Equal($"{c} character file{(c == 1 ? "" : "s")}", Plural("Settings_ArchiveLeftCharacter", c));
        Assert.Equal($"{c} identifying file{(c == 1 ? "" : "s")}", Plural("Settings_ArchiveLeftPersonal", c));
    }

    [Theory, MemberData(nameof(Counts))]
    public void The_confirm_reads_as_before(int n)
        => Assert.Equal($"Confirm — overwrite files for {n} game{(n == 1 ? "" : "s")}", Plural("Settings_ArchiveConfirmOverwrite", n));

    [Theory, MemberData(nameof(Counts))]
    public void Kept_reads_as_before(int kept)
        => Assert.Equal(
            $"Kept {kept} game{(kept == 1 ? "" : "s")} (2 KB). "
            + English()["Settings_ArchiveKeptNext"] + " " + English()["Settings_ArchiveKeptClose"],
            string.Join(" ", Plural("Settings_ArchiveKept", kept, "2 KB"),
                English()["Settings_ArchiveKeptNext"], English()["Settings_ArchiveKeptClose"]));

    [Fact]
    public void No_value_in_the_table_carries_a_leading_or_trailing_space()
        => Assert.All(English().Where(kv => kv.Key.StartsWith("Settings_", StringComparison.Ordinal)),
            kv => Assert.Equal(kv.Value.Trim(), kv.Value));
}
