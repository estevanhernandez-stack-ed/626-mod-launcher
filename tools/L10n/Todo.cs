using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace L10n;

/// <summary>For a plural family's member: the categories the culture needs, and the English of the forms English has.</summary>
public sealed record FormsInfo(IReadOnlyList<string> Required, IReadOnlyDictionary<string, string> English);

/// <summary>One sentence that needs a translation. <c>En</c> is the hash a merged entry must carry.</summary>
public sealed record TodoItem(Catalog Catalog, string Key, string English, string En, string Status, IReadOnlyList<string> Context, FormsInfo? Forms = null);

public static class Todo
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>The key's prefix up to the first <c>_</c> or <c>.</c>.</summary>
    public static string SurfaceOf(string key)
    {
        var i = key.AsSpan().IndexOfAny('_', '.');
        return i < 0 ? key : key[..i];
    }

    /// <summary>What a culture still owes: a slot with no text is missing, one whose hash differs from today's English is stale.</summary>
    public static IReadOnlyList<TodoItem> For(string root, string culture, string? surface = null)
    {
        var items = new List<TodoItem>();
        var context = new Context(root);
        foreach (var catalog in new[] { Catalog.App, Catalog.Core })
        {
            var english = Tables.ReadEnglish(root, catalog);
            var path = Paths.Json(root, culture, catalog);
            var entries = File.Exists(path) ? CatalogFile.Load(path).Entries : new SortedDictionary<string, Entry>(StringComparer.Ordinal);
            foreach (var slot in Families.Slots(english, culture))
            {
                if (surface is not null && SurfaceOf(slot.Key) != surface) continue;
                var hash = Hash.Of(slot.English);
                string status;
                if (!entries.TryGetValue(slot.Key, out var e) || string.IsNullOrWhiteSpace(e.Text)) status = "missing";
                else if (e.En != hash) status = "stale";
                else continue;
                var forms = slot.Family is null ? null : new FormsInfo(Families.Required(culture), Families.EnglishForms(english, slot.Family));
                items.Add(new TodoItem(catalog, slot.Key, slot.English, hash, status, context.Of(slot.Key), forms));
            }
        }
        return items;
    }

    /// <summary>Writes the work file: <c>{ "items": [ { catalog, key, english, en, context, forms, text } ] }</c> with <c>text</c> empty.</summary>
    public static void WriteStub(IReadOnlyList<TodoItem> items, string path)
    {
        var stub = new Stub(items.Select(i => new StubItem(i.Catalog.ToString(), i.Key, i.English, i.En, i.Context, i.Forms, "")).ToList());
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(dir);
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(stub, Options) + "\n", new UTF8Encoding(false));
            File.Move(tmp, path, overwrite: true);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    internal static Stub ReadStub(string path)
        => JsonSerializer.Deserialize<Stub>(File.ReadAllText(path, Encoding.UTF8), Options) ?? throw new InvalidDataException($"{path} is empty.");

    internal sealed record Stub(IReadOnlyList<StubItem> Items);

    internal sealed record StubItem(string Catalog, string Key, string English, string En, IReadOnlyList<string>? Context, FormsInfo? Forms, string Text);
}
