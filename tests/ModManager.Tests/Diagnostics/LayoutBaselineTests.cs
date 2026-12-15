using System;
using ModManager.Core.Diagnostics;
using Xunit;

namespace ModManager.Tests.Diagnostics;

public class LayoutBaselineTests
{
    private static LayoutReport Report(string culture, string surface, params LayoutFinding[] f) => new(culture, surface, "1280x800", f);
    private static LayoutFinding F(string kind, string id) => new(kind, id, "TextBlock", "x", 2, 1);

    [Fact]
    public void A_baselined_finding_is_not_new_and_matches_on_all_four_fields()
    {
        var baseline = LayoutBaseline.Parse("# comment\nde-DE\tMainWindow\ttrimmed\tModRow.Foo\tdata, trims by design\n");
        var reports = new[]
        {
            Report("de-DE", "MainWindow", F("trimmed", "ModRow.Foo")),   // baselined
            Report("ru-RU", "MainWindow", F("trimmed", "ModRow.Foo")),   // other culture
            Report("de-DE", "LibraryView", F("trimmed", "ModRow.Foo")),  // other surface
            Report("de-DE", "MainWindow", F("cut", "ModRow.Foo")),       // other kind
            Report("de-DE", "MainWindow", F("trimmed", "ModRow.Bar")),   // other id
        };
        Assert.Equal(4, LayoutBaseline.New(reports, baseline).Count);
    }

    [Fact]
    public void A_line_without_a_reason_is_refused() =>
        Assert.Throws<FormatException>(() => LayoutBaseline.Parse("de-DE\tMainWindow\ttrimmed\tModRow.Foo\t\n"));

    [Fact]
    public void A_star_culture_matches_every_culture()
    {
        var baseline = LayoutBaseline.Parse("*\tMainWindow\ttrimmed\tModRow.Foo\tdata, trims by design\n");
        Assert.Empty(LayoutBaseline.New([Report("zh-Hans", "MainWindow", F("trimmed", "ModRow.Foo"))], baseline));
    }
}
