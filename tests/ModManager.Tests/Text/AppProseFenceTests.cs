namespace ModManager.Tests.Text;

/// <summary>
/// The L3 C# fence, sibling of <see cref="XamlProseFenceTests"/>: the App never puts an English sentence in C#; it asks
/// Loc. The count of prose-shaped literals per .cs file under src/ModManager.App must EQUAL the baseline, so a new
/// sentence fails the day it is written and each surface PR lowers its file's line in the same commit. Regenerate with
/// MMB_UPDATE_BASELINE=1, for inspection only; on a mismatch the actual counts go to the temp folder's
/// app-prose-baseline.actual.txt.
/// </summary>
public class AppProseFenceTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string BaselinePath()
        => Path.Combine(RepoRoot(), "tests", "ModManager.Tests", "Text", "app-prose-baseline.txt");

    internal static List<string> CsFiles(string root)
    {
        var sep = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(Path.Combine(root, "src", "ModManager.App"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"))
            .ToList();
    }

    [Fact]
    public void The_scanner_counts_a_planted_sentence_and_honours_the_marker()
    {
        var dir = Path.Combine(Path.GetTempPath(), "mmb-app-prose-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var planted = Path.Combine(dir, "Planted.cs");
            File.WriteAllText(planted, "var s = \"Two words here.\";\n");
            Assert.Equal(1, CoreProseScanner.Count(File.ReadAllText(planted)));
            File.WriteAllText(planted, "var s = \"Two words here.\"; // not-prose: test\n");
            Assert.Equal(0, CoreProseScanner.Count(File.ReadAllText(planted)));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void The_App_holds_exactly_the_baseline_of_English_sentences_in_C_sharp()
    {
        var root = RepoRoot();
        var files = CsFiles(root);
        Assert.True(files.Count >= 50, $"Scanned only {files.Count} App .cs files; the walk is broken.");

        var actual = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var f in files)
        {
            var n = CoreProseScanner.Count(File.ReadAllText(f));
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

        // The exit: L5 drove the sum to 0 with the services. A blind scanner is caught by the planted-sentence test above,
        // so an empty baseline now means the App C# holds no English, and the diff below holds it there.

        var diffs = actual.Keys.Union(baseline.Keys)
            .Select(k => (k, now: actual.GetValueOrDefault(k), was: baseline.GetValueOrDefault(k)))
            .Where(d => d.now != d.was)
            .Select(d => $"{d.k}: baseline {d.was}, now {d.now}")
            .ToList();

        if (diffs.Count > 0)
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "app-prose-baseline.actual.txt"), text);

        Assert.True(diffs.Count == 0,
            "English sentences in App C# changed. A new one belongs in Strings/en-US/Resources.resw via Loc; a converted "
            + "one lowers its line in tests/ModManager.Tests/Text/app-prose-baseline.txt. " + string.Join("; ", diffs));
    }
}
