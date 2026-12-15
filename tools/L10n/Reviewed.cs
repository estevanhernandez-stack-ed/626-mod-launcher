using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace L10n;

/// <summary>
/// What the reviewer has passed, per culture: <c>docs/l10n/&lt;culture&gt;/reviewed.json</c>, field id to the hash of the English hash plus the text.
/// A field whose record equals today's hash is reviewed and unchanged; any edit to the text or the English breaks the match.
/// </summary>
public sealed record Reviewed(int SchemaVersion, SortedDictionary<string, string> Fields)
{
    public const int CurrentSchema = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string PathFor(string root, string culture) => Path.Combine(root, "docs", "l10n", culture, "reviewed.json");

    public static Reviewed Empty() => new(CurrentSchema, new SortedDictionary<string, string>(StringComparer.Ordinal));

    /// <summary>The field id the reviewer sees: the catalog in lower case, a colon, the key.</summary>
    public static string FieldId(Catalog catalog, string key) => $"{catalog.ToString().ToLowerInvariant()}:{key}";

    /// <summary>The record for an entry as it stands now.</summary>
    public static string HashOf(Entry entry) => Hash.Of(entry.En + "\n" + entry.Text);

    public bool IsReviewed(string fieldId, Entry entry) => Fields.TryGetValue(fieldId, out var h) && h == HashOf(entry);

    public static Reviewed Load(string path)
    {
        if (!File.Exists(path)) return Empty();
        var raw = JsonSerializer.Deserialize<Raw>(File.ReadAllText(path, Encoding.UTF8), Options) ?? new Raw();
        return new Reviewed(raw.SchemaVersion, new SortedDictionary<string, string>(raw.Fields ?? new(), StringComparer.Ordinal));
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var json = JsonSerializer.Serialize(new Raw { SchemaVersion = SchemaVersion, Fields = Fields }, Options);
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmp, json + "\n", new UTF8Encoding(false));
            File.Move(tmp, path, overwrite: true);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    private sealed class Raw
    {
        public int SchemaVersion { get; set; } = CurrentSchema;
        public SortedDictionary<string, string>? Fields { get; set; }
    }
}
