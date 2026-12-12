using System.Text.Json;

namespace ModManager.Core.LibraryCheck;

/// <summary>One field a fix changed. <see cref="Before"/> and <see cref="After"/> are the field's JSON value
/// (a <see cref="JsonElement"/>, serialized with the registry's camelCase options), so any property type,
/// strings, lists and records alike, is recorded and restored the same way. <see cref="Field"/> is the
/// camelCase JSON name.</summary>
public sealed record FieldChange(string Field, JsonElement Before, JsonElement After);

/// <summary>A fix the library check made (or the App made for it, for a move). <see cref="Id"/> is a fresh GUID.</summary>
/// <para><see cref="Fingerprint"/> is the finding's disk-facts fingerprint, so an Undo can record a skip that keeps the same fix
/// from being applied again on the same facts. Null on records from before it existed and on moves.</para>
public sealed record AppliedFix(string Id, string GameId, string Kind, DateTime Utc, IReadOnlyList<FieldChange> Changes, string? Fingerprint = null);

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

    /// <summary>The quiet fixes of the last week, newest first: what the library home's one-line notice and its Undo
    /// read, so the line survives a restart and a later pass that found nothing. An undone fix has left the log.</summary>
    public static IReadOnlyList<AppliedFix> RecentQuiet(LibraryCheckLog log, DateTime nowUtc)
        => log.Applied
            .Where(a => a.Kind is LibraryFindingKinds.StoreMismatch or LibraryFindingKinds.ManifestRelink)
            .Where(a => nowUtc - a.Utc <= TimeSpan.FromDays(7))
            .OrderByDescending(a => a.Utc).ToList();

    public static string PathFor(string dataRoot) => Path.Combine(dataRoot, FileName);

    public static LibraryCheckLog Read(string dataRoot)
    {
        // A damaged log is set aside and a locked one held, never read as empty and written over (#458).
        var log = Persistence.DamagedFiles.Read(PathFor(dataRoot),
            t => JsonSerializer.Deserialize<LibraryCheckLog>(t, Opts), () => new LibraryCheckLog());
        log.Applied ??= new();
        log.Skipped ??= new();
        return log;
    }

    /// <summary>Read, change and write the log as one step within this process.</summary>
    internal static T Mutate<T>(string dataRoot, Func<LibraryCheckLog, T> change)
    {
        lock (Gate)
        {
            var log = Read(dataRoot);
            var r = change(log);
            Persistence.DamagedFiles.EnsureWritable(PathFor(dataRoot));
            AtomicJson.WriteJsonAtomic(PathFor(dataRoot), log);
            return r;
        }
    }
}
