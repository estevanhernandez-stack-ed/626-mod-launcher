using System.Globalization;

namespace ModManager.Core.Text;

/// <summary>Dates a person reads, in the culture's own order with the month shortened. English keeps
/// "Dec 15" and "Dec 15, 2026" exactly. Built from the culture's patterns, never a fixed English format.</summary>
public static class DisplayDates
{
    // The invariant culture (tests, the agent tool) keeps the old English formats: its own patterns give
    // "Jan 05" and "05 Jan 2027", which no person should read.
    public static string MonthDay(DateTime local, CultureInfo culture) =>
        local.ToString(culture.Name.Length == 0 ? "MMM d" : Shorten(culture.DateTimeFormat.MonthDayPattern), culture); // not-prose: date format

    public static string Date(DateTime local, CultureInfo culture) =>
        local.ToString(culture.Name.Length == 0 ? "MMM d, yyyy" : Shorten(WithoutWeekday(culture.DateTimeFormat.LongDatePattern)), culture); // not-prose: date format

    // "MMMM" becomes "MMM"; a lone "MMM" or "M" is left as it is.
    private static string Shorten(string pattern) => pattern.Replace("MMMM", "MMM", StringComparison.Ordinal);

    // Drops "dddd" and the separator that joins it ("dddd, " in en-US and de-DE, "dddd" at the end in zh-Hans).
    private static string WithoutWeekday(string pattern)
    {
        var p = pattern.Replace("dddd, ", "", StringComparison.Ordinal)
                       .Replace(", dddd", "", StringComparison.Ordinal)
                       .Replace("dddd", "", StringComparison.Ordinal);
        return p.Trim(' ', ',');
    }
}
