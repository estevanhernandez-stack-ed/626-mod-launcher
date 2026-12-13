using System.Globalization;

namespace ModManager.Core.Text;

/// <summary>
/// CLDR cardinal plural categories for the shipped languages, integers only (counts here are never fractional).
/// Ported from RoRoRo's Plurals.cs (ROROROblox.App/Localization) and moved to Core so both Core and the App reach it.
/// A plural string is a family of keys, one per category a language needs; an unknown language uses English's split.
/// </summary>
public static class Plurals
{
    /// <summary>The categories each wave-one language must supply. Drives the L3 plural fence.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Required = new Dictionary<string, string[]>
    {
        ["en"] = ["one", "other"],
        ["de"] = ["one", "other"],
        ["ru"] = ["one", "few", "many"],
        ["zh"] = ["other"],
    };

    public static string Category(CultureInfo culture, long count)
    {
        var n = Math.Abs(count);
        var m10 = n % 10;
        var m100 = n % 100;
        return culture.TwoLetterISOLanguageName switch
        {
            "ru" => m10 == 1 && m100 != 11 ? "one"
                  : m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14) ? "few"
                  : "many",
            "zh" => "other",
            _ => n == 1 ? "one" : "other",
        };
    }
}
