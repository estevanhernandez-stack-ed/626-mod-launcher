namespace L10n;

public sealed record MergeResult(int Merged, IReadOnlyList<string> Refusals);

public static class Merge
{
    /// <summary>
    /// Takes a filled work file into the culture's catalogs. An empty text is skipped; an item whose hash is not today's expected
    /// hash for its key is refused, so work done against an older English never lands. Creates a catalog file when the culture has none.
    /// Contract: valid items are saved even when others are refused, and the CLI then exits 1. Run again after fixing the refused ones.
    /// </summary>
    public static MergeResult Into(string root, string culture, string stubPath)
    {
        var stub = Todo.ReadStub(stubPath);
        var refusals = new List<string>();
        var merged = 0;
        var files = new Dictionary<Catalog, CatalogFile>();
        var expected = new Dictionary<Catalog, Dictionary<string, string>>();

        foreach (var item in stub.Items)
        {
            if (string.IsNullOrWhiteSpace(item.Text)) continue;
            if (!Enum.TryParse<Catalog>(item.Catalog, out var catalog)) { refusals.Add($"{item.Key}: unknown catalog \"{item.Catalog}\"."); continue; }
            if (!expected.TryGetValue(catalog, out var want))
                expected[catalog] = want = Families.Slots(Tables.ReadEnglish(root, catalog), culture).ToDictionary(s => s.Key, s => s.English, StringComparer.Ordinal);
            if (!want.TryGetValue(item.Key, out var english)) { refusals.Add($"{catalog}: {item.Key} is not a key {culture} holds."); continue; }
            if (item.En != Hash.Of(english)) { refusals.Add($"{catalog}: {item.Key} answers an older English (hash differs). Run todo again."); continue; }

            if (!files.TryGetValue(catalog, out var file))
            {
                var path = Paths.Json(root, culture, catalog);
                files[catalog] = file = File.Exists(path) ? CatalogFile.Load(path) : new CatalogFile(CatalogFile.CurrentSchema, culture, new SortedDictionary<string, Entry>(StringComparer.Ordinal));
            }
            file.Entries[item.Key] = new Entry(item.Text, item.En, file.Entries.TryGetValue(item.Key, out var old) ? old.Note : null);
            merged++;
        }

        foreach (var (catalog, file) in files) file.Save(Paths.Json(root, culture, catalog));
        return new MergeResult(merged, refusals);
    }
}
