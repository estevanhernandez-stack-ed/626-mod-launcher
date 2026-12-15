using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>
/// Pins the English of the nine small dialogs (L5a) that the conversion ledger cannot hold: the plural families, and the
/// one family whose count sits ahead of an argument in the sentence. Each form is checked against the interpolation it
/// replaced, for 0, 1, 2 and 21.
/// </summary>
public class SmallDialogsEnglishPinsTests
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
    public void Adopt_reads_as_before_for_mods_and_for_loaders(int n)
    {
        Assert.Equal($"Adopt {n} mod{(n == 1 ? "" : "s")}", Plural("DiscoveryReview_AdoptMods", n));
        Assert.Equal($"Adopt {n} loader{(n == 1 ? "" : "s")}", Plural("DiscoveryReview_AdoptLoaders", n));
    }

    [Theory, MemberData(nameof(Counts))]
    public void Install_downloads_reads_as_before(int n)
        => Assert.Equal($"Install {n} download{(n == 1 ? "" : "s")}", Plural("DiscoveryReview_InstallDownloads", n));

    [Theory, MemberData(nameof(Counts))]
    public void Apply_changes_reads_as_before(int n)
        => Assert.Equal($"Apply {n} change{(n == 1 ? "" : "s")}", Plural("IdentifyReview_Apply", n));

    /// <summary>The count here is the number of warnings beyond the first one, so the call passes warnings.Count - 1.</summary>
    [Theory, MemberData(nameof(Counts))]
    public void The_theme_readability_note_reads_as_before(int more)
    {
        if (more == 0) // the caller picks the single-warning key when there is nothing more
        {
            Assert.Equal("Theme imported. Readability heads-up: low contrast",
                string.Format(CultureInfo.InvariantCulture, English()["NewTheme_ImportedWarning"], "low contrast"));
            return;
        }
        var count = more + 1; // warnings.Count
        Assert.Equal(
            $"Theme imported. Readability heads-up: low contrast (+{count - 1} more pair{(count > 2 ? "s" : "")})",
            Plural("NewTheme_ImportedWarningMore", more, "low contrast"));
    }
}
