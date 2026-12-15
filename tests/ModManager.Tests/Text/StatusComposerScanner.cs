using System.Text;
using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>Finds the status-line composers in a source file and what each one reads (L8a). A composer is the
/// <c>() =&gt;</c> passed to a status setter or to <c>HeldText.From</c> / <c>HeldText.Over</c>, a <c>status = () =&gt;</c>
/// local, or the lambda <c>WithReloadFailure</c> returns. A composer must capture values only: never a field, <c>this</c>,
/// <c>ViewModel.</c>, an instance member of the class it sits in, or a named control.</summary>
internal static class StatusComposerScanner
{
    private static readonly Regex Starts = new(
        @"(?:\b(?:SetStatus|SetStatusOver|AmbientStatus|AnswerStatus|RefreshThenSayAsync)|\bHeldText\.(?:From|Over))\(\s*(?<l>\(\)\s*=>)"
        + @"|\bstatus\s*=\s*(?<l>\(\)\s*=>)"
        + @"|\bWithReloadFailure\([^)]*\)\s*=>\s*(?<l>\(\)\s*=>)");

    // An instance member's declaration: access and other modifiers, a type, the name, then what follows a name.
    private static readonly Regex Declaration = new(
        @"^\s*(?:\[[^\]]*\]\s*)*(?<mods>(?:(?:public|private|protected|internal|readonly|partial|override|virtual|async|new|required|sealed|static|const|event|volatile)\s+)+)"
        + @"(?<type>[\w<>\[\]?,.() ]+?)\s+(?<name>[A-Za-z_]\w*)\s*(?:<[^>]*>)?\s*(?:\{|=>|=|;|\()",
        RegexOptions.Multiline);

    private static readonly Regex XName = new(@"\bx:Name=""(?<n>\w+)""");

    /// <summary>Every composer body in <paramref name="source"/>, from its <c>() =&gt;</c> to the end of the expression.</summary>
    public static IEnumerable<(int Line, string Body)> Bodies(string source)
    {
        foreach (Match m in Starts.Matches(source))
        {
            var l = m.Groups["l"];
            var end = EndOfExpression(source, l.Index + l.Length);
            yield return (source[..l.Index].Count(c => c == '\n') + 1, source[l.Index..end]);
        }
    }

    /// <summary>The instance members a class declares in <paramref name="source"/>: fields, properties and methods,
    /// static and const ones left out. Parsed, because the App cannot load in a headless test.</summary>
    public static HashSet<string> InstanceMembers(string source)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Declaration.Matches(source))
        {
            var mods = m.Groups["mods"].Value;
            if (Regex.IsMatch(mods, @"\b(static|const|event)\b")) continue;
            if (Regex.IsMatch(m.Groups["type"].Value, @"^(class|record|struct|enum|interface|delegate)\b")) continue;
            names.Add(m.Groups["name"].Value);
        }
        return names;
    }

    /// <summary>The <c>x:Name</c>s a XAML file declares: each is a field of its class.</summary>
    public static HashSet<string> NamedControls(string xaml)
        => XName.Matches(xaml).Select(m => m.Groups["n"].Value).ToHashSet(StringComparer.Ordinal);

    /// <summary>What a composer body reads that it must not, one entry per kind found. String literals and comments
    /// are ignored. An identifier after a dot is a member of something else, and "Name =" is an initializer.</summary>
    public static IEnumerable<string> BadCaptures(string body, IReadOnlySet<string> members)
    {
        var code = StripLiterals(body);
        if (Regex.IsMatch(code, @"(?<![\w.])_[a-z]\w*")) yield return "a field";
        if (Regex.IsMatch(code, @"\bthis\.")) yield return "this";
        if (Regex.IsMatch(code, @"(?<![\w.])ViewModel\.")) yield return "ViewModel.";
        foreach (Match m in Regex.Matches(code, @"(?<![\w.@])(?<n>[A-Za-z]\w*)\b(?!\s*=(?![=>]))"))
            if (members.Contains(m.Groups["n"].Value)) yield return "member " + m.Groups["n"].Value;
    }

    // Where an expression that starts at i ends: a close bracket it did not open, or a comma or semicolon at its own level.
    private static int EndOfExpression(string s, int i)
    {
        var depth = 0;
        for (; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '"' || c == '\'') { i = SkipLiteral(s, i); continue; }
            if (c == '/' && i + 1 < s.Length && (s[i + 1] == '/' || s[i + 1] == '*')) { i = SkipComment(s, i); continue; }
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') { if (depth == 0) return i; depth--; }
            else if (c is ',' or ';' && depth == 0) return i;
        }
        return s.Length;
    }

    // Index of the closing quote of the literal that opens at i. A verbatim string (@ before it) escapes with "".
    private static int SkipLiteral(string s, int i)
    {
        var quote = s[i];
        var verbatim = quote == '"' && i > 0 && (s[i - 1] == '@' || (i > 1 && s[i - 2] == '@' && s[i - 1] == '$'));
        for (var j = i + 1; j < s.Length; j++)
        {
            if (!verbatim && s[j] == '\\') { j++; continue; }
            if (s[j] != quote) continue;
            if (verbatim && j + 1 < s.Length && s[j + 1] == '"') { j++; continue; }
            return j;
        }
        return s.Length - 1;
    }

    private static int SkipComment(string s, int i)
    {
        if (s[i + 1] == '/') { var nl = s.IndexOf('\n', i); return nl < 0 ? s.Length - 1 : nl; }
        var close = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
        return close < 0 ? s.Length - 1 : close + 1;
    }

    private static string StripLiterals(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '"' || c == '\'') { i = SkipLiteral(s, i); sb.Append("\"\""); continue; }
            if (c == '/' && i + 1 < s.Length && (s[i + 1] == '/' || s[i + 1] == '*')) { i = SkipComment(s, i); sb.Append(' '); continue; }
            sb.Append(c);
        }
        return sb.ToString();
    }
}
