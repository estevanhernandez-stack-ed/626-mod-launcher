namespace ModManager.Tests.Text;

/// <summary>
/// The L2 fence (docs/superpowers/specs/2026-12-13-l2-core-text-design.md): Core never puts an English literal in a
/// sentence a person reads; it asks CoreText. The count of prose-shaped literals per Core file must EQUAL the
/// baseline: a new sentence fails the day it is written, and each surface PR lowers its files' counts in the same
/// commit. Exit: zero outside the exempt list. On a mismatch the actual counts are written next to the temp folder's
/// core-prose-baseline.actual.txt; copy the lines you meant to change, never the whole file blind.
/// </summary>
public class CoreProseFenceTests
{
    /// <summary>English on purpose, with the reason. Spec, "What stays English".</summary>
    private static readonly Dictionary<string, string> Exempt = new(StringComparer.Ordinal)
    {
        ["src/ModManager.Core/GameDefinitionPrompt.cs"] = "an LLM prompt, tuned in English",
        ["src/ModManager.Core/ThemePrompt.cs"] = "an LLM prompt, tuned in English",
        ["src/ModManager.Core/Agent/AgentWriteRules.cs"] = "agent-only text, ruling D",
        ["src/ModManager.Core/AgentTool/DataRootProbe.cs"] = "agent-only text, ruling D",
        ["src/ModManager.Core/AgentTool/AgentToolInstall.cs"] = "agent-only text and a .cmd shim, ruling D",
    };

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string BaselinePath()
        => Path.Combine(RepoRoot(), "tests", "ModManager.Tests", "Text", "core-prose-baseline.txt");

    private static SortedDictionary<string, int> Actual(out int scanned)
    {
        var root = RepoRoot();
        var sep = Path.DirectorySeparatorChar;
        var files = Directory.EnumerateFiles(Path.Combine(root, "src", "ModManager.Core"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"))
            .ToList();
        scanned = files.Count;
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var f in files)
        {
            var rel = Path.GetRelativePath(root, f).Replace('\\', '/');
            if (Exempt.ContainsKey(rel)) continue;
            var n = CoreProseScanner.Count(File.ReadAllText(f));
            if (n > 0) counts[rel] = n;
        }
        return counts;
    }

    [Theory]
    [InlineData("Modding this game for online play can get your account banned.", true)]
    [InlineData("{first.Plugin} needs {first.Master}, which isn't turned on.", true)]
    [InlineData("BAN RISK", true)]
    [InlineData("Turn on {first.Master}", true)]
    [InlineData("MMM d", false)]
    [InlineData("patch-day", false)]
    [InlineData("StateStrip_BanRiskDetail", false)]
    [InlineData("{0} {1}", false)]
    [InlineData("games-manifest.json", false)]
    public void The_scanner_knows_prose_by_shape(string body, bool prose)
        => Assert.Equal(prose, CoreProseScanner.LooksLikeProse(body));

    [Fact]
    public void The_scanner_skips_what_is_not_shown_to_a_person()
    {
        const string source = """
            // "A comment that reads like a sentence."
            [Description("An attribute that reads like a sentence")]
            throw new ArgumentException("A guard clause for programmers only.");
            var x = "Kept English on purpose, see why."; // not-prose
            var y = "This one counts as a sentence.";
            var z = $"And {y} so does this one.";
            """;
        Assert.Equal(2, CoreProseScanner.Count(source));
    }

    [Fact]
    public void The_scanner_counts_a_planted_sentence()
        => Assert.Equal(1, CoreProseScanner.Count("var s = \"Two words here.\";"));

    [Theory]
    [InlineData("[Fact]", true)]
    [InlineData("[Theory]", true)]
    [InlineData("[InlineData(\"A sentence here.\")]", true)]
    [InlineData("[JsonPropertyName(\"x\")]", true)]
    [InlineData("[assembly: InternalsVisibleTo(\"A sentence here\")]", true)]
    [InlineData("[Description(", true)]
    [InlineData("[\"key\"] = \"A sentence here.\",", false)]
    [InlineData("[Key] = \"A sentence here.\",", false)]
    [InlineData("[SomeKey.Value] = \"A sentence here.\",", false)]
    public void Only_attribute_lines_are_skipped(string line, bool skipped)
        => Assert.Equal(skipped ? 0 : 1, CoreProseScanner.Count(line));

    [Fact]
    public void The_not_prose_marker_counts_only_as_a_trailing_comment()
    {
        Assert.Equal(1, CoreProseScanner.Count("var a = \"Mentions // not-prose inside the text.\";"));
        Assert.Equal(1, CoreProseScanner.Count("var a = \"Mentions // not-prose inside the text.\"; // a real comment"));
        Assert.Equal(0, CoreProseScanner.Count("var a = \"A kept sentence here.\"; // not-prose: reason with \"quotes\""));
    }

    /// <summary>
    /// The baseline is empty, so the fence passes when the scanner finds nothing. The exempt files hold English on
    /// purpose; a scanner that reads them as clean has stopped seeing prose, and the empty baseline would hide it.
    /// </summary>
    [Fact]
    public void The_scanner_still_finds_the_prose_in_the_exempt_files()
    {
        var root = RepoRoot();
        var found = Exempt.Keys.Sum(rel => CoreProseScanner.Count(File.ReadAllText(Path.Combine(root, rel))));
        Assert.True(found > 0, "The scanner reads the exempt English files as clean; it has stopped seeing prose.");
    }

    [Fact]
    public void Core_holds_exactly_the_baseline_of_English_sentences()
    {
        var actual = Actual(out var scanned);
        Assert.True(scanned >= 100, $"Scanned only {scanned} Core files; the walk is broken.");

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

        var diffs = actual.Keys.Union(baseline.Keys)
            .Select(k => (k, now: actual.GetValueOrDefault(k), was: baseline.GetValueOrDefault(k)))
            .Where(d => d.now != d.was)
            .Select(d => $"{d.k}: baseline {d.was}, now {d.now}")
            .ToList();

        if (diffs.Count > 0)
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "core-prose-baseline.actual.txt"), text);

        Assert.True(diffs.Count == 0,
            "English sentences in Core changed. A new one belongs in CoreStrings.resx via CoreText; a converted one "
            + "lowers its line in tests/ModManager.Tests/Text/core-prose-baseline.txt. " + string.Join("; ", diffs));
    }

    [Fact]
    public void Every_exempt_file_exists()
    {
        foreach (var path in Exempt.Keys)
            Assert.True(File.Exists(Path.Combine(RepoRoot(), path)), $"Exempt file is gone, drop it from the list: {path}");
    }
}
