using System.Text.Json;

namespace ModManager.Core.Catalog;

/// <summary>
/// Per-game user overrides for direct-inject mod config-file paths. Persisted at
/// <c>&lt;gameData&gt;/direct-inject/config-overrides.json</c>. A missing file is "no overrides"; a damaged one is set
/// aside and a locked one held (<see cref="Persistence.DamagedFiles"/>), so Load never throws and Save never writes
/// over a file it couldn't read. Save goes through <see cref="AtomicJson"/>.
///
/// Key structure: <c>OverridesByModId[modId][relativeConfigPath] = absoluteOverridePath</c>.
/// Lets the user point at a Seamless settings.ini that isn't where the catalog default
/// expects it (different folder / different drive entirely).
/// </summary>
public sealed record DirectInjectConfigOverrides(
    IReadOnlyDictionary<string, Dictionary<string, string>> OverridesByModId)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public static DirectInjectConfigOverrides Empty { get; } =
        new(new Dictionary<string, Dictionary<string, string>>());

    public static DirectInjectConfigOverrides Load(string gameDataDir)
    {
        var path = PathFor(gameDataDir);
        return Persistence.DamagedFiles.Read(path, t => JsonSerializer.Deserialize<DirectInjectConfigOverrides>(t, Json), () => Empty);
    }

    private static string PathFor(string gameDataDir) => Path.Combine(gameDataDir, "direct-inject", "config-overrides.json");

    public static void Save(string gameDataDir, DirectInjectConfigOverrides overrides)
    {
        // Was delete-then-move, which left no file at all if the app died between the two (#458).
        var path = PathFor(gameDataDir);
        Persistence.DamagedFiles.EnsureWritable(path);
        AtomicJson.WriteTextAtomic(path, JsonSerializer.Serialize(overrides, Json));
    }
}
