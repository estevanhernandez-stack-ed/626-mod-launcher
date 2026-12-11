using System.Globalization;
using System.Reflection;
using System.Text.Json;
using ModManager.Core.Persistence;

namespace ModManager.Core.LibraryCheck;

public enum LibraryCheckUndoStatus { Ok, Refused, NotFound }

public sealed record LibraryCheckUndoOutcome(LibraryCheckUndoStatus Status, string Message);

/// <summary>One library check pass. The first fix of a pass backs games.json up (<see cref="EnsureBackup"/>);
/// the rest of the pass reuses that one backup.</summary>
public sealed class LibraryCheckPass
{
    public const string BackupPrefix = "games.json.bak-library-check-";
    public const int KeepBackups = 5;

    private readonly string _dataRoot;
    private readonly DateTime _nowUtc;
    private bool _done;

    public LibraryCheckPass(string dataRoot, DateTime nowUtc) { _dataRoot = dataRoot; _nowUtc = nowUtc; }

    /// <summary>Copy games.json to <c>games.json.bak-library-check-&lt;yyyyMMddTHHmmssZ&gt;</c> once per pass, then
    /// keep the newest five such backups (only that exact prefix is ever deleted).</summary>
    public void EnsureBackup()
    {
        if (_done) return;
        _done = true;
        var src = RegistryStore.PathFor(_dataRoot);
        if (!File.Exists(src)) return;
        var name = BackupPrefix + _nowUtc.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        RegistryStore.WithLock(_dataRoot, () => File.Copy(src, Path.Combine(_dataRoot, name), overwrite: true));
        try
        {
            var old = Directory.GetFiles(_dataRoot, BackupPrefix + "*")
                .Where(p => Path.GetFileName(p).StartsWith(BackupPrefix, StringComparison.Ordinal))
                .OrderByDescending(p => Path.GetFileName(p), StringComparer.Ordinal)
                .Skip(KeepBackups);
            foreach (var p in old) { try { File.Delete(p); } catch { /* an old backup left behind is harmless */ } }
        }
        catch { /* pruning is housekeeping, never a reason to fail the fix */ }
    }
}

/// <summary>Applying, recording, undoing and skipping library check findings. The registry is only ever
/// written inside <see cref="RegistryStore.Update(string, Action{GameRegistry}, TimeSpan?)"/>, and only the
/// fields a fix named, so a concurrent change to another field is kept.</summary>
public static class LibraryCheckApply
{
    private static readonly TimeSpan Debounce = TimeSpan.FromHours(24);

    private static readonly PropertyInfo[] Props = typeof(GameEntry)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.CanRead && p.SetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0)
        .ToArray();

    private static string Name(PropertyInfo p) => LibraryCheckLog.Opts.PropertyNamingPolicy!.ConvertName(p.Name);

    private static JsonElement ValueOf(PropertyInfo p, GameEntry e)
        => JsonSerializer.SerializeToElement(p.GetValue(e), p.PropertyType, LibraryCheckLog.Opts);

    /// <summary>Compact text for a JSON value, so a value read back from the indented log compares equal to a live one.</summary>
    private static string Canon(JsonElement e)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) e.WriteTo(w);
        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    /// <summary>The public settable properties whose JSON value differs, named in camelCase.</summary>
    public static IReadOnlyList<FieldChange> FieldChanges(GameEntry stored, GameEntry proposed)
    {
        var list = new List<FieldChange>();
        foreach (var p in Props)
        {
            var b = ValueOf(p, stored);
            var a = ValueOf(p, proposed);
            if (Canon(b) != Canon(a)) list.Add(new FieldChange(Name(p), b.Clone(), a.Clone()));
        }
        return list;
    }

    /// <summary>Apply a registry-only fix. Returns the applied record, or null when the game is gone (or there was
    /// nothing to change). Throws <see cref="ArgumentException"/> for a move or a finding with no proposal.</summary>
    public static AppliedFix? Apply(string dataRoot, LibraryFinding finding, DateTime nowUtc, LibraryCheckPass? pass = null)
    {
        if (finding.Kind == LibraryFindingKinds.Moved)
            throw new ArgumentException("A move is applied through the registration repair, not here.", nameof(finding));
        if (finding.Proposed is null)
            throw new ArgumentException("This finding has no fix to apply.", nameof(finding));

        var proposed = finding.Proposed;
        pass?.EnsureBackup(); // before the registry lock: the backup takes that lock itself
        IReadOnlyList<FieldChange>? changes = null;
        var found = RegistryStore.Update(dataRoot, reg =>
        {
            var entry = reg.Games.FirstOrDefault(g => g.Id == finding.GameId);
            if (entry is null) return (reg, false);
            // Set only the fields the fix names, onto the entry as it is now, so a concurrent change elsewhere is kept.
            changes = NamedChanges(entry, proposed, finding);
            foreach (var c in changes)
            {
                var p = Props.First(x => Name(x) == c.Field);
                p.SetValue(entry, p.GetValue(proposed));
            }
            return (reg, true);
        });
        if (!found || changes is null || changes.Count == 0) return null;

        var rec = new AppliedFix(Guid.NewGuid().ToString("D"), finding.GameId, finding.Kind, nowUtc, changes, finding.Fingerprint);
        LibraryCheckLog.Mutate(dataRoot, log => { log.Applied.Add(rec); return 0; });
        return rec;
    }

    // The proposal was cloned from the entry as Find saw it, so an edit to some other field since then shows up
    // as a difference too. Each kind therefore names the fields it may touch (FixFields); only those are copied.
    private static IReadOnlyList<FieldChange> NamedChanges(GameEntry now, GameEntry proposed, LibraryFinding finding)
    {
        var all = FieldChanges(now, proposed);
        if (!FixFields.TryGetValue(finding.Kind, out var allowed)) return all;
        return all.Where(c => allowed.Contains(c.Field)).ToList();
    }

    /// <summary>The fields each registry-only kind is allowed to touch. Anything else the proposal differs on
    /// came from an edit made after Find looked, and is left as it is. A kind not listed takes every field the proposal differs on; every registry-only kind is listed.</summary>
    private static readonly Dictionary<string, HashSet<string>> FixFields = new()
    {
        [LibraryFindingKinds.StoreMismatch] = new() { "steamAppId", "storeSource", "launchUrl", "launchTargets", "modEngineConfig" },
        [LibraryFindingKinds.ManifestRelink] = new() { "manifestId" },
        // Exactly the three fields GameRegistration.Apply (Re-scan) sets.
        [LibraryFindingKinds.LaunchStale] = new() { "modLocations", "launchTargets", "modEngineConfig" },
    };

    /// <summary>Log a move the App performed through the registration repair. No registry write here.</summary>
    public static AppliedFix RecordMoved(string dataRoot, GameEntry stored, GameEntry proposed, DateTime nowUtc)
    {
        var rec = new AppliedFix(Guid.NewGuid().ToString("D"), stored.Id, LibraryFindingKinds.Moved, nowUtc, FieldChanges(stored, proposed));
        LibraryCheckLog.Mutate(dataRoot, log => { log.Applied.Add(rec); return 0; });
        return rec;
    }

    public static LibraryCheckUndoOutcome Undo(string dataRoot, string appliedId)
    {
        var rec = LibraryCheckLog.Read(dataRoot).Applied.FirstOrDefault(a => a.Id == appliedId);
        if (rec is null)
            return new(LibraryCheckUndoStatus.NotFound, "626 has no record of that fix, so there is nothing to undo.");
        if (rec.Kind == LibraryFindingKinds.Moved)
            return new(LibraryCheckUndoStatus.Refused, "That fix moved the game's data on disk, so it can't be undone here. Game setup can point the game back.");

        var outcome = RegistryStore.Update(dataRoot, reg =>
        {
            var entry = reg.Games.FirstOrDefault(g => g.Id == rec.GameId);
            if (entry is null)
                return (reg, new LibraryCheckUndoOutcome(LibraryCheckUndoStatus.NotFound, "That game isn't in the library any more, so there is nothing to undo."));
            foreach (var c in rec.Changes)
            {
                var p = Props.FirstOrDefault(x => Name(x) == c.Field);
                if (p is null || Canon(ValueOf(p, entry)) != Canon(c.After))
                    return (reg, new LibraryCheckUndoOutcome(LibraryCheckUndoStatus.Refused,
                        $"Someone changed {entry.GameName} after 626 fixed it, so 626 left it alone."));
            }
            foreach (var c in rec.Changes)
            {
                var p = Props.First(x => Name(x) == c.Field);
                p.SetValue(entry, c.Before.Deserialize(p.PropertyType, LibraryCheckLog.Opts));
            }
            return (reg, new LibraryCheckUndoOutcome(LibraryCheckUndoStatus.Ok, $"Put {entry.GameName} back the way it was."));
        });
        if (outcome.Status == LibraryCheckUndoStatus.Ok)
            LibraryCheckLog.Mutate(dataRoot, log =>
            {
                log.Applied.RemoveAll(a => a.Id == appliedId);
                // An undone fix stays undone: without this skip the next pass would apply it again, unasked.
                if (rec.Fingerprint is { } fp
                    && !log.Skipped.Any(s => s.GameId == rec.GameId && s.Kind == rec.Kind && s.Fingerprint == fp))
                    log.Skipped.Add(new SkippedFinding(rec.GameId, rec.Kind, fp, DateTime.UtcNow));
                return 0;
            });
        return outcome;
    }

    public static void Skip(string dataRoot, LibraryFinding finding, DateTime nowUtc)
        => LibraryCheckLog.Mutate(dataRoot, log =>
        {
            if (!IsSkipped(log, finding))
                log.Skipped.Add(new SkippedFinding(finding.GameId, finding.Kind, finding.Fingerprint, nowUtc));
            return 0;
        });

    public static bool IsSkipped(LibraryCheckLog log, LibraryFinding finding)
        => log.Skipped.Any(s => s.GameId == finding.GameId && s.Kind == finding.Kind && s.Fingerprint == finding.Fingerprint);

    public static bool ShouldRun(LibraryCheckLog log, DateTime nowUtc, bool forced)
        => forced || NexusPollStamp.ShouldPoll(log.LastRunUtc, nowUtc, Debounce);

    public static void MarkRun(string dataRoot, DateTime nowUtc)
        => LibraryCheckLog.Mutate(dataRoot, log => { log.LastRunUtc = nowUtc; return 0; });
}
