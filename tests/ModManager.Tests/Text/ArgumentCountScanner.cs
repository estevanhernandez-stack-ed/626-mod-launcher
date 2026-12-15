using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>One Loc / CoreText Format or Plural call, a FindingText.Of or StoredText.Of / PluralOf call, or one keyed Core exception throw.</summary>
internal sealed record CallSite(string Path, int Line, string Api, string Key, bool Plural, bool Thrown, int Supplied, bool Skipped);

/// <summary>
/// Fence 9. Finds every Loc / CoreText Format and Plural call and every keyed Core*Exception throw with a literal key,
/// counts the arguments it supplies, and compares that to the {n} holes in the English value. Translators reorder
/// holes, so a call that drops or misplaces an argument breaks silently in another language.
/// </summary>
internal static class ArgumentCountScanner
{
    private static readonly Regex Call = new(
        @"\G\b(?:(?<api>Loc|CoreText)\s*\.\s*(?<m>Format|Plural|FormatInvariant|PluralInvariant)|(?<api>FindingText|StoredText)\s*\.\s*(?<m>Of|PluralOf))\s*\(",
        RegexOptions.Compiled);
    private static readonly Regex ExceptionPlural = new(
        @"\G\b(?<t>CoreInvalidOperationException|HeldCopyCollisionException|CoreIOException|CoreInvalidDataException)\s*\.\s*Plural\s*\(",
        RegexOptions.Compiled);
    private static readonly Regex Thrown = new(
        @"\G\bnew\s+(?<t>Core\w*Exception)\s*\(\s*""(?<key>[A-Za-z0-9_.]+)""\s*,\s*\[",
        RegexOptions.Compiled);
    private static readonly Regex KeyLiteral = new(@"^""(?<key>[A-Za-z0-9_.]+)""$", RegexOptions.Compiled);
    private static readonly Regex Hole = new(@"\{(\d+)", RegexOptions.Compiled);
    private static readonly string[] Categories = ["zero", "one", "two", "few", "many", "other"];

    public static IEnumerable<CallSite> Sites(string path, string source)
    {
        var i = 0;
        while (i < source.Length)
        {
            var skip = SkipNonCode(source, i);
            if (skip > i) { i = skip; continue; }
            var c = source[i];
            if ((c == 'H' || c == 'C') && (i == 0 || !IsIdent(source[i - 1])) && ExceptionPlural.Match(source, i) is { Success: true } xp)
            {
                // (key, n, object?[] args, inner?): the third argument is a collection expression, and the count is {0}.
                var xargs = SplitArgs(source, xp.Index + xp.Length - 1, out _);
                var k = xargs.Count >= 3 ? KeyLiteral.Match(xargs[0].Trim()) : null;
                var third = xargs.Count >= 3 ? xargs[2].Trim() : "";
                if (k is { Success: true } && third.StartsWith('['))
                {
                    var items = SplitArgs(third, 0, out _);
                    var spread = items.Any(a => a.TrimStart().StartsWith("..", StringComparison.Ordinal));
                    yield return new CallSite(path, LineOf(source, xp.Index), xp.Groups["t"].Value, k.Groups["key"].Value,
                        true, true, items.Count + 1, spread);
                }
                i = xp.Index + xp.Length;
                continue;
            }
            if ((c == 'L' || c == 'C' || c == 'F' || c == 'S') && (i == 0 || !IsIdent(source[i - 1])))
            {
                var m = Call.Match(source, i);
                if (m.Success)
                {
                    var args = SplitArgs(source, m.Index + m.Length - 1, out _);
                    var site = FromCall(path, source, m.Index, m.Groups["api"].Value,
                        m.Groups["m"].Value.StartsWith("Plural", StringComparison.Ordinal), args);
                    if (site is not null) yield return site;
                    // Step past the opening bracket only: calls nested in the arguments are sites of their own.
                    i = m.Index + m.Length;
                    continue;
                }
            }
            else if (c == 'n' && (i == 0 || !IsWord(source[i - 1])))
            {
                var m = Thrown.Match(source, i);
                if (m.Success)
                {
                    var items = SplitArgs(source, m.Index + m.Length - 1, out _);
                    var skipped = items.Any(a => a.TrimStart().StartsWith("..", StringComparison.Ordinal));
                    yield return new CallSite(path, LineOf(source, m.Index), m.Groups["t"].Value, m.Groups["key"].Value,
                        false, true, items.Count, skipped);
                    i = m.Index + m.Length;
                    continue;
                }
            }
            i++;
        }
    }

    private static CallSite? FromCall(string path, string source, int index, string api, bool plural, List<string> args)
    {
        if (args.Count == 0) return null;
        var k = KeyLiteral.Match(args[0].Trim());
        if (!k.Success) return null; // a computed key is AppLocKeysTests' problem, not a countable site
        var fixedArgs = plural ? 2 : 1; // key, and the count for a plural
        var extra = args.Skip(fixedArgs).Select(a => a.Trim()).ToList();
        var skipped = extra.Count == 1 && extra[0] == "args" || extra.Any(a => a.StartsWith("..", StringComparison.Ordinal));
        var supplied = Math.Max(args.Count - fixedArgs, 0) + (plural ? 1 : 0);
        return new CallSite(path, LineOf(source, index), api, k.Groups["key"].Value, plural, false, supplied, skipped);
    }

    public static List<string> Problems(IEnumerable<CallSite> sites,
        IReadOnlyDictionary<string, string> appTable, IReadOnlyDictionary<string, string> coreTable)
    {
        var problems = new List<string>();
        foreach (var s in sites)
        {
            if (s.Skipped) continue;
            var table = s.Api == "Loc" ? appTable : coreTable;
            var holes = HolesOf(table, s.Key, s.Plural);
            if (holes is null) continue; // an unknown key is the key fences' problem
            if (holes.Value != s.Supplied)
                problems.Add($"{s.Path}:{s.Line} {s.Key}: {s.Supplied} argument(s) for {holes.Value} hole(s)");
        }
        return problems;
    }

    private static int? HolesOf(IReadOnlyDictionary<string, string> table, string key, bool plural)
    {
        var values = new List<string>();
        if (plural)
        {
            foreach (var cat in Categories)
                if (table.TryGetValue($"{key}_{cat}", out var v)) values.Add(v);
        }
        else if (table.TryGetValue(key, out var v)) values.Add(v);
        if (values.Count == 0) return null;
        var max = 0;
        foreach (var v in values)
            foreach (Match m in Hole.Matches(v))
                max = Math.Max(max, int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) + 1);
        // A plural always receives its count as {0}, even when no form prints it ("A copy of it" / "A copy of each").
        return plural ? Math.Max(max, 1) : max;
    }

    /// <summary>Scans App and Core .cs files against the real English tables. Returns checked-site count, skipped count and problems.</summary>
    public static (int Sites, List<string> Problems) RealTree()
    {
        var (sites, _, problems) = RealTreeDetail();
        return (sites, problems);
    }

    public static (int Sites, int Skipped, List<string> Problems) RealTreeDetail()
    {
        var root = RepoRoot();
        var app = Catalogs.AppCultures(root)[Catalogs.English];
        var core = Catalogs.CoreCultures(root)[Catalogs.English];
        var sep = Path.DirectorySeparatorChar;
        var files = AppProseFenceTests.CsFiles(root).Concat(
            Directory.EnumerateFiles(Path.Combine(root, "src", "ModManager.Core"), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}")));
        var all = new List<CallSite>();
        foreach (var f in files)
            all.AddRange(Sites(Path.GetRelativePath(root, f).Replace('\\', '/'), File.ReadAllText(f)));
        return (all.Count, all.Count(s => s.Skipped), Problems(all, app, core));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        if (dir is null) throw new InvalidOperationException("Repo root not found."); // not-prose: test infrastructure
        return dir.FullName;
    }

    // A dot is not part of an identifier: Text.CoreText.Format is a site, so a qualified receiver reaches the match.
    private static bool IsIdent(char c) => char.IsLetterOrDigit(c) || c == '_';
    private static bool IsWord(char c) => IsIdent(c) || c == '.';

    private static int LineOf(string s, int index)
    {
        var n = 1;
        for (var i = 0; i < index && i < s.Length; i++) if (s[i] == '\n') n++;
        return n;
    }

    /// <summary>
    /// Walks from the open bracket at <paramref name="open"/> to its match and returns the top-level argument texts.
    /// A trailing empty argument (a trailing comma) is dropped.
    /// </summary>
    internal static List<string> SplitArgs(string s, int open, out int end)
    {
        var args = new List<string>();
        var depth = 0;
        var start = open + 1;
        var i = open;
        while (i < s.Length)
        {
            var skip = SkipNonCode(s, i);
            if (skip > i) { i = skip; continue; }
            var c = s[i];
            if (c == '(' || c == '[' || c == '{') depth++;
            else if (c == ')' || c == ']' || c == '}')
            {
                depth--;
                if (depth == 0)
                {
                    var last = s[start..i];
                    if (last.Trim().Length > 0) args.Add(last);
                    end = i + 1;
                    return args;
                }
            }
            else if (c == ',' && depth == 1)
            {
                args.Add(s[start..i]);
                start = i + 1;
            }
            i++;
        }
        end = s.Length;
        return args;
    }

    /// <summary>If a comment, string or char literal starts at <paramref name="i"/>, the index just past it; otherwise i.</summary>
    private static int SkipNonCode(string s, int i)
    {
        var c = s[i];
        if (c == '/' && i + 1 < s.Length)
        {
            if (s[i + 1] == '/') { var nl = s.IndexOf('\n', i); return nl < 0 ? s.Length : nl; }
            if (s[i + 1] == '*') { var e = s.IndexOf("*/", i + 2, StringComparison.Ordinal); return e < 0 ? s.Length : e + 2; }
        }
        if (c == '\'')
        {
            var j = i + 1;
            while (j < s.Length && s[j] != '\'' && s[j] != '\n') j += s[j] == '\\' ? 2 : 1;
            return Math.Min(j + 1, s.Length);
        }
        if (c == '"' || c == '$' || c == '@')
        {
            var j = i;
            var interpolated = false; var verbatim = false; var dollars = 0;
            while (j < s.Length && (s[j] == '$' || s[j] == '@'))
            {
                if (s[j] == '$') { interpolated = true; dollars++; } else verbatim = true;
                j++;
            }
            if (j >= s.Length || s[j] != '"') return i; // a lone $ or @ is not a string
            // Raw string: a run of 3 or more quotes.
            var q = 0;
            while (j + q < s.Length && s[j + q] == '"') q++;
            if (q >= 3 && !verbatim) return SkipRaw(s, j, q, interpolated ? dollars : 0);
            return SkipString(s, j + 1, interpolated, verbatim);
        }
        return i;
    }

    private static int SkipRaw(string s, int quoteStart, int q, int dollars)
    {
        var closer = new string('"', q);
        var i = quoteStart + q;
        while (i < s.Length)
        {
            if (dollars > 0 && s[i] == '{')
            {
                var run = 0;
                while (i + run < s.Length && s[i + run] == '{') run++;
                if (run >= dollars) { i = SkipHole(s, i + dollars); continue; }
                i += run; continue;
            }
            if (string.CompareOrdinal(s, i, closer, 0, q) == 0)
            {
                var run = 0;
                while (i + run < s.Length && s[i + run] == '"') run++;
                return i + run;
            }
            i++;
        }
        return s.Length;
    }

    /// <summary>From just past the opening quote of a regular or verbatim string, to just past its closing quote.</summary>
    private static int SkipString(string s, int i, bool interpolated, bool verbatim)
    {
        while (i < s.Length)
        {
            var c = s[i];
            if (c == '"')
            {
                if (verbatim && i + 1 < s.Length && s[i + 1] == '"') { i += 2; continue; }
                return i + 1;
            }
            if (c == '\\' && !verbatim) { i += 2; continue; }
            if (c == '\n' && !verbatim) return i; // unterminated: recover at the line end
            if (interpolated && c == '{')
            {
                if (i + 1 < s.Length && s[i + 1] == '{') { i += 2; continue; }
                i = SkipHole(s, i + 1);
                continue;
            }
            i++;
        }
        return s.Length;
    }

    /// <summary>From just past a hole's opening brace, to just past its matching close brace; code inside may hold strings.</summary>
    private static int SkipHole(string s, int i)
    {
        var depth = 1;
        while (i < s.Length)
        {
            var skip = SkipNonCode(s, i);
            if (skip > i) { i = skip; continue; }
            if (s[i] == '{') depth++;
            else if (s[i] == '}' && --depth == 0) return i + 1;
            i++;
        }
        return s.Length;
    }
}
