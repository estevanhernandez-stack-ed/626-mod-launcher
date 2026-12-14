using ModManager.Core;

namespace ModManager.Core.RestorePoints;

/// <summary>What the user chose in the Safe Clear dialog (Phase 1B-2 builds this).</summary>
public sealed record SafeClearOptions
{
    public bool CreateRestorePoint { get; init; } = true;          // archive on by default, skippable
    public bool KeepNexus { get; init; } = true;                    // keep nexus.json (Law D)
    public string DefaultEndState { get; init; } = "vanilla";       // applied to games without an override
    public IReadOnlyDictionary<string, string> PerGameEndState { get; init; }
        = new Dictionary<string, string>();                         // gameId -> "vanilla" | "modsActive"
}

/// <summary>Result of a Safe Clear (for the dialog to report).</summary>
public sealed record SafeClearResult(
    bool Ok, string? RefusedReason, string? RestorePointTimestamp,
    IReadOnlyList<string> PerGameSheetPaths, IReadOnlyList<string> Warnings);

/// <summary>A pre-flight blocker (free space, game running, offline drive).</summary>
public sealed record PreflightBlocker(string Kind, string Detail);

/// <summary><c>Kind</c> is the manifest's kind (see <see cref="RestorePointKinds"/>); null for a Safe Clear point.</summary>
public sealed record RestorePointInfo(string Timestamp, IReadOnlyList<string> GameNames, long TotalBytes, bool Complete,
    string? Kind = null);

/// <summary>Result of <see cref="RestorePointOrchestrator.CaptureGameOnlyAsync"/>. An expected failure
/// (unknown game, a Safe Clear in progress, no space, an unreadable file) is <c>Ok=false</c> with a reason in
/// the app's voice, never a throw; nothing is left behind.</summary>
/// <remarks><c>RefusedText</c> is the reason as a key and data, and <c>RefusedEnglish</c> its English: what Patch Day
/// stores. A refusal that never had a key (a thrown failure the caller described) carries only the English.</remarks>
public sealed record CaptureOnlyResult(bool Ok, string? RefusedReason, string? RestorePointTimestamp,
    ModManager.Core.Text.StoredText? RefusedText = null, string? RefusedEnglish = null);

/// <param name="LogDetail">On a restore that failed partway, the failure in English with its key and stack
/// (<c>CoreTextLog.Describe</c>), for the error log: <see cref="RefusedReason"/> is the person's language.</param>
public sealed record RestoreResult(bool Ok, string? RefusedReason, IReadOnlyList<RestoreConflict> Conflicts, IReadOnlyList<string> Warnings,
    string? LogDetail = null);

/// <summary>A Safe Clear that didn't finish. <c>NewerSchema</c>: the point IS sealed, by a newer 626 than
/// this one; it can't be restored here and must never be offered for discard (it is not partial).</summary>
public sealed record InterruptedClear(string Timestamp, bool Sealed, bool NewerSchema = false);

/// <summary>App-side seam: the nexus.json keep/skip decision (DPAPI lives in the App impl).</summary>
public interface INexusGate { bool IsConnected { get; } void DeleteStoredKey(); }

/// <summary>App-side seam: is any of a game's launch-target processes running?</summary>
public interface IGameRunningProbe { bool AnyRunning(GameEntry game); }

/// <summary>App-side seam: the registered games + their live contexts (LauncherService in the App).
/// The orchestrator owns the games.json FILE (it copies it verbatim into/out of the archive via its
/// dataRoot — full GameEntry fidelity, unlike the lossy per-game manifest entry). The provider only
/// reads the live registry and re-reads after the orchestrator changes games.json on disk.</summary>
public interface IGameProvider
{
    IReadOnlyList<GameEntry> Games { get; }                 // current registry (re-read fresh)
    GameContext ContextFor(GameEntry game);
    void Reload();                                          // re-read games.json + refresh UI after on-disk change
}
