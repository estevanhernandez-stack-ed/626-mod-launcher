using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>
/// Finds English sentences written as literals in C# source, by SHAPE: RoRoRo's fence banned a member name
/// (string Message) and seven composers slipped past it. A literal counts as prose when, with its {holes} and escapes
/// removed, it holds at least two words of two or more letters and a space. Skipped: comment lines, attribute lines,
/// argument-exception throws (programmer errors), lines marked // not-prose, and raw """ strings (config templates).
/// </summary>
internal static class CoreProseScanner
{
    private static readonly Regex RawString = new("\"\"\"[\\s\\S]*?\"\"\"", RegexOptions.Compiled);
    private static readonly Regex Literal = new("(?:\\$@|@\\$|\\$|@)?\"((?:[^\"\\\\\\r\\n]|\\\\.)*)\"", RegexOptions.Compiled);
    private static readonly Regex Hole = new(@"\{[^{}]*\}", RegexOptions.Compiled);
    private static readonly Regex Escape = new(@"\\.", RegexOptions.Compiled);
    private static readonly Regex Word = new("[A-Za-z]{2,}", RegexOptions.Compiled);
    private static readonly Regex ArgumentThrow = new(@"\bArgument\w*Exception\b", RegexOptions.Compiled);

    // An attribute: [Name], [Name(...)], [target: Name(...)], [A, B(...)], or a multi-line one opening [Name(.
    // An index initializer ([\"key\"] = ..., [Key] = ...) never matches: it does not start with an identifier
    // followed by ( or by a closing ] at the end of the line.
    private static readonly Regex Attribute = new(
        @"^\[\s*(?:\w+\s*:\s*)?[A-Za-z_][\w.]*\s*(?:(?:\(.*\))?\s*(?:,.*)?\]\s*$|\((?!.*\]\s*=))",
        RegexOptions.Compiled);

    private const string Marker = "// not-prose";

    // The marker counts only as a real trailing comment: an even number of unescaped quotes before it.
    internal static bool HasMarker(string line)
    {
        for (var i = line.IndexOf(Marker, StringComparison.Ordinal); i >= 0; i = line.IndexOf(Marker, i + 1, StringComparison.Ordinal))
        {
            var quotes = 0;
            for (var j = 0; j < i; j++)
                if (line[j] == '"' && (j == 0 || line[j - 1] != '\\')) quotes++;
            if (quotes % 2 == 0) return true;
        }
        return false;
    }

    public static bool LooksLikeProse(string body)
    {
        var text = Escape.Replace(Hole.Replace(body, " "), " ");
        return text.Contains(' ') && Word.Matches(text).Count >= 2;
    }

    public static int Count(string source)
    {
        var count = 0;
        foreach (var raw in RawString.Replace(source, "\"\"").Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("//") || line.StartsWith("*") || line.StartsWith("/*") || Attribute.IsMatch(line)) continue;
            if (HasMarker(line) || ArgumentThrow.IsMatch(line)) continue;
            foreach (Match m in Literal.Matches(line))
                if (LooksLikeProse(m.Groups[1].Value)) count++;
        }
        return count;
    }
}
