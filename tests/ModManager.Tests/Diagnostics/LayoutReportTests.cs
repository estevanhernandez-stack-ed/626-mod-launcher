using System.IO;
using System.Linq;
using ModManager.Core.Diagnostics;
using Xunit;

namespace ModManager.Tests.Diagnostics;

public class LayoutReportTests
{
    [Fact]
    public void Report_round_trips_as_camelCase()
    {
        var dir = Directory.CreateTempSubdirectory("mmb-layout-");
        try
        {
            var file = Path.Combine(dir.FullName, "r.json");
            var r = new LayoutReport("de-DE", "SettingsDialog", "1024x700",
                [new LayoutFinding(LayoutKinds.Cut, "SettingsNexusSignIn", "TextBlock", "Bei Nexus anmelden", 140, 100)]);
            r.Save(file);
            var json = File.ReadAllText(file);
            Assert.Contains("\"findings\"", json);
            Assert.Contains("\"needed\"", json);
            Assert.DoesNotContain("\"Findings\"", json);
            var back = LayoutReport.Load(file)!;
            Assert.Equal(r.Culture, back.Culture);
            Assert.Equal(r.Findings.Single(), back.Findings.Single());
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void A_torn_or_missing_report_loads_as_null()
    {
        var dir = Directory.CreateTempSubdirectory("mmb-layout-");
        try
        {
            Assert.Null(LayoutReport.Load(Path.Combine(dir.FullName, "none.json")));
            var torn = Path.Combine(dir.FullName, "torn.json");
            File.WriteAllText(torn, "{\"culture\":\"de");
            Assert.Null(LayoutReport.Load(torn));
        }
        finally { dir.Delete(true); }
    }

    [Theory]
    [InlineData("{\"culture\":\"de-DE\",\"surface\":\"S\",\"size\":\"1x1\",\"findings\":null}")]
    [InlineData("{\"culture\":\"de-DE\",\"surface\":\"S\",\"size\":\"1x1\"}")]
    [InlineData("{\"surface\":\"S\",\"size\":\"1x1\",\"findings\":[]}")]
    public void A_report_without_findings_loads_as_null(string json)
    {
        var dir = Directory.CreateTempSubdirectory("mmb-layout-");
        try
        {
            var file = Path.Combine(dir.FullName, "r.json");
            File.WriteAllText(file, json);
            Assert.Null(LayoutReport.Load(file));
        }
        finally { dir.Delete(true); }
    }
}
