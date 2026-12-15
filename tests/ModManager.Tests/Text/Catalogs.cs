using System.Xml.Linq;

namespace ModManager.Tests.Text;

/// <summary>Reads the translation tables off the disk. English sits under "en-US"; every other culture is a folder or a file name.</summary>
internal static class Catalogs
{
    public const string English = "en-US";

    public static IReadOnlyDictionary<string, string> ReadTable(string path)
        => XDocument.Load(path).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? "", StringComparer.Ordinal);

    /// <summary>One culture per folder under src/ModManager.App/Strings that holds a Resources.resw.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> AppCultures(string repoRoot)
    {
        var strings = Path.Combine(repoRoot, "src", "ModManager.App", "Strings");
        var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        if (!Directory.Exists(strings)) return result;
        foreach (var dir in Directory.EnumerateDirectories(strings))
        {
            var file = Path.Combine(dir, "Resources.resw");
            if (File.Exists(file)) result[Path.GetFileName(dir)] = ReadTable(file);
        }
        return result;
    }

    /// <summary>CoreStrings.resx is en-US; each CoreStrings.&lt;culture&gt;.resx is that culture.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> CoreCultures(string repoRoot)
    {
        var dir = Path.Combine(repoRoot, "src", "ModManager.Core", "Text");
        var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(dir, "CoreStrings*.resx"))
        {
            var name = Path.GetFileNameWithoutExtension(file); // CoreStrings or CoreStrings.de-DE
            if (name == "CoreStrings") result[English] = ReadTable(file);
            else if (name.StartsWith("CoreStrings.", StringComparison.Ordinal)) result[name["CoreStrings.".Length..]] = ReadTable(file);
        }
        return result;
    }
}
