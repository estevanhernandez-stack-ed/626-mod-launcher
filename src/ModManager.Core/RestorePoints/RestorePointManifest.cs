using System.Text.Json.Serialization;

namespace ModManager.Core.RestorePoints;

/// <summary>Version + sentinel constants for restore-point manifests.</summary>
public static class RestorePoint
{
    /// <summary>Bump when the manifest shape changes. Restore refuses any manifest whose
    /// schemaVersion exceeds the running build's supported value.
    /// <para>2 (2026-10-02): vanilla records <c>turnedOffByClear</c>. A build that predates it would ignore
    /// the field and restore with every one of those mods left off while reporting success, so it refuses a
    /// v2 manifest instead ("update the launcher"). A v1 manifest still restores, as it always did.</para></summary>
    public const int SchemaVersion = 2;
}

/// <summary>What a restore point is for, when it isn't a plain Safe Clear. Stored as <c>kind</c> on the
/// manifest; absent means a Safe Clear point.</summary>
public static class RestorePointKinds
{
    /// <summary>The automatic single-game snapshot taken when Patch Day detects a patch.</summary>
    public const string PatchDay = "patchDay";

    /// <summary>The snapshot of a game's current state that a restore of a kind point takes first, so the
    /// restore can itself be undone. Restored through the same safe path as any kind point.</summary>
    public const string BeforeRestore = "beforeRestore";
}

/// <summary>The sealed on-disk record of a Safe Clear. camelCase JSON. <c>Complete</c> is the seal,
/// written LAST by the orchestrator — Restore refuses a manifest that isn't complete.</summary>
public sealed record RestorePointManifest(
    int SchemaVersion,
    string LauncherVersion,
    string CreatedUtc,
    bool Complete,
    bool KeepNexus,
    long TotalBytes,
    int FileCount,
    IReadOnlyList<GameArchive> Games,
    // Optional, omitted when null (a Safe Clear point). "patchDay" marks the capture-only, one-game snapshot
    // Patch Day takes (see RestorePointOrchestrator.CaptureGameOnlyAsync): it carries no turn-off record, and
    // RestoreAsync replays it as an overlay (see RestorePointEngine.PlanOverlay), never as a Safe Clear
    // replay. "beforeRestore" is the snapshot such a restore takes of the current state first.
    // Additive, no SchemaVersion bump.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Kind = null);

/// <summary>One game's archived state. EndState is "vanilla" | "modsActive".</summary>
public sealed record GameArchive(
    string Id,
    string GameName,
    string GameRoot,
    string EndState,
    IReadOnlyList<LaunchTarget> LaunchTargets,
    string? RequiredLauncher,
    IReadOnlyList<FrameworkArchive> Frameworks,
    IReadOnlyList<LoaderModState> LoaderMods,
    IReadOnlyList<OwnedModNote> OwnedMods,
    IReadOnlyList<MovedFile> MovedFiles,
    IReadOnlyList<ArchivedMod> Mods,
    string? OffboardingSheetGameFolderPath,
    // The game's live save folder (untouched by Safe Clear) + how many launcher-made save backups were
    // captured into this restore point. Surfaced on the off-boarding sheet so a reset never leaves the
    // user wondering about their saves. Defaulted/nullable — additive, no SchemaVersion bump.
    string? SaveLocation = null,
    int SaveBackupCount = 0,
    // Vanilla only (2026-10-02 safe-clear-holds-mods): the enabled rows this clear turns off through
    // ModToggle, sealed in CAPTURE before anything moves (Law A). Restore turns exactly this set back on.
    // Null = a manifest from before the record existed, or a modsActive game: Restore turns nothing on.
    IReadOnlyList<ClearedMod>? TurnedOffByClear = null,
    // The turn-offs that refused (a held earlier copy, a locked file). Written after MUTATE by an atomic
    // rewrite of the sealed manifest: a note for the sheet and for Restore, never part of the seal.
    IReadOnlyList<ClearSkip>? TurnOffSkipped = null,
    // The game's data dir at clear time: where the turned-off mods are held. Named on the sheet.
    string? DataDir = null,
    // Vanilla only: a copy, inside this restore point (games/<id>/held/<rel>), of every data-dir holding
    // folder the turn-offs filled, each file with its size + SHA-256. Rel is relative to the data dir. Written
    // after MUTATE by an atomic rewrite, and only once every copy for the game has finished and verified, so
    // a non-null list always describes a complete copy. Null = not copied (an older manifest, a clear that
    // died before the copy was recorded, or a copy that failed): Restore turns mods on from the data folder.
    IReadOnlyList<HeldCopy>? HeldCopies = null,
    // Vanilla only: every file still left in the game's MOD-ONLY folders after the turn-offs (files no mod
    // row claims: loose scripts, framework plugins, sidecars), moved into the restore point under
    // games/<id>/vanilla-remainder/<rel>. Rel is relative to the game root. Recorded (atomic manifest
    // rewrite) BEFORE any of them moves, so after a crash each is live or archived, never neither.
    // Null = an older manifest, or no sweep: Restore puts nothing back from here.
    IReadOnlyList<MovedFile>? VanillaRemainder = null,
    // What vanilla knowingly left in place, and why (another tool's folder, the base game's own content, a
    // file that could not be moved). Empty with a non-null VanillaRemainder means the mod folders are clean.
    IReadOnlyList<InPlaceNote>? LeftInPlace = null,
    // Skyrim SE / Fallout 4 / Starfield: Plugins.txt lives in AppData, outside every mod location, so it is
    // captured explicitly. Null = not one of those games, no file yet, or an older manifest.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PluginsTxtRecord? PluginsTxt = null);

/// <summary>The game's Plugins.txt as it was at capture: where it lives and the SHA-256 of the copy kept at
/// games/&lt;id&gt;/plugins-txt/Plugins.txt. Skyrim SE, Fallout 4 and Starfield only.</summary>
public sealed record PluginsTxtRecord(string Path, string Sha256);

/// <summary>Something vanilla left in place: a folder or file (relative to the game root) and why.</summary>
public sealed record InPlaceNote(string Path, string Reason,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ModManager.Core.Text.StoredText? Text = null);

/// <summary>The archived copy of one turned-off mod's data-dir holding folders.</summary>
public sealed record HeldCopy(string Name, IReadOnlyList<MovedFile> Files);

/// <summary>A framework whose install state was captured before any uninstall. CapturedStateRel is
/// the archive-relative folder holding the captured installed files (with live config edits).</summary>
public sealed record FrameworkArchive(
    string FrameworkId,
    string DisplayName,
    string Author,
    string InstallPath,
    IReadOnlyList<string> InstalledFiles,
    string? CapturedStateRel,
    // When the framework's install record was written, at capture. An overlay restore puts a framework's
    // files back only while the live install still carries this same stamp: a framework reinstalled or
    // updated since would otherwise end up a mix of two versions. Null = not recorded; the overlay then
    // leaves that framework alone. Additive.
    DateTime? InstalledUtc = null);

/// <summary>A loader-driven mod (UE4SS/BepInEx) whose enable state lives in a manifest, not files.</summary>
public sealed record LoaderModState(string Name, string Loader, bool Enabled, string Location);

/// <summary>A mod managed by an external tool (Vortex/MO2) — noted, never moved by Safe Clear.</summary>
public sealed record OwnedModNote(string Name, string ManagedBy);

/// <summary>A game-folder file moved into the archive's vanilla-moved/ tree. Rel is relative to the
/// game root; Sha256 lets restore verify byte-for-byte.</summary>
public sealed record MovedFile(string Rel, long Bytes, string? Sha256);

/// <summary>A mod's provenance line for the off-boarding sheet.</summary>
public sealed record ArchivedMod(
    string Name,
    bool Enabled,
    string? SourceUrl,
    string? SourceConfidence,
    string? InstalledUtc);

/// <summary>One row the vanilla end-state turns off: its listing name and location tag, enough for
/// Restore to find the row again and turn it on through <see cref="ModToggle"/>.</summary>
public sealed record ClearedMod(string Name, string Location);

/// <summary>A turn-off that did not take, and why (the toggle's own words). The mod is still active.</summary>
public sealed record ClearSkip(string Name, string Reason,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ModManager.Core.Text.StoredText? Text = null);
