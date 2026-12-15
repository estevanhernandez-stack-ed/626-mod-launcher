using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace L10n;

public sealed record GenerateResult(bool Written, IReadOnlyList<string> Refusals);

/// <summary>What <see cref="Generator.Render"/> produced: the result, and the XML per catalog (empty when refused). Nothing is on disk.</summary>
public sealed record RenderResult(GenerateResult Result, IReadOnlyDictionary<Catalog, string> Xml);

public static class Generator
{
    private static readonly Catalog[] All = [Catalog.App, Catalog.Core];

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

            foreach (var key in english.Keys.Where(k => !file.Entries.ContainsKey(k)))
                refusals.Add($"{catalog}: {key} has no entry for {culture}.");
            foreach (var key in file.Entries.Keys.Where(k => !english.ContainsKey(k)))
                refusals.Add($"{catalog}: {key} is not a key in English.");
            foreach (var (key, entry) in file.Entries)
            {
                if (!english.TryGetValue(key, out var en)) continue;
                if (string.IsNullOrWhiteSpace(entry.Text)) refusals.Add($"{catalog}: {key} has empty text.");
                if (entry.En != Hash.Of(en)) refusals.Add($"{catalog}: {key} answers an older English (hash differs).");
            }
            if (refusals.Count != before) continue;

            var doc = XDocument.Load(Paths.English(root, catalog), LoadOptions.PreserveWhitespace);
            foreach (var d in doc.Root!.Elements("data"))
            {
                if (d.Attribute("type") is not null) continue;
                var name = (string)d.Attribute("name")!;
                var value = d.Element("value");
                if (value is null) { value = new XElement("value"); d.AddFirst(value); }
                value.Value = file.Entries[name].Text;
                d.Elements("comment").Remove();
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
        var sb = new StringBuilder();
        var settings = new XmlWriterSettings { Indent = false, NewLineHandling = NewLineHandling.Entitize, OmitXmlDeclaration = true };
        using (var w = XmlWriter.Create(sb, settings)) doc.Root!.WriteTo(w);
        return "<?xml version=\"1.0\" encoding=\"utf-8\"?>" + newline + sb + newline;
    }
}
