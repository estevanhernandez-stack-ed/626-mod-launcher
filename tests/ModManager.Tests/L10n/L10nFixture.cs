using L10n;

namespace ModManager.Tests.L10n;

using Cat = global::L10n.Catalog;

/// <summary>A temp repo root holding English tables, for the todo, merge and generator tests.</summary>
internal static class L10nFixture
{
    public static string Data(string key, string value) =>
        $"  <data name=\"{key}\" xml:space=\"preserve\"><value>{System.Security.SecurityElement.Escape(value)}</value></data>\r\n";

    public static string NewRoot((string Key, string En)[] app, (string Key, string En)[] core)
    {
        var root = Path.Combine(Path.GetTempPath(), "l10n-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "src", "ModManager.Core"));
        Write(Paths.English(root, Cat.App), app);
        Write(Paths.English(root, Cat.Core), core);
        return root;
    }

    private static void Write(string path, (string Key, string En)[] rows)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var body = string.Concat(rows.Select(r => Data(r.Key, r.En)));
        File.WriteAllText(path, "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<root>\r\n" + body + "</root>\r\n", new System.Text.UTF8Encoding(false));
    }

    public static void Complete(string root, Cat c, string culture, IEnumerable<(string Key, string En, string Text)> rows)
    {
        var f = new CatalogFile(1, culture, new(StringComparer.Ordinal));
        foreach (var (k, en, text) in rows) f.Entries[k] = new Entry(text, Hash.Of(en), null);
        f.Save(Paths.Json(root, culture, c));
    }

    public static void Clean(string root) { try { Directory.Delete(root, true); } catch { } }
}
