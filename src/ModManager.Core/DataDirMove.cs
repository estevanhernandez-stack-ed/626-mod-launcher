using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>How a data-dir move will be carried out.</summary>
public enum DataDirMoveKind
{
    /// <summary>Nothing to do — no source, or source and target are the same place.</summary>
    Nothing,
    /// <summary>Same volume, target absent: an atomic directory rename.</summary>
    Rename,
    /// <summary>Different volumes: copy to staging, verify, swap, then delete the source.</summary>
    CopyVerifyDelete,
}

/// <summary>What a move would do. Produced by <see cref="DataDirMove.Plan"/>; writes nothing.</summary>
public sealed record DataDirMovePlan
{
    public required string From { get; init; }
    public required string To { get; init; }
    public required DataDirMoveKind Kind { get; init; }
    public required int FileCount { get; init; }
    public required long TotalBytes { get; init; }

    /// <summary>Why this move must not happen, in the user's words, or null when it may proceed.</summary>
    public string? Refusal { get; init; }

    public bool CanProceed => Refusal is null;
}

/// <summary>
/// Moves a game's launcher data folder, safely.
///
/// <para>The data dir holds the ONLY copy of real user files — <c>disabled\</c>,
/// <c>direct-disabled\</c>, <c>loose-disabled\</c>, <c>frameworks\*\disabled-proxy\</c>,
/// <c>vortex-takeover\</c>, <c>tools\</c>. Its path is a pure function of
/// <c>(Id, GameRoot)</c> (see <see cref="Scanner.DataDirForGame"/>), so correcting a game folder
/// moves it. Getting that wrong does not lose metadata; it loses mods.</para>
///
/// <para>Split per the repo's validate-then-extract law: <see cref="Plan"/> inspects and refuses and
/// cannot write; <see cref="Execute"/> writes and cannot decide. A UI can therefore show a real path
/// and a real size before the user commits to anything.</para>
/// </summary>
public static class DataDirMove
{
    /// <param name="walks">Optional: a <see cref="DataDirWalkCache"/> that lets repeated previews in
    /// one editing session reuse the source walk. Leave it null for a plan anything will be EXECUTED
    /// from — see the cache's own doc for why.</param>
    public static DataDirMovePlan Plan(string from, string to, DataDirWalkCache? walks = null)
    {
        var src = Norm(from);
        var dst = Norm(to);

        if (src.Length == 0 || dst.Length == 0 || !Directory.Exists(src))
            return Empty(src, dst);

        if (string.Equals(src, dst, StringComparison.OrdinalIgnoreCase))
            return Empty(src, dst);

        var (fileCount, bytes) = walks?.Walk(src) ?? WalkTree(src);

        // Never merge two data dirs. Interleaving two games' disabled mods leaves no way to tell them
        // apart afterwards — the same stance the legacy MigrateDataDir already takes.
        if (Directory.Exists(dst) && Directory.EnumerateFileSystemEntries(dst).Any())
            return new DataDirMovePlan
            {
                From = src, To = dst, Kind = DataDirMoveKind.Nothing,
                FileCount = fileCount, TotalBytes = bytes,
                Refusal = CoreText.Get("DataDirMove_AlreadyLauncherData"),
            };

        var sameVolume = string.Equals(
            Path.GetPathRoot(src) ?? "", Path.GetPathRoot(dst) ?? "", StringComparison.OrdinalIgnoreCase);
        var kind = sameVolume && !Directory.Exists(dst) ? DataDirMoveKind.Rename : DataDirMoveKind.CopyVerifyDelete;

        // A rename needs no free space; a copy needs the whole thing on the far side before anything
        // is removed from this one. Checking here means we refuse before writing a single byte.
        if (kind == DataDirMoveKind.CopyVerifyDelete)
        {
            var refusal = SpaceRefusal(bytes, SpaceCheck.Require(dst, bytes));
            if (refusal is not null)
                return new DataDirMovePlan
                {
                    From = src, To = dst, Kind = kind, FileCount = fileCount, TotalBytes = bytes,
                    Refusal = refusal,
                };
        }

        return new DataDirMovePlan
        {
            From = src, To = dst, Kind = kind, FileCount = fileCount, TotalBytes = bytes,
        };
    }

    /// <summary>
    /// Carry out a plan. The ONLY method here that writes.
    ///
    /// <para>THE ORDERING IS THE SAFETY. The source is never removed until the target is verified in
    /// place, so a failure at any point leaves the user exactly where they started. A failure to
    /// remove the source at the very end is deliberately non-fatal: a harmless duplicate is a far
    /// better outcome than risking the surviving copy in order to tidy up.</para>
    /// </summary>
    public static DataDirMoveResult Execute(DataDirMovePlan plan, IProgress<(int Copied, int Total)>? progress = null)
    {
        if (!plan.CanProceed)
            return new DataDirMoveResult { Moved = false, SourceRemoved = false, Error = plan.Refusal };

        if (plan.Kind == DataDirMoveKind.Nothing)
            return new DataDirMoveResult { Moved = true, SourceRemoved = false, Error = null };

        try
        {
            // The parent folders this move is about to create, so a failure can take back exactly
            // those and nothing else (M1: a failed cross-drive move left an empty _626mods on the far
            // drive). Taken BEFORE anything is created; staging sits beside the target, so one list
            // covers both paths.
            var createdParents = MissingParents(plan.To);

            if (plan.Kind == DataDirMoveKind.Rename)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(plan.To)!);
                    Directory.Move(plan.From, plan.To);
                }
                catch
                {
                    RemoveIfEmpty(createdParents);
                    throw;
                }
                return new DataDirMoveResult { Moved = true, SourceRemoved = true, Error = null };
            }

            // Stage beside the target so the swap into place is a rename, not a second long copy.
            var staging = plan.To + ".moving-" + Environment.ProcessId;
            try
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
                CopyTreeReporting(plan.From, staging, progress);
                if (Verify(plan.From, staging) is { } mismatch)
                    throw mismatch.Kind switch
                    {
                        MismatchKind.Missing => new CoreIOException("DataDirMove_Mismatch_Missing", [mismatch.Rel]),
                        MismatchKind.DifferentSize => new CoreIOException("DataDirMove_Mismatch_DifferentSize", [mismatch.Rel]),
                        _ => new CoreIOException("DataDirMove_Mismatch_ExtraFiles", []),
                    };

                Directory.CreateDirectory(Path.GetDirectoryName(plan.To)!);
                // Plan guarantees the target is EMPTY if it exists at all (a non-empty one is refused
                // outright, never merged). Removing the empty shell keeps the swap a rename instead of
                // forcing a second copy — and without this, every move onto an existing empty folder
                // fails on Windows even though Plan said it could proceed.
                if (Directory.Exists(plan.To) && !Directory.EnumerateFileSystemEntries(plan.To).Any())
                    Directory.Delete(plan.To);
                Directory.Move(staging, plan.To);
            }
            catch
            {
                // Roll back to untouched. The source has not been read destructively, so removing the
                // staging tree puts the user exactly back where they started.
                try { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); }
                catch { /* nothing further we can safely do */ }
                RemoveIfEmpty(createdParents);
                throw;
            }

            // Tidy-up only. The data is already safe at the target, so a failure here must not be
            // reported as a failed move — that would invite a caller to "retry" onto a populated target.
            var sourceRemoved = true;
            try { Directory.Delete(plan.From, recursive: true); }
            catch { sourceRemoved = false; }

            return new DataDirMoveResult { Moved = true, SourceRemoved = sourceRemoved, Error = null };
        }
        // Moving a game's data dir is precisely when that game might be running, so a file held open
        // is the likeliest failure this path will ever see — and the raw Win32 sentence ("the process
        // cannot access the file '<long path>'") tells the user nothing they can act on. The rollback
        // above has already run by the time this is reached; only the words change.
        catch (IOException e) when (e.HResult == SafeMove.HrSharingViolation)
        {
            return new DataDirMoveResult
            {
                Moved = false, SourceRemoved = false,
                Error = CoreText.Get("DataDirMove_InUse"),
            };
        }
        catch (Exception e)
        {
            return new DataDirMoveResult { Moved = false, SourceRemoved = false, Error = e.Message };
        }
    }

    /// <summary>
    /// Copy the tree file by file, verifying each and reporting after each one.
    ///
    /// <para>Deliberately not <see cref="SafeMove.CopyDirVerified"/>, which is otherwise the same
    /// guarantee: it offers no seam to report from, and a multi-gigabyte move behind a bare spinner
    /// is indistinguishable from a hang — while killing the app mid-move is the one thing a user must
    /// not do. Empty directories are recreated first so a folder the user's tools rely on does not
    /// silently vanish; <see cref="Verify"/> only walks files and would not catch that.</para>
    ///
    /// <para>THE DENOMINATOR IS THE LIVE ENUMERATION, not <c>plan.FileCount</c>. The plan is taken
    /// before the dialog and the confirm, so a file that lands in the data dir in between would make
    /// the status line read "1,205 of 1,204 files" — an absurd number on the one operation the user
    /// must not kill. The copy itself is correct either way (<see cref="Verify"/> re-walks the source
    /// and rolls back on any mismatch); only the words the user reads depend on this.</para>
    /// </summary>
    private static void CopyTreeReporting(string from, string to, IProgress<(int, int)>? progress)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));

        var files = Directory.GetFiles(from, "*", SearchOption.AllDirectories);
        var copied = 0;
        foreach (var file in files)
        {
            SafeMove.CopyFileVerified(file, Path.Combine(to, Path.GetRelativePath(from, file)));
            progress?.Report((++copied, files.Length));
        }
    }

    /// <summary>
    /// Same set of relative paths, same byte length for each — a second pass over the SOURCE, taken
    /// after the copy has finished.
    ///
    /// <para>WHY THIS IS NOT REDUNDANT with <see cref="CopyTreeReporting"/>, which already checks
    /// every file's size as it copies it: that check can only cover files the copy actually saw.
    /// <c>CopyTreeReporting</c> enumerates the whole tree once up front, so a file that lands in — or
    /// grows in — the source after that snapshot was taken, while the copy is still running, is never
    /// enumerated and therefore never verified. It is also never copied. Without this pass that file
    /// goes to the target missing (or short) and then the source is deleted, which is a permanently
    /// lost user file: the data dir holds the ONLY copy. Re-reading the source at the end catches it
    /// while rolling back is still free.</para>
    ///
    /// <para>It deliberately does NOT hash contents: hashing gigabytes of disabled mods would add
    /// minutes to every move to catch a class of silent corruption the rename path does not have at
    /// all. Stated here rather than implied away, so no caller reads "verify" as a guarantee this
    /// does not provide.</para>
    /// </summary>
    private enum MismatchKind { Missing, DifferentSize, ExtraFiles }

    private static (MismatchKind Kind, string? Rel)? Verify(string from, string to)
    {
        var a = Directory.GetFiles(from, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(from, f), f => new FileInfo(f).Length, StringComparer.OrdinalIgnoreCase);
        var b = Directory.GetFiles(to, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(to, f), f => new FileInfo(f).Length, StringComparer.OrdinalIgnoreCase);

        foreach (var (rel, len) in a)
        {
            if (!b.TryGetValue(rel, out var copied)) return (MismatchKind.Missing, rel);
            if (copied != len) return (MismatchKind.DifferentSize, rel);
        }
        if (b.Count != a.Count) return (MismatchKind.ExtraFiles, null);

        return null;
    }

    /// <summary>The folders above <paramref name="path"/> that do not exist yet, nearest first - the
    /// ones a move would create on its way to the target.</summary>
    private static List<string> MissingParents(string path)
    {
        var missing = new List<string>();
        var dir = Path.GetDirectoryName(path);
        while (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            missing.Add(dir);
            dir = Path.GetDirectoryName(dir);
        }
        return missing;
    }

    /// <summary>Rollback tidy-up: remove the folders a failed move created, nearest first, and only
    /// while each is completely empty. A non-recursive delete of an empty folder cannot take a file
    /// with it, and the first one that holds anything - something else wrote there meanwhile - stops
    /// the walk, since every folder above it holds that one.</summary>
    private static void RemoveIfEmpty(IReadOnlyList<string> createdNearestFirst)
    {
        foreach (var dir in createdNearestFirst)
        {
            try
            {
                if (!Directory.Exists(dir)) continue;
                if (Directory.EnumerateFileSystemEntries(dir).Any()) return;
                Directory.Delete(dir);
            }
            catch { return; /* a leftover empty folder is untidy, never unsafe */ }
        }
    }

    /// <summary>Every file under <paramref name="src"/>, counted and sized. The expensive half of a
    /// plan — the one <see cref="DataDirWalkCache"/> exists to avoid repeating.</summary>
    internal static (int Files, long Bytes) WalkTree(string src)
    {
        var files = Directory.GetFiles(src, "*", SearchOption.AllDirectories);
        return (files.Length, files.Sum(f => new FileInfo(f).Length));
    }

    private static DataDirMovePlan Empty(string src, string dst) => new()
    {
        From = src, To = dst, Kind = DataDirMoveKind.Nothing, FileCount = 0, TotalBytes = 0,
    };

    /// <summary>
    /// The space decision and its words in one place, so a test can hold both to account without
    /// needing a full disk. Null means proceed.
    ///
    /// <para><see cref="SpaceCheck"/> asks for headroom (the payload plus the larger of 10% or 1 GB),
    /// not a byte-for-byte fit — a move that exactly fills the volume "succeeds" and leaves the user
    /// with a game and no room to launch it.</para>
    ///
    /// <para>Unknowable free space is NOT a refusal. <see cref="SpaceCheck.Require"/> reports a share
    /// or a volume DriveInfo cannot read as not-Ok with <c>AvailableBytes = -1</c>; refusing on that
    /// would block every legitimate move to a NAS. Let the copy report a real failure instead.</para>
    /// </summary>
    internal static string? SpaceRefusal(long payloadBytes, SpaceCheck.Result space)
    {
        if (space.Ok || space.AvailableBytes < 0) return null;
        return CoreText.Format("DataDirMove_NotEnoughSpace",
            Mb(payloadBytes), space.VolumeRoot, Mb(space.RequiredBytes), Mb(space.AvailableBytes));
    }

    private static string Mb(long bytes) => $"{bytes / 1024.0 / 1024.0:N0} MB";

    internal static string Norm(string? p)
    {
        if (string.IsNullOrWhiteSpace(p)) return "";
        try { return Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
        catch { return p.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
    }
}

/// <summary>The outcome of a <see cref="DataDirMove.Execute"/> call.</summary>
public sealed record DataDirMoveResult
{
    /// <summary>True when the data is at the target (or there was nothing to move).</summary>
    public required bool Moved { get; init; }

    /// <summary>Meaningful only when a move actually happened. False on a real move means the data is
    /// safely at the target but the old copy could not be deleted — a duplicate on disk, never a lost
    /// file. It is also false for a no-op (<see cref="DataDirMoveKind.Nothing"/>), where there is no
    /// source and nothing was duplicated, so do not warn about a leftover copy on that alone.</summary>
    public required bool SourceRemoved { get; init; }

    /// <summary>Why the move did not happen, in the user's words, or null on success.</summary>
    public string? Error { get; init; }
}

/// <summary>
/// Remembers the source walk of <see cref="DataDirMove.Plan"/> for one editing session.
///
/// <para>WHY IT EXISTS. The setup dialog re-plans on every pause in typing, and once the game folder
/// has been corrected every re-plan walks the whole data dir — <c>disabled\</c>, <c>tools\</c>, every
/// held framework — thousands of files for a well-used game, on the UI thread. The debounce made that
/// rarer; it could not make it cheap.</para>
///
/// <para>WHAT IT REMEMBERS, AND WHAT IT DOES NOT. Only the walk: the file count and byte total under
/// a source folder, keyed on the normalised path, so typing a different TARGET reuses it too. The
/// target-occupied refusal still runs live on every plan. The free-space check runs live too, but
/// against the REMEMBERED size — so if the data dir grows while the dialog is open, a preview can
/// miss a space refusal it would otherwise show. That is the price of not re-walking, and it is
/// only safe because of the next rule.</para>
///
/// <para>NEVER PASS ONE TO A PLAN THAT GETS EXECUTED. A preview may be minutes old by the time the
/// user clicks Save, so the plan the save acts on is always taken fresh, and its refusals — space
/// included — are the ones that decide. The cache belongs to the
/// dialog that owns it — one per dialog, dropped with it — never to a singleton service, where it
/// would outlive the folder it describes. Not thread-safe; a dialog previews on one thread.</para>
/// </summary>
public sealed class DataDirWalkCache
{
    private readonly Dictionary<string, (int Files, long Bytes)> _walks = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How many walks actually touched the disk. For tests: the cache is only worth having if
    /// this stays at one while the previews keep coming.</summary>
    internal int DiskWalks { get; private set; }

    internal (int Files, long Bytes) Walk(string normalisedSource)
    {
        if (_walks.TryGetValue(normalisedSource, out var known)) return known;
        var walked = DataDirMove.WalkTree(normalisedSource);
        DiskWalks++;
        _walks[normalisedSource] = walked;
        return walked;
    }
}
