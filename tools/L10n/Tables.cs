using System.Xml.Linq;

namespace L10n;

public enum Catalog { App, Core }

public static class Paths
{
    public static string Json(string root, string culture, Catalog catalog)
        => Path.Combine(root, "docs", "l10n", culture, catalog == Catalog.App ? "app.json" : "core.json");

    public static string English(string root, Catalog catalog) => catalog == Catalog.App
        ? Path.Combine(root, "src", "ModManager.App", "Strings", "en-US", "Resources.resw")
        : Path.Combine(root, "src", "ModManager.Core", "Text", "CoreStrings.resx");

    public static string CultureTable(string root, Catalog catalog, string culture) => catalog == Catalog.App
        ? Path.Combine(root, "src", "ModManager.App", "Strings", culture, "Resources.resw")
        : Path.Combine(root, "src", "ModManager.Core", "Text", $"CoreStrings.{culture}.resx");
}

public static class Tables
{
    /// <summary>The English strings in file order. A <c>data</c> element with a <c>type</c> is a resource, not a sentence, and is skipped.</summary>
    public static IReadOnlyDictionary<string, string> ReadEnglish(string root, Catalog catalog)
    {
        var doc = XDocument.Load(Paths.English(root, catalog));
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var d in doc.Root!.Elements("data"))
        {
            if (d.Attribute("type") is not null) continue;
            result[(string)d.Attribute("name")!] = (string?)d.Element("value") ?? "";
        }
        return result;
    }
}
