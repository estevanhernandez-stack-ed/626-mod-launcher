using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace L10n;

public sealed record GenerateResult(bool Written, IReadOnlyList<string> Refusals);

/// <summary>What <see cref="Generator.Render"/> produced: the result, and the XML per catalog (empty when refused). Nothing is on disk.</summary>
/// <remarks><c>Result.Written</c> is always false from <see cref="Generator.Render"/>, because Render writes nothing. Judge success by <c>Result.Refusals</c> being empty.</remarks>
public sealed record RenderResult(GenerateResult Result, IReadOnlyDictionary<Catalog, string> Xml);

public static class Generator
{
    private static readonly Catalog[] All = [Catalog.App, Catalog.Core];

    /// <summary>Checks and renders every table without touching the disk. <c>Result.Written</c> is always false here; success means no refusals.</summary>
    public static RenderResult Render(string root, string culture)
    {
        var refusals = new List<string>();
        var docs = new Dictionary<Catalog, XDocument>();
        foreach (var catalog in All)
        {
            var jsonPath = Paths.Json(root, culture, catalog);
            if (!File.Exists(jsonPath)) { refusals.Add($"{catalog}: {jsonPath} does not exist."); continue; }
            var file = CatalogFile.Load(jsonPath);
            var english = Tables.ReadEnglish(root, catalog);
            var before = refusals.Count;

            var slots = Families.Slots(english, culture);
            var expected = slots.ToDictionary(x => x.Key, x => x.English, StringComparer.Ordinal);

            foreach (var key in expected.Keys.Where(k => !file.Entries.ContainsKey(k)))
                refusals.Add($"{catalog}: {key} has no entry for {culture}.");
            foreach (var key in file.Entries.Keys.Where(k => !expected.ContainsKey(k)))
                refusals.Add(Families.FamilyOf(key) is not null
                    ? $"{catalog}: {key} is a plural form {culture} does not use."
                    : $"{catalog}: {key} is not a key in English.");
            foreach (var (key, entry) in file.Entries)
            {
                if (!expected.TryGetValue(key, out var en)) continue;
                if (string.IsNullOrWhiteSpace(entry.Text)) refusals.Add($"{catalog}: {key} has empty text.");
                if (entry.En != Hash.Of(en)) refusals.Add($"{catalog}: {key} answers an older English (hash differs).");
            }
            if (refusals.Count != before) continue;

            var doc = XDocument.Load(Paths.English(root, catalog), LoadOptions.PreserveWhitespace);
            var dropped = new List<XElement>();
            var lastOfFamily = new Dictionary<string, XElement>(StringComparer.Ordinal);
            foreach (var d in doc.Root!.Elements("data"))
            {
                if (d.Attribute("type") is not null) continue;
                var name = (string)d.Attribute("name")!;
                if (Families.FamilyOf(name) is { } fam) lastOfFamily[fam] = d;
                if (!expected.ContainsKey(name)) { dropped.Add(d); continue; }
                var value = d.Element("value");
                if (value is null) { value = new XElement("value"); d.AddFirst(value); }
                value.Value = file.Entries[name].Text;
                d.Elements("comment").Remove();
            }

            // A category English lacks (ru _few, _many) goes in right after the family's last English member, in that member's own layout.
            var present = doc.Root.Elements("data").Select(d => (string)d.Attribute("name")!).ToHashSet(StringComparer.Ordinal);
            foreach (var group in slots.Where(x => x.Family is not null && !present.Contains(x.Key)).GroupBy(x => x.Family!))
            {
                var anchor = lastOfFamily[group.Key];
                var indent = anchor.PreviousNode as XText is { } ws && string.IsNullOrWhiteSpace(ws.Value) ? ws.Value : "\n  ";
                foreach (var slot in group)
                {
                    var added = new XElement("data",
                        new XAttribute("name", slot.Key),
                        new XAttribute(XNamespace.Xml + "space", "preserve"),
                        new XElement("value", file.Entries[slot.Key].Text));
                    anchor.AddAfterSelf(new XText(indent), added);
                    anchor = added;
                }
            }
            foreach (var d in dropped)
            {
                if (d.PreviousNode is XText t && string.IsNullOrWhiteSpace(t.Value)) t.Remove();
                d.Remove();
            }
            docs[catalog] = doc;
        }

        if (refusals.Count > 0) return new RenderResult(new GenerateResult(false, refusals), new Dictionary<Catalog, string>());
        var xml = new Dictionary<Catalog, string>();
        foreach (var (catalog, doc) in docs)
            xml[catalog] = Serialize(doc, File.ReadAllText(Paths.English(root, catalog)).Contains("\r\n") ? "\r\n" : "\n");
        return new RenderResult(new GenerateResult(false, refusals), xml);
    }

    /// <summary>Renders, then writes only when nothing was refused. Each table goes through a temp file and a rename.</summary>
    public static GenerateResult Generate(string root, string culture)
    {
        var rendered = Render(root, culture);
        if (rendered.Result.Refusals.Count > 0) return rendered.Result;
        foreach (var (catalog, xml) in rendered.Xml)
        {
            var target = Paths.CultureTable(root, catalog, culture);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var tmp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, xml, new UTF8Encoding(HasBom(Paths.English(root, catalog))));
                File.Move(tmp, target, overwrite: true);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
        return new GenerateResult(true, rendered.Result.Refusals);
    }

    private static bool HasBom(string path)
    {
        using var s = File.OpenRead(path);
        Span<byte> b = stackalloc byte[3];
        return s.Read(b) == 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF;
    }

    private static string Serialize(XDocument doc, string newline)
    {
        // The XML reader folds every CRLF to LF, and Entitize would write a CR as &#xD;. So the line endings between elements go in as a marker
        // and become the English file's own ending after the write. A line feed inside a <value> stays as it is.
        const char Marker = '\uE000'; // private use, never in a sentence
        if (doc.DescendantNodes().OfType<XText>().Any(t => t.Value.Contains(Marker))) throw new InvalidOperationException("A table holds U+E000.");
        foreach (var t in doc.DescendantNodes().OfType<XText>().Where(t => t.Parent?.Name.LocalName != "value" && string.IsNullOrWhiteSpace(t.Value)).ToList())
            t.Value = t.Value.Replace("\n", Marker.ToString());
        var sb = new StringBuilder();
        var settings = new XmlWriterSettings { Indent = false, NewLineHandling = NewLineHandling.Entitize, OmitXmlDeclaration = true };
        using (var w = XmlWriter.Create(sb, settings)) doc.Root!.WriteTo(w);
        return ("<?xml version=\"1.0\" encoding=\"utf-8\"?>" + Marker + sb + Marker).Replace(Marker.ToString(), newline);
    }
}
