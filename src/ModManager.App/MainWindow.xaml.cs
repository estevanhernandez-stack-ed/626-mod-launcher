using ModManager.Core.Text;
using ModManager.Core.Transport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using ModManager.App.Text;
using ModManager.App.ViewModels;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;

namespace ModManager.App;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; }

    // The Library home surface + its VM. The app lands here; navigating into a game collapses it,
    // Home shows it again (reloading so recency / mod counts refresh). Built once, reused.
    private readonly LibraryViewModel _libraryVm;
    private readonly LibraryView _libraryView;

    /// <summary>This window's own DI scope (L8a): its view models resolve from it and are disposed with it, so a
    /// retired window gives back every handler they hung on the root's singletons. Task 9 disposes it.</summary>
    private readonly IServiceScope _scope = App.AppHost.Services.CreateScope();
    /// <summary>The handlers this window hung on singletons, taken back when the window retires (L8a).</summary>
    private readonly Services.Subscriptions _hooks = new();

    private bool _loaded;
    // The bundled icon: the window's, the taskbar's fallback, and the tray's.
    private static readonly string BundledIconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "icon.ico"); // not-prose: file path

    // Close to tray (B1): the icon while the setting is on, and whether the next close is a real one.
    private Services.TrayIcon? _tray;
    private bool _quitting;
    // Session-level opt-out for the "managed by another tool" toggle warning (set from the dialog).
    private bool _suppressOwnedToggleWarning;
    // A language switch (L8a): the state this window was built to carry, and whether it is being replaced, so a close
    // neither hides to the tray nor gives up the relaunch key the new window holds.
    private readonly WindowState? _carried;
    private bool _swapping;
    // Set by Retire: a deferred Settings reopen must never open on a window that has handed over.
    private bool _retired;

    public MainWindow() : this(null) { }

    /// <summary>A hidden start (spec 2026-12-29, section 1): a link started 626, so the window is built but not shown
    /// until a request needs the person. No tray icon goes up while hidden.</summary>
    internal bool StartHidden { get; }

    // False only while a hidden start has not shown the window yet.
    private bool _shown;

    // Completes when the first load has finished, on every path: a shown start's FirstLoadAsync and a hidden start's LoadHiddenAsync.
    private readonly TaskCompletionSource _firstLoadDone = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Build the main window. <paramref name="carried"/> is the state a language switch carries from the window
    /// this one replaces (L8a); null at startup. <paramref name="startHidden"/> builds it for a hidden start.</summary>
    internal MainWindow(WindowState? carried, bool startHidden = false)
    {
        _carried = carried;
        StartHidden = startHidden;
        _shown = !startHidden;
        // Read before anything attaches, so a constructor that fails can drop its own blooms.
        var bloomMark = Services.Bloom.Mark;
        try
        {
            InitializeComponent();
            ModManager.App.Services.A11y.WireLiveRegion(AppStatusText); // vibe-glow wave 5: announce status writes
            ViewModel = _scope.ServiceProvider.GetRequiredService<MainViewModel>();
            // Hand the same VM instance to the tools row. The control reads installed tools + catalog
            // gaps off MainViewModel directly — no separate data context for this slim strip.
            ToolsRow.ViewModel = ViewModel;

            // Glow rule (vibe-glow F-002): the two always-on sanctioned surfaces in the shell — the
            // primary action blooms accent, the ban-risk banner blooms danger. Color + blur + alpha
            // come from the applied theme's accent_bloom; ThemeService.Apply re-styles them live.
            Services.Bloom.Attach(LaunchBloomHost, LaunchSplitButton, Services.BloomToken.Accent);
            // The ban-risk text shadow went with the inline warning it decorated. The glow existed to
            // help a Border Padding="8,2" beside the theme picker get noticed; the same fact now leads
            // the game-state strip as a danger-coloured sentence under a danger-outlined chip. A glow on
            // top of that is decoration for a problem that no longer exists.

            // Active nav glow (F-077): a segment is lit exactly while its fill IS the shared accent
            // brush instance — the same signal the VM uses to mark it active. Reference equality is
            // deliberate: SegmentBrushFor returns the app's ThemeAccent instance or TransparentBrush.
            var accentBrush = Application.Current.Resources["ThemeAccent"]; // not-prose: resource key
            void WireSegment(Border host, Button segment) =>
                Services.Bloom.AttachStateGlow(host, segment, Services.BloomToken.Accent,
                    () => ReferenceEquals(segment.Background, accentBrush), Button.BackgroundProperty);
            // Ctrl+, for Settings - the platform convention. Wired here rather than in XAML because the
            // comma key is VK_OEM_COMMA (188), which the VirtualKey enum has no named member for and the
            // XAML compiler will not take as a number.
            var settingsKey = new Microsoft.UI.Xaml.Input.KeyboardAccelerator
            {
                Modifiers = Windows.System.VirtualKeyModifiers.Control,
                Key = (Windows.System.VirtualKey)188,
            };
            settingsKey.Invoked += OnSettingsAccelerator;
            RootGrid.KeyboardAccelerators.Add(settingsKey);

            WireSegment(ShowAllGlowHost, LoadoutAllSegment);
            WireSegment(ShowMpGlowHost, LoadoutMpSegment);
            WireSegment(ShowSpGlowHost, LoadoutSpSegment);

            // Library home: build the VM + view, mount into the overlay host, wire its navigation events.
            // Open (card/Manage) collapses the overlay onto the game's mod view; Add routes the discovered
            // game through the existing + Game flow, then reloads the home.
            _libraryVm = _scope.ServiceProvider.GetRequiredService<LibraryViewModel>();
            _libraryVm.GameOpened += OnLibraryGameOpened;
            // Play found a patch waiting on a choice: open the game, and ask once its verdict is computed.
            _libraryVm.GameOpenedToAskPatchDay += gameId =>
            {
                ViewModel.AskPatchDayOnNextLoad(gameId);
                HideLibraryForGame();
            };
            // Play needs the game view's own Play (a question or a guard the home can't do): open the game, launch on load.
            _libraryVm.GameOpenedToLaunch += gameId =>
            {
                ViewModel.LaunchOnNextLoad(gameId);
                HideLibraryForGame();
            };
            _libraryVm.AddGameRequested += OnLibraryAddGameRequested;
            _libraryVm.UpdatesRequested += ShowUpdates;
            // The library check moved or removed a game: the same reload the Game setup repair does after SaveAsync
            // (the game switcher and mod view first, then the home's rows).
            _libraryVm.LibraryRefreshRequested += RefreshLibraryIfVisible;
            _libraryVm.LibraryCheckReloadRequested += async () =>
            {
                await ViewModel.LoadAsync();
                RefreshLibraryIfVisible();
            };
            _libraryView = new LibraryView(_libraryVm);
            LibraryHost.Children.Add(_libraryView);
            // The collision prompt is a view concern (dialog + XamlRoot) — the VM builds the plan and
            // sequences intake, the window owns showing the dialog. null result = user cancelled.
            ViewModel.ConfirmReplacements = async plan =>
            {
                var dialog = new UpdateModsDialog(plan) { XamlRoot = Content.XamlRoot };
                return await dialog.ShowAsync() == ContentDialogResult.Primary ? dialog.ChosenReplacements() : null;
            };
            // Ban-risk acknowledgment is a view concern (dialog + XamlRoot). The VM owns the policy
            // decision (BanRiskRules.ShouldGateEnable) and only invokes this on a high-risk, un-acked game.
            // The safe-loader list lets the dialog surface "Launch / Get" buttons — installed loaders can
            // be started in one click; uninstalled loaders open the Get-it-here URL.
            ViewModel.ConfirmBanRiskEnable = ConfirmBanRiskEnableAsync;
            // Patch Day at Play: the VM decides whether to ask (PatchDay.ShouldAskAtPlay); the window owns the dialog.
            // Each ask the Play path reaches shows the window first (ShownRootAsync): a hidden start whose prediction
            // missed shows itself instead of opening a dialog on a window nobody can see (spec 2026-12-29, section 1).
            ViewModel.AskPatchDayAtPlay = async chip =>
            {
                var dialog = new PatchDayDialog(chip) { XamlRoot = await ShownRootAsync() };
                await dialog.ShowAsync();
                return dialog.Choice;
            };
            // Save-type offer at Play: the VM probes and decides (SaveOfferProbe); the window owns the dialog.
            ViewModel.AskSaveOffer = async (plan, gameName) =>
            {
                var dialog = new SaveOfferDialog(plan, gameName) { XamlRoot = await ShownRootAsync() };
                await dialog.ShowAsync();
                return dialog.Answer;
            };
            // Save-write prompt for high-risk games. The VM decides whether to ask
            // (BanRiskRules.ShouldGateSaveWrite); the shared helper owns the copy.
            ViewModel.ConfirmSaveWrite = async name => await ModManager.App.Services.SaveWriteRiskPrompt.ShowAsync(await ShownRootAsync(), name);
            // Loose-root loader-disable warning is a view concern too. The VM owns the policy trigger
            // (disabling a loader-kind loose-root row); the window owns the dialog. Warn-and-proceed,
            // never a hard block — Cancel leaves the mod exactly as it was.
            ViewModel.ConfirmLooseLoaderDisable = ConfirmLooseLoaderDisableAsync;
            // Discovery review-before-adopt is a view concern too (dialog + XamlRoot). The VM sweeps,
            // classifies, and matches; Cancel (or an unwired delegate) means nothing gets adopted.
            ViewModel.ReviewDiscoveries = async proposals =>
            {
                var dialog = new DiscoveryReviewDialog(proposals) { XamlRoot = Content.XamlRoot };
                // Three outcomes now, not two: adopt what is installed, install what is only downloaded,
                // or do neither. Cancel still writes nothing at all.
                return await dialog.ShowAsync() switch
                {
                    ContentDialogResult.Primary => new DiscoveryReviewOutcome(dialog.Approved, Array.Empty<ModManager.Core.Discovery.AdoptionProposal>()),
                    ContentDialogResult.Secondary => new DiscoveryReviewOutcome(Array.Empty<ModManager.Core.Discovery.AdoptionProposal>(), dialog.ToInstall),
                    _ => DiscoveryReviewOutcome.Nothing,
                };
            };
            // The unified identify run's single review — same view-owns-the-dialog split as above, but
            // it returns BOTH approved sections. Cancel (or an unwired delegate) writes nothing at all.
            ViewModel.ReviewIdentifyRun = async (adoptions, identifications) =>
            {
                var dialog = new IdentifyReviewDialog(adoptions, identifications) { XamlRoot = Content.XamlRoot };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                    return (Array.Empty<ModManager.Core.Discovery.AdoptionProposal>(),
                            Array.Empty<(string, ModManager.Plugins.Abstractions.SourceSearchHit)>());
                return (dialog.ApprovedAdoptions(), dialog.ApprovedIdentifications());
            };
            // A chip's action opens a dialog, and dialogs live here. The view-model says WHICH FACT the
            // user pressed on; this decides what that opens. That split is what lets the ranking stay a
            // pure Core decision with no view types anywhere near it.
            ViewModel.StateChipActionRequested += OnStateChipAction;
            ViewModel.PropertyChanged += (_, args) =>
            {
                // The storefront is scoped to one game. Switching games from the title-bar switcher while it
                // is open would leave it labelled for the game you just left, so close it instead.
                if (args.PropertyName == nameof(MainViewModel.ActiveGame))
                    HideCatalog();
            };
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            ApplyIcon();

            // Window backdrop (Solid / Mica / Acrylic). Applied on launch and re-applied whenever the
            // user picks a different value in Settings. Mica/Acrylic need a SystemBackdrop instance;
            // Solid clears it back to null so the Grid's Background ThemeBg fully fills the window.
            var appSettings = App.AppHost.Services.GetRequiredService<Services.AppSettingsService>();
            ApplyBackdrop(appSettings.Backdrop);
            _hooks.Add(_hooks.Guard((_, _) => ApplyBackdrop(appSettings.Backdrop)), h => appSettings.BackdropChanged += h, h => appSettings.BackdropChanged -= h);

            // Close to tray (B1). The icon lives exactly as long as the setting is on; a close with it on
            // hides the window instead, and the tray's Quit is the real exit.
            ApplyCloseToTray(appSettings.CloseToTray);
            _hooks.Add(_hooks.Guard((_, _) => ApplyCloseToTray(appSettings.CloseToTray)), h => appSettings.CloseToTrayChanged += h, h => appSettings.CloseToTrayChanged -= h);
            AppWindow.Closing += (_, e) =>
            {
                // Only with the icon actually showing: a hidden window with no icon has no way back.
                if (_quitting || _swapping || _tray is not { IsAdded: true }) return;
                e.Cancel = true;
                AppWindow.Hide();
            };
            // After a swap the relaunch key belongs to the new window (L8a).
            Closed += (_, _) => { if (!_swapping) ReleaseInstanceKey(); _tray?.Dispose(); _tray = null; };

            WireLibraryCheck();
            if (carried is not null) ApplyBounds(carried);
            Activated += OnFirstActivated;
            // A 626 that started second holds no key. If the first one quit, the key is free, so claim it the next time
            // this window is used, and a link finds a 626 instead of starting another. Another holder: returns it, claims
            // nothing. The holder: a no-op. Never unregisters, so the L8a rule stands.
            Activated += (_, a) =>
            {
                if (a.WindowActivationState == WindowActivationState.Deactivated) return;
                try { Microsoft.Windows.AppLifecycle.AppInstance.FindOrRegisterForKey(App.InstanceKey); }
                catch { /* the next activation tries again */ }
            };
        }
        // A constructor that fails takes back what it hooked, the tray icon it may have put up, and its blooms.
        catch
        {
            Services.Bloom.DetachFrom(bloomMark);
            _tray?.Dispose(); _tray = null; _hooks.Dispose(); _scope.Dispose();
            // Close the half-built window, so it can never keep the process alive. _swapping first: its Closed then
            // releases no key. In its own try, so the original exception is still the one thrown.
            _swapping = true;
            try { Close(); } catch { /* never shown; nothing to close */ }
            throw;
        }
    }

    // The window's icon: the user's avatar when there is one, else the bundled icon. At startup and after Settings.
    private void ApplyIcon()
    {
        var avatars = App.AppHost.Services.GetRequiredService<Services.AvatarService>();
        var iconPath = System.IO.File.Exists(avatars.AvatarIcoPath) ? avatars.AvatarIcoPath : BundledIconPath;
        if (System.IO.File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
    }

    // The library check runs on a singleton and asks whichever window is current. Assigned per window, so a language
    // switch hands both to the new one (L8a). Moved from App.RunLibraryCheckAsync.
    private void WireLibraryCheck()
    {
        var check = App.AppHost.Services.GetRequiredService<Services.LibraryCheckService>();
        var repair = App.AppHost.Services.GetRequiredService<Services.RegistrationRepairService>();
        check.OperationInProgress = () => ViewModel.IsBusy;
        // A moved game goes through Game setup's own save (refuses while busy, holds busy through the move,
        // reloads after), on the UI thread where that view model lives.
        check.MoveExecutor = (stored, proposed) =>
        {
            var done = new TaskCompletionSource<bool>();
            if (!DispatcherQueue.TryEnqueue(async () =>
                {
                    try { done.SetResult(await ViewModel.SaveRegistrationAsync(repair, stored, proposed, moveDataDir: true)); }
                    catch (Exception e) { done.SetException(e); }
                }))
                done.SetResult(false);
            return done.Task;
        };
    }

    // Before Activate, so the new window opens where the old one was and does not jump.
    private void ApplyBounds(WindowState s)
    {
        AppWindow.MoveAndResize(s.Bounds);
        if (s.Maximized && AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter p) p.Maximize();
    }

    /// <summary>What the new window needs to look like this one (L8a).</summary>
    internal WindowState CaptureState()
    {
        var pos = AppWindow.Position;
        var size = AppWindow.Size;
        var view = UpdatesHost.Visibility == Visibility.Visible ? ShellView.Updates
            : LibraryHost.Visibility == Visibility.Visible ? ShellView.Library
            : ShellView.Game;
        var chips = ViewModel.ChipState();
        var filters = _libraryVm.Filters();
        var check = _libraryVm.CheckMessages();
        return new WindowState(
            new Windows.Graphics.RectInt32(pos.X, pos.Y, size.Width, size.Height),
            AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter { State: Microsoft.UI.Windowing.OverlappedPresenterState.Maximized },
            view, ViewModel.ModFilterText, filters.Search, filters.Source, filters.Tier, filters.BanRiskOnly,
            ViewModel.ActiveMode, ViewModel.IsLoadOrderMode, ViewModel.Grouping,
            chips.GameId, chips.Expanded, chips.Dismissed,
            _suppressOwnedToggleWarning, ViewModel.Status, check.Message, check.Undo,
            ReopenSettings: true);
    }

    /// <summary>Let go of the tray icon before the new window is built, so it can put up its own. The relaunch key stays
    /// with the process: the process is the same across a swap, and WinAppSDK 2.1.3 never lets a process that unregistered
    /// the key register it again in a way another launch can find (measured, L8a Task 11 Step 8: the other launch's
    /// FindOrRegisterForKey returns null, so it starts a second 626).</summary>
    internal void ReleaseTray()
    {
        _swapping = true;
        _tray?.Dispose();
        _tray = null;
    }

    /// <summary>The new window failed: this one stays, and takes its tray back.</summary>
    internal void ReclaimTray()
    {
        _swapping = false;
        ApplyCloseToTray(App.AppHost.Services.GetRequiredService<Services.AppSettingsService>().CloseToTray);
        // The failed window may have pointed the library check at its own, now disposed, view model.
        WireLibraryCheck();
    }

    /// <summary>After the new window is built: take back every handler and dispose the view models (through the scope)
    /// first, then, best effort, close open popups and stop the bindings. A throw in a best-effort step is logged and
    /// skips nothing else.</summary>
    internal void Retire()
    {
        _swapping = true;
        _retired = true;
        _hooks.Dispose();
        _scope.Dispose();
        try { foreach (var popup in Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(Content.XamlRoot)) popup.IsOpen = false; }
        catch (Exception e) { Services.AppDiagnostics.Log("language", e); } // not-prose: log category
        try { Bindings.StopTracking(); }
        catch (Exception e) { Services.AppDiagnostics.Log("language", e); } // not-prose: log category
        try { _libraryView.StopBindings(); }
        catch (Exception e) { Services.AppDiagnostics.Log("language", e); } // not-prose: log category
        try { ToolsRow.StopBindings(); }
        catch (Exception e) { Services.AppDiagnostics.Log("language", e); } // not-prose: log category
    }

    /// <summary>Close for a swap: no hide to the tray, and the key stays with the new window.</summary>
    internal void CloseForSwap()
    {
        _swapping = true;
        Close();
    }

    /// <summary>Open Settings at the Language row, once this window's content has a XamlRoot. A new window reaches here
    /// from its first activation, before its content is loaded, and a ContentDialog with no XamlRoot throws (found live,
    /// Task 11). A retired window never opens it.</summary>
    internal void ReopenSettings() => ReopenSettingsWhenRooted(0);

    private const int RootRetries = 50;

    private void ReopenSettingsWhenRooted(int attempt)
    {
        if (_retired) return;
        if (Content is FrameworkElement root && root.XamlRoot is null)
        {
            if (!root.IsLoaded)
            {
                // Once: the handler takes itself off before it opens anything.
                void OnRootLoaded(object sender, RoutedEventArgs e)
                {
                    root.Loaded -= OnRootLoaded;
                    ReopenSettingsWhenRooted(attempt + 1);
                }
                root.Loaded += OnRootLoaded;
                return;
            }
            // Loaded but not rooted yet: try again after the dispatcher's pending work, a bounded number of times.
            if (attempt >= RootRetries
                || !DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => ReopenSettingsWhenRooted(attempt + 1)))
                Services.AppDiagnostics.Log("language", "Settings not reopened: the window has no XamlRoot"); // not-prose: developer diagnostics
            return;
        }
        OpenSettingsAtLanguage();
    }

    private async void OpenSettingsAtLanguage()
    {
        // The same one-dialog guard as the Settings button: a second ContentDialog on this XamlRoot would throw.
        if (_settingsOpen) return;
        _settingsOpen = true;
        try { await ShowSettingsAsync(focusLanguage: true); }
        catch (Exception e) { Services.AppDiagnostics.Log("language", e); } // not-prose: log category
        finally { _settingsOpen = false; }
    }

    private void ApplyBackdrop(Services.WindowBackdropKind kind)
    {
        SystemBackdrop = kind switch
        {
            Services.WindowBackdropKind.Mica    => new Microsoft.UI.Xaml.Media.MicaBackdrop(),
            Services.WindowBackdropKind.Acrylic => new Microsoft.UI.Xaml.Media.DesktopAcrylicBackdrop(),
            _                                   => null, // Solid — the Grid's ThemeBg fills the window
        };
        // A backdrop only shows where the root visual is transparent. Solid keeps ThemeBg painting
        // the central area; Mica/Acrylic clear it so the system backdrop tint reads through. The
        // title bar / command bar / footer keep their own opaque backgrounds either way - only the
        // central list area becomes translucent, matching how Win11 apps with Mica typically look.
        RootGrid.Background = kind == Services.WindowBackdropKind.Solid
            ? (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ThemeBg"] // not-prose: resource key
            : new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    private void ApplyCloseToTray(bool on)
    {
        // A hidden start puts up no tray icon; ShowForRequest applies the setting when the window shows.
        if (!_shown) return;
        if (!on)
        {
            // The key stays registered: a process that unregisters it can never register it again where another launch
            // finds it (see ReleaseTray). With the setting off, Program starts a new launch normally without asking for
            // the key, and a redirect that still lands here only brings this window forward.
            _tray?.Dispose();
            _tray = null;
            return;
        }
        if (_tray is not null) return;
        try
        {
            var tray = new Services.TrayIcon(BundledIconPath, Loc.Get("Main_TrayTooltip"));
            // Through the dispatcher, never inline: the tray raises these from inside its window
            // procedure (and the menu's modal loop), which is no place to re-enter WinUI.
            tray.OpenRequested += () => DispatcherQueue.TryEnqueue(ShowFromTray);
            tray.QuitRequested += () => DispatcherQueue.TryEnqueue(QuitFromTray);
            // The icon is gone for good (Explorer restarted and refused it): a hidden window comes
            // back, since nothing else could bring it; a showing one is left where it is.
            tray.Lost += () => DispatcherQueue.TryEnqueue(() => { if (!AppWindow.IsVisible) ShowFromTray(); });
            _tray = tray;
        }
        catch (Exception ex)
        {
            // No icon means no way back to a hidden window, so the close stays a close.
            ModManager.App.Services.AppDiagnostics.Log("tray", ex); // not-prose: log category
            _tray = null;
            return;
        }

        // The key belongs to the first 626 (Program.RedirectedToRunningInstance claims it at startup), not to the
        // tray. This call is a no-op for that process, and claims the key for a window whose process started
        // second. A key another 626 already holds stays theirs.
        try { Microsoft.Windows.AppLifecycle.AppInstance.FindOrRegisterForKey(App.InstanceKey); }
        catch (Exception ex) { ModManager.App.Services.AppDiagnostics.Log("tray", ex); } // not-prose: log category
    }

    // The key belongs to the first 626. Let go of it on the way out only (a launch redirected to a closing process would land
    // nowhere). Never while the process lives on: it could not register the key again (see ReleaseTray).
    private static void ReleaseInstanceKey()
    {
        try { Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().UnregisterKey(); }
        catch { /* never held, or already gone */ }
    }

    /// <summary>Bring the window back from the tray (or forward, when another launch was redirected
    /// here). Safe to call when it is already showing.</summary>
    public void ShowFromTray()
    {
        AppWindow.Show();
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter { State: Microsoft.UI.Windowing.OverlappedPresenterState.Minimized } p)
            p.Restore();
        Activate();
        // Activate alone loses to the foreground lock when this process is not in front (a redirected
        // launch): the window opens behind whatever the user is in, or only flashes its taskbar
        // button. The redirecting process grants this one the right first (AllowSetForegroundWindow).
        SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] // not-prose: library name
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    /// <summary>The real exit: the tray's Quit, and a hidden start whose request is done.</summary>
    internal void QuitFromTray()
    {
        _quitting = true;
        ReleaseInstanceKey();   // first, so a launch racing this quit starts fresh instead of landing here
        Close();
    }

    /// <summary>True while the window shows or has shown; false only during a hidden start that has not shown it.</summary>
    internal bool IsShown => _shown;

    /// <summary>True while a dialog or popup is open on this window: a question waits on the person, and its answer acts on
    /// the game on screen. A window with no root yet has none open.</summary>
    internal bool HasOpenDialog
        => Content?.XamlRoot is { } root
           && Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count > 0;

    /// <summary>Completes when the first load has finished, shown start or hidden start, on every path.</summary>
    internal Task FirstLoadDone => _firstLoadDone.Task;

    /// <summary>Show the window for a request that needs the person. A hidden start shows for the first time and puts up
    /// its tray icon; a window already shown (or hidden in the tray) is brought forward.</summary>
    internal void ShowForRequest()
    {
        if (!_shown)
        {
            _shown = true;
            ApplyCloseToTray(App.AppHost.Services.GetRequiredService<Services.AppSettingsService>().CloseToTray);
        }
        // The first activation of a hidden start runs OnFirstActivated, which returns at once when LoadHiddenAsync ran.
        ShowFromTray();
    }

    /// <summary>True when the startup has a question only the person can answer: an interrupted Safe Clear or restore.
    /// Those show dialogs, so the start runs shown. A check that throws counts as a question.</summary>
    internal bool StartupNeedsPerson()
    {
        try
        {
            var rp = App.AppHost.Services.GetRequiredService<Services.RestorePointService>();
            return rp.DetectInterruptedClear() is not null || rp.DetectInterruptedRestore() is not null;
        }
        catch (Exception e)
        {
            Services.AppDiagnostics.Log("activation", e); // not-prose: log category
            return true;
        }
    }

    /// <summary>The first load of a hidden start: what <see cref="FirstLoadAsync"/> does that needs no person. A move
    /// note shows the window and the same dialog a normal start shows.</summary>
    internal async Task LoadHiddenAsync()
    {
        _loaded = true;
        // Whatever happens here, a request that is waiting on the first load (a second click on an icon while this start
        // was loading) goes on: it would otherwise read a view-model that is busy with this load and be refused.
        try
        {
            var moveNote = await RecoverInterruptedMovesAsync();
            if (moveNote is not null)
            {
                ShowForRequest();
                if (await WaitForXamlRootAsync()) await ShowInterruptedMoveNoteAsync(moveNote);
            }
            await ViewModel.LoadAsync();
            ShowLibrary();
            HookRegistryChanged();
        }
        finally { _firstLoadDone.TrySetResult(); }
    }

    /// <summary>Show a sentence to the person: shows the window first, and never opens a dialog on a hidden one. When
    /// the dialog cannot show (no XamlRoot, or another dialog is open), the sentence goes to the status line instead.
    /// <paramref name="compose"/> builds the sentence, so the status line can say it again after a language switch.</summary>
    internal async Task ShowNoticeAsync(Func<string> compose)
    {
        ShowForRequest();
        if (!await WaitForXamlRootAsync())
        {
            Services.AppDiagnostics.Log("activation", "notice not shown: the window has no XamlRoot"); // not-prose: developer diagnostics
            ViewModel.SetStatus(compose);
            return;
        }
        var text = new TextBlock { Text = compose(), TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(text, "ActivationNotice"); // not-prose: automation id
        var d = new ContentDialog
        {
            Content = text,
            CloseButtonText = Loc.Get("Main_Ok"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(d);
        // Another dialog may be open on this window (a warm request): only one can show, so the sentence goes to the
        // status line.
        try { await d.ShowAsync(); }
        catch (Exception e)
        {
            Services.AppDiagnostics.Log("activation", e); // not-prose: log category
            ViewModel.SetStatus(compose);
        }
    }

    /// <summary>The XamlRoot a dialog on the Play path opens on. A hidden start shows the window first and waits for its
    /// root, so a missed prediction shows 626 instead of opening a dialog on a window nobody can see.</summary>
    private async Task<XamlRoot> ShownRootAsync()
    {
        // Always bring 626 forward: a window in the tray or minimized is as unseen as one that never showed.
        var wasShown = _shown;
        ShowForRequest();
        if (!wasShown) await WaitForXamlRootAsync();
        return Content.XamlRoot;
    }

    /// <summary>Open a game's view, as the library's Play does when it hands a game off.</summary>
    internal void OpenGame(string gameId)
    {
        App.AppHost.Services.GetRequiredService<Services.LauncherService>().SetActiveGame(gameId);
        HideLibraryForGame();
    }

    // True once this window's content has a XamlRoot. Waits for the content to load, then gives the dispatcher a bounded
    // number of turns, the same as ReopenSettings. A ContentDialog with no XamlRoot throws.
    private async Task<bool> WaitForXamlRootAsync()
    {
        for (var attempt = 0; attempt < RootRetries; attempt++)
        {
            if (_retired) return false;
            if (Content is not FrameworkElement root) return false;
            if (root.XamlRoot is not null) return true;
            await Task.Delay(100);
        }
        return Content is FrameworkElement { XamlRoot: not null };
    }

    private async Task<string?> RecoverInterruptedMovesAsync()
    {
        // A data-folder move a previous launcher left mid-save is finished or reported before the
        // first load reads the registry (A6).
        // Off the UI thread: it reads folders (one may be on a slow drive) and takes the registry lock.
        try
        {
            var repair = App.AppHost.Services.GetRequiredService<Services.RegistrationRepairService>();
            return await Task.Run(repair.RecoverInterruptedMoves);
        }
        catch (Exception ex) { return ModManager.Core.ErrorRemedy.Describe(ex, Loc.Get("Main_InterruptedMoveCheckFailed")); }
    }

    // A dialog, not the status line: the library home covers the footer, and the first game load
    // overwrites it, so a note there would never be read.
    private async Task ShowInterruptedMoveNoteAsync(string moveNote)
    {
        var d = new ContentDialog
        {
            Title = Loc.Get("Main_InterruptedMoveTitle"),
            Content = new TextBlock { Text = moveNote, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true },
            CloseButtonText = Loc.Get("Main_Ok"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(d);
        await d.ShowAsync();
    }

    private async void OnFirstActivated(object sender, WindowActivatedEventArgs args)
    {
        if (_loaded) return;
        _loaded = true;
        try { await FirstLoadAsync(); }
        finally { _firstLoadDone.TrySetResult(); }
    }

    private async Task FirstLoadAsync()
    {
#if DEBUG
        // L7: the layout harness's probe. Does nothing unless MMB_LAYOUT_PROBE names a folder. After a language
        // switch it answers from this window.
        Diagnostics.LayoutProbe.Start(this);
#endif
        if (_carried is { } carried) { await AttachCarriedAsync(carried); return; }

        var rp = App.AppHost.Services.GetRequiredService<Services.RestorePointService>();
        // A recovery that throws must never keep the library from loading: it is logged and shown, and the
        // rest of startup runs. (_loaded is already set, so this block never gets a second chance.)
        try
        {
            var interrupted = rp.DetectInterruptedClear();
            if (interrupted is not null)
                await HandleInterruptedClearAsync(rp, interrupted);

            // A Kind restore a previous launcher died in the middle of: said once, never fixed for them.
            if (rp.DetectInterruptedRestore() is { } interruptedRestore)
                await HandleInterruptedRestoreAsync(rp, interruptedRestore);
        }
        catch (Exception ex)
        {
            Services.AppDiagnostics.Log("ui", ex); // not-prose: log category
            try
            {
                await ShowRestoreFailedAsync(new ModManager.Core.RestorePoints.RestoreResult(false,
                    ModManager.Core.ErrorRemedy.Describe(ex, Loc.Get("Main_RecoveryFailed")),
                    Array.Empty<ModManager.Core.RestorePoints.RestoreConflict>(), Array.Empty<string>()));
            }
            catch (Exception) { /* a dialog that can't show must not stop the library loading */ }
        }

        var moveNote = await RecoverInterruptedMovesAsync();

        await ViewModel.LoadAsync();

        if (moveNote is not null) await ShowInterruptedMoveNoteAsync(moveNote);

        // Land on the Library home. LoadAsync above already resolved the active game + mods behind the
        // overlay, so tapping into a game is instant. Load() reads the registry + builds the rows.
        ShowLibrary();

        // One-time reconnect notice: an upgrade from a pre-OAuth build discarded the stored API key on
        // load (keys are non-compliant now). Nudge the user to reconnect via secure sign-in. Only fires
        // the launch where the key was discarded — once reconnected, the legacy file is gone for good.
        if (ViewModel.NexusLegacyKeyDiscarded)
        {
            var legacy = new ContentDialog
            {
                Title = Loc.Get("Main_NexusReconnectTitle"),
                Content = new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap,
                    Text = Loc.Get("Main_NexusReconnectBody"),
                },
                CloseButtonText = Loc.Get("Main_Ok"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = Content.XamlRoot,
            };
            ModManager.App.Services.DialogTheming.Apply(legacy); // vibe-glow wave 1: popup-scope theme brushes
            await legacy.ShowAsync();
        }

        HookRegistryChanged();
    }

    // A language switch built this window (L8a). The once-only startup (interrupted clear and restore, move recovery,
    // the Nexus legacy-key notice) already ran in the first window, so this only loads and puts the carried state back.
    private async Task AttachCarriedAsync(WindowState s)
    {
        try
        {
            await ViewModel.LoadAsync();
            ViewModel.SetGrouping(s.Grouping);
            await ViewModel.SetModeCommand.ExecuteAsync(s.ActiveMode);
            ViewModel.ModFilterText = s.ModFilterText;
            // An unapplied drag arrangement is not carried: load-order mode reopens on the saved order.
            if (s.LoadOrderMode) await ViewModel.EnterLoadOrderAsync();
            ViewModel.RestoreChips(s.ChipsGameId, s.DismissedChips, s.ExpandedChip);
            _suppressOwnedToggleWarning = s.SuppressOwnedToggleWarning;
            switch (s.View)
            {
                case ShellView.Game: ShowGameChrome(); break;
                case ShellView.Updates: ShowLibrary(); ShowUpdates(); break;
                default: ShowLibrary(); break;
            }
            _libraryVm.RestoreFilters(s.LibrarySearch, s.SourceFilter, s.TierFilter, s.BanRiskOnly);
            _libraryVm.RestoreCheckMessages(s.CheckMessage, s.CheckUndoMessage);
            // Last, so nothing above writes over it. A fixed line cannot be said again and is dropped.
            ViewModel.CarryStatus(s.Status);
        }
        catch (Exception e) { Services.AppDiagnostics.Log("language", e); } // not-prose: log category
        HookRegistryChanged();
        if (s.ReopenSettings) ReopenSettings();
    }

    // After load: wire registry-changed so Safe Clear / Restore cause the mod list to repaint.
    private void HookRegistryChanged()
    {
        var launcherService = App.AppHost.Services.GetRequiredService<Services.LauncherService>();
        _hooks.Add(_hooks.Guard(() => DispatcherQueue.TryEnqueue(async () => await ViewModel.RefreshAsync())),
            h => launcherService.RegistryChanged += h, h => launcherService.RegistryChanged -= h);
    }

    // The "Restore failed" dialog, for a restore that returned a refusal: a game folder that moved, or the
    // sentence Core composed (a restore that stopped partway says so and that it is safe to run again).
    private async Task ShowRestoreFailedAsync(ModManager.Core.RestorePoints.RestoreResult r)
    {
        // A restore that stopped partway returns rather than throws, so its English detail is logged here.
        if (r.LogDetail is { } detail) Services.AppDiagnostics.Log("restore", detail); // not-prose: log category
        string msg;
        if (r.Conflicts.Count > 0)
        {
            var ids = CoreText.List(r.Conflicts.Select(c => c.Id), ListKind.Plain);
            msg = Loc.Format("Main_RestoreFoldersMoved", ids);
        }
        else
        {
            msg = r.RefusedReason ?? Loc.Get("Main_RestoreFailedBody");
        }
        var err = new ContentDialog
        {
            Title = Loc.Get("Main_RestoreFailedTitle"),
            Content = msg,
            CloseButtonText = Loc.Get("Main_Ok"),
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(err); // vibe-glow wave 1: popup-scope theme brushes
        await err.ShowAsync();
    }

    // A restore that went through can still leave something to look at: a mod the clear turned off that is
    // not back on (a ban-risk game waits for its acknowledgment, a folder another tool now owns), or a game
    // missing from the restored registry. Said once, after the restore, instead of dropped.
    private async Task ShowRestoreNotesAsync(ModManager.Core.RestorePoints.RestoreResult result)
    {
        if (ModManager.Core.RestorePoints.SafeClearSummary.RestoreNotes(result) is not { } notes) return;
        var d = new ContentDialog
        {
            Title = Loc.Get("Main_RestoredWithNotes"),
            Content = new ScrollViewer
            {
                MaxHeight = 360,
                Content = new TextBlock { Text = notes, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true },
            },
            CloseButtonText = Loc.Get("Main_Ok"),
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(d); // vibe-glow wave 1: popup-scope theme brushes
        await d.ShowAsync();
    }

    // A Kind restore writes over a live game one file at a time. If 626 stopped partway, some of the game's
    // files are from the snapshot and some from before. Say so once, name the snapshot that goes back, and
    // restore nothing: Got it removes the reminder and only the reminder (Core: RestoreJournal).
    private async Task HandleInterruptedRestoreAsync(Services.RestorePointService rp, ModManager.Core.RestorePoints.InterruptedRestore ir)
    {
        var acknowledged = false;
        var message = new TextBlock
        {
            Text = ModManager.Core.RestorePoints.RestoreJournal.Message(ir),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(message, "InterruptedRestoreMessage"); // not-prose: automation id
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(message, Loc.Get("Main_InterruptedRestoreName"));
        var note = new TextBlock { Text = ModManager.Core.RestorePoints.RestoreJournal.AcknowledgeNote, TextWrapping = TextWrapping.Wrap };
        var gotIt = new Button { Content = Loc.Get("Main_GotIt") };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(gotIt, "InterruptedRestoreAcknowledgeButton"); // not-prose: automation id
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(gotIt, Loc.Get("Main_InterruptedRestoreGotItName"));
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(message);
        panel.Children.Add(note);
        panel.Children.Add(gotIt);

        var d = new ContentDialog
        {
            Title = Loc.Get("Main_InterruptedRestoreTitle"),
            Content = panel,
            CloseButtonText = Loc.Get("Main_RemindNextTime"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Content.XamlRoot,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(d, "InterruptedRestoreDialog"); // not-prose: automation id
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(d, Loc.Get("Main_InterruptedRestoreTitle"));
        gotIt.Click += (_, _) => { acknowledged = true; d.Hide(); };
        ModManager.App.Services.DialogTheming.Apply(d);
        await d.ShowAsync();
        if (acknowledged) rp.AcknowledgeInterruptedRestore();
    }

    private async Task HandleInterruptedClearAsync(Services.RestorePointService rp, ModManager.Core.RestorePoints.InterruptedClear ic)
    {
        if (ic.NewerSchema)
        {
            // Sealed by a newer 626: complete, just unreadable here. Never offered for discard or restore. Got it
            // removes only the lock (Core: SafeClearLock.Acknowledge), so the reminder stops and the point stays.
            var n = new ContentDialog
            {
                Title = Loc.Get("Main_ResetUnfinishedTitle"),
                Content = ModManager.Core.RestorePoints.RestorePointOrchestrator.InterruptedNewerMessage + "\n\n"
                    + ModManager.Core.RestorePoints.RestorePointOrchestrator.InterruptedNewerAcknowledge,
                PrimaryButtonText = Loc.Get("Main_GotIt"),
                CloseButtonText = Loc.Get("Main_RemindNextTime"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = Content.XamlRoot,
            };
            ModManager.App.Services.DialogTheming.Apply(n); // vibe-glow wave 1: popup-scope theme brushes
            if (await n.ShowAsync() == ContentDialogResult.Primary) rp.AcknowledgeInterruptedClear(ic.Timestamp);
            return;
        }
        if (ic.Sealed)
        {
            var d = new ContentDialog
            {
                Title = Loc.Get("Main_ResetUnfinishedTitle"),
                Content = Loc.Get("Main_ResetSealedBody"),
                PrimaryButtonText = Loc.Get("Main_Restore"),
                CloseButtonText = Loc.Get("Main_NotNow"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = Content.XamlRoot,
            };
            ModManager.App.Services.DialogTheming.Apply(d); // vibe-glow wave 1: popup-scope theme brushes
            if (await d.ShowAsync() == ContentDialogResult.Primary)
            {
                var r = await rp.RestoreAsync(ic.Timestamp);
                if (!r.Ok) await ShowRestoreFailedAsync(r);
                else await ShowRestoreNotesAsync(r);
            }
        }
        else
        {
            var d = new ContentDialog
            {
                Title = Loc.Get("Main_ResetUnfinishedTitle"),
                Content = Loc.Get("Main_ResetPartialBody"),
                PrimaryButtonText = Loc.Get("Main_Discard"),
                CloseButtonText = Loc.Get("Main_Keep"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = Content.XamlRoot,
            };
            ModManager.App.Services.DialogTheming.Apply(d); // vibe-glow wave 1: popup-scope theme brushes
            if (await d.ShowAsync() == ContentDialogResult.Primary)
                rp.DiscardPartial(ic.Timestamp);
        }
    }

    // ---------- Library home navigation ----------

    // Show the Library overlay (the landing view). Reloads its rows so recency + mod counts are fresh
    // every time the user returns — cheap read-only registry build, idempotent by design.
    private void ShowLibrary()
    {
        // The storefront is scoped to one game — going home leaves it behind.
        HideCatalog();
        // Home is the Updates view's parent surface; showing home means we are behind it, not under it.
        HideUpdates();
        _libraryVm.Load();
        LibraryHost.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        // On the home there's no current game — hide the game-context title-bar controls.
        GameTitleControls.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        LaunchSplitButton.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
    }

    // Collapse the Library overlay onto the game's mod view. The active game is already set in the
    // registry by the VM's OpenGame command before GameOpened fires; LoadAsync re-syncs the title-bar
    // switcher's selection to it and repaints the mod list for that game.
    private async void HideLibraryForGame()
    {
        ShowGameChrome();
        await ViewModel.LoadAsync();
    }

    // The game view's chrome, with no load: the caller has loaded or will load.
    private void ShowGameChrome()
    {
        HideUpdates();
        LibraryHost.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        // In a game's mod view — surface the game-context title-bar controls (name, More, Play).
        GameTitleControls.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        LaunchSplitButton.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
    }

    // Home button in the title bar — return to the Library landing view.
    private void OnGoHome(object sender, RoutedEventArgs e) => ShowLibrary();

    // Keyboard access (F-025). Each handler acts only when its surface is live and marks the
    // accelerator handled ONLY then — otherwise the key keeps its normal meaning.
    private void OnFilterAccelerator(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!ViewModel.HasGame || GameTitleControls.Visibility != Visibility.Visible) return;
        if (CatalogHost.Visibility == Visibility.Visible) return; // storefront overlay owns the keys (S1)
        ModFilterBox.Focus(FocusState.Keyboard);
        args.Handled = true;
    }

    private void OnRefreshAccelerator(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!ViewModel.HasGame || GameTitleControls.Visibility != Visibility.Visible) return;
        if (CatalogHost.Visibility == Visibility.Visible) return; // no invisible rescans under the overlay (S1)
        if (ViewModel.RefreshCommand.CanExecute(null)) { ViewModel.RefreshCommand.Execute(null); args.Handled = true; }
    }

    // Wave 10. Same guard as the two above: act only when the game view is live and the storefront
    // overlay is not on top, and mark the key handled ONLY then, so it keeps its normal meaning
    // everywhere else.
    private bool GameKeysLive =>
        ViewModel.HasGame && GameTitleControls.Visibility == Visibility.Visible
        && CatalogHost.Visibility != Visibility.Visible;

    // Ctrl+, - the platform convention for Settings, and the one accelerator here that is NOT gated
    // on a live game view: Settings is reachable from the library home too.
    private void OnSettingsAccelerator(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (CatalogHost.Visibility == Visibility.Visible) return;
        OnSettings(this, new RoutedEventArgs());
        args.Handled = true;
    }

    private void OnAddModsAccelerator(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!GameKeysLive) return;
        OnAddMods(this, new RoutedEventArgs());
        args.Handled = true;
    }

    private void OnProfilesAccelerator(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!GameKeysLive) return;
        OnProfiles(this, new RoutedEventArgs());
        args.Handled = true;
    }

    // Ctrl+1/2/3 are only safe to bind because wave 6 made these segments a FILTER. Until then they
    // enabled and disabled every mod in the game, and a number key that did that silently would have
    // been the worst control in the app.
    private void SetShowMode(string mode, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!GameKeysLive) return;
        if (ViewModel.SetModeCommand.CanExecute(mode)) { ViewModel.SetModeCommand.Execute(mode); args.Handled = true; }
    }

    private void OnShowAllAccelerator(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args) => SetShowMode("all", args); // not-prose: mode id
    private void OnShowMpAccelerator(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args) => SetShowMode("mp", args); // not-prose: mode id
    private void OnShowSpAccelerator(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args) => SetShowMode("sp", args); // not-prose: mode id

    private void OnEscapeAccelerator(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        // Esc goes home from a game view — but never while any popup/dialog is open (Esc is
        // theirs), and never from the home itself.
        if (GameTitleControls.Visibility != Visibility.Visible) return;
        if (Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(Content.XamlRoot).Count > 0) return;
        // Esc means "clear the filter" while one is live — home is the SECOND Esc (S2).
        if (!string.IsNullOrEmpty(ViewModel.ModFilterText))
        {
            ViewModel.ModFilterText = "";
            args.Handled = true;
            return;
        }
        ShowLibrary();
        args.Handled = true;
    }

    // Space toggles the focused mod row (F-025) — routed through the row's own ToggleSwitch so
    // the real enable path (ban-risk gate, busy latch, revert-on-fail) runs, same as a click.
    private void OnModListKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Space) return;
        if (e.OriginalSource is not ListViewItem item || item.Content is not ViewModels.ModRowViewModel) return;
        if (FindToggle(item) is { IsEnabled: true, Visibility: Visibility.Visible } toggle)
        {
            toggle.IsOn = !toggle.IsOn;
            e.Handled = true;
        }

        static ToggleSwitch? FindToggle(DependencyObject root)
        {
            var count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
                if (child is ToggleSwitch t) return t;
                if (FindToggle(child) is { } hit) return hit;
            }
            return null;
        }
    }

    // VM raised GameOpened after SetActiveGame — swap to that game's mod view.
    private void OnLibraryGameOpened(string gameId) => HideLibraryForGame();

    // Show the cross-game Updates overlay. Built fresh per open from the snapshot the Library VM's last
    // Load() already produced — no second pass over the metadata files, and no network call anywhere in
    // the surface. Back empties the host so a stale snapshot can never linger behind a hidden view.
    private void ShowUpdates()
    {
        var view = new UpdatesView(_libraryVm.UpdateSummaries);
        view.BackRequested += (_, _) => HideUpdates();
        // Open game routes back through the Library VM's normal open path (set active, raise GameOpened),
        // which the shell already handles — the Updates view never navigates or touches the registry.
        view.OpenGameRequested += (_, gameId) =>
        {
            HideUpdates();
            _libraryVm.OpenGameById(gameId);
        };
        UpdatesHost.Children.Clear();
        UpdatesHost.Children.Add(view);
        UpdatesHost.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
    }

    private void HideUpdates()
    {
        UpdatesHost.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        UpdatesHost.Children.Clear();
    }

    // VM raised AddGameRequested for a store-discovered game — add it, then reload the home so the
    // newly-added game leaves the discovery lane and appears in the all-games list.
    private async void OnLibraryAddGameRequested(ModManager.Core.InstalledGame game)
    {
        await AddDiscoveredGameAsync(game);
        ShowLibrary();
    }

    // Add a store-discovered game. The EA path registers a curated game straight from the manifest match
    // with no discovery sweep — Program Files\EA Games gets no read beyond installerdata.xml, and a game
    // with no mod lane gets no adoption dialog offering it one. The Steam path is unchanged: when the
    // engine is auto-detectable, register it in one step through the same GameInput path the Steam
    // quick-add uses (no guessing — Plan.Addable gates it); when it isn't, hand off to the full + Game
    // dialog so the user sets the engine — reusing the existing flow, no new mechanism. Reversible either
    // way: registration is additive; the launch mechanism is untouched.
    private async Task AddDiscoveredGameAsync(ModManager.Core.InstalledGame game)
    {
        if (game.StoreKind == ModManager.Core.Stores.EaInstallScan.StoreKind)
        {
            var eaInput = ModManager.Core.Stores.EaGameImport.Plan(
                game, ModManager.Core.Manifest.EffectiveManifest.Current.Games,
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            // Discovery only offers curated EA games, so a null here means the feed changed underneath
            // the lane. Adding it under a guessed id would lose its ban risk; do nothing instead.
            // sweep: false — this game has no mod lane, and a sweep would read up to 20,000 files (md5
            // included) under C:\Program Files\EA Games, which nothing but installerdata.xml may touch.
            if (eaInput is not null) await ViewModel.AddGameAsync(eaInput, sweep: false);
            return;
        }

        var plan = ModManager.Core.SteamGameImport.Plan(
            new ModManager.Core.SteamImportCandidate(game.AppId, game.Name, game.InstallDir),
            ModManager.Core.EngineScan.Detect(game.InstallDir));

        if (plan.Addable && plan.Input is not null)
        {
            await ViewModel.AddGameAsync(plan.Input);
            return;
        }

        // Undetectable engine — the full dialog lets the user pick it. Same flow the + Game button uses,
        // awaited: the caller repaints the home when this returns, and it must not do that with the
        // dialog still open. Filled for THIS game (B6): Start managing on a named row must not land on
        // a blank form.
        await AddGameViaDialogAsync(game);
    }

    // OneWay IsOn + this handler: ignore the programmatic set during reload (when the switch
    // already matches the committed state), act only on a real user flip.
    private async void OnModToggled(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleSwitch sw || sw.DataContext is not ModRowViewModel row) return;

        // NOTE: the loader row (IsLoader) is DECOUPLED — it toggles only its own dinput8.dll via the
        // normal per-mod path below, NOT a cascade. Live testing confirmed the hosted mods\ mods sit
        // inert-but-harmless when the loader is off (they don't load, but cause no crash), so dragging
        // them to holding alongside the loader was solving a non-problem. The loader stays a visible,
        // independently-toggleable row; the hosted mods keep their own rows, untouched by this toggle.

        // Variant-family row: the switch toggles the FAMILY on/off. ON restores the last-active
        // variant (remembered by MainViewModel across rescans); OFF disables every variant after
        // recording which was on. Single-select variant CHIPS still pick which variant is active.
        if (row.HasVariantOptions)
        {
            var familyOn = row.VariantOptions.Any(v => v.Enabled);
            if (sw.IsOn == familyOn) return; // re-entry / programmatic set - no-op
            var family = row.Mod.Name;
            await ViewModel.ToggleFamilyAsync(row, sw.IsOn);
            KeepRowInView(family); // same reload, same lost scroll position
            return;
        }

        if (sw.IsOn == row.Mod.Enabled) return;

        // Owned loader-driven mods (UE4SS manifest flip / BepInEx .dll rename): the managing tool
        // (Vortex/MO2) may overwrite the change on its next deploy. Warn before applying; cancel
        // reverts the switch.
        if (row.Mod.ReadOnly && row.Mod.Loader is "ue4ss" or "bepinex" && !_suppressOwnedToggleWarning) // not-prose: loader ids
        {
            if (!await ConfirmOwnedToggleAsync(row, turningOn: sw.IsOn))
            {
                sw.IsOn = row.Mod.Enabled; // revert visual; nothing applied (re-entry is a no-op via the guard above)
                return;
            }
        }

        row.Enabled = sw.IsOn;
        var toggled = row.Mod.Name;
        await ViewModel.ToggleAsync(row);
        KeepRowInView(toggled);
    }

    /// <summary>
    /// Put the row the user just toggled back under their eyes.
    ///
    /// <para>A toggle ends in a full reload, and the reload assigns a NEW ObservableCollection to
    /// <c>Mods</c> — so the ListView gets a new ItemsSource and drops its scroll position to the
    /// top. Invisible on a small library; on a 194-row one it throws the user back to the start of
    /// the list on every single flip, which makes toggling several mods in a row miserable.</para>
    ///
    /// <para>Matched by mod name rather than by reference: the reload builds fresh
    /// <c>ModRowViewModel</c> instances, so the object the caller held is not in the new collection.
    /// A row that the active filter drops after toggling (say "enabled only") simply is not there —
    /// no match, no scroll, which is the correct outcome rather than a special case.</para>
    ///
    /// <para>Queued rather than called inline: the new ItemsSource has not been laid out yet at the
    /// moment the await returns, and ScrollIntoView against an unrealised list is a no-op.</para>
    /// </summary>
    private void KeepRowInView(string modName)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            var again = ViewModel.Mods.FirstOrDefault(r => r.Mod.Name == modName);
            if (again is not null) ModListView.ScrollIntoView(again);
        });
    }

    // One level of a multi-variant family — toggle that specific variant independently.
    private async void OnVariantClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Microsoft.UI.Xaml.Controls.Primitives.ToggleButton tb
            || tb.DataContext is not VariantOptionVM opt) return;
        await ViewModel.ToggleVariantAsync(opt, tb.IsChecked == true);
    }

    /// <summary>Confirm flipping a mod whose folder another tool owns. Returns false on cancel.
    /// A "don't warn again" check sets a session-level opt-out.</summary>
    private async Task<bool> ConfirmOwnedToggleAsync(ModRowViewModel row, bool turningOn)
    {
        var owner = string.IsNullOrEmpty(row.Mod.Managed) ? Loc.Get("Main_AnotherTool") : row.Mod.Managed!.ToUpperInvariant();
        // Describe the actual mechanism for each loader so the warning matches reality. One whole sentence per
        // branch (loader, on or off), so a translator never splices a mechanism into the middle of one.
        var bepinex = row.Mod.Loader is "bepinex"; // not-prose: loader id
        var sentence = (bepinex, turningOn) switch
        {
            (true, true) => Loc.Format("Main_OwnedToggleBepInExOn", row.DisplayName, owner, owner),
            (true, false) => Loc.Format("Main_OwnedToggleBepInExOff", row.DisplayName, owner, owner),
            (false, true) => Loc.Format("Main_OwnedToggleUe4ssOn", row.DisplayName, owner, owner),
            (false, false) => Loc.Format("Main_OwnedToggleUe4ssOff", row.DisplayName, owner, owner),
        };
        var restoreNote = bepinex ? Loc.Get("Main_OwnedRestoreBepInEx") : Loc.Get("Main_OwnedRestoreUe4ss");
        var dontAsk = new CheckBox { Content = Loc.Get("Main_DontWarnSession"), Margin = new Thickness(0, 12, 0, 0) };
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = sentence + " " + restoreNote,
        });
        body.Children.Add(dontAsk);
        var dialog = new ContentDialog
        {
            Title = Loc.Format("Main_ManagedByOwner", owner),
            Content = body,
            PrimaryButtonText = turningOn ? Loc.Get("Main_TurnOnAnyway") : Loc.Get("Main_TurnOffAnyway"),
            CloseButtonText = Loc.Get("Main_Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
        var ok = await dialog.ShowAsync() == ContentDialogResult.Primary;
        if (ok && dontAsk.IsChecked == true) _suppressOwnedToggleWarning = true;
        return ok;
    }

    /// <summary>Warn before disabling a loose-root loader (the proxy DLL — dinput8 et al. — every
    /// ASI plugin loads through). Proceed-or-cancel only, NEVER a hard block: "Disable anyway"
    /// returns true and the reversible disable runs; Cancel returns false and nothing changes on
    /// disk. Mirrors the ConfirmBanRiskEnable wiring — the VM owns the policy, this owns the dialog.</summary>
    private async Task<bool> ConfirmLooseLoaderDisableAsync(string modName, string consequence)
    {
        var dialog = new ContentDialog
        {
            Title = Loc.Get("Main_LooseLoaderTitle"),
            Content = consequence,
            PrimaryButtonText = Loc.Get("Main_DisableAnyway"),
            CloseButtonText = Loc.Get("Main_Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>Confirm enabling mods on an anti-cheat/ban-risk game. Returns (proceed, dontWarnAgain).
    /// Cancel is the safe default; "Enable anyway" proceeds. Distinct copy from the co-op-desync
    /// warning — this is about getting your account banned, not a multiplayer mismatch.
    /// When ban-safe loaders are available for this game, the dialog surfaces them: installed loaders
    /// get a "Launch {name}" button (Process.Start); uninstalled ones get a "Get {name}" link that
    /// opens the download URL. This is guidance only — the ack gate is unchanged.</summary>
    private async Task<(bool proceed, bool dontWarnAgain)> ConfirmBanRiskEnableAsync(
        string gameName,
        IReadOnlyList<ViewModels.BanSafeLoaderOption> safeLoaders)
    {
        var root = await ShownRootAsync();
        var dontWarn = new CheckBox { Content = Loc.Get("Main_DontWarnGame"), Margin = new Thickness(0, 12, 0, 0) };
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = Loc.Get("Main_BanRiskBody"),
        });

        // Safe-loader guidance: "The safe way to mod this game:" + one button per safe loader.
        // Installed loaders → Launch button (Process.Start); not installed → Get button (opens URL).
        // Renders only when the catalog has ban-safe loaders for this game.
        if (safeLoaders.Count > 0)
        {
            body.Children.Add(new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Text = Loc.Get("Main_SafeWayToMod"),
                Margin = new Thickness(0, 8, 0, 0),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            });
            var loaderPanel = new StackPanel { Orientation = Microsoft.UI.Xaml.Controls.Orientation.Horizontal, Spacing = 8 };
            foreach (var opt in safeLoaders)
            {
                var btn = new Button
                {
                    Content = opt.LauncherPath is not null ? Loc.Format("Main_LaunchLoader", opt.DisplayName) : Loc.Format("Main_GetLoader", opt.DisplayName),
                    Tag = opt,
                };
                btn.Click += (_, _) =>
                {
                    try
                    {
                        // Installed loader -> launch its exe; otherwise open the Get-it-here URL, gated
                        // through SafeUrl.IsHttpUrl like every other URL-open site in the app.
                        if (opt.LauncherPath is not null)
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                            {
                                FileName = opt.LauncherPath,
                                UseShellExecute = true,
                                WorkingDirectory = System.IO.Path.GetDirectoryName(opt.LauncherPath) ?? "",
                            });
                        }
                        else if (ModManager.Core.SafeUrl.IsHttpUrl(opt.GetUrl))
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                            {
                                FileName = opt.GetUrl,
                                UseShellExecute = true,
                            });
                        }
                    }
                    catch { /* OS refusal — ignore silently; user sees the button did nothing */ }
                };
                loaderPanel.Children.Add(btn);
            }
            body.Children.Add(loaderPanel);
        }

        body.Children.Add(dontWarn);
        var dialog = new ContentDialog
        {
            Title = Loc.Format("Main_EnableModsOn", gameName),
            Content = body,
            PrimaryButtonText = Loc.Get("Main_EnableAnyway"),
            CloseButtonText = Loc.Get("Main_Cancel"),
            DefaultButton = ContentDialogButton.Close, // cancel is the safe default
            XamlRoot = root,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
        var proceed = await dialog.ShowAsync() == ContentDialogResult.Primary;
        return (proceed, proceed && dontWarn.IsChecked == true);
    }

#if FULL
    /// <summary>First-plugin-download consent (first-ever connect only). The combined "connect + install the
    /// signed Nexus add-on" agreement — nothing is installed until the user agrees. Wired onto the feed's
    /// <see cref="Services.PluginFeedSource.ConfirmFirstInstallAsync"/> delegate; returns true to proceed.
    /// Shown from the shell so it's never nested under SettingsDialog (which hands the connect action back
    /// here via <c>ConnectNexusRequested</c>). FULL only — the Store SKU has no plugin feed.</summary>
    private async Task<bool> ShowFirstInstallConsentAsync()
    {
        var dialog = new ContentDialog
        {
            Title = Loc.Get("Main_ConnectNexusTitle"),
            Content = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Text = Loc.Get("Main_ConnectNexusBody"),
            },
            PrimaryButtonText = Loc.Get("Main_ConnectAndInstall"),
            CloseButtonText = Loc.Get("Main_NotNow"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
#endif


    // Enabled-toggle glow (F-077): each realized row's switch gets a bloom behind it, lit while
    // IsOn. Containers are ListView-recycled — AttachStateGlow no-ops on an already-wired host,
    // and the IsOn callback reads the CURRENT row's state after rebind, so recycling stays honest.
    private void OnRowToggleLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleSwitch toggle || toggle.Parent is not Grid wrap
            || wrap.Children.Count == 0 || wrap.Children[0] is not Border host) return;
        Services.Bloom.AttachStateGlow(host, toggle, Services.BloomToken.Accent,
            () => toggle.IsOn && toggle.Visibility == Visibility.Visible,
            ToggleSwitch.IsOnProperty, UIElement.VisibilityProperty);
    }

    /// <summary>
    /// The NEEDS / MAY NEED chip (wave 8, item 5).
    ///
    /// <para>It used to be a <c>HyperlinkButton</c> straight to a GitHub releases page, so the app's
    /// answer to "you need UE4SS" was a list of files a first-time modder cannot choose between. That
    /// is where the round table's new modder closed the app — seconds after a successful toggle.</para>
    ///
    /// <para>The launcher CAN install it, and always could: a dropped archive goes through
    /// <c>AddModsAsync</c>, gets classified, shows <c>FrameworkInstallDialog</c> with exactly what
    /// lands where, and is written by <c>FrameworkInstaller.Install</c> validate-then-extract. Nothing
    /// here is a new install path — this is the existing one, finally reachable from the place that
    /// says it is needed.</para>
    /// </summary>
    private async void OnMissingFramework(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not ViewModels.ModRowViewModel row) return;
        await ShowFrameworkOfferAsync(row.MissingFrameworkOffer, row.MissingFrameworkUrl);
    }

    /// <summary>Both doors, one dialog. Reached from the row chip and from the game-state strip's
    /// FRAMEWORK chip, so the two cannot drift into offering different things for the same fact.</summary>
    private async Task ShowFrameworkOfferAsync(ModManager.Core.FrameworkOffer offer, string? getUrl)
    {
        var dialog = new ContentDialog
        {
            Title = offer.Title,
            Content = new TextBlock { Text = offer.Consequence, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = offer.InstallLabel,
            CloseButtonText = Loc.Get("Main_NotNow"),
            XamlRoot = Content.XamlRoot,
        };
        if (offer.GetLabel is not null) dialog.SecondaryButtonText = offer.GetLabel;
        ModManager.App.Services.DialogTheming.Apply(dialog);

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            // The same picker + the same intake as + Add mods. A framework archive is recognised on
            // the way in and routed to FrameworkInstallDialog, which shows the file list and the
            // destination before anything is written.
            var picker = new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            var files = await picker.PickMultipleFilesAsync();
            if (files is { Count: > 0 })
                await ViewModel.AddModsAsync(files.Select(f => f.Path).ToList());
        }
        else if (result == ContentDialogResult.Secondary && ModManager.Core.SafeUrl.IsHttpUrl(getUrl))
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(getUrl!) { UseShellExecute = true }); }
            catch (Exception ex) { ViewModel.SetStatus(() => ModManager.Core.ErrorRemedy.Describe(ex)); }
        }
    }

    /// <summary>
    /// What the in-app storefront button does when it cannot browse (wave 8, item 3).
    ///
    /// <para>It used to render nothing at all in this situation, which is why the app presented as
    /// though the in-app storefront had never been built. Both remedies are one Settings page away, so
    /// the button says which one and opens it.</para>
    /// </summary>
    private async Task ShowBrowseRemedyAsync()
    {
        var dialog = new ContentDialog
        {
            Title = ModManager.Core.ModBrowseRules.InAppLabel,
            Content = new TextBlock { Text = ViewModel.BrowseButtonDetail, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = Loc.Get("Main_OpenSettings"),
            CloseButtonText = Loc.Get("Main_NotNow"),
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog);
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            OnSettings(this, new RoutedEventArgs());
    }

    /// <summary>
    /// Point the launcher at this mod's real config file (wave 9).
    ///
    /// <para>This was a Settings section listing EVERY catalog direct-inject mod whether or not the
    /// user had it - a catalog browser filed under settings. It is per-mod configuration, so it lives
    /// on the mod. One declared path goes straight to the picker; several ask which one first, the
    /// same shape OnEditIniClick already uses.</para>
    /// </summary>
    private async void OnOverrideConfigPath(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not ModRowViewModel row) return;
        if (!row.HasConfigOverride) return;

        string rel;
        if (row.DirectInjectConfigRelPaths.Count == 1)
        {
            rel = row.DirectInjectConfigRelPaths[0];
        }
        else
        {
            var list = new ListView
            {
                ItemsSource = row.DirectInjectConfigRelPaths,
                SelectionMode = ListViewSelectionMode.Single,
            };
            var pick = new ContentDialog
            {
                Title = Loc.Format("Main_WhichConfigFile", row.DisplayName),
                Content = list,
                PrimaryButtonText = Loc.Get("Main_ChooseFile"),
                CloseButtonText = Loc.Get("Main_Cancel"),
                XamlRoot = Content.XamlRoot,
            };
            ModManager.App.Services.DialogTheming.Apply(pick);
            if (await pick.ShowAsync() != ContentDialogResult.Primary) return;
            if (list.SelectedItem is not string chosen) return;
            rel = chosen;
        }

        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        foreach (var ext in new[] { ".ini", ".toml", ".cfg", "*" }) picker.FileTypeFilter.Add(ext); // not-prose: file extensions
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        await ViewModel.RefreshThenSayFixedAsync(ViewModel.SetDirectInjectConfigOverride(row.DirectInjectModId, rel, file.Path)); // fixed: the view model returns the outcome as a composed sentence
    }

    private async void OnAddMods(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        picker.FileTypeFilter.Add("*");
        var files = await picker.PickMultipleFilesAsync();
        if (files is { Count: > 0 })
            await ViewModel.AddModsAsync(files.Select(f => f.Path).ToList());
    }

    private async void OnAddGame(object sender, RoutedEventArgs e) => await AddGameViaDialogAsync();

    /// <summary>
    /// The + Game dialog flow, awaitable.
    ///
    /// <para>Kept separate from the <c>async void</c> click handler so callers can sequence work
    /// AFTER the dialog closes. <see cref="AddDiscoveredGameAsync"/> used to invoke the handler
    /// directly, which returned at the first await — so the caller's "now repaint the home" step ran
    /// while the dialog was still open, against a library that had not been added to yet.</para>
    /// </summary>
    private async Task AddGameViaDialogAsync(ModManager.Core.InstalledGame? setUpFor = null)
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var steamGames = App.AppHost.Services.GetRequiredService<Services.SteamService>().InstalledGames();
        var dialog = new AddGameDialog(hwnd, steamGames) { XamlRoot = Content.XamlRoot };
        // Once it is on screen, so the bring-into-view and focus the fill ends with have a tree to act on.
        if (setUpFor is { } g)
            dialog.Opened += (_, _) => dialog.SetUpFor(g.AppId, g.Name, g.InstallDir);
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        // Batch mode wins when there's at least one approved row - register them in order and skip
        // the single-form path. Otherwise the existing single-game flow applies.
        if (dialog.BatchApproved.Count > 0)
        {
            // sweep: false — a batch of N games would otherwise mean N sequential recursive discovery
            // sweeps and up to N modal review dialogs stacked under one busy state with no cancel.
            // Point at the manual re-run instead of running it N times unattended.
            foreach (var (input, resolvedSaveDir) in dialog.BatchApproved)
                await ViewModel.AddGameAsync(input, resolvedSaveDir, sweep: false);
            var addedCount = dialog.BatchApproved.Count;
            ViewModel.SetStatus(() => Loc.Plural("Main_BatchAdded", addedCount));
        }
        else
        {
            await ViewModel.AddGameAsync(dialog.BuildInput(), dialog.ResolvedSaveDir);
        }

        // Single refresh site for BOTH success exits — the batch loop above and the single-game add.
        RefreshLibraryIfVisible();
    }

    /// <summary>
    /// Repaint the Library home when it is the surface the user is looking at.
    ///
    /// <para>The home grid is <see cref="LibraryViewModel"/>'s; adding a game runs
    /// <c>MainViewModel.LoadAsync</c>, which refreshes the game switcher and the mod list and never
    /// touches the library rows. Without this, adding from the home looks like nothing happened —
    /// and the "Added X." status line is no help, because the library host covers the shell's status
    /// bar on that surface.</para>
    ///
    /// <para><c>Load()</c> only, deliberately — not <c>ShowLibrary()</c>. The user never left home,
    /// so there is nothing to navigate to: <c>ShowLibrary</c> would additionally close the storefront
    /// and the Updates overlay and re-hide the game-context title-bar controls, none of which this
    /// moment asks for. <c>Load()</c> is idempotent and read-only.</para>
    /// </summary>
    private void RefreshLibraryIfVisible()
    {
        if (LibraryHost.Visibility == Visibility.Visible)
            _libraryVm.Load();
    }

    // Populate the Launch dropdown from the active game's targets each time it opens, so it
    // always reflects the current game (modded / Seamless Co-op / vanilla).
    private void OnLaunchMenuOpening(object sender, object e)
    {
        if (sender is not MenuFlyout menu) return;
        menu.Items.Clear();

        // Vanilla/modded is a second axis on top of the per-target list. Offer the OPPOSITE of the
        // current mode at the top: in modded mode you can switch to a clean vanilla run; in vanilla
        // mode you can restore your exact mod set. Switching steps loaders aside / restores them, then
        // launches. The per-target items below still launch the current state on the chosen target.
        //
        // A game with no mod lane has nothing to step aside or restore — the axis doesn't apply, so
        // both items are omitted and the plain per-target list (or the "No launch options" line) is
        // all the menu offers (F1).
        if (!ViewModel.HasNoModLane)
        {
            if (ViewModel.CurrentLaunchMode == ModManager.Core.LaunchMode.Modded)
            {
                var vanilla = new MenuFlyoutItem { Text = Loc.Get("Main_PlayVanilla") };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(vanilla, "LaunchMenuPlayVanilla"); // not-prose: automation id
                vanilla.Click += OnPlayVanilla;
                menu.Items.Add(vanilla);
            }
            else
            {
                var modded = new MenuFlyoutItem { Text = Loc.Get("Main_PlayModded") };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(modded, "LaunchMenuPlayModded"); // not-prose: automation id
                modded.Click += OnPlayModded;
                menu.Items.Add(modded);
                // Getting your mods back shouldn't require starting the game. Outside Patch Day this was the only
                // way out of vanilla mode (found on the 2026-11-07 save-offer smoke).
                var back = new MenuFlyoutItem { Text = Loc.Get("Main_BringModsBack") };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(back, "LaunchMenuBringModsBack"); // not-prose: automation id
                back.Click += OnBringModsBack;
                menu.Items.Add(back);
            }
        }
        // Desktop icons start the game in a mode from outside 626. Only for a game with a mod lane and a registry-shaped id,
        // so the menu never offers an icon that cannot be made.
        if (!ViewModel.HasNoModLane && ViewModel.DesktopIconSource() is not null)
        {
            var icons = new MenuFlyoutItem { Text = Loc.Get("Main_MakeDesktopIcons") };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(icons, "LaunchMenuMakeDesktopIcons"); // not-prose: automation id
            icons.Click += OnMakeDesktopIcons;
            menu.Items.Add(icons);
        }
        // Only a separator when there's something above it to separate from — a no-mod-lane game
        // that omitted the vanilla/modded item above starts the menu with its per-target list instead.
        if (menu.Items.Count > 0 && ViewModel.LaunchTargets.Count > 0)
            menu.Items.Add(new MenuFlyoutSeparator());

        // In vanilla mode only the ways in vanilla Play would use: no mod launcher, nothing that skips anti-cheat.
        foreach (var target in ModManager.Core.LaunchTargetPicker.MenuTargets(ViewModel.LaunchTargets, ViewModel.CurrentLaunchMode))
        {
            // The per-target list is the MECHANISM picker (Steam / Seamless / ME2) — vanilla vs modded
            // is the top item — so label by how-to-launch, never the target's legacy mode-named label.
            var item = new MenuFlyoutItem { Text = ViewModel.LaunchTargetMenuLabel(target), Tag = target };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(item, LaunchMenuTargetId(target));
            item.Click += OnLaunchTargetClick;
            menu.Items.Add(item);
        }
        if (ViewModel.LaunchTargets.Count == 0 && menu.Items.Count == 0)
            menu.Items.Add(new MenuFlyoutItem { Text = Loc.Get("Main_NoLaunchOptions"), IsEnabled = false });
    }

    private async void OnMakeDesktopIcons(object sender, RoutedEventArgs e)
    {
        if (ViewModel.DesktopIconSource() is not { } source) return;
        var dialog = new DesktopIconsDialog(source.Ctx, source.HasVanillaTarget) { XamlRoot = await ShownRootAsync() };
        // Another dialog may be open on this window: only one can show, so the reason goes to the status line.
        try { await dialog.ShowAsync(); }
        catch (Exception ex)
        {
            Services.AppDiagnostics.Log("desktop-icons", ex); // not-prose: log category
            ViewModel.ShowFixedStatus(Loc.Format("DesktopIcons_Failed", ModManager.Core.ErrorRemedy.Describe(ex))); // fixed: the reason is a sentence ErrorRemedy composed
            return;
        }
        if (dialog.Error is { } error)
        {
            ViewModel.ShowFixedStatus(dialog.Made > 0 ? Loc.Format("DesktopIcons_PartlyMade", error) : Loc.Format("DesktopIcons_Failed", error)); // fixed: the reason is a sentence ErrorRemedy composed
        }
        else if (dialog.Made > 0)
        {
            var made = dialog.Made;
            ViewModel.SetStatus(() => Loc.Plural("DesktopIcons_Made", made));
        }
    }

    private async void OnPlayVanilla(object sender, RoutedEventArgs e)
    {
        await ViewModel.StepAsideAndLaunchAsync();
    }

    // A stable key per launch target, never the label: "steam" for a Steam target, else the executable's (or script's)
    // file name without extension, e.g. LaunchMenuTarget.ersc_launcher.
    private static string LaunchMenuTargetId(ModManager.Core.LaunchTarget t)
        => "LaunchMenuTarget." + (string.Equals(t.Kind, "steam", StringComparison.OrdinalIgnoreCase) // not-prose: automation id and target kind
            ? "steam" // not-prose: automation id key
            : System.IO.Path.GetFileNameWithoutExtension(t.Target.Replace('/', '\\').Split('\\').Last()));

    private async void OnBringModsBack(object sender, RoutedEventArgs e)
    {
        await ViewModel.BringModsBackAsync();
    }

    private async void OnPlayModded(object sender, RoutedEventArgs e)
    {
        await ViewModel.RestoreAndLaunchAsync();
    }

    private async void OnLaunchTargetClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuFlyoutItem { Tag: ModManager.Core.LaunchTarget target }) return;

        // Enforcement: a vanilla/steam launch while a required launcher is in force confirms first —
        // steer to the launcher, but keep vanilla reachable behind one explicit choice.
        if (ViewModel.NeedsVanillaConfirm(target))
        {
            var launcher = ViewModel.RequiredLauncherTarget();
            var dialog = new ContentDialog
            {
                Title = Loc.Get("Main_VanillaWontLoadTitle"),
                Content = Loc.Get("Main_VanillaWontLoadBody"),
                PrimaryButtonText = launcher is not null ? Loc.Format("Main_UseLauncherNamed", launcher.Label) : Loc.Get("Main_UseLauncher"),
                SecondaryButtonText = Loc.Get("Main_LaunchVanillaAnyway"),
                CloseButtonText = Loc.Get("Main_Cancel"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = Content.XamlRoot,
            };
            ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
            switch (await dialog.ShowAsync())
            {
                case ContentDialogResult.Primary:
                    if (launcher is not null) await ViewModel.LaunchTargetExplicit(launcher);
                    else ViewModel.NotifyLauncherMissing();
                    break;
                case ContentDialogResult.Secondary:
                    await ViewModel.LaunchTargetExplicit(target);
                    break;
                // None (Cancel): do nothing.
            }
            return;
        }

        // A vanilla/steam launch with enabled direct-inject DLLs (dinput8 / Seamless / ReShade) crashes
        // at startup — those DLLs load into any process started from the game folder. Warn first, keep
        // the escape hatch. (RequiredLauncher games are handled by NeedsVanillaConfirm above.)
        if (ViewModel.NeedsDirectInjectStepAside(target))
        {
            var dialog = new ContentDialog
            {
                Title = Loc.Get("Main_DllCrashTitle"),
                Content = Loc.Get("Main_DllCrashBody"),
                PrimaryButtonText = Loc.Get("Main_LaunchAnyway"),
                CloseButtonText = Loc.Get("Main_Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = Content.XamlRoot,
            };
            ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
                await ViewModel.LaunchTargetExplicit(target);
            return;
        }

        await ViewModel.LaunchTargetExplicit(target);
    }

    // Set or clear a mod's MP-compat override from the badge flyout. Tag carries the choice.
    private void OnSetMpCompat(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuFlyoutItem { Tag: string tag } item || item.DataContext is not ModRowViewModel row) return;
        ModManager.Core.MpRisk? value = tag switch
        {
            "Safe" => ModManager.Core.MpRisk.Safe, // not-prose: tag id
            "Risky" => ModManager.Core.MpRisk.Risky, // not-prose: tag id
            "SpOnly" => ModManager.Core.MpRisk.SpOnly, // not-prose: tag id
            _ => null, // Auto / clear
        };
        ViewModel.SetMpOverride(row, value);
    }

    // Heart click: endorse ⇄ abstain this row's Nexus mod. The VM owns the write, the refusal mapping,
    // the rate-limit handling, and the in-place heart flip — this handler just routes the row through.
    private async void OnEndorse(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not ModRowViewModel row) return;
        await ViewModel.ToggleEndorseAsync(row);
    }

    // Right-click → "Match to a mod…": opens the URL paste dialog, then hands the URL to the VM.
    private async void OnManualMatch(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not ModRowViewModel row) return;
        var dialog = new ManualMatchDialog(row.DisplayName) { XamlRoot = Content.XamlRoot };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        await ViewModel.ManualMatchAsync(row, dialog.Url);
    }

    private async void OnSaves(object sender, RoutedEventArgs e)
    {
        var svc = App.AppHost.Services.GetRequiredService<Services.LauncherService>();
        var ctx = svc.ActiveContext();
        if (ctx is null) return;

        // Find the save folder (Ludusavi by Steam id, then heuristics) if it's unset or stale. A stored
        // guess one level above the curated folder is already corrected in the context
        // (SaveLocator.EffectiveSaveDir), so it is not re-detected here.
        if (string.IsNullOrEmpty(ctx.SaveDir) || !System.IO.Directory.Exists(ctx.SaveDir))
        {
            var ludu = App.AppHost.Services.GetRequiredService<Services.LudusaviService>();
            var steam = App.AppHost.Services.GetRequiredService<Services.SteamService>();
            var dir = await Services.SaveLocator.DetectAsync(ludu, ctx.Game, steam.CurrentUserId64());
            if (dir is not null) { svc.SetSaveDir(ctx.Game.Id, dir); ctx = svc.ActiveContext()!; }
        }

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        // The mods this save was made with, taken from the UNFILTERED rows - a bundle must carry
        // what the save actually used, not what the search box happens to be showing.
        var mods = ViewModel.AllModRowsPublic
            .Select(r => new ModManager.Core.Transport.BundleMod(
                r.Mod.Name, r.Mod.Version, r.NexusModId, r.Mod.Enabled))
            .ToList();

        var dialog = new SavesDialog(ctx, svc, hwnd, mods) { XamlRoot = Content.XamlRoot };
        await dialog.ShowAsync();
    }

    // ---------- inline load-order mode ----------

    private async void OnUnlockLoadOrder(object sender, RoutedEventArgs e) => await ViewModel.EnterLoadOrderAsync();
    private async void OnApplyOrder(object sender, RoutedEventArgs e) => await ViewModel.ApplyLoadOrderAsync();
    private async void OnCancelOrder(object sender, RoutedEventArgs e) => await ViewModel.CancelLoadOrderAsync();

    private void OnReorderCompleted(ListViewBase sender, DragItemsCompletedEventArgs args) => ViewModel.Renumber();

    // Type-to-jump acts on the person's commit, never on NumberBox.ValueChanged. That event also fires for every
    // binding write, and while the ListView recycles containers those writes carry another row's number, so
    // acting on it moved rows back and forth forever (and moving inside it crashed coreclr). One commit per
    // focus, for the row the box held when it got focus. The row rides on the box itself: the next box's focus
    // can land before the last one's leave.
    private void OnJumpFocus(object sender, RoutedEventArgs e)
    {
        if (sender is NumberBox box) box.Tag = box.DataContext as ModRowViewModel;
    }

    private void OnJumpKey(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        // Enter is the person, so it acts on the row in the box now. The box keeps focus and moves with its row,
        // so it is re-armed for the next number. NumberBox.Text has not taken the typed number yet when Enter
        // arrives; the inner TextBox has it.
        if (e.Key != Windows.System.VirtualKey.Enter || sender is not NumberBox box || box.DataContext is not ModRowViewModel row) return;
        box.Tag = row;
        Jump(row, (e.OriginalSource as TextBox)?.Text ?? box.Text);
    }

    private void OnJumpLostFocus(object sender, RoutedEventArgs e)
    {
        // Leaving the box commits too, but only for the row it held on focus: a recycled box answers for nobody.
        if (sender is not NumberBox box || box.Tag is not ModRowViewModel row || !ReferenceEquals(box.DataContext, row)) return;
        box.Tag = null;
        Jump(row, box.Text);
    }

    private void Jump(ModRowViewModel row, string? typed)
    {
        if (!int.TryParse(typed?.Trim(), out var target) || target == row.OrderPosition) return;
        // After the key or focus event returns: the move re-parents the box.
        DispatcherQueue.TryEnqueue(() => ViewModel.MoveTo(row, target));
    }

    private async void OnProfiles(object sender, RoutedEventArgs e)
    {
        var ctx = App.AppHost.Services.GetRequiredService<Services.LauncherService>().ActiveContext();
        if (ctx is null) return;
        var dialog = new ProfilesDialog(ctx, ViewModel) { XamlRoot = Content.XamlRoot };
        await dialog.ShowAsync();
        if (dialog.Changed) await ViewModel.RefreshAsync(); // a profile was applied
    }

    private async void OnShowChipGlossary(object sender, RoutedEventArgs e)
    {
        var content = new StackPanel { Spacing = 8 };
        void Add(string chip, string explain)
        {
            // A Grid, not a horizontal StackPanel: a StackPanel gives the sentence endless width, so it never wrapped
            // and ran past the dialog's edge in every language (L7).
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var pill = new Border
            {
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(6, 2, 6, 2),
                Background = (Brush)Application.Current.Resources["ThemePanel"], // not-prose: resource key
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = chip,
                    FontFamily = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI"), // not-prose: font family, as MonoFontFamily
                    FontSize = (double)Application.Current.Resources["MetaFontSize"], // not-prose: resource key
                    MinWidth = 56,
                    TextAlignment = TextAlignment.Center,
                },
            };
            row.Children.Add(pill);
            var sentence = new TextBlock
            {
                Text = explain,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(sentence, 1);
            row.Children.Add(sentence);
            content.Children.Add(row);
        }
        Add(Loc.Get("Main_ChipBoth"), Loc.Get("Main_ChipBothExplain"));
        Add(Loc.Get("Main_ChipSp"), Loc.Get("Main_ChipSpExplain"));
        Add(Loc.Get("Main_ChipMp"), Loc.Get("Main_ChipMpExplain"));
        Add(Loc.Get("Main_ChipMpSafe"), Loc.Get("Main_ChipMpSafeExplain"));
        Add(Loc.Get("Main_ChipMpRisky"), Loc.Get("Main_ChipMpRiskyExplain"));
        Add(Loc.Get("Main_ChipMpUnknown"), Loc.Get("Main_ChipMpUnknownExplain"));
        Add(Loc.Get("Main_ChipLevel"), Loc.Get("Main_ChipLevelExplain"));
        Add(Loc.Get("Main_ChipVariant"), Loc.Get("Main_ChipVariantExplain"));
        Add(Loc.Get("Main_ChipPlugin"), Loc.Get("Main_ChipPluginExplain"));
        Add(Loc.Get("Main_ChipShaders"), Loc.Get("Main_ChipShadersExplain"));
        Add(Loc.Get("Main_ChipLoader"), Loc.Get("Main_ChipLoaderExplain"));
        Add(Loc.Get("Main_ChipReadme"), Loc.Get("Main_ChipReadmeExplain"));
        Add(Loc.Get("Main_ChipConfig"), Loc.Get("Main_ChipConfigExplain"));
        Add(Loc.Get("Main_ChipUninstall"), Loc.Get("Main_ChipUninstallExplain"));

        var dialog = new ContentDialog
        {
            Title = Loc.Get("Main_ChipGlossaryTitle"),
            CloseButtonText = Loc.Get("Main_GotIt"),
            DefaultButton = ContentDialogButton.Close,
            Content = new ScrollViewer { Content = content, MaxHeight = 420 },
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
        await dialog.ShowAsync();
    }

    private async void OnNewTheme(object sender, RoutedEventArgs e)
    {
        var themes = App.AppHost.Services.GetRequiredService<Services.ThemeService>();
        var dialog = new NewThemeDialog(themes) { XamlRoot = Content.XamlRoot };
        // Imported alone drives the apply: a readability-warned import cancels the Primary close
        // to show its note (args.Cancel), so the result is None when the user then closes — the
        // theme is real and installed either way (vibe-glow F-046 review fix).
        await dialog.ShowAsync();
        if (dialog.Imported is not null) ViewModel.OnThemeImported(dialog.Imported);
    }

    // Build the THEME dropdown menu fresh each time it opens. Lists every installed theme with a
    // checkmark on the active one, then a "+ New theme…" item at the bottom that opens the AI
    // generator. Theme-related actions live in one place this way.
    private void OnThemeMenuOpening(object sender, object e)
    {
        if (sender is not MenuFlyout menu) return;
        menu.Items.Clear();
        foreach (var theme in ViewModel.ThemeOptions)
        {
            var item = new MenuFlyoutItem { Text = theme.Name, Tag = theme };
            if (theme.Id == ViewModel.SelectedTheme?.Id)
                item.Icon = new FontIcon { Glyph = "" }; // checkmark
            item.Click += OnPickTheme;
            menu.Items.Add(item);
        }
        menu.Items.Add(new MenuFlyoutSeparator());
        var newItem = new MenuFlyoutItem
        {
            Text = Loc.Get("Main_NewTheme"),
            Icon = new FontIcon { Glyph = "" }, // paint brush (matches the old menu item)
        };
        newItem.Click += OnNewTheme;
        menu.Items.Add(newItem);
    }

    private void OnPickTheme(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem item && item.Tag is ModManager.Core.Theme t)
            ViewModel.SelectedTheme = t;
    }

    // The standalone Nexus connect/disconnect dialog moved into SettingsDialog as a section so all
    // user-identity stuff (avatar, theme, Nexus account, window transparency) lives in one place.
    // The toolbar Nexus status pill now calls OnSettings directly — the dot still signals state.

    // Open the active game's root folder in Explorer. Quiet glyph in the bottom status bar — Este
    // asked for "doesn't need to look like a button, could just say go to game folder." Errors are
    // swallowed: a missing path / shell failure isn't worth a toast.
    private void OnOpenGameFolder(object sender, RoutedEventArgs e)
    {
        var path = ViewModel.GameRootText;
        if (string.IsNullOrEmpty(path)) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
        catch { /* path gone / shell unavailable — silent */ }
    }

    // WinUI 3 allows ONE ContentDialog per XamlRoot, and a second ShowAsync throws from an async void
    // handler -- which lands in Task.ThrowAsync and takes the whole app down, not a caught error. The
    // modal overlay stops a user reaching this button twice, but nothing stops automation, and three
    // separate smoke runs killed the app this way before the guard existed.
    private bool _settingsOpen;

    private async void OnSettings(object sender, RoutedEventArgs e)
    {
        if (_settingsOpen) return;
        _settingsOpen = true;
        try { await ShowSettingsAsync(); }
        finally { _settingsOpen = false; }
    }

    // focusLanguage opens Settings at the Language row: after a switch, and on the reopens a refused or failed switch makes (L8a).
    private async Task ShowSettingsAsync(bool focusLanguage = false)
    {
        var avatars     = App.AppHost.Services.GetRequiredService<Services.AvatarService>();
        var themes      = App.AppHost.Services.GetRequiredService<Services.ThemeService>();
        var appSettings = App.AppHost.Services.GetRequiredService<Services.AppSettingsService>();
        var hwnd        = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var dialog      = new SettingsDialog(hwnd, avatars, themes, appSettings, ViewModel, focusLanguage) { XamlRoot = Content.XamlRoot };
        await dialog.ShowAsync();
        if (dialog.Changed)
        {
            // Refresh themes list (may have a new derived theme) + the title-bar icon binding.
            ViewModel.RefreshThemes();
            ViewModel.NotifyAppIconChanged();
            // Re-apply the window/taskbar icon: prefer the user's, fall back to the bundled.
            ApplyIcon();
        }
        // A restore rewrote files under the active game; the list on screen is now stale.
        if (dialog.RestoreHappened) await ViewModel.RefreshAsync();

        // L8a: a language pick. Settings has hidden, so no dialog is open on this window. Posted, never awaited: the
        // switch runs to its end on the UI thread with no await, so the culture it applies stays applied. The return
        // makes it the last thing this window does here: after the switch its view model is disposed.
        if (dialog.LanguageChangeRequested)
        {
            var requested = dialog.RequestedLanguage;
            var previous = dialog.LanguageBefore;
            // Settings has hidden, so its one-dialog guard is done. Cleared here, not only in the caller's finally, which
            // may run after the posted switch: a Busy or WriteOnly reopen must not find it still set (review M3).
            _settingsOpen = false;
            if (!DispatcherQueue.TryEnqueue(() => Services.LanguageSwitch.Run(this, requested, previous)))
            {
                Services.AppDiagnostics.Log("language", "the switch could not be posted"); // not-prose: developer diagnostics
                appSettings.SetLanguage(previous);
            }
            return;
        }

        // ── Post-close hand-offs ─────────────────────────────────────────────────────────────────
        // WinUI 3 forbids nesting a second ContentDialog while the first is still open. For any
        // action that needs its own dialog (Reset, Restore, Delete), SettingsDialog sets a flag
        // and calls Hide() — ShowAsync() returns here with SettingsDialog fully closed, so we can
        // open the follow-up without conflict. At most one flag fires per Settings session.

        // Nexus OAuth connect: runs here (Settings closed) so the browser round-trip and the first-install
        // consent dialog never nest under the Settings ContentDialog.
        if (dialog.ConnectNexusRequested)
            await ViewModel.ConnectNexusAsync();

        var rp = App.AppHost.Services.GetRequiredService<Services.RestorePointService>();

        // The tool-configure hand-off used to live here, fed by the Settings tools inventory. Wave 9
        // moved that inventory out - ToolsPanel already had a Configure flyout on every tool chip - and
        // this branch survived as a condition that could never be true: read on every Settings close,
        // set by nothing. Dead code that still compiles is the quietest kind.
        if (dialog.OpenSafeClearRequested)
        {
            var sc = new SafeClearDialog(hwnd, rp, rp.NexusConnected) { XamlRoot = Content.XamlRoot };
            await sc.ShowAsync();
            // sc.Cleared is true on success. The UI refreshes via LauncherService.RegistryChanged → RefreshAsync.
        }
        else if (dialog.RestoreRequestedTimestamp is { } rts)
        {
            // A snapshot of one game (Patch Day, or the one saved before a restore) is an overlay on the live
            // game, not a reset of the launcher: say so, and refresh the rows by hand afterwards.
            var restoreKind = rp.ListRestorePoints().FirstOrDefault(p => p.Timestamp == rts)?.Kind;
            var confirm = new ContentDialog
            {
                Title = Loc.Get("Main_RestoreSetupTitle"),
                Content = restoreKind is null
                    ? Loc.Get("Main_RestoreSetupReset")
                    : Loc.Get("Main_RestoreSetupOverlay"),
                PrimaryButtonText = Loc.Get("Main_Restore"),
                CloseButtonText = Loc.Get("Main_Cancel"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = Content.XamlRoot,
            };
            ModManager.App.Services.DialogTheming.Apply(confirm); // vibe-glow wave 1: popup-scope theme brushes
            if (await confirm.ShowAsync() == ContentDialogResult.Primary)
            {
                var r = await rp.RestoreAsync(rts);
                // A Kind restore is no reset and leaves games.json alone (Core never calls Reload for it), so
                // nothing raises RegistryChanged and the rows would go on showing the old state. Refresh the
                // active game's rows here, once. Also after a failure: an overlay that stopped partway has
                // already changed files, and the rows should say so.
                if (restoreKind is not null) await ViewModel.RefreshAsync();
                if (!r.Ok) await ShowRestoreFailedAsync(r);
                else await ShowRestoreNotesAsync(r);
                // A Safe Clear point refreshes via LauncherService.RegistryChanged → RefreshAsync.
            }
        }
        else if (dialog.DeleteRequestedTimestamp is { } dts)
        {
            var confirm = new ContentDialog
            {
                Title = Loc.Get("Main_DeleteRestorePointTitle"),
                Content = Loc.Get("Main_DeleteRestorePointBody"),
                PrimaryButtonText = Loc.Get("Main_Delete"),
                CloseButtonText = Loc.Get("Main_Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = Content.XamlRoot,
            };
            ModManager.App.Services.DialogTheming.Apply(confirm); // vibe-glow wave 1: popup-scope theme brushes
            if (await confirm.ShowAsync() == ContentDialogResult.Primary)
            {
                rp.DeleteRestorePoint(dts);
                // List refreshes next time Settings opens — RefreshRestorePoints() runs in the SettingsDialog constructor.
            }
        }
    }

    private void OnFindMods(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuFlyoutItem item || item.Tag is not string key) return;
        var name = ViewModel.ActiveGame?.Name;
        if (string.IsNullOrEmpty(name)) return;
        var url = Services.ModSites.SearchUrl(key, name);
        if (url is not null && ModManager.Core.SafeUrl.IsHttpUrl(url))
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
    }

    // Browse Nexus in-app. The menu item stays bound to ViewModel.CatalogVisibility (true for BOTH the
    // rich and the simple path) rather than CatalogBrowseVisibility, and the SURFACE is chosen here: a
    // 0.12.x plugin only implements IModCatalog, so binding the item to the richer gate would make the
    // menu entry vanish for those users instead of degrading. Rich plugin -> the full-size storefront;
    // anything older -> the original simple-list dialog, unchanged.
    private async void OnBrowseNexusInApp(object sender, RoutedEventArgs e)
    {
        // Wave 8: this button stays on screen when in-app browsing is unavailable, because both
        // reasons it can be - signed out, plugin missing - are one Settings page away and the app used
        // to say nothing about either. A visible control that does nothing when pressed would be a
        // worse lie than the vanishing one, so the press opens the remedy.
        if (!ViewModel.BrowseCanAct)
        {
            await ShowBrowseRemedyAsync();
            return;
        }

        if (ViewModel.CatalogBrowseAvailable)
        {
            ShowCatalog();
            return;
        }

        var dlg = new NexusCatalogDialog(ViewModel, ViewModel.ActiveGame?.Name)
        {
            XamlRoot = Content.XamlRoot,
        };
        await dlg.ShowAsync();
    }

    // Show the storefront overlay. Built fresh per open so filters, paging and the loaded page never
    // carry over from a previous game or session; Back empties the host again, releasing the thumbnails.
    private void ShowCatalog()
    {
        var view = new NexusCatalogView(ViewModel, ViewModel.ActiveGame?.Name);
        view.BackRequested += (_, _) => HideCatalog();
        CatalogHost.Children.Clear();
        CatalogHost.Children.Add(view);
        CatalogHost.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
    }

    private void HideCatalog()
    {
        CatalogHost.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        CatalogHost.Children.Clear();
    }

    private async void OnRedetect(object sender, RoutedEventArgs e) => await ViewModel.RedetectActiveAsync();

    // Backfill metadata for installed mods by md5-matching the user's downloaded Nexus archives.
    private async void OnNexusBackfill(object sender, RoutedEventArgs e)
    {
        // Explain before costing the user a picker round-trip. Mirrors BackfillNexusAsync's own
        // precondition chain so the pre-check and the operation can never disagree.
        if (!ViewModel.CanBackfillFromDownloads()) return;

        var picker = new FolderPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add("*");
        var folder = await picker.PickSingleFolderAsync();
        if (folder is null) return;
        // Enumeration lives in the VM so this entry and the unified run's downloads pass share one
        // definition of "an archive in a downloads folder".
        await ViewModel.BackfillNexusAsync(MainViewModel.EnumerateDownloadArchives(folder.Path));
    }

    // One prompt before anything runs — the downloads folder is the only pass that needs input,
    // and asking mid-run would interrupt a sweep the user is watching.
    private async void OnIdentifyMyMods(object sender, RoutedEventArgs e)
    {
        // Refuse BEFORE the prompt. The view model guards the slot too, but only once this handler
        // hands control back to it — which is after the user has chosen a folder. Asking someone a
        // question and then telling them it was never going to run is worse than not asking.
        if (ViewModel.RefuseIfLongOpRunning()) return;

        // No mod lane: this whole feature is "find what's already installed so you can toggle it",
        // and a no-lane game can't toggle anything. Refuse before the prompt too, for the same reason
        // as the RefuseIfLongOpRunning check above — never ask a question this can't act on (F2).
        if (ViewModel.HasNoModLane) { ViewModel.SetStatus(() => ModManager.Core.ModListEmptyState.NoModLane); return; }

        var ask = new ContentDialog
        {
            Title = Loc.Get("Main_DownloadsFolderTitle"),
            Content = Loc.Get("Main_DownloadsFolderBody"),
            PrimaryButtonText = Loc.Get("Main_ChooseFolder"),
            CloseButtonText = Loc.Get("Main_Skip"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(ask);

        string? folder = null;
        if (await ask.ShowAsync() == ContentDialogResult.Primary)
        {
            var picker = new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            folder = (await picker.PickSingleFolderAsync())?.Path;
        }

        await ViewModel.IdentifyMyModsAsync(folder);
    }

    // The Stop button beside the busy ring. Cancellation is the VM's to own — the window only
    // forwards the click.
    private void OnCancelLongOperation(object sender, RoutedEventArgs e) => ViewModel.CancelLongOperation();

    private async void OnEnrichMetadata(object sender, RoutedEventArgs e) => await ViewModel.EnrichMetadataAsync();

    // Flag: Seamless Co-op's files are present but its launcher is missing — co-op needs it.
    private async void OnCoopHint(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            Title = Loc.Get("Main_CoopLauncherMissingTitle"),
            Content = new TextBlock
            {
                Text = Loc.Get("Main_CoopLauncherMissingWhat") + "\n\n" + Loc.Get("Main_CoopLauncherMissingFix"),
                TextWrapping = TextWrapping.Wrap,
            },
            CloseButtonText = Loc.Get("Main_GotIt"),
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
        await dialog.ShowAsync();
    }

    // The Launch Options manager: internal options the app runs ("Play this"); external options the
    // user pastes into Steam (the exact string + Copy + plain-English steps).
    private async void OnLaunchOptions(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel { Spacing = 12 };
        var dialog = new ContentDialog
        {
            Title = Loc.Get("Main_LaunchOptionsTitle"),
            Content = new ScrollViewer { Content = panel, MaxHeight = 460 },
            CloseButtonText = Loc.Get("Main_Close"),
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes

        var panelBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ThemePanel"]; // not-prose: resource key

        void Build()
        {
            panel.Children.Clear();
            var options = ViewModel.ActiveLaunchOptions;
            if (options.Count == 0)
                panel.Children.Add(new TextBlock { Text = Loc.Get("Main_NoResearchedOptions"), TextWrapping = TextWrapping.Wrap });

            foreach (var opt in options)
            {
                var card = new StackPanel { Spacing = 6 };
                card.Children.Add(new TextBlock { Text = opt.Title, FontSize = (double)Application.Current.Resources["RowTitleFontSize"], FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }); // not-prose: resource key
                card.Children.Add(new TextBlock { Text = opt.Detail, TextWrapping = TextWrapping.Wrap, Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Microsoft.UI.Xaml.Application.Current.Resources["ThemeInkSoft"] }); // not-prose: resource key

                switch (opt.Kind)
                {
#if FULL
                    // FULL only — the EAC-disable toggle is stripped from the Store SKU (LaunchOptions.For
                    // also filters the option out for Store, so this case never fires there).
                    case ModManager.Core.LaunchOptionKind.AntiCheatToggle:
                        AddAntiCheatToggle(card, opt, Build);
                        break;
#endif

                    case ModManager.Core.LaunchOptionKind.Internal:
                        var run = new Button { Content = Loc.Get("Main_PlayThis"), Margin = new Thickness(0, 2, 0, 0) };
                        run.Click += async (_, _) => { dialog.Hide(); await ViewModel.RunInternalOption(opt); };
                        card.Children.Add(run);
                        break;

                    default: // External
                        card.Children.Add(new TextBlock
                        {
                            Text = Loc.Get("Main_SteamOptionsHow"),
                            TextWrapping = TextWrapping.Wrap, Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Microsoft.UI.Xaml.Application.Current.Resources["ThemeInkSoft"], // not-prose: resource key
                        });
                        card.Children.Add(new TextBox { Text = opt.SteamOptions ?? "", IsReadOnly = true, IsSpellCheckEnabled = false });
                        var copy = new Button { Content = Loc.Get("Main_Copy") };
                        copy.Click += (_, _) => { var dp = new DataPackage(); dp.SetText(opt.SteamOptions ?? ""); Clipboard.SetContent(dp); };
                        card.Children.Add(copy);
                        break;
                }

                panel.Children.Add(new Border { Padding = new Thickness(12), CornerRadius = new CornerRadius(0), Background = panelBrush, Child = card });
            }
        }

        Build();
        await dialog.ShowAsync();
    }

#if FULL
    // Anti-cheat toggle card: shows current state and a button to flip it (reversible swap), then
    // rebuilds the dialog in place so the new state shows. Off = press Play for modded + offline.
    // FULL only — stripped from the sealed Store SKU (the option is filtered out + AntiCheat is absent).
    private void AddAntiCheatToggle(StackPanel card, ModManager.Core.LaunchOption opt, Action rebuild)
    {
        var state = ViewModel.AntiCheatStateOf(opt);
        if (state == ModManager.Core.AntiCheatState.Unsupported)
        {
            card.Children.Add(new TextBlock { Text = Loc.Get("Main_AntiCheatFilesMissing"), Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Microsoft.UI.Xaml.Application.Current.Resources["ThemeInkSoft"], TextWrapping = TextWrapping.Wrap }); // not-prose: resource key
            return;
        }

        var on = state == ModManager.Core.AntiCheatState.On;
        // Frame as ONLINE vs OFFLINE mode, not "anti-cheat on/off + a hidden trade." The toggle is
        // the consequence; the user picks the mode they want. Old copy implied "off = play modded"
        // and quietly buried the offline-mode side effect.
        card.Children.Add(new TextBlock
        {
            Text = on
                ? Loc.Get("Main_AntiCheatOnline")
                : Loc.Get("Main_AntiCheatOffline"),
            Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Microsoft.UI.Xaml.Application.Current.Resources["ThemeInkSoft"], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), // not-prose: resource key
        });
        var toggle = new Button
        {
            Content = on
                ? Loc.Get("Main_SwitchToOffline")
                : Loc.Get("Main_SwitchToOnline"),
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ThemeBg"], // not-prose: resource key
            Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ThemeAccent"], // not-prose: resource key
        };
        toggle.Click += (_, _) => { ViewModel.SetAntiCheat(opt, turnOn: !on); rebuild(); };
        card.Children.Add(toggle);
    }
#endif

    private async void OnRemoveGame(object sender, RoutedEventArgs e)
    {
        var name = ViewModel.ActiveGame?.Name;
        var dialog = new ContentDialog
        {
            Title = Loc.Get("Main_RemoveGameTitle"),
            Content = name is null ? Loc.Get("Main_RemoveGameBodyThisGame") : Loc.Format("Main_RemoveGameBody", name),
            PrimaryButtonText = Loc.Get("Main_Remove"),
            CloseButtonText = Loc.Get("Main_Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await ViewModel.RemoveActiveGameAsync();
    }

    // Session dismissal used to be two bool flags here plus a PropertyChanged listener writing
    // Visibility straight onto named panels — necessary because the x:Bind was OneWay to the VM and
    // any recompute would overwrite a raw write. The strip made that unnecessary: a dismissal is a
    // set of chip ids in the view-model, so it survives a rebuild by construction and is cleared when
    // the active game changes.

    // "Take them over" / "Take over again" — take over every Vortex-owned + re-deployed location
    // for the active game, then rescan (the VM flips the banners off when nothing's owned anymore).
    private async void OnTakeOverGame(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not null) await ViewModel.TakeOverGameAsync();
    }

    // One chip id, one thing it opens. Every target here already existed — this wave moved where
    // the user presses, not what happens when they do.
    private void OnStateChipAction(string chipId)
    {
        var e = new RoutedEventArgs();
        switch (chipId)
        {
            case "launch-options": OnLaunchOptions(this, e); break; // not-prose: chip id
            case "coop-launcher": OnCoopHint(this, e); break; // not-prose: chip id
            case "setup-drift": OnCheckSetup(this, e); break; // not-prose: chip id
            case "vortex-managed": // not-prose: chip id
            case "vortex-redeployed": OnTakeOverGame(this, e); break; // not-prose: chip id
            // An ACTION, not a dismissal: it re-records the build baseline the warning compares to.
            case "steam-updated": ViewModel.DismissBuildWarningCommand.Execute(null); break; // not-prose: chip id
            // The same kind of action: it records the executable the loaders were checked against.
            case "stale-loader": ViewModel.MarkLoadersCheckedCommand.Execute(null); break; // not-prose: chip id
            // Sets the mods whose logs failed after the update aside; the reversible toggle, on the user's click only.
            case "broke-on-update": ViewModel.SetAsideBrokenModsCommand.Execute(null); break; // not-prose: chip id
            // Back to the last setup where every loader ran; the loadout path's reversible toggles, on the user's click only.
            case "last-good": ViewModel.GoBackToKnownGoodCommand.Execute(null); break; // not-prose: chip id
            // Swaps the game's kept original back in over a file edited in place; the edited copy is held, not deleted.
            case "edited-game-file": ViewModel.PutGameOriginalBackCommand.Execute(null); break; // not-prose: chip id
            case "missing-game-file": ViewModel.PutMissingGameFileBackCommand.Execute(null); break; // not-prose: chip id
            // Turns on the 626 row that holds the master this plugin needs; the reversible toggle, on the user's click only.
            case "missing-master": ViewModel.TurnOnMissingMasterCommand.Execute(null); break; // not-prose: chip id
            // Strips 626's own load-order prefixes back off; reversible, never overwrites.
            case "load-order-prefix": ViewModel.UndoLoadOrderPrefixesCommand.Execute(null); break; // not-prose: chip id
            case "framework-missing": _ = OfferMissingFrameworkAsync(); break; // not-prose: chip id
            case "backup-waiting": _ = PutHeldBackupBackAsync(); break; // not-prose: chip id
            // PATCH DAY routes on the chip's action KEYS inside the view-model, never the button text; the
            // second and third buttons bind straight to their commands.
            case "patch-day": _ = ViewModel.RunPatchDayPrimaryActionAsync(); break; // not-prose: chip id
        }
    }

    /// <summary>The put-back sentence for what this backup carries: one whole key per shape, so the noun and the verb agree.</summary>
    private static string PutBackAllText(HeldGame held)
        => PendingRestore.Shape(held) switch
        {
            HeldShape.Settings => Loc.Get("Main_PutBackAllSettings"),
            HeldShape.Mods => Loc.Plural("Main_PutBackAllMods", held.ModFileCount),
            HeldShape.Saves => Loc.Plural("Main_PutBackAllSaves", held.SaveFileCount),
            HeldShape.Both => Loc.Format("Main_PutBackAllBoth", PendingRestore.ModFilesPhrase(held), PendingRestore.SaveFilesPhrase(held)),
            _ => throw new ArgumentOutOfRangeException(nameof(held)),
        };

    /// <summary>The put-back sentence for what this backup carries: one whole key per shape, so the noun and the verb agree.</summary>
    private static string PutBackSavesHeldText(HeldGame held)
        => PendingRestore.Shape(held) switch
        {
            HeldShape.Settings => Loc.Get("Main_PutBackSavesHeldSettings"),
            HeldShape.Mods => Loc.Plural("Main_PutBackSavesHeldMods", held.ModFileCount),
            HeldShape.Saves => Loc.Plural("Main_PutBackSavesHeldSaves", held.SaveFileCount),
            HeldShape.Both => Loc.Format("Main_PutBackSavesHeldBoth", PendingRestore.ModFilesPhrase(held), PendingRestore.SaveFilesPhrase(held)),
            _ => throw new ArgumentOutOfRangeException(nameof(held)),
        };

    /// <summary>
    /// The BACKUP chip's action: put back what has been waiting for this game.
    ///
    /// <para>Held content is a one-game profile archive, so this is the ORDINARY restore reading the
    /// ordinary shape — there is no second path to keep in step. What it does not reuse is the
    /// destination: every folder is resolved from the registry NOW, which is the entire reason the
    /// content was held instead of a path being written down. The game may well have come back on a
    /// different drive.</para>
    /// </summary>
    private async Task PutHeldBackupBackAsync()
    {
        var svc = App.AppHost.Services.GetRequiredService<Services.HeldBackupsService>();
        var held = ViewModel.HeldForActiveGame;
        // The resolved CONTEXT, not the picker's option: this needs the registry entry's real folders,
        // which is the whole point of resolving them at the moment of the restore.
        var ctx = ViewModel.ActiveContextPublic;
        if (held is null || ctx is null) return;
        var game = ctx.Game;

        // A game whose saves are not the launcher's to write (EA cloud sync, SaveWritePolicy) gets its
        // mods and settings back and keeps its saves HELD. Saying so before the press, not after.
        var all = ModManager.Core.Transport.RestoreParts.Saves
                | ModManager.Core.Transport.RestoreParts.Mods
                | ModManager.Core.Transport.RestoreParts.Settings;
        var parts = ModManager.Core.SaveWritePolicy.Permitted(game, all);
        var savesStayHeld = parts != all;

        var d = new ContentDialog
        {
            Title = Loc.Format("Main_PutBackTitle", held.GameName),
            Content = savesStayHeld ? PutBackSavesHeldText(held) : PutBackAllText(held),
            PrimaryButtonText = Loc.Get("Main_PutItBack"),
            CloseButtonText = Loc.Get("Main_NotNow"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(d);
        if (await d.ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            var request = new ModManager.Core.Transport.RestoreRequest(
                game.Id,
                parts,
                SaveDir: string.IsNullOrEmpty(game.SaveDir) ? null : game.SaveDir,
                ModDir: ctx.Locations.Count > 0 ? ctx.Locations[0].Abs : null,
                DataDir: ctx.DataDir,
                SnapshotsDir: ctx.SavesDir)
            {
                ModDirsByLocation = ctx.Locations.ToDictionary(
                    l => l.Name, l => l.Abs, StringComparer.OrdinalIgnoreCase),
            };

            var probe = new Services.GameProcessProbe();
            var result = await Task.Run(() => ModManager.Core.Transport.ProfileRestore.Restore(
                held.Path, new[] { request }, _ => probe.AnyRunning(game)));

            // Only let go of the held copy once something actually landed. A refusal - the game was
            // running, say - must leave it exactly where it was, or the one press that failed is also
            // the press that threw the backup away.
            //
            // And never while its saves were left out: the held archive is the only copy of them, so
            // discarding it because the settings landed would delete the saves outright.
            if (result.TotalFiles > 0)
            {
                if (!savesStayHeld) svc.Discard(game.Id);
                await ViewModel.RefreshAsync();
            }

            // AFTER the refresh, not before. A reload writes its own line ("2 of 2 enabled"), so
            // setting this first meant the one press that puts a whole game back reported the mod
            // count instead - the confirmation replaced by a fact nobody asked for. Caught by the
            // smoke run, which read the status line the user would have read.
            ViewModel.ShowFixedStatus(savesStayHeld // fixed: the summary is a sentence the put-back composed
                ? Loc.Format("Main_PutBackSummarySavesHeld", result.Summary)
                : result.Summary);
        }
        catch (Exception ex) { ViewModel.SetStatus(() => ModManager.Core.ErrorRemedy.Describe(ex)); }
    }

    // The FRAMEWORK chip in the game-state strip. Wave 7 wired this straight to a download page and
    // said in its own PR that item 5 would fix it; this is that. It opens the SAME offer the row chip
    // opens, so two surfaces cannot drift into saying different things about one missing framework.
    private async Task OfferMissingFrameworkAsync()
    {
        var dep = ViewModel.StripMissingFrameworks.FirstOrDefault();
        if (dep is null) return;
        await ShowFrameworkOfferAsync(
            ModManager.Core.FrameworkOfferRules.For(dep.Name, dep.GetUrl, soft: false),
            dep.GetUrl);
    }

    // Onboarding (teach in place): the hint slot, the guide index and the empty-list guide link.
    private void OnHintDismissed(object? sender, string id) => ViewModel.DismissHint(id);

    private void OnHelpGuide(object sender, RoutedEventArgs e)
        => _ = Windows.System.Launcher.LaunchUriAsync(new Uri(ModManager.Core.GuideLinks.Index));

    private void OnModListEmptyGuide(object sender, RoutedEventArgs e)
        => _ = Windows.System.Launcher.LaunchUriAsync(new Uri(ModManager.Core.GuideLinks.For("your-first-mod.md"))); // not-prose: guide page name

    private async void OnCheckSetup(object sender, RoutedEventArgs e)
    {
        var game = ViewModel.ActiveContextPublic?.Game;
        if (game is null) return;

        // Refuse here, before the dialog, rather than after the user has filled one in — the save
        // re-checks and is the authority. Chiefly this catches re-opening during a data-dir move,
        // which has no Stop and leaves the window looking idle.
        if (ViewModel.RefuseIfBusy()) return;

        var repair = App.AppHost.Services.GetRequiredService<Services.RegistrationRepairService>();
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var dialog = new GameSetupDialog(hwnd, game, repair) { XamlRoot = Content.XamlRoot };
        await dialog.ShowAsync();

        if (dialog.Proposed is not { } proposed) return;

        // The move-or-pin decision, and the save, happen HERE rather than inside the dialog: WinUI 3
        // permits one ContentDialog per XamlRoot, so a confirm cannot open while the setup dialog is up.
        // FALSE, not true. This is the answer to "did the user ask for a move", and nobody asked when
        // no plan surfaced here. The save re-previews and can find a plan this dialog did not (the
        // folder came into existence in between, say) — defaulting to true would move gigabytes of the
        // user's only copy of their disabled mods without ever putting the question on screen. Pinning
        // moves nothing, so a wrong default in this direction costs a settings key, not files.
        var move = false;
        if (dialog.MoveDataDirRequested is { } plan)
        {
            var confirm = new ContentDialog
            {
                Title = Loc.Get("Main_MoveDataTitle"),
                Content = Loc.Plural("Main_MoveDataHead", plan.FileCount, plan.From) + "\n\n"
                          + Loc.Get("Main_MoveDataChoice") + "\n\n"
                          + Loc.Get("Main_MoveDataCancel"),
                PrimaryButtonText = Loc.Get("Main_MoveIt"),
                SecondaryButtonText = Loc.Get("Main_LeaveIt"),
                CloseButtonText = Loc.Get("Main_Cancel"),
                DefaultButton = ContentDialogButton.Secondary,
                XamlRoot = Content.XamlRoot,
            };
            Services.DialogTheming.Apply(confirm);
            var answer = await confirm.ShowAsync();
            if (answer == ContentDialogResult.None) return;      // Cancel: change nothing
            move = answer == ContentDialogResult.Primary;
        }

        await ViewModel.SaveRegistrationAsync(repair, game, proposed, move);
    }

    // If the row's folder is Vortex/MO2-owned (not yet taken over), offer to take it over first.
    // Returns true if the folder is now ours (taken over, or already ours / re-deployed), false if the
    // user declined — caller should abort the operation.
    private async Task<bool> EnsureNotVortexOwnedAsync(ModRowViewModel row)
    {
        var ctx = ViewModel.ActiveContextPublic;
        if (ctx is null) return true;
        var modFolder = row.ModFolderAbs;
        if (string.IsNullOrEmpty(modFolder)) return true;
        // The location that OWNS the mod is the mod folder's PARENT (mods live one level under the location).
        var locationAbs = System.IO.Path.GetDirectoryName(modFolder);
        if (string.IsNullOrEmpty(locationAbs)) return true;
        var res = ModManager.Core.ToolOwnership.Resolve(System.IO.Path.GetFullPath(locationAbs), ctx.TakenOver);
        if (res.State != ModManager.Core.OwnershipState.Owned) return true; // NotOwned or ReDeployed -> ours, proceed

        var dlg = new Vortex.VortexTakeoverDialog(row.DisplayName) { XamlRoot = Content.XamlRoot };
        if (await dlg.ShowAsync() != ContentDialogResult.Primary) return false;
        await ViewModel.TakeOverFolderAsync(locationAbs);
        return true;
    }

    // Gated uninstall: the destructive op is always behind an explicit confirm. Family rows
    // uninstall every variant in the family - the confirm names the count so the blast radius
    // is in front of the user before they click Uninstall.
    private async void OnUninstall(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not ModRowViewModel row) return;
        if (!await EnsureNotVortexOwnedAsync(row)) return;
        // What it will delete, held folders included (B4: disabled-trees/<Mod>). Este, 2026-10-02: say what
        // it's going to do and let them cancel or proceed. One directory walk before a modal, so inline.
        if (ViewModel.PreviewUninstall(row) is not { } preview) return;
        var (title, content) = row.HasVariantOptions
            ? (Loc.Get("Main_UninstallFamilyTitle"),
               Loc.Plural("Main_UninstallFamilyBody", row.VariantOptions.Count, row.DisplayName))
            : (Loc.Get("Main_UninstallModTitle"),
               Loc.Format("Main_UninstallModBody", row.DisplayName));
        if (preview.HeldSentence() is { } held) content += " " + held;
        var dialog = new ContentDialog
        {
            Title = title,
            Content = content,
            PrimaryButtonText = Loc.Get("Main_Uninstall"),
            CloseButtonText = Loc.Get("Main_Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        if (row.HasVariantOptions) await ViewModel.UninstallFamilyAsync(row);
        else                       await ViewModel.UninstallAsync(row);
    }

    // Readme viewer: captured-at-intake readme -> CurseForge description -> empty state. Rendered
    // to native controls only (no HTML/script), links gated through SafeUrl by the renderer.
    private async void OnShowReadme(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not ModRowViewModel row) return;
        var dialog = new ContentDialog
        {
            Title = row.DisplayName,
            Content = ReadmeRenderer.Build(row.GetReadmeMarkdown()),
            CloseButtonText = Loc.Get("Main_Close"),
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
        await dialog.ShowAsync();
    }

    // Config cockpit: per-mod panel for editing config files and viewing keybinds/commands.
    // Config VALUE edits are intentionally allowed even on tool-owned folders (user-data).
    // Owned folders show a warning; the edit is not blocked. Mod CONTENT invariant is untouched.
    private async void OnShowCockpit(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not ModRowViewModel row) return;
        if (!row.HasCockpit) return;
        await ShowCockpitForRowAsync(row);
    }

    // Pencil icon next to the row. Tag carries the row VM (Task 8 convention), so the handler
    // works whether the row is a folder mod or a managed-folder mod. Single INI → straight to
    // the editor; multiple → quick picker first. Restore previous lives inside the editor itself.
    private async void OnEditIniClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not ModRowViewModel row) return;
        if (row.IniFiles.Count == 0) return; // shouldn't fire — IniIconVisibility gates it

        string? iniPath;
        if (row.IniFiles.Count == 1)
        {
            iniPath = row.IniFiles[0];
        }
        else
        {
            // Picker dialog for multiple INIs. Strings are paths from our own enumerate — safe to
            // render via the default ListView item template (textual).
            var list = new ListView { ItemsSource = row.IniFiles, SelectionMode = ListViewSelectionMode.Single };
            var picker = new ContentDialog
            {
                Title = Loc.Format("Main_EditWhichIni", row.DisplayName),
                Content = list,
                CloseButtonText = Loc.Get("Main_Cancel"),
                PrimaryButtonText = Loc.Get("Main_Open"),
                IsPrimaryButtonEnabled = false,
                XamlRoot = Content.XamlRoot,
            };
            ModManager.App.Services.DialogTheming.Apply(picker); // vibe-glow wave 1: popup-scope theme brushes
            list.SelectionChanged += (_, _) => picker.IsPrimaryButtonEnabled = list.SelectedItem is not null;
            var pickResult = await picker.ShowAsync();
            iniPath = pickResult == ContentDialogResult.Primary ? list.SelectedItem as string : null;
        }
        if (iniPath is null) return;

        var dataDir = ViewModel.GameDataDirPublic();
        if (string.IsNullOrEmpty(dataDir))
        {
            ViewModel.SetStatus(() => Loc.Get("Main_NoGameDataDir"));
            return;
        }

        var dialog = new IniEdit.IniEditorDialog(iniPath, dataDir, row.ModId) { XamlRoot = Content.XamlRoot };
        await dialog.ShowAsync();
        if (dialog.StatusMessage is not null) ViewModel.ShowFixedStatus(dialog.StatusMessage); // fixed: the INI editor hands back its outcome as a composed sentence
    }

    private async Task ShowCockpitForRowAsync(ModRowViewModel row)
    {
        var (configs, keybinds, commands) = ViewModel.BuildCockpit(row.ModFolderAbs);
        var conflicts = ModManager.Core.Hotkeys.Conflicts(keybinds);

        var panelBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ThemePanel"]; // not-prose: resource key
        var accentBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ThemeAccent"]; // not-prose: resource key
        var dangerBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ThemeDanger"]; // not-prose: resource key
        var inkSoftBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ThemeInkSoft"]; // not-prose: resource key

        var root = new StackPanel { Spacing = 12, MinWidth = 480 };

        // Owned-folder warning (shown when Mod.ReadOnly)
        if (!string.IsNullOrEmpty(row.OwnedConfigWarning))
        {
            var warn = new Border { Padding = new Thickness(10, 6, 10, 6), CornerRadius = new CornerRadius(0), Background = panelBrush };
            var warnText = new TextBlock
            {
                Text = row.OwnedConfigWarning,  // textContent — no raw mod data
                TextWrapping = TextWrapping.Wrap,
                Foreground = dangerBrush,
            };
            warn.Child = warnText;
            root.Children.Add(warn);
        }

        // Config files
        if (configs.Count == 0 && keybinds.Count == 0 && commands.Count == 0)
        {
            root.Children.Add(new TextBlock { Text = Loc.Get("Main_NoConfigFiles"), Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Microsoft.UI.Xaml.Application.Current.Resources["ThemeInkDim"], TextWrapping = TextWrapping.Wrap }); // not-prose: resource key
        }

        foreach (var cfg in configs)
        {
            var section = new StackPanel { Spacing = 8 };

            var header = new TextBlock
            {
                Text = cfg.FileName,  // filename from our own file scan, safe
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                FontSize = (double)Application.Current.Resources["BodyFontSize"], // not-prose: resource key
            };
            section.Children.Add(header);

            if (cfg.Entries.Count == 0)
            {
                section.Children.Add(new TextBlock { Text = Loc.Get("Main_NoParseableEntries"), Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Microsoft.UI.Xaml.Application.Current.Resources["ThemeInkDim"] }); // not-prose: resource key
            }

            foreach (var entry in cfg.Entries)
            {
                var row2 = new Grid { ColumnSpacing = 8 };
                row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
                row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var keyLabel = new TextBlock
                {
                    Text = entry.Key,   // key from parsed config — textContent only
                    VerticalAlignment = VerticalAlignment.Center,
                    FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"), // not-prose: font family
                    FontSize = (double)Application.Current.Resources["BodyFontSize"], // not-prose: resource key
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };
                if (!string.IsNullOrEmpty(entry.Description))
                    ToolTipService.SetToolTip(keyLabel, entry.Description);
                Grid.SetColumn(keyLabel, 0);

                var valueBox = new TextBox
                {
                    Text = entry.Value,  // value from parsed config — text binding only
                    IsSpellCheckEnabled = false,
                    FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"), // not-prose: font family
                    FontSize = (double)Application.Current.Resources["BodyFontSize"], // not-prose: resource key
                };
                Grid.SetColumn(valueBox, 1);

                // Capture loop vars for async closure
                var capturedCfgPath = cfg.Path;
                var capturedSection = entry.Section;
                var capturedKey = entry.Key;
                var capturedBox = valueBox;

                var saveBtn = new Button { Content = Loc.Get("Main_Save"), VerticalAlignment = VerticalAlignment.Center };
                saveBtn.Click += async (_, _) =>
                {
                    try { await ViewModel.SaveConfigValueAsync(capturedCfgPath, capturedSection, capturedKey, capturedBox.Text); }
                    catch (Exception ex) { ViewModel.SetStatus(() => Loc.Format("Main_ConfigSaveFailed", ModManager.Core.Text.CoreTextArg.MessageOf(ex))); }
                };
                Grid.SetColumn(saveBtn, 2);

                row2.Children.Add(keyLabel);
                row2.Children.Add(valueBox);
                row2.Children.Add(saveBtn);
                section.Children.Add(row2);
                // Each option stays a single line; its description lives on the key's hover tooltip
                // (set above) rather than a second line.
            }

            root.Children.Add(new Border { Padding = new Thickness(10), CornerRadius = new CornerRadius(0), Background = panelBrush, Child = section });
        }

        // cockpitDialog declared before building keybind rows so the Set click handlers can reference it
        ContentDialog? cockpitDialog = null;

        // Keybinds — editable for Lua-hardcoded binds (SourceFile != null), read-only for dynamic ones
        if (keybinds.Count > 0)
        {
            var kbSection = new StackPanel { Spacing = 6 };
            kbSection.Children.Add(new TextBlock { Text = Loc.Get("Main_Keybinds"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = (double)Application.Current.Resources["BodyFontSize"] }); // not-prose: resource key

            foreach (var bind in keybinds)
            {
                var modText = bind.Modifiers.Count > 0 ? string.Join("+", bind.Modifiers) + "+" : "";
                var sig = ModManager.Core.Hotkeys.Signature(bind);
                var hasConflict = conflicts.Contains(sig);

                if (bind.SourceFile is null)
                {
                    // Dynamic/unparsed bind — render read-only as before
                    var chip = new Border { Padding = new Thickness(6, 2, 6, 2), CornerRadius = new CornerRadius(0), Background = panelBrush };
                    chip.Child = new TextBlock
                    {
                        Text = modText + bind.Key,   // key/modifier names from Lua regex scan — textContent
                        FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"), // not-prose: font family
                        FontSize = (double)Application.Current.Resources["BodyFontSize"], // not-prose: resource key
                    };
                    kbSection.Children.Add(chip);
                }
                else
                {
                    // Lua-hardcoded bind with a known source file — editable
                    var bindRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };

                    // Modifier prefix (read-only — modifier editing is deferred)
                    if (bind.Modifiers.Count > 0)
                    {
                        bindRow.Children.Add(new TextBlock
                        {
                            Text = modText,   // modifier names from Lua regex — textContent
                            VerticalAlignment = VerticalAlignment.Center,
                            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"), // not-prose: font family
                            FontSize = (double)Application.Current.Resources["BodyFontSize"], // not-prose: resource key
                            Foreground = (Microsoft.UI.Xaml.Media.SolidColorBrush)Microsoft.UI.Xaml.Application.Current.Resources["ThemeInkSoft"], // not-prose: resource key
                        });
                    }

                    // Editable key TextBox
                    var capturedBind = bind;
                    var keyBox = new TextBox
                    {
                        Text = bind.Key,    // key name from Lua regex scan — text property only
                        Width = 80,
                        IsSpellCheckEnabled = false,
                        FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"), // not-prose: font family
                        FontSize = (double)Application.Current.Resources["BodyFontSize"], // not-prose: resource key
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    bindRow.Children.Add(keyBox);

                    // Conflict marker (shown when this signature clashes with another bind)
                    if (hasConflict)
                    {
                        var conflictMark = new TextBlock
                        {
                            Text = "!",   // literal — not mod-supplied
                            Foreground = dangerBrush,
                            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                            VerticalAlignment = VerticalAlignment.Center,
                            FontSize = (double)Application.Current.Resources["RowTitleFontSize"], // not-prose: resource key
                        };
                        ToolTipService.SetToolTip(conflictMark, Loc.Get("Main_KeybindConflict"));
                        bindRow.Children.Add(conflictMark);
                    }

                    var capturedKeyBox = keyBox;
                    var setBtn = new Button { Content = Loc.Get("Main_Set"), Padding = new Thickness(6, 2, 6, 2), VerticalAlignment = VerticalAlignment.Center };
                    setBtn.Click += async (_, _) =>
                    {
                        await ViewModel.RemapKeyBindAsync(capturedBind, capturedKeyBox.Text);
                        // Dismiss current cockpit and rebuild to reflect the new key
                        cockpitDialog?.Hide();
                        await ShowCockpitForRowAsync(row);
                    };
                    bindRow.Children.Add(setBtn);

                    kbSection.Children.Add(bindRow);
                }
            }

            root.Children.Add(new Border { Padding = new Thickness(10), CornerRadius = new CornerRadius(0), Background = panelBrush, Child = kbSection });
        }

        // Console commands (read-only)
        if (commands.Count > 0)
        {
            var cmdSection = new StackPanel { Spacing = 6 };
            cmdSection.Children.Add(new TextBlock { Text = Loc.Get("Main_ConsoleCommands"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = (double)Application.Current.Resources["BodyFontSize"] }); // not-prose: resource key
            foreach (var cmd in commands)
            {
                var row3 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                var chip = new Border { Padding = new Thickness(6, 2, 6, 2), CornerRadius = new CornerRadius(0), Background = panelBrush };
                chip.Child = new TextBlock
                {
                    Text = cmd.Name,  // command name from Lua regex scan — textContent
                    FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"), // not-prose: font family
                    FontSize = (double)Application.Current.Resources["BodyFontSize"], // not-prose: resource key
                };
                var copyBtn = new Button { Content = Loc.Get("Main_Copy"), Padding = new Thickness(6, 2, 6, 2) };
                var capturedCmdName = cmd.Name;
                copyBtn.Click += (_, _) => { var dp = new Windows.ApplicationModel.DataTransfer.DataPackage(); dp.SetText(capturedCmdName); Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dp); };
                row3.Children.Add(chip);
                row3.Children.Add(copyBtn);
                cmdSection.Children.Add(row3);
            }
            root.Children.Add(new Border { Padding = new Thickness(10), CornerRadius = new CornerRadius(0), Background = panelBrush, Child = cmdSection });
        }

        var dialog = new ContentDialog
        {
            Title = Loc.Format("Main_CockpitTitle", row.DisplayName),
            Content = new ScrollViewer { Content = root, MaxHeight = 560, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            CloseButtonText = Loc.Get("Main_Close"),
            XamlRoot = Content.XamlRoot,
        };
        ModManager.App.Services.DialogTheming.Apply(dialog); // vibe-glow wave 1: popup-scope theme brushes
        cockpitDialog = dialog;
        await dialog.ShowAsync();
    }

    // Drops are game-scoped writes. On the Library home no game is on screen and the status
    // receipt is painted over — a drop there would install into the LAST-opened game with an
    // invisible result (vibe-glow F-033). Refuse with an instruction; in a game view, name the
    // game in the caption so the target is explicit.
    private bool DropTargetIsHome => LibraryHost.Visibility == Microsoft.UI.Xaml.Visibility.Visible
        || CatalogHost.Visibility == Microsoft.UI.Xaml.Visibility.Visible; // storefront also paints over the receipt

    // The full NoModLane sentence is three sentences and reads fine in the empty-state panel, but a
    // drag caption is a one-line tooltip — every other caption here is a short phrase (23-34 chars).
    // Only the first sentence fits that register; the rest is detail the empty state already carries
    // once the drop is refused and the user looks at the mod list itself (F9).
    private static string NoModLaneDragCaption =>
        ModManager.Core.ModListEmptyState.NoModLaneCaption;

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        if (DropTargetIsHome)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            if (e.DragUIOverride is not null) e.DragUIOverride.Caption = CatalogHost.Visibility == Microsoft.UI.Xaml.Visibility.Visible
                    ? Loc.Get("Main_DropCloseStore") : Loc.Get("Main_DropOpenGame");
            return;
        }
        if (ViewModel.HasNoModLane)
        {
            // Never promise an install this game refuses (F9) — AddModsAsync already refuses it too,
            // but the caption up to now claimed "Install to <game>" right before that refusal fired.
            e.AcceptedOperation = DataPackageOperation.None;
            if (e.DragUIOverride is not null) e.DragUIOverride.Caption = NoModLaneDragCaption;
            return;
        }
        e.AcceptedOperation = DataPackageOperation.Copy;
        var game = ViewModel.ActiveGame?.Name;
        if (e.DragUIOverride is not null)
            e.DragUIOverride.Caption = string.IsNullOrEmpty(game) ? Loc.Get("Main_InstallToActive") : Loc.Format("Main_InstallToGame", game);
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (DropTargetIsHome) return; // belt to OnDragOver's braces — never a silent home install
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        var items = await e.DataView.GetStorageItemsAsync();
        var paths = items.Select(i => i.Path).Where(p => !string.IsNullOrEmpty(p)).ToList();
        if (paths.Count > 0) await ViewModel.AddModsAsync(paths);
    }
}
