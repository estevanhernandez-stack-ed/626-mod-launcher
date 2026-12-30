using ModManager.Core;
using ModManager.Core.Activation;

namespace ModManager.App.Services;

/// <summary>Runs one request that arrived from outside (spec 2026-12-29, sections 1 and 2). The decision comes first:
/// IconPlay predicts every gate, so the hidden path never opens a dialog. Anything that would ask shows the window and
/// runs the game view's own Play.</summary>
/// <remarks>The window is resolved from <see cref="App.MainWindow"/> at every use, never captured: a language switch
/// replaces it (ruling P2).</remarks>
internal sealed class ActivationRouter(LauncherService svc, PatchDayDetector patchDay, DirectInjectService direct,
    SteamService steam)
{
    private static int _inFlight;

    // One request decides and acts at a time: a second click on an icon decides only after the first has moved its
    // files, so it sees the game running (or the new mode) and never runs a second step-aside on the same folder.
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);

    /// <summary>How many requests are running in this process, so a hidden start never exits under a later one.</summary>
    public static int InFlight => Volatile.Read(ref _inFlight);

    /// <summary>The request showed the window, or must.</summary>
    public bool NeedsPerson { get; private set; }

    /// <summary>The request has finished, whatever it decided.</summary>
    public bool Done { get; private set; }

    private static MainWindow Window => App.MainWindow as MainWindow
        ?? throw new InvalidOperationException("no main window"); // not-prose: programmer error, logged only

    public async Task RunAsync(string url)
    {
        Interlocked.Increment(ref _inFlight);
        await OneAtATime.WaitAsync();
        try
        {
            // A request that arrives while this 626 is still on its first load (a second click on an icon, a few hundred
            // milliseconds after the first) waits for it: the load holds the view-model busy, and the request would be
            // refused with a notice whose open dialog then holds up the first request too. Counted in InFlight, so a
            // hidden start never exits under a request that is waiting.
            if (App.MainWindow is MainWindow starting) await starting.FirstLoadDone;
            switch (ActivationRequest.Parse(url))
            {
                case PlayRequest play:
                    await PlayAsync(play);
                    break;
                case NexusDownloadRequest: // slice 4
                default:
                    NeedsPerson = true;
                    AppDiagnostics.Log("activation", "unreadable activation"); // not-prose: log text
                    await Window.ShowNoticeAsync(() => Text.Loc.Get("Activation_UnreadableLink"));
                    break;
            }
        }
        catch (Exception e)
        {
            AppDiagnostics.Log("activation", e); // not-prose: log category
            NeedsPerson = true;
            try { Window.ShowForRequest(); }
            catch (Exception again) { AppDiagnostics.Log("activation", again); } // not-prose: log category
        }
        finally
        {
            Done = true;
            OneAtATime.Release();
            Interlocked.Decrement(ref _inFlight);
        }
    }

    private async Task PlayAsync(PlayRequest play)
    {
        var game = svc.LoadRegistry().Games.FirstOrDefault(g => string.Equals(g.Id, play.GameId, StringComparison.Ordinal));
        var facts = game is null ? null : await Task.Run(() => FactsFor(game, play.Mode));
        var patchDayAsks = game is not null && await patchDay.ShouldOpenToAskAsync(game);
        var kind = IconPlay.Decide(facts is null
            ? new IconPlayFacts(false, false, false, false, LaunchMode.Modded, play.Mode, HomePlayKind.Launch, false)
            : facts with { PatchDayAsks = patchDayAsks });

        switch (kind)
        {
            case IconPlayKind.UnknownGame:
                NeedsPerson = true;
                await Window.ShowNoticeAsync(() => Text.Loc.Get("Activation_UnknownGame"));
                return;
            case IconPlayKind.GameRunning:
            {
                NeedsPerson = true;
                var name = game!.GameName;
                await Window.ShowNoticeAsync(() => Text.Loc.Format("MainVm_GameRunningNothingMoved", name));
                return;
            }
            case IconPlayKind.NoVanillaWay:
                // A step-aside would run and the launch then refuse: say why first, and move nothing.
                NeedsPerson = true;
                await Window.ShowNoticeAsync(() => Text.Loc.Get("MainVm_NoWayToStart"));
                return;
        }

        // A named long operation (Identify, a scan) is running: switching the game would change it under that
        // operation. Its own sentence says what is in the way.
        if (Window.ViewModel.LongOpRefusal is { } refusal)
        {
            NeedsPerson = true;
            await Window.ShowNoticeAsync(() => refusal);
            return;
        }

        // 626 is working (a step-aside, a restore, an install): opening or switching a game would change the game under
        // that operation. Show the busy sentence as a notice, and move nothing.
        if (Window.ViewModel.IsBusy)
        {
            NeedsPerson = true;
            // A notice, not only the status line: on the library home the footer is covered.
            await Window.ShowNoticeAsync(() => Text.Loc.Get("MainVm_BusyWait"));
            return;
        }

        // A question is open on the window (the ban-risk gate, the save offer): IsBusy is false while it waits, and its
        // answer acts on the game on screen. Switching the game now would land that answer on this game. Bring 626
        // forward to the question, say why on the status line (a second dialog cannot show), and move nothing.
        if (Window.HasOpenDialog)
        {
            NeedsPerson = true;
            Window.ShowForRequest();
            Window.ViewModel.SetStatus(() => Text.Loc.Get("Activation_FinishWhatIsOpen"));
            return;
        }

        switch (kind)
        {
            case IconPlayKind.AskPatchDay:
                NeedsPerson = true;
                Window.ShowForRequest();
                Window.ViewModel.AskPatchDayOnNextLoad(game!.Id);
                Window.OpenGame(game.Id);
                return;
            case IconPlayKind.OpenGameView:
                OpenToPlay(game!.Id, play.Mode);
                return;
            default: // Launch, SwitchAndLaunch: nothing asks
            {
                svc.SetActiveGame(game!.Id);
                var vm = Window.ViewModel;
                await vm.LoadAsync();
                // A load already in flight (a warm request) can leave another game on screen; Play must act on this one.
                if (!vm.IsSettledOn(game.Id))
                {
                    OpenToPlay(game.Id, play.Mode);
                    return;
                }
                if (!await vm.PlayInModeAsync(play.Mode))
                {
                    NeedsPerson = true;          // the status line holds the reason
                    Window.ShowForRequest();
                    Window.OpenGame(game.Id);
                }
                return;
            }
        }
    }

    // Show the window and run the game view's own Play in the requested mode, where a gate can ask.
    private void OpenToPlay(string gameId, LaunchMode mode)
    {
        NeedsPerson = true;
        Window.ShowForRequest();
        Window.ViewModel.PlayInModeOnNextLoad(gameId, mode);
        Window.OpenGame(gameId);
    }

    // The same probes LibraryViewModel.DecideAsync reads, off the UI thread. HomeVerdict is decided for the EFFECTIVE
    // mode: a game with no mod lane cannot switch, so it plays in the mode already on disk.
    private IconPlayFacts FactsFor(GameEntry g, LaunchMode requested)
    {
        var saveDir = SaveLocator.EffectiveSaveDir(g);
        var ctx = Scanner.GameContext(g, saveDir);
        var current = VanillaLaunch.CurrentMode(ctx.DataDir);
        var noModLane = ModListing.HasNoModLane(ctx);
        var effective = noModLane ? current : requested;
        var seamless = direct.SeamlessFullyInstalled(g);
        var home = HomePlay.Decide(g, effective, seamless, steam.IsReady(),
            (target, m) => SaveOfferProbe.For(g, saveDir, m, target) is not null).Kind;
        var hasVanillaTarget = LaunchTargetPicker.Pick(g, LaunchMode.Vanilla, seamless) is not null;
        var banRisk = BanRiskRules.ShouldGateEnable(BanRiskCatalog.Effective(g), BanRiskAckStore.IsAcked(ctx.DataDir, g.Id));
        var running = !PlayGuard.MayMoveFiles(g, new GameProcessProbe());
        return new IconPlayFacts(true, running, false, noModLane, current, requested, home, banRisk, hasVanillaTarget);
    }
}
