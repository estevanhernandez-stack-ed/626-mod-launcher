using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace L10n;

/// <summary>One translated sentence: the text, the hash of the English it answers, and an optional translator note.</summary>
public sealed record Entry(string Text, string En, string? Note);

/// <summary>A culture's catalog for one table, <c>docs/l10n/&lt;culture&gt;/{app,core}.json</c>. Entries sort ordinally so diffs stay stable.</summary>
public sealed record CatalogFile(int SchemaVersion, string Culture, SortedDictionary<string, Entry> Entries)
{
    public const int CurrentSchema = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public static CatalogFile Load(string path)
    {
        var raw = JsonSerializer.Deserialize<Raw>(File.ReadAllText(path, Encoding.UTF8), Options)
            ?? throw new InvalidDataException($"{path} is empty.");
        var entries = new SortedDictionary<string, Entry>(StringComparer.Ordinal);
        foreach (var (k, v) in raw.Entries ?? new()) entries[k] = v;
        return new CatalogFile(raw.SchemaVersion, raw.Culture ?? "", entries);
    }

    /// <summary>Writes through a temp file and a rename.</summary>
    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(dir);
        var sorted = new SortedDictionary<string, Entry>(Entries, StringComparer.Ordinal);
        var json = JsonSerializer.Serialize(new Raw { SchemaVersion = SchemaVersion, Culture = Culture, Entries = sorted }, Options);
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
        public int SchemaVersion { get; set; }
        public string? Culture { get; set; }
        public SortedDictionary<string, Entry>? Entries { get; set; }
    }
}

public static class Hash
{
    public static string Of(string english) => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(english)));
}
