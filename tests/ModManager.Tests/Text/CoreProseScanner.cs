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
            if (line.StartsWith("//") || line.StartsWith("*") || line.StartsWith("/*") || line.StartsWith("[")) continue;
            if (line.Contains("// not-prose") || ArgumentThrow.IsMatch(line)) continue;
            foreach (Match m in Literal.Matches(line))
                if (LooksLikeProse(m.Groups[1].Value)) count++;
        }
        return count;
    }
}
