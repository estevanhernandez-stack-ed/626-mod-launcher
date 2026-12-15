using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>
/// The App's key fence: every Loc key the code asks for is in the English table, every plural family has its English
/// forms, no dot-free table key is dead, and no key is computed (a computed key cannot be checked). Keys with a dot are
/// x:Uid keys, which XamlProseFenceTests owns.
/// </summary>
public class AppLocKeysTests
{
    private static readonly Regex Call = new(@"\bLoc\s*\.\s*(Get|Format|Plural)\s*\(\s*(\$?@?"")?(?:([^""\\]*)"")?", RegexOptions.Compiled);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    /// <summary>Problems in the Loc calls of <paramref name="files"/> (path, source) against the English table keys.</summary>
    internal static List<string> Problems(IEnumerable<(string Path, string Source)> files, IReadOnlyCollection<string> tableKeys)
    {
        var problems = new List<string>();
        var table = new HashSet<string>(tableKeys, StringComparer.Ordinal);
        var plain = new HashSet<string>(StringComparer.Ordinal);
        var plural = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (path, source) in files)
        {
            foreach (Match m in Call.Matches(source))
            {
                var line = source.Take(m.Index).Count(c => c == '\n') + 1;
                // A call on a comment line, or after a trailing //, is prose about Loc, not a call.
                var lineStart = source.LastIndexOf('\n', Math.Max(m.Index - 1, 0)) + 1;
                var before = source[lineStart..m.Index];
                if (before.TrimStart().StartsWith("//") || AppCodeScanner.CutTrailingComment(before).Length != before.Length) continue;
                var kind = m.Groups[1].Value;
                var opening = m.Groups[2].Value;
                if (opening != "\"" || !m.Groups[3].Success)
                {
                    problems.Add($"{path}:{line}: Loc.{kind} takes a key that is not a string literal; a computed key cannot be checked.");
                    continue;
                }
                var key = m.Groups[3].Value;
                if (kind == "Plural")
                {
                    plural.Add(key);
                    foreach (var form in new[] { "one", "other" })
                        if (!table.Contains($"{key}_{form}"))
                            problems.Add($"{path}:{line}: Loc.Plural(\"{key}\") needs the key {key}_{form} in the English table.");
                }
                else
                {
                    plain.Add(key);
                    if (!table.Contains(key))
                        problems.Add($"{path}:{line}: Loc.{kind}(\"{key}\") has no key {key} in the English table.");
                }
            }
        }

        foreach (var key in table.Where(k => !k.Contains('.')).OrderBy(k => k, StringComparer.Ordinal))
        {
            if (plain.Contains(key) || plural.Contains(CatalogFences.Unit(key))) continue;
            problems.Add($"The table key {key} is used by no Loc call.");
        }
        return problems;
    }

    private static List<string> One(string source, params string[] keys)
        => Problems([("Fixture.cs", source)], keys);

    [Fact]
    public void A_call_with_no_key_in_the_table_names_the_key()
        => Assert.Contains(One("var s = Loc.Get(\"Nope\");"), p => p.Contains("Nope"));

    [Fact]
    public void A_plural_missing_its_one_form_names_it()
        => Assert.Contains(One("var s = Loc.Plural(\"P\", n);", "P_other"), p => p.Contains("P_one"));

    [Fact]
    public void A_table_key_nothing_calls_is_named()
        => Assert.Contains(One("var s = 1;", "Dead_Key"), p => p.Contains("Dead_Key"));

    [Fact]
    public void A_computed_key_fails_naming_the_file_and_line()
    {
        var p = One("var a = 1;\nvar s = Loc.Get($\"X_{a}\");");
        Assert.Contains(p, x => x.Contains("Fixture.cs:2") && x.Contains("not a string literal"));
        Assert.Contains(One("var s = Loc.Format(key, 1);"), x => x.Contains("Fixture.cs:1"));
    }

    [Fact]
    public void A_complete_use_is_clean()
        => Assert.Empty(One(
            "var a = Loc.Get(\"A\"); var b = Loc.Format(\n  \"B\", 1); var c = Loc.Plural(\"C\", n);\n// Loc.Get(key) in prose",
            "A", "B", "C_one", "C_other", "C_few", "Some_Uid.Content"));

    [Fact]
    public void The_real_tree_agrees_with_the_English_table()
    {
        var root = RepoRoot();
        var cultures = Catalogs.AppCultures(root);
        Assert.True(cultures.ContainsKey("en-US"), "Strings/en-US/Resources.resw is missing.");
        var files = AppProseFenceTests.CsFiles(root)
            .Select(f => (Path.GetRelativePath(root, f).Replace('\\', '/'), File.ReadAllText(f)));
        var problems = Problems(files, cultures["en-US"].Keys.ToList());
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    [Fact]
    public void A_Loc_mention_in_a_trailing_comment_is_not_a_call()
        => Assert.Empty(One("var a = 1; // see Loc.Get(key) for the lookup"));

    [Fact]
    public void The_unkeyed_scanner_ignores_escapes_and_trailing_comments()
    {
        Assert.Empty(AppCodeScanner.Unkeyed("var a = \"\\n\"; var b = \"\\t\"; x(); // the \"Apply\" button"));
        Assert.Equal([(1, "Line\\n")], AppCodeScanner.Unkeyed("var a = \"Line\\n\";"));
        Assert.Equal([(1, "Apply")], AppCodeScanner.Unkeyed("var a = \"Apply\"; // fine"));
    }

    [Fact]
    public void The_unkeyed_scanner_finds_every_letter_literal_except_the_exempt_ones()
    {
        const string source = """
            // "A comment."
            var a = "Apply";
            var b = Loc.Get("Settings_Apply");
            var c = Loc.Format(
                "Settings_Moved", "Extra");
            var d = "Kept"; // not-prose: test
            throw new ArgumentException("Programmer only");
            var e = "12";
            """;
        var found = AppCodeScanner.Unkeyed(source);
        Assert.Equal([(2, "Apply"), (5, "Extra")], found);
    }
}
