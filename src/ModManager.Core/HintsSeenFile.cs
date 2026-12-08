using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModManager.Core;

/// <summary>
/// The onboarding hints a person has dismissed: <c>"hintsSeen": [ids]</c> in <c>app-settings.json</c>.
/// Kept out of <see cref="AppSettingsSnapshot"/> on purpose: that positional record is what the agent's
/// <c>get_app_settings</c> reports, and this key is nobody's business but the hint slots. Writes go
/// through <see cref="AppSettingsFile.WriteKey"/>, so the lock, the atomic rename and every other key
/// are kept. Ids this build does not know are carried forward, so an older build never erases a newer
/// one's dismissals. Never throws on read.
/// </summary>
public static class HintsSeenFile
{
    public const string Key = "hintsSeen";

    public static IReadOnlySet<string> Read(string path)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            if (!File.Exists(path)) return seen;
            string text;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(fs)) text = r.ReadToEnd();
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty(Key, out var arr)
                || arr.ValueKind != JsonValueKind.Array) return seen;
            foreach (var e in arr.EnumerateArray())
                if (e.ValueKind == JsonValueKind.String && e.GetString() is { Length: > 0 } id) seen.Add(id);
        }
        catch { /* torn or unreadable: nothing seen, so the hints show again rather than vanish */ }
        return seen;
    }

    /// <summary>Records <paramref name="id"/> as dismissed. Reads then merges through
    /// <see cref="AppSettingsFile.WriteKey"/>, which takes the settings lock itself; wrapping this in
    /// <see cref="AppSettingsFile.WithLock"/> as well would block on its own file lock.</summary>
    public static void Dismiss(string path, string id)
    {
        var seen = Read(path);
        if (seen.Contains(id)) return;
        var arr = new JsonArray();
        foreach (var s in seen.Append(id)) arr.Add(s);
        AppSettingsFile.WriteKey(path, Key, arr);
    }

    public static void Reset(string path) => AppSettingsFile.WriteKey(path, Key, new JsonArray());
}
