using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace ModManager.Tests.Text;

/// <summary>
/// scripts/apply-xaml-manifest.ps1 takes the writer's conversion manifest and lands its rows in the App ledger, lowers the
/// XAML baseline, and reports the sites the writer staged. Every case works on temp copies and passes explicit paths: the
/// real ledger and baseline are never touched. The fixture is a slice of the writer's real dry run on 626.
/// </summary>
public class ApplyXamlManifestTests : IDisposable
{
    private const string HintBar = "src/ModManager.App/HintBar.xaml";
    private const string CharacterEdit = "src/ModManager.App/CharacterEditDialog.xaml";
    private const string MainWindow = "src/ModManager.App/MainWindow.xaml";
    private const string ToolsPanel = "src/ModManager.App/Tools/ToolsPanel.xaml";
    private const string Settings = "src/ModManager.App/SettingsDialog.xaml";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "apply-manifest-" + Guid.NewGuid().ToString("N"));

    public ApplyXamlManifestTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string FixtureManifest()
        => Path.Combine(RepoRoot(), "tests", "ModManager.Tests", "Text", "Fixtures", "xaml-manifest.json");

    private string Temp(string name) => Path.Combine(_dir, name);

    private string Ledger(string text)
    {
        var p = Temp("ledger.txt");
        File.WriteAllText(p, text, new UTF8Encoding(false));
        return p;
    }

    private string Baseline(string text)
    {
        var p = Temp("baseline.txt");
        File.WriteAllText(p, text, new UTF8Encoding(false));
        return p;
    }

    private static (int Exit, string Output) Run(params string[] args)
    {
        var psi = new ProcessStartInfo("pwsh")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-File");
        psi.ArgumentList.Add(Path.Combine(RepoRoot(), "scripts", "apply-xaml-manifest.ps1"));
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var err = p.StandardError.ReadToEndAsync();
        var output = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, output + err.Result);
    }

    private const string OneSection =
        "# The ledger.\r\n# " + Settings + "\r\nSettingsTitle.Text\tSettings\r\n";

    [Fact]
    public void Rows_land_under_file_headers_as_key_tab_literal_in_manifest_order()
    {
        var ledger = Ledger(OneSection);
        var (exit, output) = Run("-Manifest", FixtureManifest(), "-Ledger", ledger, "-NoBaseline");
        Assert.True(exit == 0, output);

        var text = File.ReadAllText(ledger);
        Assert.StartsWith(OneSection, text);
        Assert.DoesNotContain("\n", text.Replace("\r\n", ""));
        var lines = text.Split("\r\n");
        Assert.Equal("", lines[^1]);

        var tail = lines.Skip(3).Where(l => l.Length > 0).ToList();
        Assert.Equal(
        [
            "# " + HintBar,
            "HintBarGuideLink.Content\tLearn more",
            "HintBarDismissButton.Content\tGot it",
            "# " + CharacterEdit,
            "CharacterEditSaveEdit.PrimaryButtonText\tSave edit",
            "CharacterEditSaveEdit.CloseButtonText\tCancel",
            "CharacterEditSaveEdit.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name\tEdit character",
            "# " + MainWindow,
            "MenuRedetect.Text\tRe-detect launchers &amp; frameworks",
            "# " + ToolsPanel,
            "ToolsTOOLS.Text\tTOOLS",
            "ToolsConfigure.Text\tConfigure…",
        ], tail);
    }

    [Fact]
    public void The_ledger_lines_it_writes_pass_the_ledger_check_against_the_decoded_table()
    {
        var ledger = Ledger(OneSection);
        Assert.Equal(0, Run("-Manifest", FixtureManifest(), "-Ledger", ledger, "-NoBaseline").Exit);

        var table = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["SettingsTitle.Text"] = "Settings",
            ["HintBarGuideLink.Content"] = "Learn more",
            ["HintBarDismissButton.Content"] = "Got it",
            ["CharacterEditSaveEdit.PrimaryButtonText"] = "Save edit",
            ["CharacterEditSaveEdit.CloseButtonText"] = "Cancel",
            ["CharacterEditSaveEdit.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name"] = "Edit character",
            ["MenuRedetect.Text"] = "Re-detect launchers & frameworks",
            ["ToolsTOOLS.Text"] = "TOOLS",
            ["ToolsConfigure.Text"] = "Configure…",
        };
        Assert.Empty(AppConversionLedgerTests.Problems(File.ReadAllLines(ledger), table));
    }

    [Fact]
    public void A_file_that_already_has_a_header_gets_its_rows_inside_that_section()
    {
        var ledger = Ledger(
            "# " + HintBar + "\r\nHintBarOld.Content\tOld\r\n# " + Settings + "\r\nSettingsTitle.Text\tSettings\r\n");
        Assert.Equal(0, Run("-Manifest", FixtureManifest(), "-Ledger", ledger, "-NoBaseline").Exit);

        var lines = File.ReadAllLines(ledger);
        var hint = Array.IndexOf(lines, "# " + HintBar);
        Assert.Equal(1, lines.Count(l => l == "# " + HintBar));
        Assert.Equal("HintBarOld.Content\tOld", lines[hint + 1]);
        Assert.Equal("HintBarGuideLink.Content\tLearn more", lines[hint + 2]);
        Assert.Equal("HintBarDismissButton.Content\tGot it", lines[hint + 3]);
        Assert.Equal("# " + Settings, lines[hint + 4]);
    }

    [Fact]
    public void A_key_already_in_the_ledger_with_another_literal_is_refused_and_nothing_is_written()
    {
        var before = OneSection + "# " + HintBar + "\r\nHintBarGuideLink.Content\tSomething else\r\n";
        var ledger = Ledger(before);
        var baselineBefore = "src/ModManager.App/HintBar.xaml\t2\r\n";
        var baseline = Baseline(baselineBefore);
        var counts = Temp("counts.json");
        File.WriteAllText(counts, "{\"" + HintBar + "\":0}");

        var (exit, output) = Run("-Manifest", FixtureManifest(), "-Ledger", ledger, "-Baseline", baseline,
            "-BaselineCounts", counts);

        Assert.NotEqual(0, exit);
        Assert.Contains("HintBarGuideLink.Content", output);
        Assert.Equal(before, File.ReadAllText(ledger));
        Assert.Equal(baselineBefore, File.ReadAllText(baseline));
    }

    [Fact]
    public void A_key_repeated_inside_the_manifest_is_refused_and_nothing_is_written()
    {
        var node = JsonNode.Parse(File.ReadAllText(FixtureManifest()))!;
        var rows = node["rows"]!.AsArray();
        rows.Add(JsonNode.Parse(rows[0]!.ToJsonString()));
        var manifest = Temp("dup.json");
        File.WriteAllText(manifest, node.ToJsonString());

        var ledger = Ledger(OneSection);
        var (exit, output) = Run("-Manifest", manifest, "-Ledger", ledger, "-NoBaseline");

        Assert.NotEqual(0, exit);
        Assert.Contains("HintBarGuideLink.Content", output);
        Assert.Equal(OneSection, File.ReadAllText(ledger));
    }

    [Fact]
    public void A_manifest_that_is_not_the_writers_object_is_refused()
    {
        var manifest = Temp("bare-array.json");
        File.WriteAllText(manifest, "[{\"key\":\"A.Text\",\"literal\":\"A\",\"file\":\"x.xaml\"}]");
        var ledger = Ledger(OneSection);

        var (exit, output) = Run("-Manifest", manifest, "-Ledger", ledger, "-NoBaseline");

        Assert.NotEqual(0, exit);
        Assert.Contains("rows", output);
        Assert.Equal(OneSection, File.ReadAllText(ledger));
    }

    [Fact]
    public void The_second_run_on_the_same_manifest_changes_nothing()
    {
        var ledger = Ledger(OneSection);
        var baseline = Baseline(
            HintBar + "\t2\r\n" + CharacterEdit + "\t6\r\n" + MainWindow + "\t3\r\n" + ToolsPanel + "\t4\r\n");
        var counts = Temp("counts.json");
        File.WriteAllText(counts, "{\"" + HintBar + "\":0,\"" + CharacterEdit + "\":2}");

        var first = Run("-Manifest", FixtureManifest(), "-Ledger", ledger, "-Baseline", baseline, "-BaselineCounts", counts);
        Assert.True(first.Exit == 0, first.Output);
        var ledgerAfter = File.ReadAllBytes(ledger);
        var baselineAfter = File.ReadAllBytes(baseline);

        var second = Run("-Manifest", FixtureManifest(), "-Ledger", ledger, "-Baseline", baseline, "-BaselineCounts", counts);

        Assert.True(second.Exit == 0, second.Output);
        Assert.Equal(ledgerAfter, File.ReadAllBytes(ledger));
        Assert.Equal(baselineAfter, File.ReadAllBytes(baseline));
        Assert.Contains("0 row(s) added", second.Output);
    }

    [Fact]
    public void Baseline_counts_lower_or_remove_the_named_files_and_leave_the_rest_alone()
    {
        var baseline = Baseline(
            "src/ModManager.App/AddGameDialog.xaml\t42\r\n" + CharacterEdit + "\t6\r\n" + HintBar + "\t2\r\n"
            + MainWindow + "\t3\r\n");
        var counts = Temp("counts.json");
        File.WriteAllText(counts, "{\"" + HintBar + "\":0,\"" + CharacterEdit + "\":2}");

        var (exit, output) = Run("-Manifest", FixtureManifest(), "-Ledger", Ledger(OneSection), "-Baseline", baseline,
            "-BaselineCounts", counts);

        Assert.True(exit == 0, output);
        Assert.Equal(
            "src/ModManager.App/AddGameDialog.xaml\t42\r\n" + CharacterEdit + "\t2\r\n" + MainWindow + "\t3\r\n",
            File.ReadAllText(baseline));
    }

    [Fact]
    public void The_staged_report_lists_each_staged_site_and_the_totals_by_reason()
    {
        var report = Temp("staged.txt");
        var ledger = Ledger(OneSection);

        var (exit, output) = Run("-Manifest", FixtureManifest(), "-Ledger", ledger, "-NoBaseline",
            "-Report", report);

        Assert.True(exit == 0, output);
        var text = File.ReadAllText(report);
        foreach (var shown in new[] { output, text })
        {
            Assert.Contains("3 site(s)", shown);
            Assert.Contains("uid-collision: 3", shown);
            Assert.Contains("src/ModManager.App/GameSetupDialog.xaml:22", shown);
            Assert.Contains("src/ModManager.App/LibraryView.xaml:83", shown);
            Assert.Contains("src/ModManager.App/Tools/ToolsPanel.xaml:116", shown);
            Assert.Contains("Click to launch.", shown);
        }
        Assert.DoesNotContain("Click to launch.", File.ReadAllText(ledger));
    }
}
