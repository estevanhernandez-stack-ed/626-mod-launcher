using System.Globalization;
using ModManager.Core.Diagnostics;

namespace L10n;

/// <summary>Compares layout reports with the layout baseline. Exit 0 none new, 1 new findings, 2 bad input.</summary>
public static class LayoutCheck
{
    public static (int Exit, IReadOnlyList<string> Lines) Run(string reportsFolder, string baselineFile)
    {
        var files = Directory.Exists(reportsFolder)
            ? Directory.GetFiles(reportsFolder, "*.json", SearchOption.AllDirectories)
            : [];
        if (files.Length == 0) return (2, [$"no layout reports in {reportsFolder}"]);

        var reports = new List<LayoutReport>();
        foreach (var file in files)
        {
            var r = LayoutReport.Load(file);
            if (r is null) return (2, [$"torn report: {file}"]);
            reports.Add(r);
        }

        IReadOnlyList<BaselineLine> baseline;
        try { baseline = LayoutBaseline.Parse(File.Exists(baselineFile) ? File.ReadAllText(baselineFile) : ""); }
        catch (FormatException e) { return (2, [e.Message]); }

        var lines = LayoutBaseline.New(reports, baseline)
            .Select(x => string.Join('\t', x.Report.Culture, x.Report.Surface, x.Report.Size, x.Finding.Kind, x.Finding.Id,
                Num(x.Finding.Needed) + ">" + Num(x.Finding.Actual), x.Finding.Text))
            .Order(StringComparer.Ordinal)
            .ToList();
        return (lines.Count == 0 ? 0 : 1, lines);
    }

    private static string Num(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);
}
