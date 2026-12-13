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

    internal static IEnumerable<string> Holes(string literal)
    {
        // A C# interpolation hole: { … } with nested braces/quotes inside; "{{" and "}}" are escaped braces, not holes.
        for (var i = 0; i < literal.Length; i++)
        {
            if (literal[i] != '{') continue;
            if (i + 1 < literal.Length && literal[i + 1] == '{') { i++; continue; }
            var depth = 0; var start = i; var quoted = false;
            for (; i < literal.Length; i++)
            {
                var c = literal[i];
                if (c == '"') quoted = !quoted;
                if (quoted) continue;
                if (c == '{') depth++;
                else if (c == '}' && --depth == 0) break;
            }
            yield return literal[start..Math.Min(i + 1, literal.Length)];
        }
    }

    /// <summary>The alignment (",5") and format spec (":N0") of a hole as written, each "" when absent. The first colon
    /// outside parentheses and quotes starts the spec, so a parenthesised conditional's colon is not one.</summary>
    internal static (string Align, string Spec) Parts(string hole)
    {
        var body = hole[1..^1];
        int depth = 0, colon = -1, comma = -1; var quoted = false;
        for (var i = 0; i < body.Length && colon < 0; i++)
        {
            var c = body[i];
            if (c == '"') { quoted = !quoted; continue; }
            if (quoted) continue;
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

    /// <summary>The table value with each {n} replaced by the literal's n-th hole, in the literal's own escaping (escaped
    /// braces stay doubled). A hole whose alignment or spec differs from the table's, or one the literal lacks, renders as
    /// a marker that cannot equal the literal.</summary>
    internal static string Render(string tableValue, string literal)
    {
        var holes = Holes(literal).ToList();
        return TableToken.Replace(tableValue, m =>
        {
            if (!m.Groups[1].Success) return m.Value;
            var n = int.Parse(m.Groups[1].Value);
            if (n >= holes.Count) return $"<<missing hole {n}>>";
            var (align, spec) = Parts(holes[n]);
            var tAlign = m.Groups[2].Success ? "," + int.Parse(m.Groups[2].Value.TrimStart(',')) : "";
            var tSpec = m.Groups[3].Success ? m.Groups[3].Value : "";
            return tAlign == align && tSpec == spec ? holes[n] : $"<<format {tAlign}{tSpec} vs {holes[n]}>>";
        });
    }

    private static string Unescape(string s) => s.Replace("\\\"", "\"").Replace("\\\\", "\\");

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
    public void The_checker_tells_a_faithful_move_from_a_changed_one(string table, string literal, bool same)
        => Assert.Equal(same, Unescape(Render(table, literal)) == Unescape(literal));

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
        => Assert.Equal(Unescape(literal), Unescape(Render(CoreText.RawEnglish(key), literal)));

    [Fact(Skip = "until Task 3")]
    public void The_ledger_is_not_empty_once_a_surface_moved()
        => Assert.NotEmpty(Lines());
}
