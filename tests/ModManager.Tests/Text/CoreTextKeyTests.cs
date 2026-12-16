using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ModManager.Tests.Text;

/// <summary>Every key Core asks for exists in CoreStrings.resx, every plural family has its English forms, and the
/// table holds no key nobody asks for. A typo is a red test, not a key on someone's screen.</summary>
public class CoreTextKeyTests
{
    private static readonly Regex Call = new(@"CoreText\.(Get|Format|Plural)\(\s*""(\w+)""", RegexOptions.Compiled);
    // A plural family thrown through a typed exception's factory: HeldCopyCollisionException.Plural("Key", n, [..]).
    private static readonly Regex ThrownPlural = new(@"(?:HeldCopyCollision|CoreInvalidOperation|CoreIO|CoreInvalidData)Exception\.Plural\(\s*""(\w+)""", RegexOptions.Compiled);
    // A sentence stored beside its English: StoredText.Of("Key", ..), StoredText.PluralOf("Key", n, ..), or the writers
    // Stored("Key", ..) in RestorePointRemainder.
    private static readonly Regex Stored = new(@"(?:(?:StoredText|FindingText)\.(Of|PluralOf)|\bStored)\(\s*""(\w+)""", RegexOptions.Compiled);
    // A key named in a table of keys (the system-folder kinds in RestorePointEngine, the hydrator's key kinds): only
    // counted as in use, because it reaches a call through a variable.
    private static readonly Regex KeyLiteral = new(@"""((?:(?:Remainder|Engine|OffBoarding|Sheet|RestorePoint|Shape)_\w+|List_(?:And|Or|Plain|Clauses)_(?:Two|Start|Middle|End)|Sentence_Join|Detail_Join))""", RegexOptions.Compiled);
    private static readonly Regex Thrown = new(@"new\s+(?:Core|Held|OlderBuild|PluginsTxt)\w*Exception\(\s*""(\w+)""", RegexOptions.Compiled);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static HashSet<string> TableKeys()
        => XDocument.Load(Path.Combine(RepoRoot(), "src", "ModManager.Core", "Text", "CoreStrings.resx"))
            .Root!.Elements("data").Select(d => (string)d.Attribute("name")!).ToHashSet(StringComparer.Ordinal);

    private static (HashSet<string> Plain, HashSet<string> Plural) UsedKeys()
    {
        var sep = Path.DirectorySeparatorChar;
        var plain = new HashSet<string>(StringComparer.Ordinal);
        var plural = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "ModManager.Core"), "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}")))
        {
            var src = File.ReadAllText(f);
            foreach (Match m in Call.Matches(src))
                (m.Groups[1].Value == "Plural" ? plural : plain).Add(m.Groups[2].Value);
            foreach (Match m in Stored.Matches(src))
                (m.Groups[1].Value == "PluralOf" ? plural : plain).Add(m.Groups[2].Value);
            foreach (Match m in Thrown.Matches(src)) plain.Add(m.Groups[1].Value);
            foreach (Match m in ThrownPlural.Matches(src)) plural.Add(m.Groups[1].Value);
        }
        return (plain, plural);
    }

    private static HashSet<string> LiteralKeys()
    {
        var sep = Path.DirectorySeparatorChar;
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "ModManager.Core"), "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}")))
            foreach (Match m in KeyLiteral.Matches(File.ReadAllText(f))) keys.Add(m.Groups[1].Value);
        return keys;
    }

    [Fact]
    public void Every_key_named_by_a_literal_is_in_the_table()
    {
        var table = TableKeys();
        // A family base (Remainder_CantTellFolder) exists when both its forms do.
        var missing = LiteralKeys()
            .Where(k => !table.Contains(k) && !(table.Contains(k + "_one") && table.Contains(k + "_other")))
            .ToList();
        Assert.True(missing.Count == 0, "Keys named in Core but missing from CoreStrings.resx: " + string.Join(", ", missing));
    }

    [Fact]
    public void Every_key_Core_uses_is_in_the_table()
    {
        var table = TableKeys();
        var (plain, plural) = UsedKeys();
        Assert.True(plain.Count + plural.Count >= 30, "Found too few CoreText calls; the scan is broken.");

        var missing = plain.Where(k => !table.Contains(k))
            .Concat(plural.SelectMany(k => new[] { k + "_one", k + "_other" }).Where(k => !table.Contains(k)))
            .ToList();
        Assert.True(missing.Count == 0, "Keys used in Core but missing from CoreStrings.resx: " + string.Join(", ", missing));
    }

    [Fact]
    public void The_table_holds_no_key_nobody_uses()
    {
        var (plain, plural) = UsedKeys();
        var used = plain.Concat(plural.SelectMany(k => new[] { k + "_one", k + "_other" })).ToHashSet(StringComparer.Ordinal);
        foreach (var f in Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "ModManager.Core"), "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
            foreach (Match m in KeyLiteral.Matches(File.ReadAllText(f)))
            {
                // A literal may name a plural family's base, which the table holds as _one and _other.
                used.Add(m.Groups[1].Value);
                used.Add(m.Groups[1].Value + "_one");
                used.Add(m.Groups[1].Value + "_other");
            }
        var orphans = TableKeys().Where(k => !k.StartsWith("CoreText_") && !used.Contains(k)).ToList();
        Assert.True(orphans.Count == 0, "Keys in CoreStrings.resx nothing asks for: " + string.Join(", ", orphans));
    }

    [Fact]
    public void No_value_starts_or_ends_with_a_space()
    {
        var doc = XDocument.Load(Path.Combine(RepoRoot(), "src", "ModManager.Core", "Text", "CoreStrings.resx"));
        var padded = doc.Root!.Elements("data")
            .Where(d => d.Element("value")!.Value is { } v && v != v.Trim())
            .Select(d => (string)d.Attribute("name")!)
            .ToList();
        Assert.True(padded.Count == 0, "Values with leading or trailing spaces: " + string.Join(", ", padded));
    }
}
