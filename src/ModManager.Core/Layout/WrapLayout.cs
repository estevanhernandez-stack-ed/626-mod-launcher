namespace ModManager.Core.Layout;

/// <summary>Where one item goes: its line's top, and the line's height, so the item can align inside its line.</summary>
public readonly record struct WrapPlace(double X, double Y, double Width, double Height);

/// <summary>Where each line sits in the space: from the left edge, or ending at the right edge.</summary>
public enum WrapAlign { Left, Right }

public sealed record WrapResult(IReadOnlyList<WrapPlace> Places, double Width, double Height);

/// <summary>
/// The arithmetic behind the App's wrap panel: items left to right, and an item that would cross the edge starts the
/// next line. On one line it matches a horizontal StackPanel with the same spacing, so a row that fits in English looks
/// the same, and a longer translation wraps instead of running out of its parent.
/// </summary>
public static class WrapLayout
{
    /// <summary>How far past the edge an item may end and still count as fitting: layout rounding at a display scale
    /// other than 100% can leave a sum of child widths a hair above the width Measure reported.</summary>
    public const double Epsilon = 0.5;

    public static WrapResult Arrange(IReadOnlyList<(double Width, double Height)> sizes, double available,
        double horizontalSpacing, double verticalSpacing, WrapAlign align = WrapAlign.Left)
    {
        var x = new double[sizes.Count];
        var line = new int[sizes.Count];
        var lineHeights = new List<double>();
        var lineWidths = new List<double>();
        double cursor = 0, lineHeight = 0, widest = 0;
        var itemsOnLine = 0;

        for (var i = 0; i < sizes.Count; i++)
        {
            var (w, h) = sizes[i];
            if (w <= 0 && h <= 0) { x[i] = cursor; line[i] = lineHeights.Count; continue; }
            var start = itemsOnLine == 0 ? 0 : cursor + horizontalSpacing;
            if (itemsOnLine > 0 && start + w > available + Epsilon)
            {
                lineHeights.Add(lineHeight);
                lineWidths.Add(cursor);
                start = 0; lineHeight = 0; itemsOnLine = 0;
            }
            x[i] = start;
            line[i] = lineHeights.Count;
            cursor = start + w;
            lineHeight = Math.Max(lineHeight, h);
            widest = Math.Max(widest, cursor);
            itemsOnLine++;
        }
        if (itemsOnLine > 0) { lineHeights.Add(lineHeight); lineWidths.Add(cursor); }

        // Right: each line ends at the edge (the widest line's end when the space is unbounded), never left of 0.
        var edge = double.IsInfinity(available) ? widest : available;
        double Shift(int l) => align == WrapAlign.Right && lineWidths.Count > 0 ? Math.Max(0, edge - lineWidths[l]) : 0;

        var tops = new double[lineHeights.Count + 1];
        for (var l = 1; l <= lineHeights.Count; l++) tops[l] = tops[l - 1] + lineHeights[l - 1] + verticalSpacing;

        var places = new WrapPlace[sizes.Count];
        for (var i = 0; i < sizes.Count; i++)
        {
            var l = Math.Min(line[i], Math.Max(lineHeights.Count - 1, 0));
            var height = lineHeights.Count == 0 ? 0 : lineHeights[l];
            places[i] = new WrapPlace(x[i] + Shift(l), tops[l], sizes[i].Width, height);
        }
        var total = lineHeights.Count == 0 ? 0 : tops[lineHeights.Count] - verticalSpacing;
        return new WrapResult(places, widest, total);
    }
}
