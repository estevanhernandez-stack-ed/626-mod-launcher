using System.Text.Json;
using System.Text.RegularExpressions;
using ModManager.Core.Catalog;

namespace ModManager.Core;

/// <summary>
/// A recognized direct-inject mod: a friendly name, a kind chip, the file/folder we saw, and the
/// full set of mod-owned entries (files/folders) present — the things a toggle moves.
/// </summary>
public sealed record DirectInjectMod(string Name, string Kind, string Evidence, IReadOnlyList<string> Entries);

/// <summary>
/// Recognizes — and reversibly enables/disables — FromSoftware mods that don't use Mod Engine 2:
/// the loose-file kind dropped into the game's exe folder (ReShade, Seamless Co-op, frame-gen
/// loaders, a replaced regulation.bin, ultrawide fixes). Loose files there are indistinguishable
/// from the game's own, so this is a curated signature catalog, not a heuristic — which is what
/// makes moving a mod's owned set safe (the catalog never lists vanilla or shared-loader files).
/// Disabling MOVES the owned set to a holding folder; nothing is ever deleted.
/// </summary>
public static class DirectInject
{
    // The archive seam: one reader for all mod-archive reading (zip/7z/rar/tar via SharpCompress).
    // Static so the existing static install methods keep their shape. Replaces raw ZipFile.OpenRead.
    private static readonly IArchiveReader Archive = new SharpCompressArchiveReader();

    // True for any archive container we route through the seam (zip/7z/rar). Mirrors intake.
    private static bool IsArchive(string src)
        => Intake.ArchiveExtensions.Any(a => src.EndsWith(a, StringComparison.OrdinalIgnoreCase));

    // Detection catalog now lives in KnownDirectInjectMod.Catalog — Phase 1 of the unified
    // mod/tool/framework catalog. Same six entries, same matching behavior (Files / Dirs /
    // FileContains renamed to InstallSignatureFiles / Dirs / Contains); plus a new ConfigPaths
    // field that drives the pencil icon for direct-inject mods.

    /// <summary>
    /// Recognize which catalog-named direct-inject mods a zip archive INSTALLS, by running the same
    /// signature rules (<see cref="Signature"/>) the on-disk recognizer uses against the archive's
    /// entry list. Case-insensitive. Returns distinct mod names that matched; empty if nothing did.
    /// Pure - takes the entry names only, no IO.
    /// </summary>
    public static IReadOnlyList<string> MatchSignaturesInZip(IEnumerable<string> zipEntryNames)
    {
        var entries = (zipEntryNames ?? Enumerable.Empty<string>())
            .Where(n => !string.IsNullOrEmpty(n))
            .Select(n => n.Replace('\\', '/'))
            .ToList();
        if (entries.Count == 0) return Array.Empty<string>();

        // Pre-compute the things each Signature predicate looks at.
        var basenamesLower = entries
            .Select(n => System.IO.Path.GetFileName(n).ToLowerInvariant())
            .Where(n => n.Length > 0)
            .ToHashSet();
        var dirSegmentsLower = entries
            .SelectMany(n => n.Split('/', StringSplitOptions.RemoveEmptyEntries).SkipLast(1))
            .Select(s => s.ToLowerInvariant())
            .ToHashSet();

        var hits = new List<string>();
        foreach (var sig in KnownDirectInjectMod.Catalog)
        {
            if (sig.InstallSignatureFiles.Any(f => basenamesLower.Contains(f.ToLowerInvariant()))) { hits.Add(sig.DisplayName); continue; }
            if (sig.InstallSignatureDirs.Any(d => dirSegmentsLower.Contains(d.ToLowerInvariant()))) { hits.Add(sig.DisplayName); continue; }
            if (sig.InstallSignatureContains.Any(f =>
                basenamesLower.Any(b => b.Contains(f, StringComparison.OrdinalIgnoreCase))))
            {
                hits.Add(sig.DisplayName);
            }
        }
        return hits.Distinct().ToList();
    }

    /// <summary>The catalog label for the bare DLL mod loader — hidden once its individual mods are listed.</summary>
    public const string LoaderName = "DLL mod loader"; // not-prose: identity, compared at DirectInjectListing.cs:89 and persisted as DisabledMeta.Name
    internal const string ModsDir = "mods";

    /// <summary>DLL proxies the OS auto-loads into ANY process started from the game's exe folder (the
    /// loader-hijack surface — dinput8 et al. are the names Windows probes adjacent to the exe). One of
    /// these sitting at the play-folder TOP crashes a plain vanilla/Steam launch ("unable to start
    /// correctly", 0xc000007b / 0xc0000142).</summary>
    public static readonly IReadOnlyList<string> ProcessLoadProxies =
        new[] { "dinput8.dll", "dxgi.dll", "d3d11.dll", "d3d9.dll", "version.dll", "winmm.dll", "winhttp.dll", "ersc.dll" };

    /// <summary>True when any TOP-LEVEL file is a process-load proxy DLL. Takes the play folder's
    /// top-level file names directly — deliberately NOT the mod-row list, which drops the loader row
    /// when its mods\ folder has contents and would hide dinput8.dll from this physical check. The OS
    /// hijack is a fact of the filesystem, not of how the launcher chooses to display rows. Pure.</summary>
    public static bool AnyProcessLoadProxy(IEnumerable<string> topLevelFiles)
        => (topLevelFiles ?? Enumerable.Empty<string>())
            .Select(f => Path.GetFileName(f))
            .Any(n => ProcessLoadProxies.Contains(n, StringComparer.OrdinalIgnoreCase));

    /// <summary>The recognized process-load proxy DLL NAMES present among the given top-level paths
    /// (the list form of <see cref="AnyProcessLoadProxy"/>; same name set, <see cref="ProcessLoadProxies"/>).</summary>
    public static IReadOnlyList<string> ProcessLoadProxiesIn(IEnumerable<string> topLevelPaths)
        => topLevelPaths.Select(Path.GetFileName)
            .Where(n => n is not null && ProcessLoadProxies.Contains(n!, StringComparer.OrdinalIgnoreCase))
            .Select(n => n!).ToList();

    /// <summary>Where a proxy DLL goes when it is stepped aside. ONE spelling, in Core, because two
    /// callers need it and they must never disagree: the vanilla-launch step-aside writes here, and
    /// the listing lane reads here to decide whether a loader row shows as off. If those drifted, a
    /// stepped-aside loader would disappear from the list instead of reading disabled - a one-way
    /// door in a launcher whose whole promise is that nothing is.</summary>
    public static string VanillaProxyHolding(string playFolder) => Path.Combine(playFolder, "_626", "vanilla-proxy");

    /// <summary>Step a single top-level file aside to a holding folder (reversible move, no delete).
    /// No-op when the file is absent; never clobbers an existing held copy.</summary>
    public static void DisableSingleFile(string playFolder, string holdingRoot, string fileName)
    {
        var src = Path.Combine(playFolder, fileName);
        if (!File.Exists(src)) return;
        Directory.CreateDirectory(holdingRoot);
        var dest = Path.Combine(holdingRoot, fileName);
        if (File.Exists(dest)) return;          // already aside
        File.Move(src, dest);
    }

    /// <summary>Restore a single file stepped aside by <see cref="DisableSingleFile"/> (no-clobber).</summary>
    public static void EnableSingleFile(string playFolder, string holdingRoot, string fileName)
    {
        var src = Path.Combine(holdingRoot, fileName);
        var dest = Path.Combine(playFolder, fileName);
        if (!File.Exists(src) || File.Exists(dest)) return;
        File.Move(src, dest);
    }

    private const string MetaFile = "__626mod.json";

    // AtomicJson writes camelCase (Electron-shared convention); read tolerant of casing.
    private static readonly JsonSerializerOptions MetaJson = new() { PropertyNameCaseInsensitive = true };

    private sealed class DisabledMeta
    {
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "";
        public List<string> Entries { get; set; } = new();
        /// <summary>Game files this turn-off put back from the replaced store, so turning the mod on knows to return
        /// them to their batch. Null on a record from an older build, and on a mod that replaced nothing.</summary>
        public List<RestoredOriginal>? Restored { get; set; }
    }

    /// <summary>One original swapped back into the play folder: the entry, the batch folder (its name under
    /// <see cref="ReplacedRoot"/>) it came out of and goes back into, and its size and SHA-256. The original is known
    /// by CONTENT: a different file later put at the same path (another mod dropped over it) is not the original, and
    /// is never hidden, exempted from vanilla, or filed away into the batch as one (reversibility audit, 2026-11-18).</summary>
    private sealed class RestoredOriginal
    {
        public string Entry { get; set; } = "";
        public string Batch { get; set; } = "";
        public long Bytes { get; set; }
        public string Sha256 { get; set; } = "";
    }

    /// <summary>The batch folder holding the game's own copy of <paramref name="entry"/>. A later batch can hold an older
    /// version of a MOD (vanilla, then v1, then v2 leaves v1 in the second batch), so the earliest batch is the one that
    /// holds what was there before 626 touched the path. Except across a game patch: a copy stashed before the game
    /// executable's last write is the previous version's file, and 1.0's regulation.bin against a 1.1 executable won't
    /// start. So the earliest batch stashed after that write wins, and the earliest overall only when there is none.
    /// Null when nothing was replaced there, or the copy is gone.
    /// <para>Reads only the store beside the game (<see cref="ReplacedRoot"/>), not <c>Scanner.ExecuteIntake</c>'s under
    /// the data folder. Every FromSoft drop goes through this class's own <c>Execute</c> into that store: the drop lane
    /// follows the engine, and Mod Engine 2 drops are refused (pinned by
    /// <c>DropRouterTests.A_fromsoft_drop_never_reaches_the_mod_folder_lane_so_its_originals_stay_beside_the_game</c>).
    /// Route a FromSoft drop through the mod-folder lane and this must read the data-folder store too, matched on
    /// <c>OriginalPath</c>, or a turn-off finds no original and leaves the game without its file.</para></summary>
    private static string? OriginalBatch(string playFolder, string entry) => PickOriginal(playFolder, entry).Batch;

    /// <summary><see cref="OriginalBatch"/>, plus whether every copy it could choose is from an OLDER Steam build than the
    /// one installed: builds were recorded, none of the stashes is under the installed build, and the newest placement was
    /// under another one. The game patched after 626 last touched the file, so the copy the date rule would hand back is
    /// the previous version's (a regulation-only patch never moves the executable's date). A turn-off refuses then rather
    /// than swap it in (#418) or leave no file at all.</summary>
    private static (string? Batch, bool OlderBuildOnly) PickOriginal(string playFolder, string entry)
    {
        var root = ReplacedRoot(playFolder);
        if (!Directory.Exists(root)) return (null, false);
        var rel = NormEntry(entry);
        string[] batches;
        try { batches = Directory.GetDirectories(root); }
        catch { return (null, false); }
        var candidates = batches
            .Select(b => (Dir: b, Hit: ReplacedStore.ReadBatch(b).FirstOrDefault(e => NormEntry(e.RelPath) == rel)))
            .Where(x => x.Hit is not null && File.Exists(Path.Combine(x.Dir, x.Hit.RelPath)))
            .OrderBy(x => x.Hit!.TakenUtc).ThenBy(x => Path.GetFileName(x.Dir), StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0) return (null, false);
        var olderBuildOnly = false;
        // A patch that ships only a new copy of the file leaves the executable's date alone, so the date rule below can't
        // see it. Where builds were recorded, the original for the build installed NOW is the earliest copy stashed under
        // that build which is not a file 626 placed (an older copy of the mod, stashed by an update, is the mod's).
        if (candidates.Any(x => x.Hit!.PlacedBuildId is { Length: > 0 }) && SteamInstall.BuildIdFor(playFolder) is { } liveBuild)
        {
            // Every record for the entry, including batches whose stash is swapped out or gone.
            var records = batches.SelectMany(b => ReplacedStore.ReadBatch(b)).Where(e => NormEntry(e.RelPath) == rel).ToList();
            var placed = records.Select(e => e.PlacedSha256).Where(h => h is { Length: > 0 })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var sameBuild = candidates.FirstOrDefault(x =>
                string.Equals(x.Hit!.PlacedBuildId, liveBuild, StringComparison.OrdinalIgnoreCase)
                && TryHash(Path.Combine(x.Dir, x.Hit.RelPath)) is { } sha && !placed.Contains(sha));
            if (sameBuild.Dir is not null) return (sameBuild.Dir, false);
            // The newest placement under the installed build means the file was 626's when the game was already on it
            // (a patch that left the file alone): the date rule below still finds the right original. Under another build,
            // the game patched since, and every stash is the previous version's.
            olderBuildOnly = records.OrderBy(r => r.TakenUtc).LastOrDefault()?.PlacedBuildId is { Length: > 0 } newest
                && !string.Equals(newest, liveBuild, StringComparison.OrdinalIgnoreCase);
        }
        var parent = Path.GetDirectoryName(playFolder);
        var exe = StaleLoaders.GameExecutable(parent is null ? new[] { playFolder } : new[] { playFolder, parent });
        var afterPatch = exe is { } e ? candidates.FirstOrDefault(x => x.Hit!.TakenUtc >= e.Utc) : default;
        return (afterPatch.Dir ?? candidates[0].Dir, olderBuildOnly);
    }

    /// <summary>Where the game's original of <paramref name="entry"/> is kept, and whether every copy kept is from an
    /// older Steam build than the one installed (then it must not go back in: the #418 shape). Batch null when none is
    /// kept. Read-only.</summary>
    public static (string? Original, bool OlderBuildOnly) KeptOriginal(string playFolder, string entry)
    {
        var (batch, older) = PickOriginal(playFolder, entry);
        return (batch is null ? null : Path.Combine(batch, entry), older);
    }

    /// <summary>
    /// Put the game's original of <paramref name="entry"/> back into an EMPTY slot under a mod a build before #418 turned
    /// off: that turn-off moved the mod to holding and left the original in its batch, so the game had no file. The
    /// holding record gains the <c>restored</c> line a current turn-off writes, BEFORE the original moves, so turning the
    /// mod on files the original back into its batch. A crash between the two leaves a line that names a file not in
    /// place, which every reader checks by content and skips. Refuses, moving nothing, when the slot is occupied, the
    /// record isn't this mod's, no original is kept, or the only one is an older build's.
    /// </summary>
    public static void PutBackMissingOriginal(string playFolder, string holdingRoot, string modName, string entry)
    {
        var dir = Path.Combine(holdingRoot, EnginePresets.Slugify(modName));
        var meta = ReadMeta(dir);
        if (meta is null || (meta.Name is { Length: > 0 } && !SameMod(meta.Name, modName))
            || !meta.Entries.Any(e => NormEntry(e) == NormEntry(entry)))
            throw new InvalidOperationException($"626 isn't holding \"{modName}\" with {entry}, so it left the game folder as it is. Nothing was moved.");
        var slot = Path.Combine(playFolder, entry);
        if (Exists(slot))
            throw new InvalidOperationException($"{Path.GetFileName(entry)} is already back in the game folder. Nothing was moved.");
        var (batch, older) = PickOriginal(playFolder, entry);
        if (batch is null || older)
            throw new InvalidOperationException(
                $"626 doesn't have an original of {Path.GetFileName(entry)} for the game version installed now. Nothing was moved. "
                + "Verify the game's files in Steam to get it back.");
        var original = Path.Combine(batch, entry);
        var line = new RestoredOriginal
        {
            Entry = entry, Batch = Path.GetFileName(batch),
            Bytes = new FileInfo(original).Length, Sha256 = RestorePoints.FileTally.Sha256(original),
        };

        // A record whose held copy is gone (removed by hand) gets no line: a line there is one every reader ignores, and a
        // turn-on that bypassed ModToggle would file the original away and empty the slot again. The file still goes back.
        if (!StillHolds(dir, meta)) { MoveAny(original, slot); return; }

        var metaPath = Path.Combine(dir, MetaFile);
        var before = meta.Restored;
        meta.Restored = (before ?? new List<RestoredOriginal>()).Where(r => NormEntry(r.Entry) != NormEntry(entry)).Append(line).ToList();
        AtomicJson.WriteJsonAtomic(metaPath, meta);
        try { MoveAny(original, slot); }
        catch
        {
            meta.Restored = before;
            try { AtomicJson.WriteJsonAtomic(metaPath, meta); } catch { /* the line names a file not in place: skipped by content */ }
            throw;
        }
    }

    /// <summary>
    /// Clear the slot for a held mod coming back over a live game file that is byte-identical to an original 626 already
    /// keeps (the old turn-off left the slot empty, then Steam's verify put the same file back). The live copy moves into a
    /// new batch beside the game, recorded as a replace of the copy about to be placed, exactly as an install's replace
    /// would be, so nothing is deleted and a later turn-off swaps an original back in. The record is written before the
    /// file moves. Returns the batch, or null, moving nothing, when the live file matches no kept original by content or
    /// is not a single file. Undo with <see cref="UnfileOriginal"/>.
    /// </summary>
    public static string? FileAwayIdenticalOriginal(string playFolder, string entry, string heldCopy)
    {
        var live = Path.Combine(playFolder, entry);
        if (!File.Exists(live) || !File.Exists(heldCopy)) return null;
        if (!MatchesAKeptOriginal(playFolder, entry, live)) return null;

        var root = ReplacedRoot(playFolder);
        var batch = ReplacedStore.NewBatch(root);
        try
        {
            ReplacedStore.WriteManifest(batch, new[]
            {
                new ReplacedStore.ReplacedEntry(live, entry, DateTime.UtcNow)
                {
                    PlacedSha256 = TryHash(heldCopy), PlacedBuildId = SteamInstall.BuildIdFor(playFolder),
                },
            });
            // Checked again at the last moment: only a copy identical to one already kept may leave the game folder.
            if (!MatchesAKeptOriginal(playFolder, entry, live, except: batch))
                throw new IOException($"{entry} changed while 626 was checking it.");
            MoveAny(live, Path.Combine(batch, entry));
            return batch;
        }
        catch
        {
            DropEmptyBatch(batch);
            throw;
        }
    }

    /// <summary>Undo <see cref="FileAwayIdenticalOriginal"/>: the copy goes back into an empty slot and the batch it made
    /// goes away. A slot something else now occupies is left alone, and so is the batch, where Restore finds it.</summary>
    public static void UnfileOriginal(string playFolder, string batch, string entry)
    {
        var slot = Path.Combine(playFolder, entry);
        if (Exists(slot)) return;
        MoveAny(Path.Combine(batch, entry), slot);
        DropEmptyBatch(batch);
    }

    private static bool MatchesAKeptOriginal(string playFolder, string entry, string live, string? except = null)
    {
        var root = ReplacedRoot(playFolder);
        if (!Directory.Exists(root) || TryHash(live) is not { } liveSha) return false;
        var rel = NormEntry(entry);
        foreach (var b in Directory.GetDirectories(root))
        {
            if (except is not null && string.Equals(b, except, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var e in ReplacedStore.ReadBatch(b).Where(e => NormEntry(e.RelPath) == rel))
                if (File.Exists(Path.Combine(b, e.RelPath))
                    && string.Equals(TryHash(Path.Combine(b, e.RelPath)), liveSha, StringComparison.OrdinalIgnoreCase))
                    return true;
        }
        return false;
    }

    // A batch this class just made and that holds nothing but its own record. Anything else in it stays.
    private static void DropEmptyBatch(string batch)
    {
        try
        {
            var record = Path.Combine(batch, ReplacedStore.ManifestFile);
            if (Directory.EnumerateFileSystemEntries(batch).All(p => string.Equals(p, record, StringComparison.OrdinalIgnoreCase)))
            {
                if (File.Exists(record)) File.Delete(record);
                Directory.Delete(batch);
            }
        }
        catch { /* a record naming a file not in place is skipped by every reader */ }
    }

    /// <summary>True when the replaced store beside the game holds the game's original for <paramref name="entry"/>, so a
    /// turn-off can swap it back. Vanilla leaves such a file to the turn-off rather than moving it bare.</summary>
    public static bool HasStashedOriginal(string playFolder, string entry) => OriginalBatch(playFolder, entry) is not null;

    /// <summary>Where the game's original of <paramref name="entry"/> is kept in the play folder's own replaced store: the
    /// copy a turn-off swaps back in. Null when there is none. Read-only.</summary>
    public static string? StashedOriginal(string playFolder, string entry)
        => OriginalBatch(playFolder, entry) is { } batch ? Path.Combine(batch, entry) : null;

    private static string? TryHash(string file)
    {
        try { return RestorePoints.FileTally.Sha256(file); }
        catch { return null; }
    }

    /// <summary>The hashes of every game original a held record says it swapped back in, by normalized entry. Provenance
    /// reads these as "this content is the game's", alongside the copies still stashed in the replaced store.</summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> SwappedInOriginalHashes(string holdingRoot)
    {
        var map = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(holdingRoot) || !Directory.Exists(holdingRoot)) return new Dictionary<string, IReadOnlySet<string>>();
        string[] dirs;
        try { dirs = Directory.GetDirectories(holdingRoot); }
        catch { dirs = Array.Empty<string>(); }
        foreach (var dir in dirs)
            foreach (var r in ReadMeta(dir)?.Restored ?? new List<RestoredOriginal>())
                if (r.Sha256.Length > 0)
                {
                    var k = NormEntry(r.Entry);
                    if (!map.TryGetValue(k, out var set)) map[k] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    set.Add(r.Sha256);
                }
        return map.ToDictionary(kv => kv.Key, kv => (IReadOnlySet<string>)kv.Value, StringComparer.Ordinal);
    }

    private static string NormEntry(string? p) => (p ?? "").Replace('\\', '/').Trim('/').ToLowerInvariant();

    /// <summary>The swap is still in effect: the file in the play folder is the original this record put there.</summary>
    private static bool InEffect(RestoredOriginal r, string playFolder)
    {
        if (r.Batch.Length == 0 || r.Sha256.Length == 0) return false;
        var live = Path.Combine(playFolder, r.Entry);
        try
        {
            return File.Exists(live) && new FileInfo(live).Length == r.Bytes
                && string.Equals(RestorePoints.FileTally.Sha256(live), r.Sha256, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    /// <summary>A record that still holds something of its own. One whose entries have all gone home is stale (its delete
    /// failed, or a crash beat it), and says nothing about the play folder: the same rule <see cref="Disable"/> applies
    /// before writing over a record.</summary>
    private static bool StillHolds(string dir, DisabledMeta meta)
        => (meta.Entries ?? new List<string>()).Any(e => Exists(Path.Combine(dir, e)));

    /// <summary>The play-folder entries where a held mod's turn-off put the game's original back AND that original is
    /// still the file there, normalized (forward slashes, lower case). While a mod is off these are the game's files: the
    /// listing does not show them as a second row and a return to vanilla leaves them in place. A record that no longer
    /// holds anything, or a path now holding a different file, does not count.</summary>
    public static IReadOnlySet<string> RestoredEntries(string holdingRoot, string playFolder)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(holdingRoot) || string.IsNullOrEmpty(playFolder) || !Directory.Exists(holdingRoot)) return set;
        string[] dirs;
        try { dirs = Directory.GetDirectories(holdingRoot); }
        catch { return set; }
        foreach (var dir in dirs)
        {
            var meta = ReadMeta(dir);
            if (meta?.Restored is not { Count: > 0 } restored || !StillHolds(dir, meta)) continue;
            foreach (var r in restored)
                if (InEffect(r, playFolder)) set.Add(NormEntry(r.Entry));
        }
        return set;
    }

    /// <summary>The same, for one held mod: the game files its own turn-off put back that are still in place. Turning that
    /// mod on reverses the swap, so those files in the way are expected, not a collision.</summary>
    public static IReadOnlySet<string> RestoredEntries(string holdingRoot, string modName, string playFolder)
    {
        var dir = Path.Combine(holdingRoot, EnginePresets.Slugify(modName));
        var meta = ReadMeta(dir);
        if (meta?.Restored is not { Count: > 0 } restored || !StillHolds(dir, meta)) return new HashSet<string>();
        return restored.Where(r => InEffect(r, playFolder)).Select(r => NormEntry(r.Entry)).ToHashSet(StringComparer.Ordinal);
    }

    public static IReadOnlyList<DirectInjectMod> Detect(IEnumerable<string> files, IEnumerable<string> dirs)
    {
        var fileList = (files ?? Enumerable.Empty<string>()).Select(Norm).Where(n => n.Length > 0).ToList();
        var dirList = (dirs ?? Enumerable.Empty<string>()).Select(Norm).Where(n => n.Length > 0).ToList();
        var fileSet = new HashSet<string>(fileList, StringComparer.OrdinalIgnoreCase);
        var dirSet = new HashSet<string>(dirList, StringComparer.OrdinalIgnoreCase);

        var found = new List<DirectInjectMod>();
        foreach (var sig in KnownDirectInjectMod.Catalog)
        {
            // Every owned entry present in the folder — what a toggle will move, most-specific first.
            var entries = new List<string>();
            entries.AddRange(dirList.Where(d => sig.InstallSignatureDirs.Contains(d, StringComparer.OrdinalIgnoreCase)));
            entries.AddRange(fileList.Where(f => sig.InstallSignatureFiles.Contains(f, StringComparer.OrdinalIgnoreCase)));
            entries.AddRange(fileList.Where(f => sig.InstallSignatureContains.Any(c => f.Contains(c, StringComparison.OrdinalIgnoreCase))));
            if (entries.Count == 0) continue;
            // Companions only after recognition, and after the evidence entry, so they never decide what the mod is.
            entries.AddRange(fileList.Where(f => (sig.CompanionFiles ?? Array.Empty<string>()).Contains(f, StringComparer.OrdinalIgnoreCase)
                                                 && !entries.Contains(f, StringComparer.OrdinalIgnoreCase)));
            found.Add(new DirectInjectMod(sig.DisplayName, sig.ChipKind, entries[0], entries));
        }
        return found;
    }

    /// <summary>
    /// The individual mods run by a DLL mod loader (techiew's): each DLL in its <c>mods\</c> folder
    /// is its own mod, owning that DLL plus a same-named config folder if present. Entries are
    /// relative to the play folder (<c>mods\Name.dll</c>) so the toggle moves them like any other.
    /// </summary>
    public static IReadOnlyList<DirectInjectMod> DetectLoaderMods(IEnumerable<string> modsFiles, IEnumerable<string> modsDirs)
    {
        var dirSet = new HashSet<string>((modsDirs ?? Enumerable.Empty<string>()).Select(Norm), StringComparer.OrdinalIgnoreCase);
        var result = new List<DirectInjectMod>();
        foreach (var f in (modsFiles ?? Enumerable.Empty<string>()).Select(Norm))
        {
            if (!f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
            var stem = Path.GetFileNameWithoutExtension(f);
            var entries = new List<string> { Path.Combine(ModsDir, f) };
            if (dirSet.Contains(stem)) entries.Add(Path.Combine(ModsDir, stem)); // its config folder
            result.Add(new DirectInjectMod(Prettify(stem), LoaderModKind(stem), entries[0], entries));
        }
        return result;
    }

    // "UltrawideFix" -> "Ultrawide Fix" (space before a capital that follows a lower/digit).
    private static string Prettify(string name) => Regex.Replace(name, "(?<=[a-z0-9])(?=[A-Z])", " ");

    private static string LoaderModKind(string name)
    {
        var n = name.ToLowerInvariant();
        if (n.Contains("ultrawide") || n.Contains("widescreen") || n.Contains("fov") || n.Contains("resolution")) return "display";
        if (n.Contains("vignette") || n.Contains("chromatic") || n.Contains("bloom") || n.Contains("reshade")) return "graphics";
        return "tweak";
    }

    /// <summary>Disable: move the mod's owned entries into a per-mod holding folder, then record what moved.
    /// Rolls back any partial move on failure so the mod is never left half-disabled.
    ///
    /// <para><b>Refuses, moving nothing, when an earlier copy of this mod is already held.</b> Turn a mod
    /// off, install a fresh copy, then turn the fresh copy off: the holding folder already holds the old
    /// one under the same names. This used to hit the name collision mid-move, and the rollback cleared
    /// the holding folder with a recursive delete — the old copy gone for good. Nothing a toggle does may
    /// delete the user's files, so the collision is found first and nothing is touched.</para>
    ///
    /// <para><b>The record is written before anything moves.</b> Written after, a failed write or a
    /// crash left the files in holding with no record, and the listing skips a folder without one: the
    /// mod vanished from the app with its files still on disk.</para></summary>
    public static void Disable(string playFolder, string holdingRoot, DirectInjectMod mod)
    {
        var dir = Path.Combine(holdingRoot, EnginePresets.Slugify(mod.Name));
        var present = mod.Entries.Where(e => Exists(Path.Combine(playFolder, e))).ToList();

        // The slug merges names ("Foo" and "foo-" are both "foo"), so the folder may hold ANOTHER mod. While any
        // of that mod's recorded entries is still held there, it is not this mod's to write into: writing our
        // record over it would hand that mod's files to this one. A stale record (none of its entries held any
        // more) protects nothing, so it is treated as empty and replaced.
        if (ReadMeta(dir) is { Name: { Length: > 0 } heldName } other && !SameMod(heldName, mod.Name)
            && (other.Entries ?? new List<string>()).Any(e => Exists(Path.Combine(dir, e))))
            throw new HeldCopyCollisionException(
                $"626 can't turn \"{mod.Name}\" off: 626 is already holding \"{heldName}\" in the same folder. "
                + $"Turn \"{heldName}\" on first. Nothing was moved.");

        // Validate before acting. Files already in holding are an earlier copy; moving over them would
        // collide, and writing a new record over theirs would orphan them even where no name collides.
        if (HoldingFolder.HoldsFiles(dir, MetaFile) || present.Any(e => Exists(Path.Combine(dir, e))))
            throw new HeldCopyCollisionException(
                $"Couldn't turn \"{mod.Name}\" off: an earlier copy of it is already turned off and held. "
                + "Nothing was moved. Turn that copy on, or remove one of the two, first.");

        // A file 626 put OVER one of the game's own has the original waiting in the replaced store. Turning the mod off
        // puts it back, or "off" leaves the game with no file at all (Elden Ring's regulation.bin, #397 audit). Found
        // before anything moves, and recorded in the same write, so a crash mid-swap still leaves a record that says
        // which batch the original belongs to.
        var swaps = new List<RestoredOriginal>();
        // Only a file the GAME ships (BaseGameFiles: regulation.bin) has a game original to put back. A stash under a mod's
        // own name (mods\AdjustTheFov.dll, dinput8.dll) holds an older copy of the MOD, from a reinstall or an update:
        // swapping that back left the mod live while the list said it was off (Neb, 2026-11-18, all six TechieW DLLs).
        foreach (var e in present.Where(e => BaseGameFiles.IsDirectInjectGameFileName(e) && File.Exists(Path.Combine(playFolder, e))))
        {
            var (picked, olderBuildOnly) = PickOriginal(playFolder, e);
            if (picked is not { } batch) continue;
            if (olderBuildOnly)
                throw new OlderBuildOriginalException(
                    $"Couldn't turn \"{mod.Name}\" off: the game updated since 626 put {Path.GetFileName(e)} there, and the "
                    + "original 626 kept is from the older version, which won't start with this one. Nothing was moved. "
                    + "To get the game's current file, verify the game's files in Steam.");
            var original = Path.Combine(batch, e);
            try
            {
                swaps.Add(new RestoredOriginal
                {
                    Entry = e, Batch = Path.GetFileName(batch),
                    Bytes = new FileInfo(original).Length, Sha256 = RestorePoints.FileTally.Sha256(original),
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Nothing has moved yet. Turning the mod off without its original would leave the game with no file.
                throw new InvalidOperationException(
                    $"Couldn't turn \"{mod.Name}\" off: the game's own {e}, kept at {original}, can't be read ({ex.Message}). "
                    + "Nothing was moved.", ex);
            }
        }

        var dirExisted = Directory.Exists(dir);
        var metaPath = Path.Combine(dir, MetaFile);
        var moved = new List<string>();
        var swapped = new List<RestoredOriginal>();
        try
        {
            Directory.CreateDirectory(dir);
            AtomicJson.WriteJsonAtomic(metaPath, new DisabledMeta
            {
                Name = mod.Name, Kind = mod.Kind, Entries = present, Restored = swaps.Count > 0 ? swaps : null,
            });
            foreach (var entry in present)
            {
                MoveAny(Path.Combine(playFolder, entry), Path.Combine(dir, entry));
                moved.Add(entry);
            }
            foreach (var s in swaps)
            {
                MoveAny(Path.Combine(ReplacedRoot(playFolder), s.Batch, s.Entry), Path.Combine(playFolder, s.Entry));
                swapped.Add(s);
            }
        }
        catch (Exception e)
        {
            // Originals first, back into their batches, so the mod's own files have their names free to return to.
            var notReturned = new List<RestoredOriginal>();
            foreach (var s in swapped)
            {
                try { MoveAny(Path.Combine(playFolder, s.Entry), Path.Combine(ReplacedRoot(playFolder), s.Batch, s.Entry)); }
                catch { notReturned.Add(s); /* stays in the game folder: the game still starts, and the record below keeps its batch */ }
            }
            var stranded = MoveBack(moved, from: dir, to: playFolder);
            if (stranded.Count > 0)
            {
                // What could not go back stays held and LISTED, so it can be turned on from the app. An original that could
                // not return to its batch stays in the record too, so turning the mod on knows to send it home instead of
                // reading it as a fresh install in the way.
                try
                {
                    AtomicJson.WriteJsonAtomic(metaPath, new DisabledMeta
                    {
                        Name = mod.Name, Kind = mod.Kind, Entries = stranded, Restored = notReturned.Count > 0 ? notReturned : null,
                    });
                }
                catch { /* the message below still names them */ }
            }
            else
            {
                try { File.Delete(metaPath); } catch { /* a stale record with nothing behind it blocks nothing */ }
                // Only a folder this call created, and only once it holds no files.
                if (!dirExisted) HoldingFolder.RemoveIfNoFiles(dir);
            }
            throw new InvalidOperationException(
                $"Couldn't disable \"{mod.Name}\" ({e.Message}) — is the game running?"
                + (stranded.Count == 0
                    ? " Nothing was left moved."
                    : $" {Names(stranded)} could not be moved back, {(stranded.Count == 1 ? "is" : "are")} held in {dir}, and show{(stranded.Count == 1 ? "s" : "")} as turned off."), e);
        }
    }

    /// <summary>Enable: move a disabled mod's entries back into the play folder, all or nothing, then
    /// drop the holding record.
    ///
    /// <para><b>Refuses, moving nothing, when any of the held names is already taken in the play
    /// folder.</b> This used to skip each taken name and then clear the holding folder with a recursive
    /// delete, so a held copy turned back on over a fresh install was destroyed. Now both copies stay
    /// exactly where they are and the user decides which to keep.</para>
    ///
    /// <para>A move that fails partway puts back what it had already moved, so the mod is never left
    /// half-enabled with a record that no longer matches the disk.</para></summary>
    public static void Enable(string playFolder, string holdingRoot, string modName)
    {
        var dir = Path.Combine(holdingRoot, EnginePresets.Slugify(modName));
        var meta = ReadMeta(dir);
        if (meta is null) return;
        // The slug merges names, so the folder may hold a different mod. The record stores whose it is; a
        // record from an older build without a name keeps the old behaviour.
        if (meta.Name is { Length: > 0 } && !SameMod(meta.Name, modName))
            throw new HeldCopyCollisionException(
                $"626 can't turn \"{modName}\" on: the files held under that name belong to \"{meta.Name}\". Nothing was moved.");

        var held = meta.Entries.Where(e => Exists(Path.Combine(dir, e))).ToList();
        // A game original the turn-off swapped back in occupies the mod's name on purpose; it goes back to its batch
        // first. Only one that is actually still in the game folder needs moving.
        var swaps = (meta.Restored ?? new List<RestoredOriginal>())
            .Where(r => InEffect(r, playFolder))   // by content: a different file at that path is in the way, not the original
            .ToList();
        var swapNames = swaps.Select(r => NormEntry(r.Entry)).ToHashSet(StringComparer.Ordinal);
        var taken = held.Where(e => Exists(Path.Combine(playFolder, e)) && !swapNames.Contains(NormEntry(e))).ToList();
        if (taken.Count > 0)
            throw new HeldCopyCollisionException(
                $"Couldn't turn \"{meta.Name}\" back on: {Names(taken)} {(taken.Count == 1 ? "is" : "are")} already in "
                + "the game folder, probably from a fresh install. Nothing was moved. Turn that copy off or remove it, "
                + "then try again.");
        // The batch slot an original returns to must be empty, or moving it in would destroy whichever file is there.
        var refilled = swaps.Where(r => Exists(Path.Combine(ReplacedRoot(playFolder), r.Batch, r.Entry))).Select(r => r.Entry).ToList();
        if (refilled.Count > 0)
            throw new HeldCopyCollisionException(
                $"Couldn't turn \"{meta.Name}\" back on: the game's original {Names(refilled)} can't go back to where 626 keeps it, "
                + $"because another copy is already there ({ReplacedRoot(playFolder)}). Nothing was moved.");

        var unswapped = new List<RestoredOriginal>();
        var restored = new List<string>();
        try
        {
            foreach (var s in swaps)
            {
                MoveAny(Path.Combine(playFolder, s.Entry), Path.Combine(ReplacedRoot(playFolder), s.Batch, s.Entry));
                unswapped.Add(s);
            }
            foreach (var entry in held)
            {
                MoveAny(Path.Combine(dir, entry), Path.Combine(playFolder, entry));
                restored.Add(entry);
            }
        }
        catch (Exception e)
        {
            var stranded = MoveBack(restored, from: playFolder, to: dir);
            // Then the originals back into the game folder, so a failed turn-on leaves the game able to start.
            foreach (var s in unswapped)
            {
                try { MoveAny(Path.Combine(ReplacedRoot(playFolder), s.Batch, s.Entry), Path.Combine(playFolder, s.Entry)); }
                catch { /* it stays in its batch, where Restore finds it */ }
            }
            throw new InvalidOperationException(
                $"Couldn't turn \"{meta.Name}\" back on ({e.Message}) — is the game running?"
                + (stranded.Count == 0 ? " It is still turned off." : $" {Names(stranded)} could not be moved back to holding and {(stranded.Count == 1 ? "is" : "are")} in the game folder."), e);
        }

        // Every held entry is back. The record goes; the folder goes only if nothing else is in it.
        try { File.Delete(Path.Combine(dir, MetaFile)); } catch { /* best effort */ }
        HoldingFolder.RemoveIfNoFiles(dir);
    }

    // Put entries back where they came from, returning the ones that could not be moved.
    private static List<string> MoveBack(IEnumerable<string> entries, string from, string to)
    {
        var stranded = new List<string>();
        foreach (var entry in entries)
        {
            try { MoveAny(Path.Combine(from, entry), Path.Combine(to, entry)); }
            catch { stranded.Add(entry); }
        }
        return stranded;
    }

    private static string Names(IReadOnlyList<string> entries)
        => entries.Count == 1 ? $"\"{entries[0]}\"" : string.Join(", ", entries.Select(e => $"\"{e}\""));

    // ---------- install (drop a zip / files into the exe folder) ----------

    /// <summary>
    /// Install dropped sources into the game's exe folder: zips are extracted (a single wrapping
    /// folder flattened), loose files/folders copied in. Path-traversal entries are refused and
    /// existing files are never overwritten — both surfaced as skips. Mirrors the intake contract.
    /// </summary>
    public static IntakeResult Install(string playFolder, IEnumerable<string> sourcePaths)
    {
        var result = new IntakeResult();
        Directory.CreateDirectory(playFolder);
        foreach (var src in sourcePaths ?? Enumerable.Empty<string>())
        {
            try
            {
                if (Directory.Exists(src)) InstallDir(src, playFolder, result);
                else if (IsArchive(src)) InstallZip(src, playFolder, result);
                else InstallFile(src, Path.GetFileName(src), playFolder, result);
            }
            catch (Exception e) { result.Skipped.Add(new SkippedItem(Path.GetFileName(src), e.Message)); }
        }
        return result;
    }

    /// <summary>Where a direct-inject drop keeps the originals it replaces: under the play folder, so they
    /// travel with the game and can be reverted. The app and the agent's intake both use it.</summary>
    public static string ReplacedRoot(string playFolder) => Path.Combine(playFolder, "_626", "replaced");

    /// <summary>Classify a drop against the play folder into add / collision / unsafe — no writes.</summary>
    public static IntakePlan Plan(string playFolder, IEnumerable<string> sourcePaths)
    {
        var add = new List<IntakeItem>();
        var collisions = new List<IntakeCollision>();
        var unsafeItems = new List<SkippedItem>();

        void Consider(string rel, string existingAbsDir, string incoming)
        {
            var dest = Path.Combine(existingAbsDir, rel);
            if (!IsUnder(playFolder, dest)) { unsafeItems.Add(new SkippedItem(rel, SkipReasons.UnsafePath)); return; }
            var name = Path.GetFileName(rel);
            if (Exists(dest)) collisions.Add(new IntakeCollision(name, rel, dest, incoming));
            else add.Add(new IntakeItem(name, rel, incoming));
        }

        foreach (var src in sourcePaths ?? Enumerable.Empty<string>())
        {
            try
            {
                if (Directory.Exists(src))
                {
                    // Treat the dropped folder's own name as a single wrapper (like a zip's wrapping
                    // folder) and strip it, so its CONTENTS install relative to the target — never
                    // nested under "SomeMod v1.2\". Inner subfolders are preserved.
                    var baseName = new DirectoryInfo(src).Name;
                    foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                    {
                        var entryName = baseName + "/" + Path.GetRelativePath(src, file).Replace('\\', '/');
                        var rel = SafeRelative(entryName, baseName);
                        if (rel is null) { unsafeItems.Add(new SkippedItem(entryName, SkipReasons.UnsafePath)); continue; }
                        Consider(rel, playFolder, file);
                    }
                }
                else if (IsArchive(src))
                {
                    using var zip = Archive.Open(src);
                    var names = zip.EntryNames; // file entries only (dirs excluded by the seam)
                    var prefix = WrapperPrefix(names);
                    foreach (var entryName in names)
                    {
                        var rel = SafeRelative(entryName, prefix);
                        if (rel is null) { unsafeItems.Add(new SkippedItem(entryName, SkipReasons.UnsafePath)); continue; }
                        Consider(rel, playFolder, $"{src}!{entryName}");
                    }
                }
                else Consider(Path.GetFileName(src), playFolder, src);
            }
            catch (Exception e) { unsafeItems.Add(new SkippedItem(Path.GetFileName(src), e.Message)); }
        }
        return new IntakePlan(add, collisions, unsafeItems);
    }

    private static void CopyIncoming(string incoming, string destAbs)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destAbs)!);
        var bang = incoming.IndexOf('!');
        if (bang < 0) { File.Copy(incoming, destAbs, overwrite: true); return; }
        using var zip = Archive.Open(incoming[..bang]);
        zip.Extract(incoming[(bang + 1)..], destAbs, overwrite: true);
    }

    /// <summary>Execute a play-folder plan: install new files, back-up-then-replace chosen collisions, skip the rest.</summary>
    public static IntakeResult Execute(string playFolder, string replacedRoot, IntakePlan plan, ISet<string> replaceRelPaths)
    {
        var result = new IntakeResult();
        foreach (var u in plan.Unsafe) result.Skipped.Add(u);
        Directory.CreateDirectory(playFolder);
        string? batch = null;
        string Batch() => batch ??= ReplacedStore.NewBatch(replacedRoot);
        // The Steam build the game is on, read once and only when something is replaced: it is what later tells an edit
        // made in place from a patch's new copy of the same file (EditedGameFile).
        var buildRead = false;
        string? build = null;
        string? Build() { if (!buildRead) { buildRead = true; build = SteamInstall.BuildIdFor(playFolder); } return build; }

        foreach (var item in plan.ToAdd)
        {
            try { CopyIncoming(item.IncomingSource, Path.Combine(playFolder, item.RelPath)); result.Added.Add(item.RelPath); }
            catch (Exception e) { result.Skipped.Add(new SkippedItem(item.Name, e.Message)); }
        }
        var manifest = new List<ReplacedStore.ReplacedEntry>();
        foreach (var col in plan.Collisions)
        {
            if (!replaceRelPaths.Contains(col.RelPath)) { result.Skipped.Add(new SkippedItem(col.Name, SkipReasons.KeptExisting)); continue; }
            string? backupPath = null;
            try
            {
                backupPath = ReplacedStore.Backup(col.ExistingPath, col.RelPath, Batch());
                CopyIncoming(col.IncomingSource, col.ExistingPath);
                // The placed file's hash: what tells 626's file from the game's own later, when the path is the same.
                manifest.Add(new ReplacedStore.ReplacedEntry(col.ExistingPath, col.RelPath, DateTime.UtcNow)
                {
                    PlacedSha256 = TryHash(col.ExistingPath),
                    PlacedBuildId = Build(),
                });
                result.Updated.Add(col.RelPath);
            }
            catch (Exception e)
            {
                // roll back the partial move so the original is never left missing
                try { if (backupPath != null && File.Exists(backupPath) && !File.Exists(col.ExistingPath)) File.Move(backupPath, col.ExistingPath); }
                catch { /* best effort */ }
                result.Skipped.Add(new SkippedItem(col.Name, e.Message));
            }
        }
        if (batch != null && manifest.Count > 0) ReplacedStore.WriteManifest(batch, manifest);
        return result;
    }

    /// <summary>The single top-level folder that wraps every zip entry (to flatten), or null when
    /// files sit at the root, entries span multiple top folders, or the prefix is a traversal.</summary>
    public static string? WrapperPrefix(IEnumerable<string> entryNames)
    {
        var names = (entryNames ?? Enumerable.Empty<string>())
            .Select(n => n.Replace('\\', '/').TrimStart('/')).Where(n => n.Length > 0).ToList();
        if (names.Count == 0) return null;
        string? top = null;
        foreach (var n in names)
        {
            var slash = n.IndexOf('/');
            if (slash < 0) return null; // a root-level file — no single wrapper
            var seg = n[..slash];
            if (seg is "." or "..") return null; // never flatten a traversal
            if (top is null) top = seg;
            else if (!string.Equals(top, seg, StringComparison.OrdinalIgnoreCase)) return null;
        }
        return top;
    }

    /// <summary>A safe relative destination for a zip entry (wrapper stripped), or null for a
    /// directory entry or any path that tries to escape via traversal / absolute / drive root.</summary>
    public static string? SafeRelative(string entryName, string? stripPrefix)
        => PathGate.SafeRelative(entryName, stripPrefix);

    private static void InstallZip(string zipPath, string playFolder, IntakeResult result)
    {
        using var zip = Archive.Open(zipPath);
        var names = zip.EntryNames; // file entries only (dirs excluded by the seam)
        var prefix = WrapperPrefix(names);
        foreach (var entryName in names)
        {
            var rel = SafeRelative(entryName, prefix);
            if (rel is null) { result.Skipped.Add(new SkippedItem(entryName, SkipReasons.UnsafePath)); continue; }
            var dest = Path.Combine(playFolder, rel);
            if (!IsUnder(playFolder, dest)) { result.Skipped.Add(new SkippedItem(rel, SkipReasons.UnsafePath)); continue; }
            if (Exists(dest)) { result.Skipped.Add(new SkippedItem(rel, SkipReasons.AlreadyPresent)); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            zip.Extract(entryName, dest, overwrite: false);
            result.Added.Add(rel);
        }
    }

    private static void InstallFile(string src, string name, string playFolder, IntakeResult result)
    {
        var dest = Path.Combine(playFolder, name);
        if (Exists(dest)) { result.Skipped.Add(new SkippedItem(name, SkipReasons.AlreadyPresent)); return; }
        File.Copy(src, dest);
        result.Added.Add(name);
    }

    private static void InstallDir(string src, string playFolder, IntakeResult result)
    {
        // Strip the dropped folder's own name (the single wrapper, like a zip) so its contents
        // install relative to the play folder — not nested under "SomeMod\". Inner folders survive.
        var baseName = new DirectoryInfo(src).Name;
        foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
        {
            var entryName = baseName + "/" + Path.GetRelativePath(src, file).Replace('\\', '/');
            var rel = SafeRelative(entryName, baseName);
            if (rel is null) { result.Skipped.Add(new SkippedItem(entryName, SkipReasons.UnsafePath)); continue; }
            var dest = Path.Combine(playFolder, rel);
            if (!IsUnder(playFolder, dest)) { result.Skipped.Add(new SkippedItem(rel, SkipReasons.UnsafePath)); continue; }
            if (Exists(dest)) { result.Skipped.Add(new SkippedItem(rel, SkipReasons.AlreadyPresent)); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest);
            result.Added.Add(rel);
        }
    }

    private static bool IsUnder(string root, string path) => PathGate.IsContainedAbsolute(path, root);

    /// <summary>The currently-disabled direct-inject mods, read from holding-folder metadata.</summary>
    public static IReadOnlyList<DirectInjectMod> ListDisabled(string holdingRoot)
    {
        var result = new List<DirectInjectMod>();
        if (!Directory.Exists(holdingRoot)) return result;
        foreach (var dir in Directory.GetDirectories(holdingRoot))
        {
            var meta = ReadMeta(dir);
            if (meta is null) continue;
            result.Add(new DirectInjectMod(meta.Name, meta.Kind, meta.Entries.FirstOrDefault() ?? meta.Name, meta.Entries));
        }
        return result;
    }

    // One mod, as the user names it: case does not make two mods, the slug folder compares the same way.
    private static bool SameMod(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static DisabledMeta? ReadMeta(string dir)
    {
        try { return JsonSerializer.Deserialize<DisabledMeta>(File.ReadAllText(Path.Combine(dir, MetaFile)), MetaJson); }
        catch { return null; }
    }

    private static bool Exists(string p) => File.Exists(p) || Directory.Exists(p);

    private static void MoveAny(string src, string dest)
    {
        // Verified, cross-volume-safe, surfaces sharing violations (game holding the DLL) — shared with
        // Scanner.MoveAny via SafeMove. Create the dest parent first so the same-volume rename has somewhere to land.
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        SafeMove.Move(src, dest);
    }

    private static string Norm(string s) => (s ?? "").Trim();
}
