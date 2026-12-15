using L10n;
using ModManager.Core.Diagnostics;

namespace ModManager.Tests.L10n;

public class LayoutCheckTests
{
    private static string Temp() => Directory.CreateTempSubdirectory("layoutcheck").FullName;

    private static LayoutReport Report(params LayoutFinding[] findings) =>
        new("de-DE", "SettingsDialog", "1024x700", findings);

    [Fact]
    public void A_clean_report_against_an_empty_baseline_exits_0()
    {
        var dir = Temp();
        try
        {
            Report().Save(Path.Combine(dir, "a.json"));
            var baseline = Path.Combine(dir, "baseline.txt");
            File.WriteAllText(baseline, "");
            var (exit, lines) = LayoutCheck.Run(dir, baseline);
            Assert.Equal(0, exit);
            Assert.Empty(lines);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_finding_not_on_the_baseline_exits_1_with_one_line()
    {
        var dir = Temp();
        try
        {
            var reports = Path.Combine(dir, "reports");
            Directory.CreateDirectory(reports);
            Report(new LayoutFinding("cut", "SettingsNexusSignIn", "Button", "Bei Nexus anmelden", 140, 100))
                .Save(Path.Combine(reports, "a.json"));
            var baseline = Path.Combine(dir, "baseline.txt");
            File.WriteAllText(baseline, "");
            var (exit, lines) = LayoutCheck.Run(reports, baseline);
            Assert.Equal(1, exit);
            Assert.Equal(["de-DE\tSettingsDialog\t1024x700\tcut\tSettingsNexusSignIn\t140>100\tBei Nexus anmelden"], lines);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_finding_on_the_baseline_is_accepted()
    {
        var dir = Temp();
        try
        {
            var reports = Path.Combine(dir, "reports");
            Directory.CreateDirectory(reports);
            Report(new LayoutFinding("cut", "SettingsNexusSignIn", "Button", "x", 140.5, 100))
                .Save(Path.Combine(reports, "a.json"));
            var baseline = Path.Combine(dir, "baseline.txt");
            File.WriteAllText(baseline, "de-DE\tSettingsDialog\tcut\tSettingsNexusSignIn\ton purpose\n");
            Assert.Equal(0, LayoutCheck.Run(reports, baseline).Exit);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void An_empty_folder_exits_2()
    {
        var dir = Temp();
        try
        {
            var baseline = Path.Combine(dir, "baseline.txt");
            File.WriteAllText(baseline, "");
            var reports = Path.Combine(dir, "reports");
            Directory.CreateDirectory(reports);
            var (exit, lines) = LayoutCheck.Run(reports, baseline);
            Assert.Equal(2, exit);
            Assert.Single(lines);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_torn_report_exits_2_and_names_the_file()
    {
        var dir = Temp();
        try
        {
            var reports = Path.Combine(dir, "reports");
            Directory.CreateDirectory(reports);
            var torn = Path.Combine(reports, "torn.json");
            File.WriteAllText(torn, "{ \"culture\": \"de-D");
            var baseline = Path.Combine(dir, "baseline.txt");
            File.WriteAllText(baseline, "");
            var (exit, lines) = LayoutCheck.Run(reports, baseline);
            Assert.Equal(2, exit);
            Assert.Contains(torn, Assert.Single(lines));
        }
        finally { Directory.Delete(dir, true); }
    }
    [Fact]
    public void A_report_whose_probe_failed_on_elements_exits_1_with_one_line()
    {
        var dir = Temp();
        try
        {
            var reports = Path.Combine(dir, "reports");
            Directory.CreateDirectory(reports);
            // The probe's report: LayoutReport's fields plus its counts under "probe". No findings, so only the count fails it.
            File.WriteAllText(Path.Combine(reports, "a.json"),
                """{"culture":"de-DE","surface":"SettingsDialog","size":"1024x700","findings":[],"probe":{"measured":40,"covered":2,"offscreen":3,"failed":2,"zeroClones":0}}""");
            var baseline = Path.Combine(dir, "baseline.txt");
            File.WriteAllText(baseline, "");
            var (exit, lines) = LayoutCheck.Run(reports, baseline);
            Assert.Equal(1, exit);
            Assert.Equal(["de-DE SettingsDialog 1024x700 probe failed on 2 elements"], lines);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_report_whose_probe_failed_on_nothing_is_clean()
    {
        var dir = Temp();
        try
        {
            var reports = Path.Combine(dir, "reports");
            Directory.CreateDirectory(reports);
            File.WriteAllText(Path.Combine(reports, "a.json"),
                """{"culture":"de-DE","surface":"SettingsDialog","size":"1024x700","findings":[],"probe":{"measured":40,"covered":2,"offscreen":3,"failed":0,"zeroClones":0}}""");
            var baseline = Path.Combine(dir, "baseline.txt");
            File.WriteAllText(baseline, "");
            Assert.Equal(0, LayoutCheck.Run(reports, baseline).Exit);
        }
        finally { Directory.Delete(dir, true); }
    }
}
