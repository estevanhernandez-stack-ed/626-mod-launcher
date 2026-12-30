using System.Net.Http;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Xaml;
using ModManager.App.Services;
using ModManager.App.ViewModels;
using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.App;

public partial class App : Application
{
    // The deployed metadata proxy (holds the CurseForge key server-side; the URL is not secret).
    private const string MetadataProxy = "https://626-mod-metadata-proxy.626labs.workers.dev";

    public static IHost AppHost { get; private set; } = null!;

    /// <summary>The active main window — set during <see cref="OnLaunched"/>, and again by a language switch
    /// (<see cref="SetMainWindow"/>). Exposed so non-window surfaces (e.g. the tools panel) can wire
    /// <c>InitializeWithWindow</c> on Win11 pickers without walking the visual tree.</summary>
    public static Window? MainWindow { get; private set; }

    /// <summary>Point at the window a language switch built (L8a).</summary>
    internal static void SetMainWindow(Window window) => MainWindow = window;

    /// <summary>The AppInstance key the first 626 holds, so a relaunch or an outside link can find it.</summary>
    public const string InstanceKey = "main";

    /// <summary>The link this process was started with (mod626: or nxm:), set by Program before the app starts.</summary>
    public static string? PendingActivationUrl { get; set; }

    /// <summary>Raised on the UI thread with a link redirected from another launch.</summary>
    public static event Action<string>? ActivationReceived;

    // What other launches handed this one, in arrival order: a link, or null for a plain relaunch. Filled from the first
    // moment Program hooks activations, so a link that arrives while 626 is still starting is kept, and drained on the UI
    // thread once the window exists.
    private static readonly System.Collections.Concurrent.ConcurrentQueue<string?> Arrivals = new();

    /// <summary>Hook redirected activations: the one subscription for this process (ruling 2). Called by Program right
    /// after the instance key is claimed, before the app starts.</summary>
    internal static void HookActivations()
    {
        Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().Activated += (_, e) =>
        {
            var url = UrlOf(e);
            // Queued first, then the window read: if the window is not there yet, OnLaunched drains the queue after it
            // sets the window, so nothing is lost between the two.
            Arrivals.Enqueue(url);
            DrainSoon();
        };
    }

    /// <summary>The link an activation carries: on the command line of a launch, or the URI of a protocol activation (the
    /// Store build, whose manifest owns the schemes). Null when it carries none.</summary>
    internal static string? UrlOf(Microsoft.Windows.AppLifecycle.AppActivationArguments e) => e.Kind switch
    {
        Microsoft.Windows.AppLifecycle.ExtendedActivationKind.Launch =>
            ModManager.Core.Activation.ActivationRequest.UrlInCommandLine(
                (e.Data as Windows.ApplicationModel.Activation.ILaunchActivatedEventArgs)?.Arguments),
        Microsoft.Windows.AppLifecycle.ExtendedActivationKind.Protocol =>
            (e.Data as Windows.ApplicationModel.Activation.IProtocolActivatedEventArgs)?.Uri?.OriginalString,
        _ => null,
    };

    // Raised on a background thread. The window read here only supplies the queue; a language switch queued ahead
    // replaces it, so the drain resolves the current window again.
    private static void DrainSoon()
    {
        if (Volatile.Read(ref _mainWindowReady) && MainWindow is global::ModManager.App.MainWindow reach)
            reach.DispatcherQueue.TryEnqueue(DrainArrivals);
    }

    private static bool _mainWindowReady;

    // On the UI thread. A plain relaunch brings the window forward (it shows a hidden start too); a link goes to the router.
    private static void DrainArrivals()
    {
        if (MainWindow is not global::ModManager.App.MainWindow current) return;
        while (Arrivals.TryDequeue(out var url))
        {
            if (url is null) current.ShowForRequest();
            else ActivationReceived?.Invoke(url);
        }
    }

    public App()
    {
        InitializeComponent();
        HookCrashLogging();
        AppHost = Host.CreateDefaultBuilder()
            .ConfigureServices(services =>
            {
                services.AddSingleton<HttpClient>();
                services.AddSingleton<ICurseForgeClient>(sp =>
                    new CurseForgeClient(sp.GetRequiredService<HttpClient>(), new CurseForgeOptions { BaseUrl = MetadataProxy }));
                services.AddSingleton<LauncherService>();
                services.AddSingleton<ModEngineService>();
                services.AddSingleton<DirectInjectService>();
                services.AddSingleton<ThemeService>();
                services.AddSingleton<SteamService>();
                services.AddSingleton<EaLibrary>();
                // Store-agnostic surfaces (discovery, covers, last-played) see every store. Steam-specific
                // code keeps resolving SteamService directly.
                services.AddSingleton<IStoreLibrary>(sp => new CompositeStoreLibrary(new IStoreLibrary[]
                {
                    sp.GetRequiredService<SteamService>(),
                    sp.GetRequiredService<EaLibrary>(),
                }));
                services.AddSingleton<LudusaviService>();
                services.AddSingleton<GameDefinitionResolver>();
                services.AddSingleton<NexusService>();
                // The loopback PKCE OAuth flow. Config defaults to the baked public endpoints here; Task 10
                // overlays the signed remote client_id at startup. RefreshAsync is wired into NexusService
                // after Build() so the token store can refresh without knowing any App/HTTP types.
                services.AddSingleton<NexusOAuthService>(sp =>
                    new NexusOAuthService(
                        sp.GetRequiredService<HttpClient>(),
                        sp.GetRequiredService<NexusService>()));
                services.AddSingleton<SaveEditorService>();
                services.AddSingleton<AvatarService>();
                services.AddSingleton<AppSettingsService>();
                services.AddSingleton<HintsService>();
                services.AddSingleton<UpdateChecker>();
                services.AddSingleton<NexusUpdatePoll>();
                services.AddSingleton<RemoteManifestSource>();
                services.AddSingleton<RestorePointService>();
                // Patch Day detection + the automatic restore point, shared by the game view and the library Play click.
                services.AddSingleton<Services.PatchDayDetector>();
                // Find-what's-already-there discovery: read-only sweep + the per-game Nexus name
                // index it identifies against.
                services.AddSingleton<Services.DiscoveryScanService>();
                services.AddSingleton<Services.ModNameIndexSource>();
                // Registration repair: previews what an edit would do and applies it, move-before-write.
                services.AddSingleton<Services.RegistrationRepairService>();
                services.AddSingleton<Services.LibraryCheckService>();
                services.AddSingleton<Services.ProfileArchiveBuilder>();
                services.AddSingleton<Services.HeldBackupsService>();
                // The contribution sink loaded plugins register their mod sources into. Empty when no
                // plugin loads (the Store SKU + the zero-plugins path) — every consumer tolerates empty.
                services.AddSingleton<ModSourceRegistry>();
#if FULL
                // The off-Store plugin feed: fetches, verifies, and hot-loads the Nexus plugin on connect.
                // Absent from the STORE build — the Store SKU has no plugin host and no feed URL.
                services.AddSingleton<PluginFeedSource>(sp =>
                {
                    var nexus = sp.GetRequiredService<NexusService>();
                    return new PluginFeedSource(
                        sp.GetRequiredService<HttpClient>(),
                        sp.GetRequiredService<ModSourceRegistry>(),
                        nexus,
                        Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0",
                        () => nexus.IsConnected,
                        sp.GetRequiredService<AppSettingsService>());
                });
#endif
                services.AddTransient<MainViewModel>();
                services.AddTransient<LibraryViewModel>();
            })
            .Build();

        // Wire the OAuth flow into the token store: given a refresh token, NexusService can obtain a fresh
        // token set without knowing any App/HTTP types (it holds only this injected delegate). Harmless in
        // the Store SKU — the delegate is just parked on the store until a connect happens.
        {
            var nexus = AppHost.Services.GetRequiredService<NexusService>();
            var oauth = AppHost.Services.GetRequiredService<NexusOAuthService>();
            nexus.RefreshAsync = oauth.RefreshAsync;

            // Task 10: apply the cached signed client_id synchronously — instant, no network — so it's
            // already present the moment the user could click Connect. Independent of connect/plugin
            // consent (the client_id has to exist BEFORE connect can work at all); any failure falls
            // back to the baked config, which is always the floor.
            oauth.Config = new NexusOAuthConfigSource(AppHost.Services.GetRequiredService<HttpClient>())
                .LoadCachedEffective();
        }

        // Nexus, compiled into every build. Same Register() entry point and same host services the
        // plugin loader uses, so only the delivery differs and nothing downloaded is ever executed.
        BuiltInModSources.RegisterAll(
            AppHost.Services.GetRequiredService<ModSourceRegistry>(),
            AppHost.Services.GetRequiredService<HttpClient>(),
            AppHost.Services.GetRequiredService<NexusService>());

#if FULL
        // BEFORE this line, Nexus is already registered. That ORDER is what makes an old downloaded
        // Nexus plugin left on disk a clean no-op rather than a fight: ModSourceRegistry.Add ignores a
        // source whose id is already present, so the compiled-in one wins and the stale file is simply
        // never consulted. (StalePluginCleanup removes it too, but the ordering is what makes the
        // outcome correct even on the run before that happens - or if it fails.)
        //
        // The loader stays, and is still FULL-only. It has nothing of OURS left to load, which is the
        // point: it is the lane for plugins we want on GitHub before, or instead of, the Store.
        PluginHost.LoadAll(
            AppHost.Services.GetRequiredService<ModSourceRegistry>(),
            AppHost.Services.GetRequiredService<HttpClient>(),
            AppHost.Services.GetRequiredService<NexusService>(),
            Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0");

        // Tidy up after ourselves: the downloaded Nexus plugin had a job that no longer exists, and a
        // file that looks active while being ignored is its own kind of wrong.
        Services.StalePluginCleanup.Run();
#endif
    }

    // Wire app-wide exception logging as early as possible. WinUI can swallow exceptions thrown from
    // input-event handlers — leaving the UI dead with no trace. Log every escape hatch; for the
    // UI-thread one keep the app alive (a logged near-miss beats a silent dead dialog or a hard crash).
    // AppDomain / unobserved-Task escapes can only be logged, not recovered.
    private void HookCrashLogging()
    {
        UnhandledException += (_, e) => { AppDiagnostics.Log("ui", e.Exception); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            AppDiagnostics.Log("appdomain", e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject?.ToString() ?? "unknown"));
        TaskScheduler.UnobservedTaskException += (_, e) => { AppDiagnostics.Log("task", e.Exception); e.SetObserved(); };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // A saved language whose first window cannot build would otherwise stop 626 at every launch. Fall back to English
        // once, save it so the next launch starts in English too, and build again. The failed window's constructor has
        // already disposed what it held (see LanguageSwitch). A failure in English is thrown as before.
        // A link started this 626 (spec 2026-12-29, section 1): the window is built hidden and shown only when a request
        // needs the person.
        var url = PendingActivationUrl;
        PendingActivationUrl = null;
        var shell = ModManager.Core.Text.StartupLanguageGuard.Build(
            System.Globalization.CultureInfo.CurrentUICulture.Name,
            () => new MainWindow(null, startHidden: url is not null),
            e =>
            {
                AppDiagnostics.Log("language", e); // not-prose: log category
                LanguageApply.Apply(ModManager.Core.Text.UiLanguage.Fallback);
                ModManager.App.Text.Loc.Reset();
                try { AppHost.Services.GetRequiredService<AppSettingsService>().SetLanguage(ModManager.Core.Text.UiLanguage.Fallback); }
                catch (Exception again) { AppDiagnostics.Log("language", again); } // not-prose: log category
            });
        MainWindow = shell;
        if (url is null) shell.Activate();
        else _ = RunHiddenStartAsync(shell, url);

        // A link redirected here from another launch (Program.HookActivations queues it). A warm request never exits
        // the process; the router shows the window only when a gate needs the person.
        ActivationReceived += u => _ = RunWarmAsync(u);
        // Anything that arrived while 626 was starting, now that the window exists.
        Volatile.Write(ref _mainWindowReady, true);
        DrainArrivals();

        // Fire-and-forget update check (debounced 24h, fails silently). Comfort, not load-bearing.
        // Only meaningful when the app was installed via the Velopack Setup.exe — UpdateChecker
        // detects "not installed" (dev runs, portable zip) and exits without touching the network.
        _ = AppHost.Services.GetRequiredService<UpdateChecker>().CheckForUpdatesAsync();

        // Refresh the remote game-definition cache for the next launch (debounced 24h). The feed
        // has been live since v0.6.0. Fire-and-forget; failures are swallowed.
        _ = AppHost.Services.GetRequiredService<RemoteManifestSource>().RefreshAsync();

        // Keep a set-up agent tool on this version's server (copy + repoint; old copies go once no
        // Claude session holds them). Fire-and-forget; a failure keeps the previous launcher working.
        _ = Task.Run(ModManager.App.Services.AgentToolService.RefreshIfSetUp);

        // Background: fetch + verify a freshly-delivered OAuth client_id (same signed manifest rail,
        // Task 10). On success, hot-apply it to the live NexusOAuthService.Config so THIS session can
        // pick it up without a restart — deliberately independent of connect/plugin consent, since the
        // client_id must exist BEFORE the user connects. Fire-and-forget; failures are swallowed.
        _ = RefreshNexusOAuthConfigAsync();

        // Library check: daily, quiet, after the first load has settled so it never races it. Findings the
        // check applies reach the library through LibraryCheckService.Changed. Fire-and-forget; a failure is
        // logged and never blocks anything.
        _ = RunLibraryCheckAsync(shell);
    }

    private static ActivationRouter NewRouter() => new(
        AppHost.Services.GetRequiredService<LauncherService>(),
        AppHost.Services.GetRequiredService<PatchDayDetector>(),
        AppHost.Services.GetRequiredService<DirectInjectService>(),
        AppHost.Services.GetRequiredService<SteamService>());

    // Held so the timer lives as long as the hidden start it watches.
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _hiddenStartTimer;

    /// <summary>A link started this 626 (spec 2026-12-29, section 1). Startup questions run shown, as a normal start.
    /// Otherwise the window loads hidden, the router runs, and <see cref="HiddenStartPolicy"/> ends the start shown or
    /// exited.</summary>
    private static async Task RunHiddenStartAsync(MainWindow shell, string url)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (shell.StartupNeedsPerson())
            {
                // An interrupted Safe Clear or restore asks first. The process stays open like a normal start.
                shell.ShowForRequest();
                await shell.FirstLoadDone;
                await NewRouter().RunAsync(url);
                return;
            }
        }
        catch (Exception e)
        {
            AppDiagnostics.Log("activation", e); // not-prose: log category
            try { (MainWindow as MainWindow ?? shell).ShowForRequest(); }
            catch (Exception again) { AppDiagnostics.Log("activation", again); } // not-prose: log category
            return;
        }

        // The watchdog arms before the first load: a load or a request that never returns still ends the start, shown at
        // the deadline (the request is not done), so a hidden 626 never stays for good.
        var router = NewRouter();
        ArmHiddenStartWatchdog(shell, router, clock);
        try
        {
            await shell.LoadHiddenAsync();
            await router.RunAsync(url);
        }
        catch (Exception e)
        {
            AppDiagnostics.Log("activation", e); // not-prose: log category
            try { (MainWindow as MainWindow ?? shell).ShowForRequest(); }
            catch (Exception again) { AppDiagnostics.Log("activation", again); } // not-prose: log category
        }
    }

    private static void ArmHiddenStartWatchdog(MainWindow shell, ActivationRouter router, System.Diagnostics.Stopwatch clock)
    {
        var timer = shell.DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.IsRepeating = true;
        timer.Tick += (t, _) =>
        {
            // The current window, never the one captured: a language switch replaces it.
            if (MainWindow is not MainWindow current) { t.Stop(); return; }
            var step = ModManager.Core.Activation.HiddenStartPolicy.Next(
                current.IsShown, router.NeedsPerson, router.Done && ActivationRouter.InFlight == 0,
                current.ViewModel.LaunchCheckDone.IsCompleted, current.ViewModel.IsBusy, clock.Elapsed);
            switch (step)
            {
                case ModManager.Core.Activation.HiddenStartStep.Show:
                    t.Stop();
                    current.ShowForRequest();
                    break;
                case ModManager.Core.Activation.HiddenStartStep.Exit:
                    // A link handed over during this tick is queued with its drain posted: wait one more tick, and the
                    // router it starts keeps the process open.
                    if (!Arrivals.IsEmpty) break;
                    t.Stop();
                    AppDiagnostics.Log("activation", string.Create(System.Globalization.CultureInfo.InvariantCulture, $"hidden start done after {clock.Elapsed.TotalSeconds:F1} s")); // not-prose: log text
                    current.QuitFromTray();
                    // A window that was never shown may not count as the last window closing; end the app outright.
                    Current.Exit();
                    break;
                default:
                    if (current.IsShown) t.Stop();   // a shown window is the person's to close
                    break;
            }
        };
        _hiddenStartTimer = timer;
        timer.Start();
    }

    /// <summary>A link reached the running 626. It never exits the process.</summary>
    private static async Task RunWarmAsync(string url)
    {
        try
        {
            await NewRouter().RunAsync(url);
        }
        catch (Exception e) { AppDiagnostics.Log("activation", e); } // not-prose: log category
    }

    private static async Task RunLibraryCheckAsync(MainWindow shell)
    {
        try
        {
            // OperationInProgress and MoveExecutor are wired by the main window itself (MainWindow.WireLibraryCheck),
            // so a language switch hands them to the new window.
            var check = AppHost.Services.GetRequiredService<LibraryCheckService>();
            shell.DispatcherQueue.TryEnqueue(check.LoadRecent);
            await Task.Delay(TimeSpan.FromSeconds(8)).ConfigureAwait(false);
            await check.RunAsync(forced: false).ConfigureAwait(false);
        }
        catch (Exception e) { AppDiagnostics.Log("library-check", e); }
    }

    // Task 10 background refresh glue: NexusOAuthConfigSource.RefreshAsync doesn't know about
    // NexusOAuthService (App services stay decoupled); this is the one place that connects "freshly
    // verified config" to "the live service the rest of the app reads Config from."
    private static async Task RefreshNexusOAuthConfigAsync()
    {
        var source = new NexusOAuthConfigSource(AppHost.Services.GetRequiredService<HttpClient>());
        var fresh = await source.RefreshAsync().ConfigureAwait(false);
        if (fresh is not null)
            AppHost.Services.GetRequiredService<NexusOAuthService>().Config = fresh;
    }
}
