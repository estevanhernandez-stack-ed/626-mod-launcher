using System.Text.RegularExpressions;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Every literal L2 moved out of Core, beside the key it became. The table's English, with its {0} {1} holes
/// replaced by the literal's own holes in order, must equal the literal: the byte-identity proof for text no test can
/// reach without a real game folder. The reviewer checks that each literal appears as a removed line in the diff.</summary>
public class ConversionLedgerTests
{
    // An escaped brace, or a table hole {n}, {n,align}, {n:spec}, {n,align:spec}.
    private static readonly Regex TableToken = new(@"\{\{|\}\}|\{(\d+)(,-?\d+)?(:[^}]*)?\}", RegexOptions.Compiled);

    // A backslash a C# escape would use. A real resx value never needs one: it would display the backslash.
    private static readonly Regex PastedEscape = new(@"\\[""\\nrt0u']", RegexOptions.Compiled);

    /// <summary>The index just past the string or char literal that starts at <paramref name="i"/>, honouring
    /// backslash escapes. Throws when it never closes.</summary>
    private static int SkipLiteral(string s, int i)
    {
        var quote = s[i];
        for (var j = i + 1; j < s.Length; j++)
        {
            if (s[j] == '\\') { j++; continue; }
            if (s[j] == quote) return j + 1;
        }
        throw new FormatException($"unterminated {quote} literal in: {s}");
    }

    /// <summary>The literal split into text runs and interpolation holes (holes verbatim, braces included). Throws on an
    /// unterminated hole, a lone brace in text, or an escape it cannot decode.</summary>
    internal static List<(bool IsHole, string Text)> Segments(string literal)
    {
        var segs = new List<(bool, string)>();
        var text = new System.Text.StringBuilder();
        void Flush() { if (text.Length > 0) { segs.Add((false, text.ToString())); text.Clear(); } }
        for (var i = 0; i < literal.Length; i++)
        {
            var c = literal[i];
            if (c == '{' && i + 1 < literal.Length && literal[i + 1] == '{') { text.Append('{'); i++; }
            else if (c == '}' && i + 1 < literal.Length && literal[i + 1] == '}') { text.Append('}'); i++; }
            else if (c == '}') throw new FormatException($"lone }} in: {literal}");
            else if (c == '{')
            {
                Flush();
                var start = i; var depth = 0;
                for (; i < literal.Length; i++)
                {
                    var d = literal[i];
                    if (d is '"' or '\'') { i = SkipLiteral(literal, i) - 1; continue; }
                    if (d == '{') depth++;
                    else if (d == '}' && --depth == 0) break;
                }
                if (i >= literal.Length) throw new FormatException($"unterminated hole in: {literal}");
                segs.Add((true, literal[start..(i + 1)]));
            }
            else if (c == '\\')
            {
                if (++i >= literal.Length) throw new FormatException($"trailing backslash in: {literal}");
                switch (literal[i])
                {
                    case '"': text.Append('"'); break;
                    case '\\': text.Append('\\'); break;
                    case '\'': text.Append('\''); break;
                    case 'n': text.Append('\n'); break;
                    case 't': text.Append('\t'); break;
                    case 'r': text.Append('\r'); break;
                    case '0': text.Append('\0'); break;
                    case 'u':
                        text.Append((char)Convert.ToInt32(literal.Substring(i + 1, 4), 16)); i += 4; break;
                    default: throw new FormatException($"cannot decode \\{literal[i]} in: {literal}");
                }
            }
            else text.Append(c);
        }
        Flush();
        return segs;
    }

    internal static List<string> Holes(string literal)
        => Segments(literal).Where(s => s.IsHole).Select(s => s.Text).ToList();

    /// <summary>What the literal displays once the compiler has run: text decoded, holes left as written.</summary>
    internal static string Decode(string literal) => string.Concat(Segments(literal).Select(s => s.Text));

    /// <summary>The alignment (",5") and format spec (":N0") of a hole as written, each "" when absent. The first colon
    /// outside parentheses and quotes starts the spec, so a parenthesised conditional's colon is not one.</summary>
    internal static (string Align, string Spec) Parts(string hole)
    {
        var body = hole[1..^1];
        int depth = 0, colon = -1, comma = -1;
        for (var i = 0; i < body.Length && colon < 0; i++)
        {
            var c = body[i];
            if (c is '"' or '\'') { i = SkipLiteral(body, i) - 1; continue; }
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (depth == 0 && c == ',') comma = i;
            else if (depth == 0 && c == ':') colon = i;
        }
        var head = colon < 0 ? body : body[..colon];
        var spec = colon < 0 ? "" : body[colon..];
        var align = "";
        if (comma >= 0 && int.TryParse(head[(comma + 1)..].Trim(), out var a)) align = "," + a;
        return (align, spec);
    }

    /// <summary>The table value, as string.Format would show it, with each {n} replaced by the literal's n-th hole.
    /// The table is never unescaped. A table that string.Format would reject or that carries a pasted C# escape, a hole
    /// count that differs from the literal's, or a hole whose alignment or spec differs, renders as a marker that cannot
    /// equal the decoded literal.</summary>
    internal static string Render(string tableValue, string literal)
    {
        var holes = Holes(literal);
        if (PastedEscape.IsMatch(tableValue)) return "<<table holds a pasted C# escape>>";
        if (TableToken.Replace(tableValue, "").AsSpan().IndexOfAny('{', '}') >= 0)
            return "<<table holds a brace string.Format would reject>>";
        var count = TableToken.Matches(tableValue).Count(m => m.Groups[1].Success);
        if (count != holes.Count) return $"<<table has {count} holes, literal has {holes.Count}>>";
        return TableToken.Replace(tableValue, m =>
        {
            if (!m.Groups[1].Success) return m.Value == "{{" ? "{" : "}";
            var n = int.Parse(m.Groups[1].Value);
            if (n >= holes.Count) return $"<<missing hole {n}>>";
            var (align, spec) = Parts(holes[n]);
            var tAlign = m.Groups[2].Success ? "," + int.Parse(m.Groups[2].Value.TrimStart(',')) : "";
            var tSpec = m.Groups[3].Success ? m.Groups[3].Value : "";
            return tAlign == align && tSpec == spec ? holes[n] : $"<<format {tAlign}{tSpec} vs {holes[n]}>>";
        });
    }

    [Theory]
    [InlineData("Couldn't move {0}.", "Couldn't move {name}.", true)]
    [InlineData("{0} of {1}", "{done} of {total}", true)]
    [InlineData("{1} of {0}", "{done} of {total}", false)]
    [InlineData("{0:N0} files", "{count:N0} files", true)]
    [InlineData("{0} files", "{count:N0} files", false)]
    [InlineData("Couldnt move {0}.", "Couldn't move {name}.", false)]
    // Conditional with quotes and a colon: no spec, so a plain {0} matches; a spec in the table does not.
    [InlineData("{0} files", "{(n == 1 ? \"a\" : \"b\")} files", true)]
    [InlineData("{0:N0} files", "{(n == 1 ? \"a\" : \"b\")} files", false)]
    [InlineData("{0:N0}", "{(n == 1 ? \"a\" : \"b\"):N0}", true)]
    [InlineData("{0}", "{(n == 1 ? \"a\" : \"b\"):N0}", false)]
    // Escaped braces are text, not holes.
    [InlineData("Use {{0}} then {0}", "Use {{0}} then {name}", true)]
    [InlineData("{0}}}", "{name}}}", true)]
    [InlineData("Use {0}", "Use {{0}} then {name}", false)]
    // Alignment.
    [InlineData("{0,5}|", "{x,5}|", true)]
    [InlineData("{0}|", "{x,5}|", false)]
    [InlineData("{0,-5:N0}|", "{x,-5:N0}|", true)]
    [InlineData("{0,5}|", "{x,6}|", false)]
    // Escapes decode on the literal side only: a pasted escape in the table would show its backslashes.
    [InlineData("say \"hi\" {0}", "say \\\"hi\\\" {x}", true)]
    [InlineData("say \\\"hi\\\" {0}", "say \\\"hi\\\" {x}", false)]
    [InlineData("a\\b {0}", "a\\\\b {x}", true)]
    [InlineData("a\\\\b {0}", "a\\\\b {x}", false)]
    [InlineData("a\nb {0}", "a\\nb {x}", true)]
    [InlineData("a\\nb {0}", "a\\nb {x}", false)]
    // A table hole is numeric; a named one throws in string.Format.
    [InlineData("Move {name}.", "Move {name}.", false)]
    // A hole that holds a quote, brace or escaped quote must end where it ends, so the tail stays checked.
    [InlineData("{0} tail", "{(c == '\"' ? 1 : 2)} tail", true)]
    [InlineData("{0}", "{(c == '\"' ? 1 : 2)} tail", false)]
    [InlineData("{0} tail", "{(c == '{' ? 1 : 2)} tail", true)]
    [InlineData("{0}", "{(c == '{' ? 1 : 2)} tail", false)]
    [InlineData("{0} tail", "{(c == '}' ? 1 : 2)} tail", true)]
    [InlineData("{0}", "{(c == '}' ? 1 : 2)} tail", false)]
    [InlineData("{0} tail", "{(s == \"a\\\"b\" ? 1 : 2)} tail", true)]
    [InlineData("{0}", "{(s == \"a\\\"b\" ? 1 : 2)} tail", false)]
    public void The_checker_tells_a_faithful_move_from_a_changed_one(string table, string literal, bool same)
        => Assert.Equal(same, Render(table, literal) == Decode(literal));

    [Theory]
    [InlineData("oops {x")]
    [InlineData("{(c == '\"' ? 1 : 2)")]
    [InlineData("a } b")]
    public void A_malformed_literal_throws_instead_of_passing(string literal)
        => Assert.Throws<FormatException>(() => Render("{0}", literal));

    private static string LedgerPath()
    {
        // The source tree, the way CoreProseFenceTests finds its baseline: no copy item, no stale bin copy.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "tests", "ModManager.Tests", "Text", "conversion-ledger.txt");
    }

    public static IEnumerable<object[]> Lines()
    {
        foreach (var raw in File.ReadAllLines(LedgerPath()))
        {
            if (raw.Length == 0 || raw.StartsWith('#')) continue;
            var tab = raw.IndexOf('\t');
            if (tab < 0) throw new InvalidDataException($"conversion-ledger.txt line has no tab: {raw}");
            yield return [raw[..tab], raw[(tab + 1)..]];
        }
    }

    // xUnit fails a theory whose data is empty, so this skips with the Fact below until Task 3 adds the first line.
    [Theory(Skip = "until Task 3")]
    [MemberData(nameof(Lines))]
    public void Each_moved_literal_reads_the_same_from_the_table(string key, string literal)
        => Assert.Equal(Decode(literal), Render(CoreText.RawEnglish(key), literal));

    [Fact(Skip = "until Task 3")]
    public void The_ledger_is_not_empty_once_a_surface_moved()
        => Assert.NotEmpty(Lines());
}
