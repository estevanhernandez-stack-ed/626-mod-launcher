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

    /// <summary>
    /// Where a surface filter reads: the key starts with <paramref name="prefix"/>, ordinal and case-sensitive.
    /// <c>Settings</c> takes <c>Settings_Backdrop</c> and <c>SettingsAgentToolSetUp.Content</c>; <c>Settings_</c> takes the first only.
    /// </summary>
    public static bool Matches(string key, string? prefix) => prefix is null || key.StartsWith(prefix, StringComparison.Ordinal);

    /// <summary>
    /// What a culture still owes: a slot with no text is missing, one whose hash differs from today's English is stale.
    /// <paramref name="surface"/> is a key prefix (see <see cref="Matches"/>).
    /// </summary>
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
                if (!Matches(slot.Key, surface)) continue;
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

    /// <summary>The items a run asks for, and why it asks for nothing when it does.</summary>
    public sealed record Selection(IReadOnlyList<TodoItem> Items, string? Problem);

    /// <summary>
    /// <see cref="For"/> cut to a chunk: the matches in ordinal key order (the App's before the Core's on a tie), then
    /// <paramref name="skip"/> dropped and at most <paramref name="max"/> kept. A prefix no English key starts with, a skip past
    /// the end or a max below 1 is a <see cref="Selection.Problem"/>, never an empty success.
    /// </summary>
    public static Selection Select(string root, string culture, string? surface, int skip, int? max)
    {
        if (max is < 1) return new([], $"--max {max} selects nothing: give 1 or more.");
        if (skip < 0) return new([], $"--skip {skip} is below 0.");
        if (surface is not null && !AnyEnglishKey(root, surface))
            return new([], $"No English key starts with \"{surface}\" (a prefix match, case counts).");
        var owed = For(root, culture, surface).OrderBy(i => i.Key, StringComparer.Ordinal).ThenBy(i => i.Catalog).ToList();
        if (skip > 0 && skip >= owed.Count)
            return new([], $"--skip {skip} is past the end: {owed.Count} items match.");
        var chunk = owed.Skip(skip);
        if (max is { } m) chunk = chunk.Take(m);
        return new(chunk.ToList(), null);
    }

    /// <summary>True when any English key of either table starts with the prefix.</summary>
    public static bool AnyEnglishKey(string root, string prefix)
        => new[] { Catalog.App, Catalog.Core }.Any(c => Tables.ReadEnglish(root, c).Keys.Any(k => Matches(k, prefix)));

    /// <summary>
    /// Counts for the printed list. With a prefix there is one group, the prefix. Without, a group is the first PascalCase word of
    /// the key's surface (<c>SettingsAgentToolSetUp.Content</c> is <c>Settings</c>), a prefix that selects that group.
    /// </summary>
    public static IReadOnlyList<(string Group, int Count)> Groups(IReadOnlyList<TodoItem> items, string? prefix)
    {
        if (prefix is not null) return items.Count == 0 ? [] : [(prefix, items.Count)];
        return items.GroupBy(i => FirstWord(SurfaceOf(i.Key)), StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, g.Count()))
            .ToList();
    }

    private static string FirstWord(string surface)
    {
        for (var i = 1; i < surface.Length; i++)
            if (char.IsUpper(surface[i]) && char.IsLower(surface[i - 1])) return surface[..i];
        return surface;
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
