using System.Xml.Linq;
using global::L10n;
using Cat = global::L10n.Catalog;

namespace ModManager.Tests.Text;

/// <summary>Fence 8 in one function: no translation is stale against its English, and no generated culture table was hand-edited.</summary>
internal static class StaleTranslationFence
{
    /// <summary>
    /// Every culture folder under docs/l10n is checked three ways. A stale entry is one <see cref="Todo"/> marks stale (the one hash rule).
    /// A refusal is anything <see cref="Generator.Render"/> declines. A table differs when the on-disk culture table is not what Render writes.
    /// </summary>
    public static IReadOnlyList<string> Problems(string root)
    {
        var problems = new List<string>();
        var l10n = Path.Combine(root, "docs", "l10n");
        if (!Directory.Exists(l10n)) return problems;
        foreach (var dir in Directory.EnumerateDirectories(l10n).OrderBy(d => d, StringComparer.Ordinal))
        {
            var culture = Path.GetFileName(dir);
            foreach (var item in Todo.For(root, culture).Where(i => i.Status == "stale"))
                problems.Add($"{culture}: {item.Catalog} {item.Key} is stale, its English moved.");

            var rendered = Generator.Render(root, culture);
            foreach (var refusal in rendered.Result.Refusals)
                problems.Add($"{culture}: the generator refuses: {refusal}");
            if (rendered.Result.Refusals.Count > 0) continue;

            foreach (var (catalog, xml) in rendered.Xml)
            {
                var path = Paths.CultureTable(root, catalog, culture);
                if (!File.Exists(path)) { problems.Add($"{culture}: {catalog} has no generated table at {path}."); continue; }
                var expected = Read(XDocument.Parse(xml));
                var actual = Read(XDocument.Load(path));
                foreach (var key in expected.Keys.Where(k => !actual.ContainsKey(k)))
                    problems.Add($"{culture}: {catalog} {key} is missing from the table on disk (hand edit).");
                foreach (var key in actual.Keys.Where(k => !expected.ContainsKey(k)))
                    problems.Add($"{culture}: {catalog} {key} is in the table on disk and not in the generated one (hand edit).");
                foreach (var (key, value) in expected.Where(e => actual.TryGetValue(e.Key, out var a) && !string.Equals(a, e.Value, StringComparison.Ordinal)))
                    problems.Add($"{culture}: {catalog} {key} differs from the generated table (hand edit).");
            }
        }
        return problems;
    }

    private static Dictionary<string, string> Read(XDocument doc)
        => doc.Root!.Elements("data")
            .Where(d => d.Attribute("type") is null)
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? "", StringComparer.Ordinal);
}
