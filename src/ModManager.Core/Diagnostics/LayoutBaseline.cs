namespace ModManager.Core.Diagnostics;

public sealed record BaselineLine(string Culture, string Surface, string Kind, string Id, string Reason);

/// <summary>The layout findings accepted on purpose, each with its reason.</summary>
public static class LayoutBaseline
{
    private const string AnyCulture = "*"; // not-prose: layout report token

    public static IReadOnlyList<BaselineLine> Parse(string text)
    {
        var lines = new List<BaselineLine>();
        var n = 0;
        foreach (var raw in text.Split('\n'))
        {
            n++;
            var line = raw.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
            var f = line.Split('\t');
            if (f.Length != 5 || string.IsNullOrWhiteSpace(f[4]))
                throw new FormatException($"layout baseline line {n}: need 5 tab fields with a reason"); // not-prose: layout report token
            lines.Add(new BaselineLine(f[0], f[1], f[2], f[3], f[4]));
        }
        return lines;
    }

    public static IReadOnlyList<(LayoutReport Report, LayoutFinding Finding)> New(
        IEnumerable<LayoutReport> reports, IReadOnlyList<BaselineLine> baseline)
    {
        var result = new List<(LayoutReport, LayoutFinding)>();
        foreach (var r in reports)
            foreach (var f in r.Findings)
                if (!baseline.Any(b =>
                        (b.Culture == AnyCulture || string.Equals(b.Culture, r.Culture, StringComparison.Ordinal))
                        && string.Equals(b.Surface, r.Surface, StringComparison.Ordinal)
                        && string.Equals(b.Kind, f.Kind, StringComparison.Ordinal)
                        && string.Equals(b.Id, f.Id, StringComparison.Ordinal)))
                    result.Add((r, f));
        return result;
    }
}
