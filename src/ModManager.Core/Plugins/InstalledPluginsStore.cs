// src/ModManager.Core/Plugins/InstalledPluginsStore.cs
using System.IO;
using System.Text.Json;

namespace ModManager.Core.Plugins;

/// <summary>The on-disk record of which plugin is installed at which version (lives next to the
/// plugin dlls). Drives the "already current" gate and the "is anything installed" decision. camelCase
/// + atomic (via <see cref="AtomicJson"/>); a missing or corrupt file reads as "nothing installed".</summary>
public static class InstalledPluginsStore
{
    private sealed class File_ { public Dictionary<string, string> Versions { get; set; } = new(); }

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public static IReadOnlyDictionary<string, string> Read(string path)
    {
        // A damaged record is set aside and a locked one held, never read as empty and written over (#458).
        return Persistence.DamagedFiles.Read<IReadOnlyDictionary<string, string>>(path,
            t => JsonSerializer.Deserialize<File_>(t, Json)?.Versions, () => new Dictionary<string, string>());
    }

    public static void Write(string path, IReadOnlyDictionary<string, string> versions)
    {
        Persistence.DamagedFiles.EnsureWritable(path);
        AtomicJson.WriteJsonAtomic(path, new File_ { Versions = new Dictionary<string, string>(versions) });
    }
}
