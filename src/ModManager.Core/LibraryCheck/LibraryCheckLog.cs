using System.Text.Json;

namespace ModManager.Core.LibraryCheck;

/// <summary>One field a fix changed. <see cref="Before"/> and <see cref="After"/> are the field's JSON value
/// (a <see cref="JsonElement"/>, serialized with the registry's camelCase options), so any property type,
/// strings, lists and records alike, is recorded and restored the same way. <see cref="Field"/> is the
/// camelCase JSON name.</summary>
public sealed record FieldChange(string Field, JsonElement Before, JsonElement After);

/// <summary>A fix the library check made (or the App made for it, for a move). <see cref="Id"/> is a fresh GUID.</summary>
public sealed record AppliedFix(string Id, string GameId, string Kind, DateTime Utc, IReadOnlyList<FieldChange> Changes);

/// <summary>A finding the person said no to. It holds while the fingerprint (the disk facts behind it) is the same.</summary>
public sealed record SkippedFinding(string GameId, string Kind, string Fingerprint, DateTime Utc);

/// <summary>
/// The library check's log, <c>library-check.json</c> in the data root: what was fixed (so it can be undone),
/// what was skipped (so it isn't asked again), and when the check last ran (the 24-hour debounce).
/// camelCase, written via <see cref="AtomicJson"/>. <see cref="Read"/> never throws: a missing or torn file
/// reads as empty.
/// </summary>
public sealed class LibraryCheckLog
{
    public const string FileName = "library-check.json";

    public List<AppliedFix> Applied { get; set; } = new();
    public List<SkippedFinding> Skipped { get; set; } = new();
    public DateTime? LastRunUtc { get; set; }

    internal static readonly JsonSerializerOptions Opts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private static readonly object Gate = new();

    public static string PathFor(string dataRoot) => Path.Combine(dataRoot, FileName);

    public static LibraryCheckLog Read(string dataRoot)
    {
        try
        {
            var path = PathFor(dataRoot);
            if (!File.Exists(path)) return new LibraryCheckLog();
            var log = JsonSerializer.Deserialize<LibraryCheckLog>(File.ReadAllText(path), Opts) ?? new LibraryCheckLog();
            log.Applied ??= new();
            log.Skipped ??= new();
            return log;
        }
        catch { return new LibraryCheckLog(); }
    }

    /// <summary>Read, change and write the log as one step within this process.</summary>
    internal static T Mutate<T>(string dataRoot, Func<LibraryCheckLog, T> change)
    {
        lock (Gate)
        {
            var log = Read(dataRoot);
            var r = change(log);
            AtomicJson.WriteJsonAtomic(PathFor(dataRoot), log);
            return r;
        }
    }
}
