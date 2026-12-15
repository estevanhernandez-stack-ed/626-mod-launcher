namespace ModManager.Tests.Text;

/// <summary>
/// The L3 XAML fence (docs/superpowers/specs, L3 mechanism): the App never puts an English sentence in XAML; it uses
/// x:Uid and a Resources.resw key. The count of prose-shaped display literals per .xaml file must EQUAL the baseline,
/// so a new sentence fails the day it is written and each surface PR lowers its file's line in the same commit.
/// Exit (L5): the baseline is empty. Regenerate with MMB_UPDATE_BASELINE=1; on a mismatch the actual counts are
/// written to the temp folder's app-xaml-prose-baseline.actual.txt.
/// </summary>
public class XamlProseFenceTests
{
    private const string Root =
        "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" "
        + "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">{0}</Grid>";

    private static int Count(string fragment) => XamlProseScanner.Count(string.Format(Root, fragment));

    [Theory]
    [InlineData("<TextBlock Text=\"Show tips again\" />")]
    [InlineData("<Button AutomationProperties.Name=\"Open the guide\" />")]
    [InlineData("<ContentDialog CloseButtonText=\"Not now please\" />")]
    [InlineData("<TextBlock>Two words here</TextBlock>")]
    [InlineData("<Run>Made by people</Run>")]
    [InlineData("<Hyperlink>the license text</Hyperlink>")]
    public void The_scanner_counts_a_planted_sentence(string fragment)
        => Assert.Equal(1, Count(fragment));

    [Theory]
    [InlineData("<TextBlock Text=\"{x:Bind Name}\" />")]
    [InlineData("<TextBlock Text=\"OK\" />")]
    [InlineData("<TextBlock x:Uid=\"Foo\" />")]
    [InlineData("<Border Tag=\"Not a display attribute\" />")]
    public void The_scanner_passes_what_is_not_a_sentence(string fragment)
        => Assert.Equal(0, Count(fragment));

    [Fact]
    public void CountAll_sees_a_one_word_label_that_Count_cannot()
    {
        const string label = "<Button Content=\"Apply\" />";
        Assert.Equal(0, Count(label));
        Assert.Equal(1, XamlProseScanner.CountAll(string.Format(Root, label)));
    }

    [Theory]
    [InlineData("<TextBlock Text=\"{x:Bind Name}\" />")]
    [InlineData("<TextBlock Text=\"\u2014\" />")]
    [InlineData("<TextBlock Text=\"12\" />")]
    [InlineData("<Border Tag=\"Apply\" />")]
    public void CountAll_skips_bindings_and_values_with_no_letters(string fragment)
        => Assert.Equal(0, XamlProseScanner.CountAll(string.Format(Root, fragment)));

    [Fact]
    public void CountAll_counts_a_sentence_too()
        => Assert.Equal(1, XamlProseScanner.CountAll(string.Format(Root, "<TextBlock>Two words here</TextBlock>")));

    // L3c is done: SettingsDialog.xaml holds no display literal. The About credits are built in code from one
    // sentence (Settings_Credits), so the Run text the spec once kept in XAML is gone.
    [Fact]
    public void Settings_holds_no_display_literals()
        => Assert.Equal(0, XamlProseScanner.CountAll(
            File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "SettingsDialog.xaml"))));

    [Fact]
    public void The_scanner_reads_x_Uid_values()
        => Assert.Equal(new[] { "Foo", "Bar" },
            XamlProseScanner.Uids(string.Format(Root, "<TextBlock x:Uid=\"Foo\" /><Button x:Uid=\"Bar\" />")));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string BaselinePath()
        => Path.Combine(RepoRoot(), "tests", "ModManager.Tests", "Text", "app-xaml-prose-baseline.txt");

    internal static List<string> XamlFiles(string root)
    {
        var sep = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(Path.Combine(root, "src", "ModManager.App"), "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"))
            .ToList();
    }

    [Fact]
    public void The_App_holds_exactly_the_baseline_of_English_sentences_in_XAML()
    {
        var root = RepoRoot();
        var files = XamlFiles(root);
        Assert.True(files.Count >= 20, $"Scanned only {files.Count} XAML files; the walk is broken.");

        var actual = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var f in files)
        {
            var n = XamlProseScanner.Count(File.ReadAllText(f));
            if (n > 0) actual[Path.GetRelativePath(root, f).Replace('\\', '/')] = n;
        }

        var text = string.Join("\n", actual.Select(kv => $"{kv.Key}\t{kv.Value}")) + "\n";
        if (Environment.GetEnvironmentVariable("MMB_UPDATE_BASELINE") == "1")
        {
            File.WriteAllText(BaselinePath(), text);
            return;
        }

        var baseline = File.ReadAllLines(BaselinePath())
            .Where(l => l.Length > 0)
            .Select(l => l.Split('\t'))
            .ToDictionary(p => p[0], p => int.Parse(p[1]), StringComparer.Ordinal);

        // Today's truth: L5 drives the sum to 0, and then this floor becomes an exempt-file floor like Core's.
        Assert.True(baseline.Values.Sum() > 0, "The baseline is empty; XAML still holds English, or the scanner is blind.");

        var diffs = actual.Keys.Union(baseline.Keys)
            .Select(k => (k, now: actual.GetValueOrDefault(k), was: baseline.GetValueOrDefault(k)))
            .Where(d => d.now != d.was)
            .Select(d => $"{d.k}: baseline {d.was}, now {d.now}")
            .ToList();

        if (diffs.Count > 0)
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "app-xaml-prose-baseline.actual.txt"), text);

        Assert.True(diffs.Count == 0,
            "English sentences in XAML changed. A new one belongs in Strings/en-US/Resources.resw via x:Uid; a converted "
            + "one lowers its line in tests/ModManager.Tests/Text/app-xaml-prose-baseline.txt. " + string.Join("; ", diffs));
    }

    [Fact]
    public void Every_x_Uid_in_XAML_has_a_key_in_the_English_table()
    {
        var root = RepoRoot();
        var uids = XamlFiles(root).SelectMany(f => XamlProseScanner.Uids(File.ReadAllText(f))).Distinct().ToList();
        var cultures = Catalogs.AppCultures(root);
        Assert.True(cultures.ContainsKey("en-US"), "Strings/en-US/Resources.resw is missing.");
        var problems = CatalogFences.UidsWithoutKeys(uids, cultures["en-US"].Keys.ToList());
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }
}
