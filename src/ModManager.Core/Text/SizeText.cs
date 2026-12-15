namespace ModManager.Core.Text;

/// <summary>A byte count for a person, one formatter for Core. Each unit is a whole-value key (number and unit in one
/// string), so a language can place the unit and use its own digits and separators. The number formats with the current
/// culture.</summary>
public static class SizeText
{
    public static string Human(long bytes)
    {
        double v = Math.Max(bytes, 0);
        var i = 0;
        while (v >= 1024 && i < 4) { v /= 1024; i++; }
        return i switch
        {
            0 => CoreText.Format("Size_B", v),
            1 => CoreText.Format("Size_KB", v),
            2 => CoreText.Format("Size_MB", v),
            3 => CoreText.Format("Size_GB", v),
            _ => CoreText.Format("Size_TB", v),
        };
    }

    /// <summary>Whole megabytes, grouped, for a space figure in a refusal.</summary>
    public static string WholeMegabytes(long bytes) => CoreText.Format("Size_MBWhole", bytes / 1024.0 / 1024.0);
}
