namespace ModManager.Core.Diagnostics;

public sealed record TextMeasure(bool IsTrimmed, bool Wraps, double LiveWidth, double LiveHeight,
    double CloneWidth, double CloneHeightAtLiveWidth, double Right, double Bottom, double? ClipRight, double? ClipBottom);

/// <summary>Turns one text element's measurements into layout findings.</summary>
public static class LayoutRules
{
    public const double Tolerance = 1.0;

    public static IReadOnlyList<(string Kind, double Needed, double Actual)> Classify(TextMeasure m)
    {
        var found = new List<(string Kind, double Needed, double Actual)>();
        if (m.IsTrimmed)
            found.Add((LayoutKinds.Trimmed, m.CloneWidth, m.LiveWidth));
        else if (!m.Wraps && m.CloneWidth > m.LiveWidth + Tolerance)
            found.Add((LayoutKinds.Cut, m.CloneWidth, m.LiveWidth));
        else if (m.Wraps && m.CloneHeightAtLiveWidth > m.LiveHeight + Tolerance)
            found.Add((LayoutKinds.Overflow, m.CloneHeightAtLiveWidth, m.LiveHeight));

        if (m.ClipRight is { } cr && m.Right > cr + Tolerance)
            found.Add((LayoutKinds.Outside, m.Right, cr));
        else if (m.ClipBottom is { } cb && m.Bottom > cb + Tolerance)
            found.Add((LayoutKinds.Outside, m.Bottom, cb));
        return found;
    }
}
