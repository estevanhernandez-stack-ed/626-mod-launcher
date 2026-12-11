using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;

namespace ModManager.App.Services;

/// <summary>One quiet fix the check applied: what was written, and the line the one-line notice can show.</summary>
public sealed record LibraryCheckNotice(AppliedFix Fix, string GameName, string Sentence);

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
    private readonly RegistrationRepairService _repair;
    private readonly GameProcessProbe _probe = new();
    private readonly SemaphoreSlim _gate = new(1, 1);

    public LibraryCheckService(LauncherService svc, IStoreLibrary store, RegistrationRepairService repair)
    {
        _svc = svc; _store = store; _repair = repair;
    }

    /// <summary>The newest pass's result, for the UI to bind to. Starts as "not run".</summary>
    public LibraryCheckResult LatestResult { get; private set; } = LibraryCheckResult.NotRun;

    /// <summary>True while a registration save, scan or similar is in flight. Set by the main window to its
    /// view model's busy flag; when it reads true, findings that rewrite where a game lives are held back.</summary>
    public Func<bool>? OperationInProgress { get; set; }

    /// <summary>Raised (on a worker thread) after a run, apply, skip or undo changed what the library shows.</summary>
    public event EventHandler? Changed;

    public async Task<LibraryCheckResult> RunAsync(bool forced, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var result = await Task.Run(() => RunCore(forced, ct), ct).ConfigureAwait(false);
            if (result.Ran) { LatestResult = result; Changed?.Invoke(this, EventArgs.Empty); }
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
        catch (Exception e) { AppDiagnostics.Log("library-check", e); installed = Array.Empty<InstalledGame>(); }

        var log = LibraryCheckLog.Read(root);
        var busy = OperationInProgress?.Invoke() == true;
        var found = LibraryChecker.Find(registry, EffectiveManifest.Current.Games, installed)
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
                applied.Add(new LibraryCheckNotice(fix, name, f.Fix is { Length: > 0 } fx ? $"{f.Problem} {fx}" : f.Problem));
            }
            catch (Exception e) { AppDiagnostics.Log("library-check", e); }
        }

        LibraryCheckApply.MarkRun(root, now);
        return new LibraryCheckResult(true, applied, found.Where(f => f.Tier == LibraryFindingTier.Offered).ToList());
    }

    /// <summary>Apply one finding. Returns null on success, otherwise a sentence for the status line.</summary>
    public async Task<string?> ApplyAsync(LibraryFinding finding)
    {
        if (finding.Kind == LibraryFindingKinds.Missing)
            return "626 can't fix a missing folder. Use Remove from 626 if the game is gone for good.";
        if (finding.Proposed is null) return finding.Problem;

        var registry = _svc.LoadRegistry();
        var stored = registry.Games.FirstOrDefault(g => g.Id == finding.GameId);
        if (stored is null) return "That game isn't in your library any more.";
        if (IsRunning(registry, finding.GameId))
            return $"{stored.GameName} is running. Close it, then try again.";

        try
        {
            if (finding.Kind == LibraryFindingKinds.Moved)
            {
                var outcome = await _repair.SaveAsync(stored, finding.Proposed, moveDataDir: true, progress: null).ConfigureAwait(false);
                if (!outcome.Saved) return outcome.Message;
                await Task.Run(() => LibraryCheckApply.RecordMoved(LauncherService.DataRoot, stored, finding.Proposed, DateTime.UtcNow)).ConfigureAwait(false);
            }
            else
            {
                var fix = await Task.Run(() => LibraryCheckApply.Apply(LauncherService.DataRoot, finding, DateTime.UtcNow,
                    new LibraryCheckPass(LauncherService.DataRoot, DateTime.UtcNow))).ConfigureAwait(false);
                if (fix is null) return "Nothing needed changing.";
            }
        }
        catch (Exception e)
        {
            AppDiagnostics.Log("library-check", e);
            return ErrorRemedy.Describe(e, "Couldn't apply that fix, so nothing was changed");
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
            var r = LatestResult;
            LatestResult = r with { QuietApplied = r.QuietApplied.Where(n => n.Fix.Id != appliedId).ToList() };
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
