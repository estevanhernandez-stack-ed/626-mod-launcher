using System.Text.RegularExpressions;

namespace L10n;

/// <summary>Where a key is used, for the translator: at most two locations, found by reading the sources once.</summary>
public sealed class Context
{
    private const int Max = 2;
    private readonly string _root;
    private readonly Lazy<List<(string Rel, string Text)>> _xaml;
    private readonly Lazy<List<(string Rel, string[] Lines)>> _cs;

    public Context(string root)
    {
        _root = root;
        _xaml = new(() => Read(root, "*.xaml").Select(f => (f.Rel, f.Text)).ToList());
        _cs = new(() => Read(root, "*.cs").Select(f => (f.Rel, f.Text.Split('\n'))).ToList());
    }

    private static IEnumerable<(string Rel, string Text)> Read(string root, string pattern)
    {
        var src = Path.Combine(root, "src");
        if (!Directory.Exists(src)) yield break;
        foreach (var f in Directory.EnumerateFiles(src, pattern, SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                     .OrderBy(f => f, StringComparer.Ordinal))
            yield return (Path.GetRelativePath(root, f).Replace('\\', '/'), File.ReadAllText(f));
    }

    public IReadOnlyList<string> Of(string key)
    {
        var dot = key.IndexOf('.');
        return dot > 0 ? ForUid(key[..dot], key[(dot + 1)..]) : ForCode(key);
    }

    private List<string> ForUid(string uid, string property)
    {
        var found = new List<string>();
        var rx = new Regex(@"<([A-Za-z_][\w:.]*)\b[^<>]*?\bx:Uid=""" + Regex.Escape(uid) + @"""", RegexOptions.CultureInvariant);
        foreach (var (rel, text) in _xaml.Value)
            foreach (Match m in rx.Matches(text))
            {
                found.Add($"{rel}: <{m.Groups[1].Value}> {property}");
                if (found.Count == Max) return found;
            }
        return found;
    }

    private static readonly string[] Categories = ["zero", "one", "two", "few", "many", "other"];

    /// <summary>The family of a plural key in any CLDR category, so a ru <c>_few</c> reads where its <c>_one</c> does.</summary>
    private static string? PluralFamily(string key)
    {
        var i = key.LastIndexOf('_');
        return i > 0 && Array.IndexOf(Categories, key[(i + 1)..]) >= 0 ? key[..i] : null;
    }

    private List<string> ForCode(string key)
    {
        var found = new List<string>();
        var needles = new List<string> { $"\"{key}\"" };
        var family = PluralFamily(key);
        if (family is not null) needles.Add($"\"{family}\"");
        foreach (var needle in needles)
            foreach (var (rel, lines) in _cs.Value)
                for (var i = 0; i < lines.Length; i++)
                    if (lines[i].Contains(needle, StringComparison.Ordinal))
                    {
                        found.Add($"{rel}:{i + 1}: {lines[i].Trim()}");
                        if (found.Count == Max) return found;
                    }
        return found;
    }
}
