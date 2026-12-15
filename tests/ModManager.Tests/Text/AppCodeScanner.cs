using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>
/// Finds every string literal holding a letter in App C# source that is not a Loc key and not marked. Stricter than
/// <see cref="CoreProseScanner"/>, which counts sentences by shape: a surface is done when this reaches 0, one-word
/// labels included. Skipped: comment lines, lines marked // not-prose, Argument*Exception lines, and the first argument
/// of a Loc.Get, Loc.Format or Loc.Plural call. Raw """ strings are blanked, newlines kept so line numbers hold.
/// </summary>
internal static class AppCodeScanner
{
    private static readonly Regex RawString = new("\"\"\"[\\s\\S]*?\"\"\"", RegexOptions.Compiled);
    private static readonly Regex Literal = new("(?:\\$@|@\\$|\\$|@)?\"((?:[^\"\\\\\\r\\n]|\\\\.)*)\"", RegexOptions.Compiled);
    private static readonly Regex ArgumentThrow = new(@"\bArgument\w*Exception\b", RegexOptions.Compiled);
    private static readonly Regex LocKey = new(@"\bLoc\s*\.\s*(?:Get|Format|Plural)\s*\(\s*$", RegexOptions.Compiled);
    private static readonly Regex Letter = new(@"\p{L}", RegexOptions.Compiled);

    private static readonly Regex Escape = new(@"\\.", RegexOptions.Compiled);

    /// <summary>The line up to a real trailing // (one outside a string literal).</summary>
    internal static string CutTrailingComment(string line)
    {
        var inString = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inString && c == '\\') { i++; continue; }
            if (c == '"') inString = !inString;
            else if (!inString && c == '/' && i + 1 < line.Length && line[i + 1] == '/') return line[..i];
        }
        return line;
    }

    public static IReadOnlyList<(int Line, string Literal)> Unkeyed(string source)
    {
        var blanked = RawString.Replace(source, m => "\"\"" + new string('\n', m.Value.Count(c => c == '\n')));
        var found = new List<(int, string)>();
        var lines = blanked.Split('\n');
        for (var n = 0; n < lines.Length; n++)
        {
            var line = lines[n].Trim();
            if (line.StartsWith("//") || line.StartsWith('*') || line.StartsWith("/*")) continue;
            if (CoreProseScanner.HasMarker(line) || ArgumentThrow.IsMatch(line)) continue;
            line = CutTrailingComment(line);
            foreach (Match m in Literal.Matches(line))
            {
                if (!Letter.IsMatch(Escape.Replace(m.Groups[1].Value, ""))) continue;
                // The first argument of a Loc call: the key. It may open on the previous line.
                var before = line[..m.Index];
                if (before.Length == 0 && n > 0) before = lines[n - 1].TrimEnd();
                if (LocKey.IsMatch(before)) continue;
                found.Add((n + 1, m.Groups[1].Value));
            }
        }
        return found;
    }
}
