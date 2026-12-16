using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;
using ModManager.Core.Text;
using ModManager.App.Text;

namespace ModManager.App.Services;

/// <summary>A quiet fix the check applied. <see cref="Sentence"/> is the finding's problem and fix, composed in the current
/// language when read; empty for a fix read back from the log (its sentence was never stored).</summary>
public sealed record LibraryCheckNotice(AppliedFix Fix, string GameName, LibraryFinding? Finding)
{
    public string Sentence => Finding is null ? ""
        : Finding.Fix is { Length: > 0 } fix ? CoreText.Sentences(Finding.Problem, fix) : Finding.Problem;
}

/// <summary>What one pass did. <see cref="Ran"/> is false when the daily debounce said not yet.</summary>
public sealed record LibraryCheckResult(
    bool Ran, IReadOnlyList<LibraryCheckNotice> QuietApplied, IReadOnlyList<LibraryFinding> Offered)
{
    public static LibraryCheckResult NotRun { get; } = new(false, Array.Empty<LibraryCheckNotice>(), Array.Empty<LibraryFinding>());
}

/// <summary>
/// Orchestration for the library check: take the snapshots, ask Core what is wrong, apply the quiet fixes,
/// hand back the offered ones. Every decision (what is a finding, what a fix writes, how undo works) lives in
/// <c>ModManager.Core.LibraryCheck</c> behind tests.
///
/// <para>Never raises the registry-changed event: its only subscriber enqueues a full mod reload, which would
/// race the library's own refresh (see <see cref="RegistrationRepairService.SaveAsync"/>). <see cref="Changed"/>
/// is the narrower signal for the library to re-read the registry.</para>
/// </summary>
public sealed class LibraryCheckService
{
    private readonly LauncherService _svc;
    private readonly IStoreLibrary _store;
    private readonly GameProcessProbe _probe = new();
    private readonly SemaphoreSlim _gate = new(1, 1);

    public LibraryCheckService(LauncherService svc, IStoreLibrary store)
    {
        _svc = svc; _store = store;
    }

    /// <summary>The newest pass's result, for the UI to bind to. Starts as "not run".</summary>
    public LibraryCheckResult LatestResult { get; private set; } = LibraryCheckResult.NotRun;

    /// <summary>True while a registration save, scan or similar is in flight. Set by the main window to its
    /// view model's busy flag; when it reads true, findings that rewrite where a game lives are held back.</summary>
    public Func<bool>? OperationInProgress { get; set; }

    /// <summary>Raised (on a worker thread) after a run, apply, skip or undo changed what the library shows.</summary>
    public event EventHandler? Changed;

    /// <summary>Runs a move for a <c>moved</c> finding through Game setup's own path
    /// (<c>MainViewModel.SaveRegistrationAsync</c>): it refuses while 626 is busy, holds busy for the whole move so
    /// nothing else touches the data folder mid-move, and reloads after. True when the move saved. Set by the App at
    /// startup; null means moves are unavailable.</summary>
    public Func<GameEntry, GameEntry, Task<bool>>? MoveExecutor { get; set; }

    /// <summary>Load the last week's quiet fixes from the check log, so the one-line notice and its Undo survive a
    /// restart. Call once at startup.</summary>
    public void LoadRecent()
    {
        LatestResult = LatestResult with { QuietApplied = RecentQuiet() };
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private IReadOnlyList<LibraryCheckNotice> RecentQuiet()
    {
        var names = _svc.LoadRegistry().Games.ToDictionary(g => g.Id, g => g.GameName, StringComparer.Ordinal);
        return LibraryCheckLog.RecentQuiet(LibraryCheckLog.Read(LauncherService.DataRoot), DateTime.UtcNow)
            .Where(a => names.ContainsKey(a.GameId))
            .Select(a => new LibraryCheckNotice(a, names[a.GameId], null))
            .ToList();
    }

    public async Task<LibraryCheckResult> RunAsync(bool forced, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var result = await Task.Run(() => RunCore(forced, ct), ct).ConfigureAwait(false);
            // The home's quiet line reads the log (the last week), not just this pass, so a pass that fixed
            // nothing new does not take away the Undo for the one before it.
            if (result.Ran) { LatestResult = result with { QuietApplied = RecentQuiet() }; Changed?.Invoke(this, EventArgs.Empty); }
            return result;
        }
        finally { _gate.Release(); }
    }

    private LibraryCheckResult RunCore(bool forced, CancellationToken ct)
    {
        var root = LauncherService.DataRoot;
        var now = DateTime.UtcNow;
        if (!LibraryCheckApply.ShouldRun(LibraryCheckLog.Read(root), now, forced)) return LibraryCheckResult.NotRun;

        var registry = _svc.LoadRegistry();
        IReadOnlyList<InstalledGame> installed;
        try { installed = _store.InstalledGames(); }
        catch (Exception e) { AppDiagnostics.Log("library-check", e); installed = Array.Empty<InstalledGame>(); } // not-prose: a log source tag

        var log = LibraryCheckLog.Read(root);
        var busy = OperationInProgress?.Invoke() == true;
        var found = LibraryChecker.Find(registry, EffectiveManifest.Current.Games, installed, EffectiveManifest.HasRemote)
            .Where(f => !LibraryCheckApply.IsSkipped(log, f))
            .Where(f => !IsRunning(registry, f.GameId))
            .Where(f => !(busy && f.Kind is LibraryFindingKinds.LaunchStale or LibraryFindingKinds.Moved))
            .ToList();

        ct.ThrowIfCancellationRequested();
        var pass = new LibraryCheckPass(root, now);
        var applied = new List<LibraryCheckNotice>();
        foreach (var f in found.Where(f => f.Tier == LibraryFindingTier.Quiet))
        {
            try
            {
                var fix = LibraryCheckApply.Apply(root, f, now, pass);
                if (fix is null) continue;
                var name = registry.Games.FirstOrDefault(g => g.Id == f.GameId)?.GameName ?? f.GameId;
                applied.Add(new LibraryCheckNotice(fix, name, f));
            }
            catch (Exception e) { AppDiagnostics.Log("library-check", e); } // not-prose: a log source tag
        }

        LibraryCheckApply.MarkRun(root, now);
        return new LibraryCheckResult(true, applied, found.Where(f => f.Tier == LibraryFindingTier.Offered).ToList());
    }

    /// <summary>Apply one finding. Returns null on success, otherwise a sentence for the status line.</summary>
    public async Task<string?> ApplyAsync(LibraryFinding finding)
    {
        if (finding.Kind == LibraryFindingKinds.Missing)
            return Loc.Get("LibraryCheck_CannotFixMissing");
        if (finding.Proposed is null) return finding.Problem;

        var registry = _svc.LoadRegistry();
        var stored = registry.Games.FirstOrDefault(g => g.Id == finding.GameId);
        if (stored is null) return Loc.Get("LibraryCheck_GameGone");
        if (IsRunning(registry, finding.GameId))
            return Loc.Format("LibraryCheck_GameRunning", stored.GameName);

        try
        {
            if (finding.Kind == LibraryFindingKinds.Moved)
            {
                // Rebuilt from the entry as it is NOW, changing only the folder: the finding's copy is as old as the
                // pass, and saving it whole would revert anything edited since (a quiet relink from the same pass
                // included). The disk is re-read too: the old folder may be back, the new one gone.
                if (MoveExecutor is null) return Loc.Get("LibraryCheck_CannotMoveHere");
                if (OperationInProgress?.Invoke() == true) return Loc.Get("LibraryCheck_Busy");
                var newRoot = finding.Proposed.GameRoot;
                if (Directory.Exists(stored.GameRoot)) return Loc.Format("LibraryCheck_FolderBack", stored.GameName);
                if (string.IsNullOrEmpty(newRoot) || !Directory.Exists(newRoot)) return Loc.Format("LibraryCheck_NewFolderGone", stored.GameName, newRoot);
                var proposed = stored.CloneShallow();
                proposed.GameRoot = newRoot;
                if (!await MoveExecutor(stored, proposed)) return Loc.Get("LibraryCheck_MoveDidNotHappen");
                await Task.Run(() => LibraryCheckApply.RecordMoved(LauncherService.DataRoot, stored, proposed, DateTime.UtcNow)).ConfigureAwait(false);
            }
            else
            {
                var fix = await Task.Run(() => LibraryCheckApply.Apply(LauncherService.DataRoot, finding, DateTime.UtcNow,
                    new LibraryCheckPass(LauncherService.DataRoot, DateTime.UtcNow))).ConfigureAwait(false);
                if (fix is null) return Loc.Get("LibraryCheck_NothingToChange");
            }
        }
        catch (Exception e)
        {
            AppDiagnostics.Log("library-check", e); // not-prose: a log source tag
            return ErrorRemedy.Describe(e, Loc.Get("LibraryCheck_ApplyFailed"));
        }

        Drop(finding);
        Changed?.Invoke(this, EventArgs.Empty);
        return null;
    }

    public void Skip(LibraryFinding finding)
    {
        LibraryCheckApply.Skip(LauncherService.DataRoot, finding, DateTime.UtcNow);
        Drop(finding);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public LibraryCheckUndoOutcome Undo(string appliedId)
    {
        var outcome = LibraryCheckApply.Undo(LauncherService.DataRoot, appliedId);
        if (outcome.Status == LibraryCheckUndoStatus.Ok)
        {
            LatestResult = LatestResult with { QuietApplied = RecentQuiet() };
            Changed?.Invoke(this, EventArgs.Empty);
        }
        return outcome;
    }

    private void Drop(LibraryFinding finding)
    {
        var r = LatestResult;
        LatestResult = r with { Offered = r.Offered.Where(f => f != finding).ToList() };
    }

    private bool IsRunning(GameRegistry registry, string gameId)
    {
        var game = registry.Games.FirstOrDefault(g => g.Id == gameId);
        if (game is null) return false;
        try { return _probe.AnyRunning(game); }
        catch { return true; }   // can't tell: leave the game alone this pass
    }
}
