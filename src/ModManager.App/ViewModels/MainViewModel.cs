using ModManager.Core.Text;
using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using ModManager.App.Frameworks;
using ModManager.App.Services;
using ModManager.App.Text;
using ModManager.App.Tools;
using ModManager.Core;
using ModManager.Core.Activation;
using ModManager.Core.Discovery;
using ModManager.Core.Frameworks;
using ModManager.Core.Loaders;
using ModManager.Core.LooseMods;
using ModManager.Core.Nexus;
using ModManager.Core.Plugins;
using ModManager.Core.RestorePoints;
using ModManager.Core.Tools;
using ModManager.Plugins.Abstractions;

namespace ModManager.App.ViewModels;

public sealed record GameOption(string Id, string Name)
{
    // Local Steam cover-art path, resolved once at load; Cover builds the image on the UI thread when
    // the switcher renders it. Mirrors SteamAddRow.Cover — null degrades to the placeholder swatch.
    public string? CoverPath { get; init; }

    public ImageSource? Cover => string.IsNullOrEmpty(CoverPath)
        ? null
        : new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new System.Uri(CoverPath));
}

/// <summary>App-side view row for a detected mod loader. Wraps <see cref="DetectedLoader"/> into a
/// bindable shape the XAML DataTemplate can address without a Core reference in the template.
/// <see cref="BanSafe"/> drives an optional tooltip hint in the XAML.</summary>
public sealed record DetectedLoaderRow(string DisplayName, string LauncherPath, bool BanSafe);

/// <summary>One entry in the safe-loader list shown inside the ban-risk gate dialog.
/// <see cref="LauncherPath"/> is non-null when the loader is already installed in the play folder —
/// the dialog shows a "Launch {DisplayName}" button. Null means not installed — the dialog shows a
/// "Get {DisplayName}" button that opens <see cref="GetUrl"/>.</summary>
public sealed record BanSafeLoaderOption(string DisplayName, string? LauncherPath, string GetUrl);

/// <summary>
/// Orchestrates the shell over the proven Core: loads the active game's mods, toggles them
/// reversibly, applies MP/SP loadouts, fetches metadata, intakes drops, and launches. All
/// filesystem work delegates to Scanner; this VM only sequences and surfaces state.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly LauncherService _svc;
    // Play paths ask this before they move a file. Built here because GameProcessProbe is not in DI.
    private readonly IGameRunningProbe _running = new GameProcessProbe();
    private readonly ModEngineService _me2;
    private readonly DirectInjectService _direct;
    private readonly ThemeService _themes;
    private readonly LudusaviService _ludu;
    private readonly NexusService _nexus;
    private readonly NexusOAuthService _oauth;
    private readonly AvatarService _avatars;
    private readonly SteamService _steam;
    private readonly AppSettingsService _appSettings;
    private readonly NexusUpdatePoll _nexusPoll;
    private readonly ModSourceRegistry _sources;
    private readonly Services.DiscoveryScanService _discovery;
    private readonly Services.ModNameIndexSource _nameIndex;
    // Dispatcher captured at VM construction (UI thread, because DI builds the VM during the
    // MainWindow ctor). Used to marshal cross-thread notifications — e.g. tool Process.Exited,
    // which fires on a thread-pool thread — back to the UI thread before touching VM state.
    private readonly DispatcherQueue? _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
    private GameContext? _ctx;
    private bool _suppressActiveSwitch;

    // Per-family last-active variant memory. Keyed by Mod.BaseTitle (the variant family's shared
    // name). Survives mod-list rebuilds so an off-then-on flip of the family switch restores the
    // variant the user had selected, not the first one. In-memory only - rebuilds reset to "first
    // variant" if the app restarts; persistence is a separate concern.
    private readonly Dictionary<string, string> _familyLastActive = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Shows the collision prompt and returns the rel-paths to replace, or null if cancelled. The
    /// view wires this (the dialog + XamlRoot live in the code-behind, not the VM). When unset,
    /// intake replaces nothing — new files still install, collisions are left untouched.
    /// </summary>
    public Func<IntakePlan, Task<ISet<string>?>>? ConfirmReplacements { get; set; }

    /// <summary>
    /// Shows the ban-risk acknowledgment for a high-risk game and returns (proceed, dontWarnAgain).
    /// The view wires this (the dialog + XamlRoot live in the code-behind, not the VM). When unset
    /// the gate proceeds — the Core decision (<see cref="BanRiskRules.ShouldGateEnable"/>) only asks
    /// for it on a high-risk, un-acked game, so an unwired delegate degrades to no extra friction.
    /// The safe-loader list is passed so the dialog can surface "Launch / Get" options — installed
    /// loaders get a Process.Start button; catalog-only loaders get a Get-it-here link.
    /// </summary>
    public Func<string, IReadOnlyList<BanSafeLoaderOption>, Task<(bool proceed, bool dontWarnAgain)>>? ConfirmBanRiskEnable { get; set; }

    /// <summary>
    /// Asks the Patch Day question at Play: given the PATCH DAY chip for the active game, returns the action the
    /// player picked (PlayVanilla, PlayModded or Snooze), or null when they dismissed it. The view owns the dialog
    /// (XamlRoot), same as <see cref="ConfirmBanRiskEnable"/>. When unset, Play launches as it always did.
    /// </summary>
    public Func<GameStateChip, Task<PatchDayAction?>>? AskPatchDayAtPlay { get; set; }

    /// <summary>
    /// The save-type offer at Play: the save this launch reads has no characters and another mode's save does
    /// (spec 2026-11-07-save-type-offer-design). Given the plan and the game's name, returns the player's answer,
    /// or null when they closed it (nothing launches). The view owns the dialog. When unset, Play launches as it
    /// always did.
    /// </summary>
    public Func<SaveOfferPlan, string, Task<SaveOfferAnswer?>>? AskSaveOffer { get; set; }

    /// <summary>
    /// Shows the save-write prompt for a high-risk game and returns (proceed, dontAskAgain). The view wires
    /// it (dialog + XamlRoot live in code-behind). Unlike the enable gate, an UNWIRED delegate refuses:
    /// writing a changed save without the prompt is the one thing this gate exists to prevent.
    /// </summary>
    public Func<string, Task<(bool proceed, bool dontAskAgain)>>? ConfirmSaveWrite { get; set; }

    /// <summary>
    /// Shows the loader-disable warning for a loose-root loader row (a proxy like dinput8.dll — the
    /// DLL every ASI plugin loads through) and returns true to proceed with the disable. The view
    /// wires this (the dialog + XamlRoot live in the code-behind, not the VM). Warn-and-proceed,
    /// never a hard block; when unset the disable proceeds without extra friction. Mirrors the
    /// <see cref="ConfirmBanRiskEnable"/> delegate pattern.
    /// </summary>
    /// <summary>Takes the row name AND the consequence sentence, because the consequence is a Core
    /// decision now: it depends on what the FILE says it is, not on what it is called (A24).</summary>
    public Func<string, string, Task<bool>>? ConfirmLooseLoaderDisable { get; set; }

    /// <summary>
    /// Shows the review-before-adopt dialog for a discovery sweep's proposals and returns the
    /// approved subset (empty on Cancel). The view wires this (dialog + XamlRoot live in the
    /// code-behind, not the VM) — exactly the <see cref="ConfirmBanRiskEnable"/> pattern. When unset,
    /// <see cref="DiscoverExistingModsAsync"/> stops after building proposals: nothing is adopted.
    /// </summary>
    public Func<IReadOnlyList<AdoptionProposal>, Task<DiscoveryReviewOutcome>>? ReviewDiscoveries { get; set; }

    /// <summary>Set by the view to show the unified review. Returns what the user approved in each
    /// section. Null (unwired view) means the run proposes and writes nothing.</summary>
    public Func<IReadOnlyList<AdoptionProposal>, IReadOnlyList<LooseIdentifyProposal>,
        Task<(IReadOnlyList<AdoptionProposal> Adoptions, IReadOnlyList<(string ModKey, SourceSearchHit Hit)> Identifications)>>? ReviewIdentifyRun { get; set; }

    // FromSoft games whose mods are driven by a Mod Engine 2 config (not filesystem scans).
    private bool ConfigBacked => _ctx is not null && _me2.IsConfigBacked(_ctx.Game);

    // FromSoft games without ME2: mods are direct-inject loose files (recognized + toggled by name).
    private bool DirectInjectBacked => _ctx is not null && !ConfigBacked && _direct.Applies(_ctx.Game);

    // Loose-root (decima) games: mods sit as loose files in the GAME ROOT (catalog + by-nature
    // detection), toggled by name through the same reversible DirectInject move machinery with
    // <dataDir>/loose-disabled as the holding root. Never scanner-world — without this lane a
    // toggle falls through to Scanner.SetLoaderModEnabledAsync and silently no-ops. Routes on the
    // resolved context's form via the ONE predicate (LooseRootListing.Applies) — the same dispatch
    // ModListing.Resolve consults, so the toggle lane and the listing can never disagree.
    private bool LooseRootBacked => _ctx is not null && !ConfigBacked && LooseRootService.Applies(_ctx);

    [ObservableProperty] public partial IReadOnlyList<Theme> ThemeOptions { get; set; } = Array.Empty<Theme>();
    [ObservableProperty] public partial Theme? SelectedTheme { get; set; }

    [ObservableProperty] public partial ObservableCollection<GameOption> Games { get; set; } = new();
    [ObservableProperty] public partial GameOption? ActiveGame { get; set; }
    [ObservableProperty] public partial ObservableCollection<ModRowViewModel> Mods { get; set; } = new();
    private HeldText _status = HeldText.From(() => Loc.Get("MainVm_NoGame"));

    /// <summary>The status line as held text: what a language switch carries and says again (L8a).</summary>
    public HeldText Status => _status;

    /// <summary>The status line. Bound by AppStatusText. Set it through <see cref="SetStatus"/> or <see cref="ShowFixedStatus"/>.</summary>
    public string StatusText => _status.Text;

    /// <summary>Compose a status line and keep the composer. The composer captures locals, never a field or this.</summary>
    public void SetStatus(Func<string> compose) => ShowStatus(HeldText.From(compose));

    /// <summary>A status line that cannot be composed again. Each call site says why, with a "// fixed:" comment.</summary>
    public void ShowFixedStatus(string text) => ShowStatus(HeldText.Fixed(text));

    /// <summary>A status line that says earlier held texts again inside its composer. Fixed as a whole when any part is
    /// fixed, so a switch drops it rather than showing half of it in the old language.</summary>
    private void SetStatusOver(Func<string> compose, params HeldText?[] parts) => ShowStatus(HeldText.Over(compose, parts));

    /// <summary>Say a carried status line again in this view model's language (L8a). A fixed line is dropped.</summary>
    internal void CarryStatus(HeldText carried)
    {
        if (carried.Recompose() is { } again) ShowStatus(again);
    }

    private void ShowStatus(HeldText held)
    {
        var changed = !string.Equals(_status.Text, held.Text, StringComparison.Ordinal);
        _status = held;
        if (changed) OnPropertyChanged(nameof(StatusText));
    }
    [ObservableProperty] public partial string GameRootText { get; set; } = "";
    [ObservableProperty] public partial string ActiveMode { get; set; } = "all"; // not-prose: loadout mode id

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GameVisibility))]
    public partial bool HasGame { get; set; }

    // The mod list's empty state depends on whether a game is active, so it recomputes when that
    // changes. See RefreshEmptyState - one message, four causes.
    partial void OnHasGameChanged(bool value) => RefreshEmptyState(_allRows.Count, Mods.Count);

    /// <summary>Framework dependencies the active game is missing — surfaced as a status banner.
    /// Refreshed at every <see cref="ReloadModsAsync"/>. Empty = nothing missing (banner hidden).</summary>
    public ObservableCollection<FrameworkDep> MissingFrameworks { get; } = new();

    /// <summary>The missing frameworks the game-state strip names: only those a row actually needs, where the
    /// framework has a per-row rule (<see cref="FrameworkApplicability.ForStrip"/>). The row chips keep reading
    /// <see cref="MissingFrameworks"/>, which is every framework not on disk.</summary>
    public IReadOnlyList<FrameworkDep> StripMissingFrameworks { get; private set; } = Array.Empty<FrameworkDep>();

    /// <summary>True when the strip has a missing framework to name.</summary>
    public bool HasMissingFrameworks => StripMissingFrameworks.Count > 0;

    /// <summary>What the probe found for each of the active game's frameworks, missing ones included.
    /// Kept beside <see cref="MissingFrameworks"/> rather than replacing it: the row chips key off the
    /// dep, and this only feeds the sentence.</summary>
    private IReadOnlyList<FrameworkPresence> _presences = Array.Empty<FrameworkPresence>();

    /// <summary>One-line summary for the banner. Names the missing HALF when a framework is half
    /// installed — "UE4SS — loader present, runtime missing" — because "Missing: UE4SS" is what a user
    /// reads right after seeing the runtime sitting on disk, and it sends them to reinstall something
    /// they already have. A framework missing outright is still named plainly; there is nothing to
    /// qualify (A13).</summary>
    public string MissingFrameworksSummary
    {
        get
        {
            if (StripMissingFrameworks.Count == 0) return "";
            var byName = _presences.Where(p => !p.IsPresent).ToDictionary(p => p.Dep.Name, StringComparer.Ordinal);
            var parts = StripMissingFrameworks.Select(d =>
                byName.TryGetValue(d.Name, out var presence) ? presence.Describe() : d.Name);
            return Loc.Format("MainVm_MissingList", CoreText.List(parts, ListKind.Plain));
        }
    }

    /// <summary>Tools installed for the active game. Refreshed at every <see cref="ReloadModsAsync"/>.</summary>
    public ObservableCollection<ToolEntry> Tools { get; } = new();

    /// <summary>Catalog entries that apply to the active game but aren't installed. Surfaced as
    /// "Get it here" chips on the tools row.</summary>
    public ObservableCollection<KnownTool> MissingTools { get; } = new();

    /// <summary>Mod loaders detected in the active game's play folder (e.g. Mod Engine 2,
    /// Seamless Co-op). Refreshed at every <see cref="ReloadModsAsync"/>. Surfaced as
    /// "Launch via X" buttons in the tools bar — one-click to start the loader instead of the
    /// base game. Ban-safe loaders are the preferred play path on games with anti-cheat.</summary>
    public ObservableCollection<DetectedLoaderRow> Loaders { get; } = new();

    public bool HasLoaders => Loaders.Count > 0;

    /// <summary>Frameworks installed for the active game (UE4SS, ELM, ...) read from the per-game
    /// framework registry, each wrapped with its editable-config state. Surfaced as buttons next to
    /// Tools; the name shows a live "how to use" toast, the pencil edits the framework's settings INI.
    /// Refreshed every <see cref="ReloadModsAsync"/>.</summary>
    public ObservableCollection<FrameworkRowViewModel> FrameworkRows { get; } = new();

    public bool HasInstalledFrameworks => FrameworkRows.Count > 0;

    /// <summary>Active-game locations that are Vortex/MO2-owned and NOT yet taken over — drives the
    /// "Some folders are managed by Vortex" banner. Recomputed each ReloadModsAsync.</summary>
    public ObservableCollection<string> OwnedLocations { get; } = new();

    /// <summary>Active-game locations we took over but where a marker REAPPEARED (Vortex re-deployed).</summary>
    public ObservableCollection<string> ReDeployedLocations { get; } = new();

    public bool HasOwnedLocations => OwnedLocations.Count > 0;
    public bool HasReDeployedLocations => ReDeployedLocations.Count > 0;

    public Visibility OwnedBannerVisibility => HasOwnedLocations ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ReDeployedBannerVisibility => HasReDeployedLocations ? Visibility.Visible : Visibility.Collapsed;

    // Drift that is provably costing something — nothing found AND a declared folder that is not
    // there. See GameShape.NeedsAttention for why this is not "is it drifted": a banner on every
    // drift would flag Elden Ring and every other loader-based install, all of them working fine.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SetupBannerVisibility))]
    public partial bool SetupNeedsAttention { get; set; }

    public Visibility SetupBannerVisibility =>
        SetupNeedsAttention ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Live "how to use" for an installed framework, read from its on-disk settings. The view
    /// calls this on a framework-button click and renders the lines in a toast.</summary>
    public static FrameworkUsageInfo FrameworkUsageFor(FrameworkInstallManifest m)
        => FrameworkUsage.Describe(m.FrameworkId, m.InstallPath);

    public bool HasTools => Tools.Count > 0;
    public bool HasMissingTools => MissingTools.Count > 0;
    public Visibility ToolsRowVisible => _ctx is not null ? Visibility.Visible : Visibility.Collapsed;
    /// <summary>Empty-state hint visibility for the tools row — collapsed when there's at least
    /// one installed tool or a "Get …" catalog chip showing.</summary>
    public Visibility ToolsEmptyHintVisibility => HasTools || HasMissingTools
        ? Visibility.Collapsed
        : Visibility.Visible;

    [ObservableProperty] public partial bool IsBusy { get; set; }

    /// <summary>True while a long operation is running that the user is allowed to stop. Drives the
    /// Stop button beside the busy ring. Separate from <see cref="IsBusy"/> because most busy work
    /// is a quick, atomic file op that must NOT be interruptible mid-flight — only a long,
    /// read-only, resumable run (the Nexus name-search sweep) offers Stop.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CancelVisibility))]
    public partial bool IsCancellable { get; set; }

    public Visibility CancelVisibility => IsCancellable ? Visibility.Visible : Visibility.Collapsed;

    private CancellationTokenSource? _longOpCts;

    /// <summary>The one long operation this window can be running. The DECISION — held, by whom,
    /// and what to say when a second one asks — lives in Core where it is tested; what stays here is
    /// only the WinUI state that decision governs.</summary>
    private readonly LongOperationSlot _longOp = new();

    /// <summary>Keeps an answer readable while a progress counter is running. See
    /// <see cref="StatusHold"/> — a refusal written once loses to a ticker written constantly.</summary>
    private readonly StatusHold _statusHold = new();

    /// <summary>How long an answer owns the line. Long enough to read a sentence without feeling
    /// stuck; the progress counter picks straight back up afterwards.</summary>
    private static readonly TimeSpan AnswerHold = TimeSpan.FromSeconds(4);

    /// <summary>A progress tick. Yields to an answer the user is still reading.</summary>
    private void AmbientStatus(Func<string> compose)
    {
        if (_statusHold.AmbientAllowed) SetStatus(compose);
    }

    /// <summary>An answer to something the user just did. Holds the line against ambient ticks.</summary>
    private void AnswerStatus(Func<string> compose)
    {
        SetStatus(compose);
        _statusHold.Hold(AnswerHold);
    }

    /// <summary>An answer that cannot be composed again. Each call site says why, with a "// fixed:" comment.</summary>
    private void AnswerFixedStatus(string text)
    {
        ShowFixedStatus(text); // fixed: the caller's reason stands
        _statusHold.Hold(AnswerHold);
    }

    /// <summary>
    /// Take the slot along with the busy ring, the Stop button, and the cancellation source, or
    /// refuse and say what is in the way.
    ///
    /// <para>The slot is claimed LAST, after everything that can throw. <see cref="IsBusy"/> and
    /// <see cref="IsCancellable"/> are <c>[ObservableProperty]</c> setters that raise PropertyChanged
    /// synchronously into x:Bind handlers; a throw there with the slot already taken would strand it
    /// for the session and silently disable every long action until restart. Claimed last, a throw
    /// leaves it free.</para>
    /// </summary>
    private bool TryBeginLongOp(CancellationTokenSource cts, string what)
    {
        if (RefuseIfLongOpRunning()) return false;
        IsBusy = true;
        _longOpCts = cts;
        IsCancellable = true;
        _longOp.TryClaim(what);
        // A run actually starting supersedes whatever answer was on the line — including a refusal
        // from a moment ago, which is now stale news about a slot that just changed hands.
        _statusHold.Clear();
        return true;
    }

    /// <summary>Release the slot and the state it governs. Belongs in the <c>finally</c> of whatever
    /// claimed it, so every exit — normal, cancelled, or thrown — hands it back.</summary>
    private void EndLongOp()
    {
        _longOp.Release();
        IsCancellable = false;
        _longOpCts = null;
        IsBusy = false;
    }

    /// <summary>The sentence that names the long operation running now, or null when none runs. For a request from
    /// outside, which must not switch the game under it.</summary>
    public string? LongOpRefusal => _longOp.IsHeld ? _longOp.RefusalMessage : null;

    /// <summary>
    /// Refuse a second long operation, naming the one already running.
    ///
    /// <para>Public because a caller may need to refuse BEFORE it asks the user anything. "Identify
    /// my mods…" opens a downloads-folder prompt first, and <see cref="TryBeginLongOp"/> only runs
    /// once that answer comes back — so without this the user answers a modal and is then told it
    /// was never going to run. <see cref="TryBeginLongOp"/> remains the authority and re-checks.</para>
    /// </summary>
    public bool RefuseIfLongOpRunning()
    {
        if (!_longOp.IsHeld) return false;
        // An ANSWER, not chatter: the run being refused is writing its own counter several times a
        // second, and without the hold it erases this before it can be read — which is precisely how
        // a working guard reads as a dead click.
        // The slot's refusal reads its live holder, which is gone once the run ends: keep the sentence as composed.
        AnswerFixedStatus(_longOp.RefusalMessage); // fixed: the slot's sentence names a holder that is gone once the run ends
        return true;
    }

    /// <summary>
    /// Refuse a second run while anything is still working, naming what is in the way when it has a
    /// name.
    ///
    /// <para>Wider than <see cref="RefuseIfLongOpRunning"/>, which reads only the cancellable-long-op
    /// slot. An operation that must NOT be interruptible never claims that slot — it cannot, since
    /// claiming it lights the Stop button — so it is invisible to that check and needs this one.</para>
    ///
    /// <para>Public for the same reason its sibling is: the view has to refuse BEFORE it opens a
    /// dialog, not after the user has filled one in.</para>
    /// </summary>
    public bool RefuseIfBusy()
    {
        if (RefuseIfLongOpRunning()) return true;   // it has a name — use it
        if (!IsBusy) return false;
        AnswerStatus(() => Loc.Get("MainVm_BusyWait"));
        return true;
    }

    /// <summary>Stop the running long operation. Safe at any moment: the run it cancels writes
    /// nothing on its own — whatever finished is still handed to the review dialog for approval.</summary>
    public void CancelLongOperation()
    {
        var cts = _longOpCts;
        if (cts is null) return;
        SetStatus(() => Loc.Get("MainVm_Stopping"));
        // The run that owns this source can finish and dispose it between the read above and the
        // call below — Stop losing that race must be a no-op, not an error on screen. Only the
        // disposed case is absorbed; anything else still surfaces.
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LaunchHintVisibility))]
    public partial bool LaunchNeedsAttention { get; set; }

    public Visibility LaunchHintVisibility => LaunchNeedsAttention ? Visibility.Visible : Visibility.Collapsed;

    // Steam updated this game since we last recorded its build — installed mods may need rechecking.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SteamBuildWarningVisibility))]
    public partial bool SteamBuildChanged { get; set; }

    [ObservableProperty] public partial string SteamBuildMessage { get; set; } = "";

    // The live build to re-baseline to when the user dismisses the warning.
    private string? _pendingSteamBuild;

    public Visibility SteamBuildWarningVisibility => SteamBuildChanged ? Visibility.Visible : Visibility.Collapsed;

    // A17. A version-locked loader older than the game's executable, not yet marked checked against it.
    [ObservableProperty] public partial string? StaleLoaderMessage { get; set; }

    /// <summary>Patch Day: live DLL mods whose own logs say they failed after the game's last update
    /// (<see cref="BrokenModLogs"/>). Null when none. The rows behind it are in <see cref="_brokenMods"/>.</summary>
    [ObservableProperty] public partial string? BrokenOnUpdateMessage { get; set; }
    private IReadOnlyList<BrokenMod> _brokenMods = Array.Empty<BrokenMod>();

    /// <summary>What broke, second slice: the LAST GOOD chip's offer (<see cref="KnownGood.Offer"/>). Only computed for the
    /// game whose last modded launch this session had a loader that did not run (<see cref="_loaderDidNotRunGameId"/>).</summary>
    [ObservableProperty] public partial KnownGoodOffer? LastGoodOffer { get; set; }
    /// <summary>The EDITED chip: a game file 626 replaced, changed in place since under the same Steam build.</summary>
    [ObservableProperty] public partial EditedGameFileOffer? EditedGameFileOffer { get; set; }
    /// <summary>The MISSING chip: a game file a held mod owns is gone from the game folder (an old turn-off left it empty).</summary>
    [ObservableProperty] public partial MissingGameFileOffer? MissingGameFileOffer { get; set; }

    // Plugins.txt games: active plugins whose master isn't turned on. Set once per reload; feeds the strip chip and its action.
    private IReadOnlyList<ModManager.Core.Plugins.MissingMaster>? _missingMasters;
    private string? _loaderDidNotRunGameId;

    // The executable write time "Mark as checked" records.
    private DateTime? _staleLoaderExeUtc;

    // Patch Day (design 2026-10-16). The verdict is derived from the pieces below on every reload and again
    // after a chip action; it belongs to ONE game (the id), so a game switch never shows the last game's chip.
    private PatchDayVerdict? _patchDayVerdict;
    private string? _patchDayVerdictGameId;
    private StaleLoaderReport _patchDayReport = StaleLoaderReport.None;
    private string? _patchDayLiveBuild;

    // Detection, persistence and the automatic restore point live in the shared detector, which the library
    // home's Play click also runs; its in-flight set keeps the two from capturing one game twice.
    private readonly Services.PatchDayDetector _patchDay;

    // One-shot hand-off from the library home: Play opened this game because a patch is waiting on a choice.
    // Consumed once, at the end of the load that follows, after the reload has computed the real verdict.
    private string? _pendingPatchDayAskGameId;

    // 626's own load-order prefixes on disk (Scanner.PlanUndoLoadOrder), as the LOAD ORDER chip's sentence.
    [ObservableProperty] public partial string? LoadOrderPrefixMessage { get; set; }

    // True when those prefixes break the game (a plugin game) rather than order it.
    private bool _loadOrderPrefixBreaks;

    // True when Undo can take none of them off (every one collides or sits in an owned mirror).
    private bool _loadOrderPrefixStuck;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoopHintVisibility))]
    public partial bool CoopLauncherMissing { get; set; }

    public Visibility CoopHintVisibility => CoopLauncherMissing ? Visibility.Visible : Visibility.Collapsed;

    // MP-safety summary: how many enabled mods read as not-co-op-safe (Risky or SP-only). Non-blocking.
    private int MpRiskyEnabledCount => _allRows.Count(m => m.Enabled && m.EffectiveMp is MpRisk.Risky or MpRisk.SpOnly);
    public Visibility MpWarningVisibility => MpRiskyEnabledCount > 0 ? Visibility.Visible : Visibility.Collapsed;
    public string MpWarningText
    {
        get { var n = MpRiskyEnabledCount; return Loc.Plural("MainVm_MpWarning", n); }
    }
    private void NotifyMpWarning() { OnPropertyChanged(nameof(MpWarningVisibility)); OnPropertyChanged(nameof(MpWarningText)); RebuildStateChips(); }

    // Game-level ban-risk banner: resolved live from the whole game (Steam id, manifest id, compiled floor) via
    // BanRiskCatalog.Effective, distinct from the per-mod co-op-desync MpWarning above. Shows for high and
    // medium; stays visible even after the enable gate is acked (the risk is never hidden) and
    // covers the dropped-live-pak case the gate can't see. Recomputed on the same notify as
    // MpWarning when the active game changes.
    public Visibility BanRiskWarningVisibility =>
        _ctx is not null && BanRiskCatalog.Effective(_ctx.Game) >= GameBanRisk.Medium ? Visibility.Visible : Visibility.Collapsed;
    public string BanRiskWarningText => Loc.Get("MainVm_BanRiskWarning");
    private void NotifyBanRiskWarning() { OnPropertyChanged(nameof(BanRiskWarningVisibility)); OnPropertyChanged(nameof(BanRiskWarningText)); }

    // ---------------------------------------------------------------------------------------------
    // The game-state strip (wave 7)
    //
    // These states used to render in EIGHT places across TWO registers: four full-width banners above
    // the mod list, in declaration order, and four inline warnings wedged into the command bar's right
    // cluster beside the theme picker. So the weights ran backwards against consequence — the one
    // warning whose cost lands outside this machine was the smallest thing on the screen, and "another
    // tool has files in a folder" took a full-width bar and pushed the mods down.
    //
    // One strip now, one chip per condition, ordered by GameStateStrip.For — which lives in Core under
    // test, because the ranking is the arguable part and XAML declaration order is not an argument.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Raised when a chip's action button is pressed. The view owns the dialogs, so the
    /// view-model states WHAT was asked for and MainWindow decides what that opens.</summary>
    public event Action<string>? StateChipActionRequested;

    public ObservableCollection<GameStateChipViewModel> StateChips { get; } = new();

    public Visibility StateStripVisibility => StateChips.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Session dismissals, by chip id. Cleared when the active game changes — a dismissal is
    /// about THIS game's state, and carrying it to the next game would hide a fact the user has not
    /// seen yet.</summary>
    private readonly HashSet<string> _dismissedChips = new(StringComparer.Ordinal);

    // The main window's one onboarding hint slot (docs/superpowers/specs/2026-12-07-onboarding-design.md).
    private readonly HintsService _hints;
    // The game a mod was just turned on in. Keyed by game, not cleared on every _ctx assignment: _ctx is
    // reassigned on every reload, including the one that follows the toggle, so clearing it there would
    // wipe the flag before the hint was ever picked. A different game means the moment has passed.
    private string? _justEnabledGameId;

    [ObservableProperty] public partial FirstRunHint? MainHint { get; set; }

    public void RefreshHint()
    {
        if (_ctx is null) { MainHint = null; return; }
        if (!string.Equals(_justEnabledGameId, _ctx.Game.Id, StringComparison.Ordinal)) _justEnabledGameId = null;
        MainHint = HintPicker.ForMain(new HintContext
        {
            ManagedGames = 1,
            // A dismissed BAN RISK chip is still a ban-risk game: dismissing the chip is not learning what it means.
            HasBanRiskChip = StateChips.Any(c => c.Id == HintIds.BanRisk) || _dismissedChips.Contains(HintIds.BanRisk),
            BanRiskAsksFirst = BanRiskCatalog.Effective(_ctx.Game) == GameBanRisk.High,
            LoaderName = _allRows.FirstOrDefault(r => r.Mod.IsLoader)?.DisplayName,
            JustEnabled = _justEnabledGameId is not null,
        }, _hints.Seen);
    }

    public void DismissHint(string id) => _hints.Dismiss(id);
    private string? _chipsGameId;

    /// <summary>The strip's per-game choices, for a language switch to carry (L8a).</summary>
    internal (string? GameId, string? Expanded, IReadOnlyList<string> Dismissed) ChipState()
        => (_chipsGameId, ExpandedChip?.Id, _dismissedChips.ToArray());

    private string? _carriedExpanded;

    /// <summary>Put back the carried dismissals and expansion, only for the game they were made on.</summary>
    internal void RestoreChips(string? gameId, IReadOnlyList<string> dismissed, string? expanded)
    {
        if (gameId is null || !string.Equals(gameId, _ctx?.Game.Id, StringComparison.Ordinal)) return;
        _chipsGameId = gameId;
        _dismissedChips.UnionWith(dismissed);
        _carriedExpanded = expanded;
        RebuildStateChips();
    }

    /// <summary>The chip whose sentence is showing. Defaults to the most severe one, so the highest-
    /// consequence line reads as a full sentence with no interaction — which is the whole point of
    /// the wave.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateDetailVisibility))]
    [NotifyPropertyChangedFor(nameof(StateDetailText))]
    [NotifyPropertyChangedFor(nameof(StateDetailActionLabel))]
    [NotifyPropertyChangedFor(nameof(StateDetailActionVisibility))]
    [NotifyPropertyChangedFor(nameof(StateDetailSecondaryActionLabel))]
    [NotifyPropertyChangedFor(nameof(StateDetailSecondaryActionVisibility))]
    [NotifyPropertyChangedFor(nameof(StateDetailTertiaryActionLabel))]
    [NotifyPropertyChangedFor(nameof(StateDetailTertiaryActionVisibility))]
    [NotifyPropertyChangedFor(nameof(StateDetailDismissVisibility))]
    [NotifyPropertyChangedFor(nameof(StateDetailAccent))]
    public partial GameStateChipViewModel? ExpandedChip { get; set; }

    public Visibility StateDetailVisibility => ExpandedChip is null ? Visibility.Collapsed : Visibility.Visible;
    public string StateDetailText => ExpandedChip?.Detail ?? "";
    public string StateDetailActionLabel => ExpandedChip?.ActionLabel ?? "";
    public Visibility StateDetailActionVisibility => ExpandedChip?.ActionVisibility ?? Visibility.Collapsed;
    public string StateDetailSecondaryActionLabel => ExpandedChip?.SecondaryActionLabel ?? "";
    public Visibility StateDetailSecondaryActionVisibility => ExpandedChip?.SecondaryActionVisibility ?? Visibility.Collapsed;
    public string StateDetailTertiaryActionLabel => ExpandedChip?.TertiaryActionLabel ?? "";
    public Visibility StateDetailTertiaryActionVisibility => ExpandedChip?.TertiaryActionVisibility ?? Visibility.Collapsed;
    public Visibility StateDetailDismissVisibility => ExpandedChip?.DismissVisibility ?? Visibility.Collapsed;
    public Brush StateDetailAccent => ExpandedChip?.Accent ?? (Brush)Application.Current.Resources["ThemeInk"]; // not-prose: theme resource key

    [RelayCommand]
    private void RunStateChipAction()
    {
        if (ExpandedChip is not null) StateChipActionRequested?.Invoke(ExpandedChip.Id);
    }

    [RelayCommand]
    private void DismissStateChip()
    {
        if (ExpandedChip is null) return;
        DismissChip(ExpandedChip.Id);
    }

    private void SelectChip(GameStateChipViewModel chip)
    {
        foreach (var c in StateChips) c.IsExpanded = ReferenceEquals(c, chip);
        ExpandedChip = chip;
    }

    private void DismissChip(string id)
    {
        _dismissedChips.Add(id);
        RebuildStateChips();
    }

    /// <summary>What holds true for the active game right now, in the shape Core ranks. Every value
    /// here is one the view-model already computed for the old banners — this wave changed where they
    /// render, not how they are decided.</summary>
    private GameStateConditions CurrentConditions() => new()
    {
        BanRisk = _ctx is not null && BanRiskCatalog.Effective(_ctx.Game) >= GameBanRisk.Medium,
        LaunchOptionsNeeded = LaunchNeedsAttention,
        SteppedAside = CurrentLaunchMode == LaunchMode.Vanilla,
        // A13's sentence finally has somewhere to go. Until this wave MissingFrameworksSummary was
        // computed on every reload and bound in no XAML file at all.
        MissingFrameworks = HasMissingFrameworks ? MissingFrameworksSummary : null,
        SetupDrift = SetupNeedsAttention,
        SteamUpdated = SteamBuildChanged,
        SteamMessage = SteamBuildMessage,
        StaleLoader = StaleLoaderMessage,
        BrokenOnUpdate = BrokenOnUpdateMessage,
        LastGood = LastGoodOffer,
        EditedGameFile = EditedGameFileOffer,
        MissingGameFile = MissingGameFileOffer,
        MissingMasters = _missingMasters,
        LoadOrderPrefixed = LoadOrderPrefixMessage,
        LoadOrderPrefixBreaks = _loadOrderPrefixBreaks,
        LoadOrderPrefixStuck = _loadOrderPrefixStuck,
        CoopLauncherMissing = CoopLauncherMissing,
        MpWarning = MpRiskyEnabledCount > 0 ? MpWarningText : null,
        VortexReDeployed = HasReDeployedLocations,
        VortexManaged = HasOwnedLocations,
        // Step 4. A backup was opened on a machine that did not have this game yet, so its contents
        // were held rather than guessed at a path. The game exists now, which is the first moment
        // there is anywhere to put it.
        HeldBackup = HeldForActiveGame is { } h ? ModManager.Core.Transport.PendingRestore.StripDetail(h) : null,
        GameName = _ctx?.Game.GameName,
        // Only this game's verdict: it is computed in the reload, so a game switch reads null until then.
        PatchDay = _ctx is not null && string.Equals(_patchDayVerdictGameId, _ctx.Game.Id, StringComparison.Ordinal)
            ? _patchDayVerdict : null,
    };

    /// <summary>What is being held for the active game, or null. Read fresh rather than cached: it
    /// changes when the user holds something in Settings or puts one back, and both happen while this
    /// view-model is alive.</summary>
    public ModManager.Core.Transport.HeldGame? HeldForActiveGame
        => App.AppHost.Services.GetRequiredService<Services.HeldBackupsService>().For(_ctx?.Game.Id);

    public void RebuildStateChips()
    {
        // A dismissal AND an expansion are both scoped to the game they were made on. Carrying either
        // across a game switch is how the smoke harness caught this wave's own bug: Windrose had its
        // "Steam updated" chip expanded, and opening Palworld — which is ban-risk AND Steam-updated —
        // kept the Steam sentence showing while BAN RISK sat first in the row unread. The one thing
        // this wave exists to prevent, reintroduced by a convenience.
        var gameId = _ctx?.Game.Id;
        var sameGame = string.Equals(gameId, _chipsGameId, StringComparison.Ordinal);
        if (!sameGame)
        {
            _dismissedChips.Clear();
            _chipsGameId = gameId;
        }

        var chips = GameStateStrip.For(_ctx is null ? null : CurrentConditions())
            .Where(c => !_dismissedChips.Contains(c.Id))
            .ToList();

        // Only within the same game does the user's choice of what to read survive a rebuild.
        // A carried expansion (a language switch) counts as the user's choice, once, and still yields to a worse chip.
        // It comes first: by the time RestoreChips rebuilds, LoadAsync has already expanded the default lead.
        var keepExpanded = sameGame ? _carriedExpanded ?? ExpandedChip?.Id : null;
        _carriedExpanded = null;
        StateChips.Clear();
        foreach (var chip in chips)
            StateChips.Add(new GameStateChipViewModel(chip, SelectChip, id => StateChipActionRequested?.Invoke(id), DismissChip));

        // Keep whatever the user had open UNLESS something worse has appeared since. That rule is
        // GameStateStrip.ExpandedFor, in Core under test, because getting it wrong is not a display
        // detail: keeping the open chip unconditionally meant a Danger condition could arrive while a
        // Warning was expanded and the app would go on showing the milder one. Found by uninstalling
        // UE4SS on the rig, and the second time this same "preserve what the user had" convenience
        // produced it - the first was carrying an expansion across a game switch.
        var lead = GameStateStrip.ExpandedFor(chips, keepExpanded) is { } l
            ? StateChips.FirstOrDefault(c => c.Id == l.Id)
            : null;

        ExpandedChip = lead;
        if (lead is not null) foreach (var c in StateChips) c.IsExpanded = ReferenceEquals(c, lead);

        OnPropertyChanged(nameof(StateStripVisibility));
        RefreshHint();
    }

    // The strip is derived state, so it rebuilds wherever its inputs move. These five are
    // [ObservableProperty] fields; the collection-backed ones rebuild at the end of ReloadModsAsync.
    partial void OnSetupNeedsAttentionChanged(bool value) => RebuildStateChips();
    partial void OnSteamBuildChangedChanged(bool value) => RebuildStateChips();
    partial void OnLaunchNeedsAttentionChanged(bool value) => RebuildStateChips();
    partial void OnCoopLauncherMissingChanged(bool value) => RebuildStateChips();
    partial void OnStaleLoaderMessageChanged(string? value) => RebuildStateChips();
    partial void OnBrokenOnUpdateMessageChanged(string? value) => RebuildStateChips();
    partial void OnLastGoodOfferChanged(KnownGoodOffer? value) => RebuildStateChips();
    partial void OnEditedGameFileOfferChanged(EditedGameFileOffer? value) => RebuildStateChips();
    partial void OnMissingGameFileOfferChanged(MissingGameFileOffer? value) => RebuildStateChips();
    partial void OnLoadOrderPrefixMessageChanged(string? value) => RebuildStateChips();

    /// <summary>Set or clear (Auto = null) a mod's MP-compat override, persist it, refresh the badge + summary.</summary>
    public void SetMpOverride(ModRowViewModel row, MpRisk? value)
    {
        if (_ctx is null) return;
        try { MpCompatStore.SetOverride(_ctx.DataDir, row.Mod.Name, value); }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); return; }
        row.MpOverride = value;
        NotifyMpWarning();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LoadOrderVisibility))]
    [NotifyPropertyChangedFor(nameof(NormalBarVisibility))]
    public partial bool IsLoadOrderMode { get; set; }

    /// <summary>True when the active game resolves to no mod lane at all (spec 6a: a STATE, never a
    /// store/engine check) — App-side surfaces (launch menu, drag caption, Play label) that live
    /// outside this VM's private <c>_ctx</c> read this instead of reaching for <c>ModListing</c>
    /// themselves.</summary>
    public bool HasNoModLane => _ctx is not null && ModListing.HasNoModLane(_ctx);

    /// <summary>What the desktop-icons dialog needs for the active game: its context, and whether a Vanilla icon makes
    /// sense (a vanilla Play target exists). Null when there is no active game or its id is outside the registry shape,
    /// so the menu never offers an icon that cannot be made.</summary>
    public (GameContext Ctx, bool HasVanillaTarget)? DesktopIconSource()
        => _ctx is { } c && DesktopIcon.IsGameId(c.Game.Id)
            ? (c, LaunchTargetPicker.Pick(c.Game, LaunchMode.Vanilla, _direct.SeamlessFullyInstalled(c.Game)) is not null)
            : null;

    public Visibility GameVisibility => HasGame ? Visibility.Visible : Visibility.Collapsed;
    // EmptyVisibility (HasGame ? Collapsed : Visible) lived here and drove a TextBlock hard-coded to
    // "No game registered yet". A registered game with zero mods fell straight through it and rendered
    // a blank rectangle. ModListEmptyState answers the whole question now, so there is nothing left
    // for a boolean to say - see FilterEmptyText.
    public Visibility LoadOrderVisibility => IsLoadOrderMode ? Visibility.Visible : Visibility.Collapsed;
    public Visibility NormalBarVisibility => IsLoadOrderMode ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>The handlers this view model hung on singletons, taken back by <see cref="Dispose"/> (L8a).</summary>
    private readonly Subscriptions _hooks = new();

    /// <summary>Take back every handler this view model hung on a singleton (L8a). Late callbacks land on nothing.</summary>
    public void Dispose() => _hooks.Dispose();

    public MainViewModel(LauncherService svc, ModEngineService me2, DirectInjectService direct, ThemeService themes, LudusaviService ludu, NexusService nexus, NexusOAuthService oauth, AvatarService avatars, SteamService steam, AppSettingsService appSettings, NexusUpdatePoll nexusPoll, ModSourceRegistry sources, Services.DiscoveryScanService discovery, Services.ModNameIndexSource nameIndex, Services.PatchDayDetector patchDay, HintsService hints)
    {
        _svc = svc;
        _hints = hints;
        _hooks.Add(_hooks.Guard((_, _) => RefreshHint()), h => _hints.Changed += h, h => _hints.Changed -= h);
        _me2 = me2;
        _direct = direct;
        _themes = themes;
        _ludu = ludu;
        _nexus = nexus;
        _oauth = oauth;
        _avatars = avatars;
        _steam = steam;
        _appSettings = appSettings;
        GroupOption = GroupOptions[0];
        _nexusPoll = nexusPoll;
        _sources = sources;
        _discovery = discovery;
        _nameIndex = nameIndex;
        _patchDay = patchDay;
        _hooks.Add(_hooks.Guard<string, PatchDayRecord?>(OnPatchDayRestorePointSettled),
            h => _patchDay.RestorePointSettled += h, h => _patchDay.RestorePointSettled -= h);
        ThemeOptions = themes.Themes;
        // Restore the user's saved pick (F-080); Default (the flagship) covers first-run, a
        // cleared setting, and a saved id whose theme has since been deleted.
        RestoreThemeSelection(appSettings.ThemeId);

        // A theme saved outside this window (an agent's apply_theme, another launcher window) shows
        // here as it happens, not at the next start (agent-access law 10).
        _hooks.Add(_hooks.Guard((_, _) => _dispatcherQueue?.TryEnqueue(() => { if (!_hooks.IsDisposed) OnThemeSavedElsewhere(); })),
            h => appSettings.ThemeSavedElsewhere += h, h => appSettings.ThemeSavedElsewhere -= h);
        appSettings.WatchForOutsideChanges();
    }

    private bool _restoringTheme;

    /// <summary>Select the theme for a saved id without saving it again or warning about it: the
    /// startup restore, a Settings reload, and a pick saved outside this window. The gate keeps these
    /// from PERSISTING: first-run must not pin the current default as if the user chose it, and a
    /// transiently unreadable user theme must not overwrite a good saved id with the fallback (B4.5
    /// review catch). Only real picks save.</summary>
    private void RestoreThemeSelection(string? savedId)
    {
        _restoringTheme = true;
        try { SelectedTheme = ModManager.Core.Themes.PickActive(ThemeOptions, savedId).Active; }
        finally { _restoringTheme = false; }
    }

    private void OnThemeSavedElsewhere()
    {
        // The saved id as it stands NOW, not when the file event fired: a pick made in this window
        // since then is newer and already showing, and a queued switch must not put the older one back.
        var savedId = _appSettings.ThemeId;
        if (savedId is null || SelectedTheme?.Id == savedId) return;

        // Reload first: an agent may have picked a user theme file this window has not listed yet.
        _themes.Reload();
        ThemeOptions = _themes.Themes;
        RestoreThemeSelection(savedId);
        if (SelectedTheme is not { } showing) return;
        var wanted = savedId;
        var shownId = showing.Id;
        var shownName = showing.Name;
        SetStatus(() => shownId == wanted
            ? Loc.Format("MainVm_ThemeSwitched", shownName)
            : Loc.Format("MainVm_ThemeUnknown", wanted, shownName));
        _outsideThemeStatus = Status;
    }

    // The status line an outside theme change last set. A pick made here afterwards replaces it, or it
    // would go on naming a theme that is no longer showing (PR375 live check).
    private HeldText? _outsideThemeStatus;

    // Segmented Loadout control: the selected segment tints with the theme accent; the others stay
    // transparent so the surrounding Border background shows through. Twin foregrounds keep contrast.
    // Inactive segments return the resource-backed ThemeInk brush directly so theme switches
    // propagate via the in-place color mutation in ThemeService.Set (no extra notify needed for
    // inactive). The active foreground is the resource-backed ThemeBg brush (F-078) — the same
    // bg-on-accent convention every other accent fill uses, re-themed live like ThemeInk.
    private static readonly SolidColorBrush TransparentBrush = new(Colors.Transparent);

    public Brush ShowAllBrush => SegmentBrushFor("all"); // not-prose: loadout mode id
    public Brush ShowMpBrush  => SegmentBrushFor("mp"); // not-prose: loadout mode id
    public Brush ShowSpBrush  => SegmentBrushFor("sp"); // not-prose: loadout mode id
    public Brush ShowAllForeground => SegmentForegroundFor("all"); // not-prose: loadout mode id
    public Brush ShowMpForeground  => SegmentForegroundFor("mp"); // not-prose: loadout mode id
    public Brush ShowSpForeground  => SegmentForegroundFor("sp"); // not-prose: loadout mode id

    private Brush SegmentBrushFor(string mode)
        => string.Equals(ActiveMode, mode, StringComparison.OrdinalIgnoreCase)
            ? (Brush)Application.Current.Resources["ThemeAccent"] // not-prose: theme resource key
            : TransparentBrush;

    private Brush SegmentForegroundFor(string mode)
        => string.Equals(ActiveMode, mode, StringComparison.OrdinalIgnoreCase)
            ? (Brush)Application.Current.Resources["ThemeBg"] // not-prose: theme resource key
            : (Brush)Application.Current.Resources["ThemeInk"]; // not-prose: theme resource key

    partial void OnActiveModeChanged(string value)
    {
        NotifyLoadoutBrushes();
    }

    partial void OnSelectedThemeChanged(Theme? value)
    {
        if (value is not null) _themes.Apply(value);
        if (value is not null && !_restoringTheme) _appSettings.SetThemeId(value.Id); // F-080: real picks survive restart

        // Warn-on-APPLY (F-076): the import-time advisory only fires once; a stored low-contrast
        // theme applied later was silent. Recomputed from the theme itself (derive, don't persist —
        // Este's call), advisory-only, and skipped during the startup restore to keep launch quiet.
        if (value is not null && !_restoringTheme)
        {
            if (_outsideThemeStatus is not null && ReferenceEquals(Status, _outsideThemeStatus)) { var name = value.Name; SetStatus(() => Loc.Format("MainVm_ThemeApplied", name)); }
            _outsideThemeStatus = null;
            var contrast = ModManager.Core.Themes.ContrastReport(value);
            if (contrast.Count > 0)
            {
                // The report is composed from the theme, so the composer asks it again in the language of the moment.
                var theme = value;
                SetStatus(() =>
                {
                    var report = ModManager.Core.Themes.ContrastReport(theme);
                    return report.Count == 0 ? "" : CoreText.Sentences(Loc.Format("MainVm_ThemeReadability", theme.Name, report[0]),
                        report.Count > 1 ? Loc.Plural("MainVm_ThemeMorePairs", report.Count - 1) : "");
                });
            }
        }
        // Inactive-segment foreground uses the resource-backed ThemeInk brush, so its color tracks
        // the theme via ThemeService.Set's in-place mutation. The ACTIVE segment's brush is
        // ThemeAccent (also resource-backed) - same story. We still re-notify so any caller that
        // wraps the brush (binding helpers, etc.) sees a fresh reference, and so the active-mode
        // tint re-paints immediately on theme switch.
        NotifyLoadoutBrushes();
        OnPropertyChanged(nameof(SelectedThemeName));
    }

    /// <summary>The active theme's display name (or a placeholder when none is selected). Drives the
    /// THEME DropDownButton's content label.</summary>
    public string SelectedThemeName => SelectedTheme?.Name ?? Loc.Get("MainVm_ThemeFallback");

    private void NotifyLoadoutBrushes()
    {
        OnPropertyChanged(nameof(ShowAllBrush));
        OnPropertyChanged(nameof(ShowMpBrush));
        OnPropertyChanged(nameof(ShowSpBrush));
        OnPropertyChanged(nameof(ShowAllForeground));
        OnPropertyChanged(nameof(ShowMpForeground));
        OnPropertyChanged(nameof(ShowSpForeground));
    }

    /// <summary>Refresh the theme list after an import and select (apply) the new one.</summary>
    public void OnThemeImported(Theme imported)
    {
        ThemeOptions = _themes.Themes;
        SelectedTheme = ThemeOptions.FirstOrDefault(t => t.Id == imported.Id) ?? imported;
    }

    /// <summary>URI for the title-bar Image. Returns the user avatar if set; otherwise the bundled
    /// icon. Notified when the avatar changes (so the title bar swaps live without restart).</summary>
    public string AppIconSource => _avatars.HasAvatar
        ? new Uri(_avatars.AvatarPngPath).AbsoluteUri
        : "ms-appx:///Assets/icon.ico"; // not-prose: asset URI

    public void NotifyAppIconChanged() => OnPropertyChanged(nameof(AppIconSource));

    /// <summary>Reload the theme list (a new derived theme may have just been imported), preserving
    /// the active selection where possible.</summary>
    public void RefreshThemes()
    {
        _themes.Reload();
        ThemeOptions = _themes.Themes;
        // Reload() rebuilds instances, so this reassign ALWAYS fires the setter even when the id
        // is unchanged — gate it like the startup restore or every Settings close re-persists and
        // re-warns as if the user picked a theme (B5-B8 review, S3).
        RestoreThemeSelection(SelectedTheme?.Id);
    }

    // LoadAsync rebuilds the games dropdown (Games.Clear + repopulate) and is NON-atomic — it awaits
    // mid-rebuild (ReloadModsAsync). Restore fires it TWICE: once from the RegistryChanged event the
    // orchestrator raises via its mid-operation Reload, and once explicitly after restore completes.
    // Two overlapping calls interleave their Clear/repopulate on the UI-bound Games collection and can
    // leave the dropdown with a partial set (live-smoke 2026-05-30: a restore showed only the active
    // game). Serialize: if a load is already in flight, flag one more pass and return; the running loop
    // re-runs after its await, reading the latest registry. The final pass always wins, clean.
    private bool _loading;
    private bool _loadPending;

    public async Task LoadAsync()
    {
        if (_loading) { _loadPending = true; return; }
        _loading = true;
        try
        {
            do
            {
                _loadPending = false;
                var reg = _svc.LoadRegistry();
                _suppressActiveSwitch = true;
                Games.Clear();
                var store = App.AppHost.Services.GetRequiredService<IStoreLibrary>();
                foreach (var g in reg.Games)
                    Games.Add(new GameOption(g.Id, g.GameName)
                    {
                        CoverPath = string.IsNullOrEmpty(g.SteamAppId) ? null : store.ResolveCoverArtPath(g.SteamAppId),
                    });
                var active = Registry.GetActiveGame(reg);
                ActiveGame = active is null ? null : Games.FirstOrDefault(x => x.Id == active.Id);
                _suppressActiveSwitch = false;
                await ReloadModsAsync();
            } while (_loadPending);
        }
        finally { _loading = false; }

        // After the loop, so the verdict is the reload's own and a caller that bounced off _loading never
        // asks early; the outermost load is the one that reaches here with the final state.
        await AskPatchDayIfPendingAsync();
        await LaunchIfPendingAsync();
    }

    partial void OnActiveGameChanged(GameOption? value)
    {
        if (_suppressActiveSwitch || value is null) return;
        // A filter typed for one game must not pre-narrow the next game's first render (F-061).
        // Through the setter, so the box and the list agree while the next game loads: the outgoing
        // game's rows show unfiltered for one in-memory render, never narrowed by a search the
        // now-empty box no longer shows. (This used to write the backing field to skip that render.)
        ModFilterText = "";
        _svc.SetActiveGame(value.Id);
        _ = ReloadModsAsync();
    }

    /// <summary>Reloads running right now (UI thread only). Play reads it through <see cref="PatchDay.PlayMustWait"/>:
    /// a reload switches <c>_ctx</c> first and computes the Patch Day verdict later.</summary>
    private int _reloadsInFlight;

    private async Task ReloadModsAsync()
    {
        _reloadsInFlight++;
        try { await ReloadModsCoreAsync(); }
        finally { _reloadsInFlight--; ReportDamagedFiles(); }
    }

    // #458: a state file that wouldn't parse was set aside (kept as <file>.corrupt-<UTC>), or one that couldn't be
    // read is held so nothing saves over it. Say so once, and leave the full path in the error log.
    private void ReportDamagedFiles()
    {
        var notices = ModManager.Core.Persistence.DamagedFiles.TakeNotices();
        foreach (var n in notices)
            AppDiagnostics.Log("damaged-file", $"{ModManager.Core.Persistence.DamagedFiles.SentenceEnglish(n)} ({n.AsidePath ?? n.Path})"); // not-prose: log line, English by design
        if (notices.Count > 0) { var last = notices[^1]; AnswerStatus(() => ModManager.Core.Persistence.DamagedFiles.Sentence(last)); }
    }

    private async Task ReloadModsCoreAsync()
    {
        _ctx = _svc.ActiveContext();
        HasGame = _ctx is not null;
        if (_ctx is null)
        {
            Mods.Clear();
            _allRows = Array.Empty<ModRowViewModel>(); // no ghost rows through the filter (F-015/S7)
            ModFilterText = "";
            RefreshEmptyState(0, 0);
            GameRootText = "";
            SetStatus(() => Loc.Get("MainVm_NoGameAdd"));
            MissingFrameworks.Clear();
            StripMissingFrameworks = Array.Empty<FrameworkDep>();
            _presences = Array.Empty<FrameworkPresence>();
            OnPropertyChanged(nameof(HasMissingFrameworks));
            OnPropertyChanged(nameof(MissingFrameworksSummary));
            Tools.Clear();
            MissingTools.Clear();
            Loaders.Clear();
            FrameworkRows.Clear();
            OwnedLocations.Clear();
            ReDeployedLocations.Clear();
            SetupNeedsAttention = false; // collapse the setup banner when no game is active
            SteamBuildChanged = false; // collapse the build-update banner when no game is active
            StaleLoaderMessage = null;
            BrokenOnUpdateMessage = null;
            _brokenMods = Array.Empty<BrokenMod>();
            LastGoodOffer = null;
            EditedGameFileOffer = null;
            MissingGameFileOffer = null;
            _missingMasters = null;
            LoadOrderPrefixMessage = null;
            OnPropertyChanged(nameof(HasTools));
            OnPropertyChanged(nameof(HasMissingTools));
            OnPropertyChanged(nameof(HasLoaders));
            OnPropertyChanged(nameof(ToolsRowVisible));
            OnPropertyChanged(nameof(ToolsEmptyHintVisibility));
            OnPropertyChanged(nameof(HasInstalledFrameworks));
            OnPropertyChanged(nameof(HasOwnedLocations));
            OnPropertyChanged(nameof(HasReDeployedLocations));
            OnPropertyChanged(nameof(OwnedBannerVisibility));
            OnPropertyChanged(nameof(ReDeployedBannerVisibility));
            OnPropertyChanged(nameof(CatalogAvailable));
            OnPropertyChanged(nameof(CatalogVisibility));
        NotifyBrowse();
            NotifyBrowse();
            OnPropertyChanged(nameof(CatalogBrowseAvailable));
            OnPropertyChanged(nameof(CatalogBrowseVisibility));
            OnPropertyChanged(nameof(CatalogDetailAvailable));
            OnPropertyChanged(nameof(CatalogDetailVisibility));
            OnPropertyChanged(nameof(CatalogActionsAvailable));
            OnPropertyChanged(nameof(CatalogActionsVisibility));
            RebuildStateChips();
            return;
        }
        // Save/restore, never a bare `false`. This reload is routinely NESTED inside a longer
        // operation that raised the ring itself — the unified identify run reloads between passes,
        // and so does every apply that writes metadata. A nested callee must not lower a ring it
        // did not raise: doing so left the run's longest await (the pass-4 name search) rendering
        // as idle. Restoring the prior value makes a reload transparent to whatever composes it,
        // which is why this belongs here rather than as a re-assert at each call site.
        var wasBusy = IsBusy;
        IsBusy = true;
        try
        {
            // Four worlds: Mod Engine 2 games read their mods from the config; FromSoft games
            // without ME2 are direct-inject (loose files next to the exe) — toggled by name, never
            // deleted; loose-root (decima) games list from the game root via LooseRootListing;
            // everything else is a filesystem scan via the proven Scanner pipeline.
            // The lane, worked out once per list: the branches below and every row's uninstall rule.
            var listingLane = ModListing.MechanismFor(_ctx!.Game, _ctx);
            var directInject = listingLane == ListingMechanism.DirectInject;
            var looseRoot = listingLane == ListingMechanism.LooseRoot;
            // Scanner-world only: migrate the data dir, then list, then persist the auto-seeded
            // classification — exactly the two writes the old scanner branch did. The shared
            // read-only resolver (used by the agent-access MCP too) performs neither. Loose-root
            // rows aren't scanner rows — persisting a classification for them would seed garbage
            // entries keyed by detector names.
            if (!ConfigBacked && !directInject && !looseRoot)
                await Scanner.MigrateDataDirAsync(_ctx);
            // One read-only listing path shared with the MCP: dispatch by engine (ME2 / direct-inject /
            // scanner) + merge metadata.json. See ModManager.Core.ModListing.Resolve. The metadata
            // merge is load-bearing: without it, Nexus / CurseForge entries written by
            // Md5IdentifyArchivesAsync / RefreshMetadataByNameAsync never reach the displayed fromsoft rows.
            IReadOnlyList<Mod> list = ModListing.Resolve(_ctx.Game);
            if (!ConfigBacked && !directInject && !looseRoot)
                Scanner.PersistClassification(_ctx, list);

            // Direct-inject mods can be toggled (reversible move) but not uninstalled here.
            // Order rows so variant-family members (same mod page / _Nx base) sit together, and mark
            // the members of a multi-variant family so the row shows a VARIANT chip. Toggles stay
            // per-row (the user enables as many as they want; disabling holds, never re-downloads).
            var mpOverrides = MpCompatStore.Load(_ctx.DataDir);
            // Refresh missing-framework state BEFORE building rows — the per-row chip reads from
            // MissingFrameworks at row-construction time. The notify pings further down keep the
            // banner binding fresh; this just lifts the source of truth to where rows see it.
            MissingFrameworks.Clear();
            // One probe, both readings: the missing list the chips key off, and the per-component
            // detail the banner sentence needs. Two calls would be two walks of the same disk.
            // The stash, so a loader Play vanilla set aside reads as held, not missing (2026-11-09 smoke).
            _presences = FrameworkDeps.Check(_ctx, VanillaStashStore.Load(_ctx.DataDir));
            foreach (var presence in _presences.Where(p => !p.IsPresent))
                MissingFrameworks.Add(presence.Dep);
            // Load direct-inject mod config-path overrides once. The resolver consults these to
            // pick a user-chosen path over the catalog default when set. Empty overrides for the
            // common case (no per-user customization) — no disk hit if file missing.
            var directInjectOverrides = ModManager.Core.Catalog.DirectInjectConfigOverrides.Load(_ctx.DataDir);
            // Per-game metadata, loaded once for the loop. The endorse heart needs the Nexus mod id, which
            // lives on the persisted ModMeta (not the in-memory Mod), so each row resolves it from here via
            // the same deterministic resolver the endorse write uses — keeping the displayed key and the
            // written key in lockstep.
            var metaByKey = Scanner.LoadMetadata(_ctx);
            var rows = new List<ModRowViewModel>();
            // The frameworks the rows' own chips name, so the strip says only what a mod actually needs.
            var neededByRows = new HashSet<string>(StringComparer.Ordinal);
            // B4: the other folders this game's mods also write to (from the manifest), read once per
            // reload. Each row says which of them turn on and off with it, from the same Core selection
            // the toggle makes, and a turned-off row names the folders held for it.
            var extraTrees = Scanner.ExtraTreeRowsFor(_ctx);
            // A multi-variant family (e.g. Faster Ships 5x/10x/20x) collapses to ONE row whose levels
            // are inline toggle chips; a singleton renders as a normal row. Build in variant-group order;
            // OrderAndStampSections then orders + sections per Grouping.
            foreach (var fam in VariantGroups.Group(list))
            {
                var rep = fam.Members[0]; // representative carries the row's name/description/metadata
                var folderAbs = rep.IsFolder
                    ? System.IO.Path.Combine(Scanner.LocByName(rep.Location, _ctx!).Abs, rep.Name)
                    : "";
                // .ini files for the row's pencil icon. Two branches:
                //   - Direct-inject rows (Location == "direct-inject"): no folderAbs to glob;
                //     pull from KnownDirectInjectMod.Catalog.ConfigPaths via the resolver, with
                //     per-user overrides applied. Resolver returns only paths that exist on disk
                //     so the icon stays hidden when the catalog default isn't installed.
                //   - Folder-tracked rows: existing recursive *.ini glob, capped at 20 so a
                //     pathological folder doesn't stall reload.
                IReadOnlyList<string> iniFiles = Array.Empty<string>();
                // Wave 9: the DECLARED paths too, not just the resolved ones. Resolve returns only
                // files that exist, so a row would offer "override this path" exactly when the path was
                // already right - the one case where nobody needs it.
                var declaredConfig = ("", (IReadOnlyList<string>)Array.Empty<string>());
                if (rep.Location == "direct-inject") // not-prose: location id matched by code
                {
                    iniFiles = ModManager.Core.Catalog.DirectInjectModConfigResolver
                        .Resolve(rep.Name, _ctx.GameRoot, directInjectOverrides);
                    declaredConfig = ModManager.Core.Catalog.DirectInjectModConfigResolver.Declared(rep.Name);
                }
                else if (!string.IsNullOrEmpty(folderAbs) && Directory.Exists(folderAbs))
                {
                    try
                    {
                        iniFiles = Directory.EnumerateFiles(folderAbs, "*.ini", SearchOption.AllDirectories) // not-prose: file pattern
                            .Take(20)
                            .ToArray();
                    }
                    catch { /* leave empty on enumerate failure */ }
                }
                // ModId is a stable slug from the family display name — same row across reloads
                // gets the same INI-history bucket. Falls back to the mod's Name when DisplayName
                // would slug to empty (e.g. all-symbol titles).
                var displayName = !string.IsNullOrEmpty(rep.DisplayName) ? rep.DisplayName : rep.Name;
                var modId = Slugify(displayName);
                if (string.IsNullOrEmpty(modId)) modId = Slugify(rep.Name);
                var options = fam.IsMulti
                    ? (IReadOnlyList<VariantOptionVM>)fam.Members
                        .Select(m => new VariantOptionVM(
                            m.Name,
                            string.IsNullOrEmpty(m.Variant) ? m.Name : m.Variant!.ToUpperInvariant(),
                            m.Enabled,
                            !m.ReadOnly || m.Loader is "ue4ss" or "bepinex")) // not-prose: loader ids
                        .ToList()
                    : System.Array.Empty<VariantOptionVM>();
                // Row-level missing-framework chip. FromSoft has two candidates and each row only
                // needs ONE of them: folder mods need Mod Engine 2, direct-inject mods need Elden
                // Mod Loader. Critically there's NO cross-fallback — if a direct-inject row's ELM
                // is satisfied, we don't show "NEEDS Mod Engine 2" instead (direct-inject mods
                // don't load through ME2). Single-framework engines (UE4SS / BepInEx / SMAPI /
                // Forge-Fabric) just show whatever's first in MissingFrameworks.
                FrameworkDep? primaryMissing;
                if (_ctx.Game.Engine == "fromsoft") // not-prose: engine id
                {
                    var needs = FrameworkApplicability.FromSoftRowNeeds(rep);
                    primaryMissing = needs is null ? null : MissingFrameworks.FirstOrDefault(d => d.Name == needs);
                }
                else
                {
                    primaryMissing = MissingFrameworks.FirstOrDefault();
                    // UE4SS is needed only by Lua/script mods + Blueprint LogicMods paks — not plain
                    // content paks (Witchfire, and ~mods/paks-root content mods generally). Drop the
                    // chip for a row that doesn't need it so we stop falsely flagging content paks.
                    if (primaryMissing?.Name == "UE4SS") // not-prose: framework name matched by code
                    {
                        var locPath = Scanner.LocByName(rep.Location, _ctx!).Abs;
                        if (!FrameworkApplicability.ModNeedsUe4ss(rep, locPath))
                            primaryMissing = null;
                    }
                }
                if (primaryMissing is not null) neededByRows.Add(primaryMissing.Name);
                // A direct-inject mod that brings its own proxy (Seamless ships ersc.dll, ReShade
                // ships its own) doesn't truly need Elden Mod Loader — soften the hint from red
                // "NEEDS" to amber "MAY NEED" so we don't drive an unnecessary loader install.
                var selfProvidesProxy = primaryMissing?.Name == "Elden Mod Loader" // not-prose: framework name matched by code
                    && ModManager.Core.Catalog.KnownDirectInjectMod.Catalog.Any(
                        k => k.SelfProvidesProxy && (k.DisplayName == rep.Name || k.DisplayName == rep.Base));
                // Loose-root rows: never uninstallable here (we never delete loose files in the
                // game root — same law as direct-inject), and the disabled-but-unrestorable
                // sentinel (corrupt/missing __626mod.json sidecar) can't be toggled — there's
                // nothing safe to restore, so its switch renders disabled. A loose-root row honors
                // ReadOnly strictly (a Vortex/MO2-owned root stays read-only until takeover — the
                // scanner world's semantics; loose rows have no loader-manifest escape), with NO
                // IsLoader bypass: that escape stays only for the fromsoft direct-inject lane.
                var unrestorable = LooseRootListing.IsUnrestorable(rep);
                var looseRow = rep.Location == LooseRootListing.LooseRootLocation;
                rows.Add(new ModRowViewModel(rep,
                    canToggle: !unrestorable && (looseRow
                        ? !rep.ReadOnly
                        : rep.IsLoader || !rep.ReadOnly || rep.Loader is "ue4ss" or "bepinex"), // not-prose: loader ids
                    canUninstall: ModUninstall.Refusal(listingLane, rep) is null)
                {
                    ReadmeFilePath = Scanner.ReadmePathFor(rep.Name, _ctx!),
                    MpOverride = mpOverrides.TryGetValue(rep.Name, out var o) ? o : null,
                    ModFolderAbs = folderAbs,
                    IniFiles = iniFiles,
                    DirectInjectModId = declaredConfig.Item1,
                    DirectInjectConfigRelPaths = declaredConfig.Item2,
                    ModId = modId,
                    VariantOptions = options,
                    MissingFrameworkName = primaryMissing?.Name ?? "",
                    MissingFrameworkUrl = primaryMissing?.GetUrl,
                    MissingFrameworkNote = primaryMissing?.Note ?? "",
                    LoaderHintIsSoft = selfProvidesProxy,
                    // The endorse heart needs a resolved Nexus mod id (the write key), a live connection,
                    // AND a loaded Nexus source plugin (the heart routes through IModSource.SetEndorsedAsync,
                    // so it's absent on the STORE flavor / zero-plugins path). All captured at row build,
                    // fresh every rescan, no per-row notify.
                    NexusModId = metaByKey.TryGetValue(rep.Name, out var repMeta)
                        ? NexusRefresh.ResolveModId(repMeta)
                        : null,
                    NexusConnected = NexusActionsAvailable,
                    AlsoIn = extraTrees.TextFor(rep),
                });
            }
            OrderAndStampSections(rows);
            NotifyMpWarning();
            NotifyBanRiskWarning();
            GameRootText = _ctx.GameRoot;
            // LaunchOptions.NeedsAttention fires on Steam App ID alone — it doesn't know what's
            // installed. For Elden Ring, the only recommended option is the anti-cheat OFF swap,
            // which only matters for users WITHOUT Seamless Co-op. When Seamless is fully wired
            // (mod files + launcher both present), the user doesn't need the vanilla anti-cheat
            // toggle — Seamless brings its own bypass. Suppress the toolbar warning then.
            LaunchNeedsAttention = LaunchOptions.NeedsAttention(_ctx.Game.SteamAppId)
                && !_direct.SeamlessFullyInstalled(_ctx.Game);
            CoopLauncherMissing = _direct.SeamlessNeedsLauncher(_ctx.Game);

            // Build-id watch: warn when Steam updated this game since we last recorded its build. First sight
            // records the baseline silently; the pure comparator decides. _steam.InstalledGames() is a local
            // Steam scan (no network) and matches the active game by app id.
            var liveBuild = InstalledGameMatch.ByAppId(_steam.InstalledGames(), _ctx.Game.SteamAppId)?.BuildId;
            switch (SteamBuildCheck.Evaluate(_ctx.Game.LastKnownSteamBuildId, liveBuild))
            {
                case SteamBuildStatus.NoBaseline:
                    _svc.SetSteamBuildBaseline(_ctx.Game.Id, liveBuild);
                    _ctx.Game.LastKnownSteamBuildId = liveBuild;
                    SteamBuildChanged = false;
                    break;
                case SteamBuildStatus.Updated:
                    _pendingSteamBuild = liveBuild;
                    SteamBuildMessage = Loc.Format("MainVm_SteamUpdated", _ctx.Game.GameName);
                    SteamBuildChanged = true;
                    break;
                default: // Unchanged / Unknown
                    SteamBuildChanged = false;
                    break;
            }

            // A17. The version-locked loaders' file dates against the game's executable. Off the UI thread:
            // it lists the executables in every probe root, and this reload runs on every toggle.
            var loaderCtx = _ctx;
            var stale = await Task.Run(() => StaleLoaders.Find(loaderCtx));
            _staleLoaderExeUtc = stale.Loaders.Count > 0 ? stale.GameExeUtc : null;
            StaleLoaderMessage = stale.Summary(loaderCtx.Game.LoaderCheckedExeUtc);

            // Patch Day: DLL mods whose own logs say they failed after the update (read-only, off the UI thread; a
            // log can be megabytes, so only its tail is read). Direct-inject only: that is the lane with mods\<Mod>\.
            // No executable found means no date to tie a failure to (the report's date is then default, year 1).
            DateTime? exeUtc = stale.ExeUtcIfFound;
            _brokenMods = directInject
                ? await Task.Run(() => BrokenModLogs.Find(DirectInjectListing.PlayFolder(loaderCtx.GameRoot), exeUtc))
                : Array.Empty<BrokenMod>();
            BrokenOnUpdateMessage = BrokenModLogs.Summary(_brokenMods, exeUtc);

            // What broke, second slice: recomputed on every reload, so a toggle that makes going back a no-op clears it.
            LastGoodOffer = await Task.Run(() => LastGoodOfferFor(loaderCtx, exeUtc));

            // A game file 626 replaced and the user since edited in place (regulation.bin): the way back to the game's
            // original, offered only under the build 626 placed it under. Read-only; hashes the file, so off the UI thread.
            EditedGameFileOffer = directInject
                ? await Task.Run(() => EditedGameFile.Offer(loaderCtx.Game, liveBuild))
                : null;
            // A game file an old turn-off left missing (regulation.bin before #418): the game can't start until it's back.
            MissingGameFileOffer = directInject
                ? await Task.Run(() => MissingGameFile.Offer(loaderCtx.Game))
                : null;
            // Skyrim SE / Fallout 4 / Starfield: an active plugin whose master isn't on. One scan per reload,
            // never per chip render. A chip must never break a reload, so any failure reads as none.
            try
            {
                _missingMasters = ModManager.Core.Plugins.PluginsTxtSync.InScope(loaderCtx)
                    ? await Scanner.FindMissingMastersAsync(loaderCtx)
                    : null;
            }
            catch (Exception e) { AppDiagnostics.Log("missing-masters", e); _missingMasters = null; } // not-prose: log line, English by design

            // Patch Day. While mods are stepped aside a live scan sees no loaders (their proxies sit in holding
            // folders), so the verdict reads the stash's named proxies by their held files' dates instead (D7).
            // The UPDATED and OLD LOADER paths above keep their behavior; the strip hides them while this shows.
            await EvaluatePatchDayAsync(loaderCtx, liveBuild, stale);

            // 626's own load-order prefixes, on any game: the only way to see them, and to take them off.
            // Off the UI thread for the same reason — it lists every mod folder and runs on every toggle.
            var undoPlan = await Task.Run(() => Scanner.PlanUndoLoadOrder(loaderCtx));
            _loadOrderPrefixBreaks = LoadOrderSupport.IsPluginGame(loaderCtx.Game.Engine, loaderCtx.DeclaredExts);
            _loadOrderPrefixStuck = undoPlan.Stuck;
            LoadOrderPrefixMessage = undoPlan.IsEmpty ? null : undoPlan.Describe(_loadOrderPrefixBreaks);
            if (directInject)
                // Direct-inject IS a complete setup, not a missing-feature state. The earlier copy
                // read as "you don't have Mod Engine 2 (you should)" — which is wrong; for a
                // Seamless Co-op / EML stack, ME2 actively conflicts. Name what's running so the
                // user knows they're fine, and present ME2 as one path among others, not the goal.
            {
                var detected = list.Count;
                SetStatus(() => detected > 0
                    ? Loc.Plural("MainVm_Detected", detected)
                    : Loc.Get("MainVm_NoModsYet"));
            }
            else UpdateStatus();
            // MissingFrameworks was refreshed above the row loop (the per-row chip reads from it); the strip
            // names only what a row flagged. These notifies keep the bindings in lockstep.
            StripMissingFrameworks = FrameworkApplicability.ForStrip(_ctx.Game.Engine, MissingFrameworks, neededByRows);
            OnPropertyChanged(nameof(HasMissingFrameworks));
            OnPropertyChanged(nameof(MissingFrameworksSummary));

            // Refresh tools collection from the per-game registry. Malformed tools.json doesn't fail
            // the reload — leave the list empty and let the user fix or replace the file.
            Tools.Clear();
            try
            {
                foreach (var t in ToolRegistry.Load(_ctx.DataDir).Tools) Tools.Add(t);
            }
            catch (ModManager.Core.Text.CoreInvalidDataException) { /* malformed tools.json — leave empty */ }

            // Derive missing-tools: catalog entries that apply to this game but aren't installed yet.
            MissingTools.Clear();
            var installedIds = new HashSet<string>(Tools.Select(t => t.ToolId));
            foreach (var known in ToolCatalog.Catalog)
            {
                if (known.Engine != _ctx.Game.Engine) continue;
                if (known.SteamAppId != _ctx.Game.SteamAppId) continue;
                if (installedIds.Contains(known.ToolId)) continue;
                MissingTools.Add(known);
            }

            // Refresh installed frameworks from the per-game registry — surfaced as "how to use"
            // buttons next to Tools. Unreadable manifests are skipped by FrameworkRegistry.List.
            FrameworkRows.Clear();
            foreach (var fw in FrameworkRegistry.List(_ctx.DataDir)) FrameworkRows.Add(new FrameworkRowViewModel(fw));

            // Detect mod loaders installed in the play folder (Mod Engine 2, Seamless Co-op, …)
            // and surface them as "Launch via X" buttons in the tools bar. LoaderScan.Detect is pure
            // File.Exists — no I/O beyond that. On ban-risk games, these are the primary safe path.
            Loaders.Clear();
            var pf = DirectInjectService.PlayFolder(_ctx.Game.GameRoot);
            foreach (var d in LoaderScan.Detect(pf, _ctx.Game))
                Loaders.Add(new DetectedLoaderRow(d.Loader.DisplayName, d.LauncherPath, d.Loader.BanSafe));
            OnPropertyChanged(nameof(HasLoaders));

            // Vortex/MO2 ownership posture per active-game location — drives the "managed by Vortex"
            // banner. Normalize with Path.GetFullPath so the taken-over membership check matches how
            // the Scanner/Core side stores the set (else a taken-over folder silently reads as owned).
            OwnedLocations.Clear();
            ReDeployedLocations.Clear();
            foreach (var loc in _ctx.Locations)
            {
                var res = ToolOwnership.Resolve(System.IO.Path.GetFullPath(loc.Abs), _ctx.TakenOver);
                if (res.State == OwnershipState.Owned) OwnedLocations.Add(loc.Abs);
                else if (res.State == OwnershipState.ReDeployed) ReDeployedLocations.Add(loc.Abs);
            }
            OnPropertyChanged(nameof(HasOwnedLocations));
            OnPropertyChanged(nameof(HasReDeployedLocations));
            OnPropertyChanged(nameof(OwnedBannerVisibility));
            OnPropertyChanged(nameof(ReDeployedBannerVisibility));

            // The predicate, not the whole shape. GameShape.Of rebuilds the scanner context twice more,
            // re-resolves every mod, and computes content roots and alignment — on every toggle, game
            // switch and drop — all to read a two-term boolean the list above already has the inputs
            // for. NeedsAttentionFor is that same predicate in Core, so the banner and the dialog still
            // cannot disagree (GameShapeTests.Banner_predicate_agrees_with_the_dialog_shape).
            SetupNeedsAttention = _ctx is not null && GameShape.NeedsAttentionFor(_ctx, list.Count);

            OnPropertyChanged(nameof(HasTools));
            OnPropertyChanged(nameof(HasMissingTools));
            OnPropertyChanged(nameof(ToolsRowVisible));
            OnPropertyChanged(nameof(ToolsEmptyHintVisibility));
            OnPropertyChanged(nameof(HasInstalledFrameworks));
            // Toggling a mod (especially Seamless) may change which target the Launch button fires.
            // Re-publish the computed properties so the toolbar label tracks state without a manual
            // refresh. Fires after every Toggle / game switch / Redetect that lands in ReloadModsAsync.
            OnPropertyChanged(nameof(EffectiveLaunchTarget));
            OnPropertyChanged(nameof(LaunchButtonLabel));
            OnPropertyChanged(nameof(CurrentLaunchMode));
            OnPropertyChanged(nameof(HasNoModLane));
            // Search and browse gate on the Nexus connection plus the active game's domain; detail and
            // actions gate on the connection plus the plugin's capability. A game switch can change the
            // domain, so recompute them on every row rebuild too, or the buttons never appear on switch.
            OnPropertyChanged(nameof(CatalogAvailable));
            OnPropertyChanged(nameof(CatalogVisibility));
        NotifyBrowse();
            NotifyBrowse();
            OnPropertyChanged(nameof(CatalogBrowseAvailable));
            OnPropertyChanged(nameof(CatalogBrowseVisibility));
            OnPropertyChanged(nameof(CatalogDetailAvailable));
            OnPropertyChanged(nameof(CatalogDetailVisibility));
            OnPropertyChanged(nameof(CatalogActionsAvailable));
            OnPropertyChanged(nameof(CatalogActionsVisibility));

            // Last, because every input the strip reads has settled by here — the framework probe,
            // the Vortex ownership pass, the Steam build compare and the setup predicate all ran above.
            RebuildStateChips();
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = wasBusy; }

        // Debounced Nexus auto-check (once per 24h per game, off the UI hot path). Fire-and-forget:
        // it polls Nexus by mod id for the active game, flags newer versions, and persists — then we
        // reload rows to surface UPDATE chips only if it actually changed something. Self-limiting via
        // the per-game stamp, so the per-toggle re-entry of ReloadModsAsync costs a stamp read + bail.
        // Every failure is swallowed inside MaybePollAsync — it can never break the session.
        if (_ctx is { } ctx)
        {
            _ = AutoCheckNexusUpdatesAsync(ctx);
            // Same debounce shape, different payload: seed the per-game Nexus name index so the
            // discovery sweep's tier-2 match actually has something to match against. Task 7 shipped
            // SeedAsync with no caller ever gating or calling it — ModNameIndexSource.MaybeSeedAsync
            // closes that gap using the exact NexusPollStamp mechanism MaybePollAsync uses, gated on
            // the SAME AutoCheckModUpdates setting MaybePollAsync checks (a user who turned auto-check
            // off shouldn't still get up to 10 catalog requests per game per day for this).
            _ = _nameIndex.MaybeSeedAsync(ctx.DataDir, ctx.Game.Id, NexusDomains.Effective(ctx.Game), _nexus.IsConnected, _appSettings.AutoCheckModUpdates, NexusSource);
        }
    }

    /// <summary>Fire-and-forget debounced Nexus auto-check launched at the tail of a game load. Runs on
    /// the thread-pool (off the UI hot path); if it persisted any newer-version data, it marshals a row
    /// reload back onto the UI thread — but only when the polled game is still the active one (the user
    /// may have switched games while the network call was in flight).</summary>
    private async Task AutoCheckNexusUpdatesAsync(GameContext ctx)
    {
        var changed = await _nexusPoll.MaybePollAsync(ctx, NexusSource, _nexus, _appSettings);
        if (!changed) return;

        void Reload()
        {
            // Don't clobber a different game the user switched to mid-poll.
            if (_ctx is null || !ReferenceEquals(_ctx, ctx)) return;
            _ = ReloadModsAsync();
        }

        if (_dispatcherQueue is { } dq) dq.TryEnqueue(Reload);
        else Reload();
    }

    private void UpdateStatus()
    {
        var enabled = _allRows.Count(m => m.Enabled);
        var total = _allRows.Count;
        SetStatus(() => Loc.Format("MainVm_EnabledCount", enabled, total));
    }

    private static string DropCountsSentence(int updated, int added, int skipped)
        => updated > 0 ? Loc.Format("MainVm_DropCountsKept", updated, added, skipped) : Loc.Format("MainVm_DropCounts", updated, added, skipped);

    /// <summary>The "Identified N on ..." sentence: one whole key per shape, empty when nothing matched.</summary>
    private static string DropIdentifiedSentence(int curseForge, int nexus)
        => (curseForge, nexus) switch
        {
            (> 0, > 0) => Loc.Format("MainVm_DropIdentifiedBoth", curseForge, nexus),
            (> 0, _) => Loc.Format("MainVm_DropIdentifiedCf", curseForge),
            (_, > 0) => Loc.Format("MainVm_DropIdentifiedNexus", nexus),
            _ => "",
        };

    /// <summary>Suffix for the post-drop status line when the active game has a missing framework.
    /// Empty string when nothing's missing. The drop status line gets a sentence, "Heads up: this mod needs X
    /// — get it at &lt;url&gt;.", joined on so the user sees the gap the moment they drop.</summary>
    private string MissingFrameworkDropSuffix() => MissingFrameworkDropSuffixFor(StripMissingFrameworks.FirstOrDefault());

    // Static over the strip's first framework, so a status composer captures it and never the view model.
    private static string MissingFrameworkDropSuffixFor(FrameworkDep? dep)
    {
        // The strip's list, not every framework off disk: a loose DLL dropped on Elden Ring does not need Mod
        // Engine 2, and "this mod needs" it would be false. Both callers reload first, so it is current.
        if (dep is null) return "";
        // Trim the URL to a host-ish form so the status line stays readable. The persistent chip
        // carries the full clickable link; this is the just-dropped callout.
        var host = "";
        try { host = new Uri(dep.GetUrl).Host; } catch { host = dep.GetUrl; }
        return Loc.Format("MainVm_DepHint", dep.Name, host);
    }

    // View toggle: group the list by source (paks / UE4SS installed / bundled), by MP-safety class or by category.
    // The id is the identity; the label is read once per view model, in its language.
    public IReadOnlyList<GroupingOption> GroupOptions { get; } =
        new[] { ModGrouping.Source, ModGrouping.Class, ModGrouping.Category }.Select(g => new GroupingOption(g, GroupingLabel(g))).ToArray();

    [ObservableProperty] public partial GroupingOption? GroupOption { get; set; }

    public ModGrouping Grouping => GroupOption?.Id ?? ModGrouping.Source;

    public void SetGrouping(ModGrouping id) => GroupOption = GroupOptions.First(o => o.Id == id);

    private static string GroupingLabel(ModGrouping g) => g switch
    {
        ModGrouping.Class => Loc.Get("MainVm_GroupByClass"),
        ModGrouping.Category => Loc.Get("MainVm_GroupByCategory"),
        ModGrouping.Source => Loc.Get("MainVm_GroupBySource"),
        _ => Loc.Get("MainVm_GroupBySource"),
    };

    partial void OnGroupOptionChanged(GroupingOption? value)
    {
        // Re-group from the STATE list, never the filtered render list — regrouping while a
        // filter is typed must not collapse _allRows (OrderAndStampSections reassigns it), or
        // Disable-all / play-vanilla silently act on the visible subset (F-015 close-out fix).
        if (_allRows.Count > 0) OrderAndStampSections(_allRows.ToList()); // re-group in place, no rescan
    }

    // Loose-root rows group by mod NATURE (their Class carries the detector's kind), not by the
    // scanner taxonomies — fixed category order: plugins, then shader/addon packages, then the
    // loader proxies the plugins depend on. ReShade's catalog kind is "graphics"; it belongs with
    // shaders. The disabled-but-unrestorable sentinel sinks to its own bottom section so a
    // held-but-orphaned mod stays visible, never mixed in as a healthy row. Applies in every
    // Grouping — the scanner groupings (source / MP class / CF category) are meaningless here.
    private static (int Rank, string Label)? LooseRootSectionOf(Mod m)
    {
        if (LooseRootListing.IsUnrestorable(m)) return (3, Loc.Get("MainVm_SecUnrestorable"));
        if (m.Location != LooseRootListing.LooseRootLocation) return null;
        return (m.Class ?? "").ToLowerInvariant() switch
        {
            "loader" => (2, Loc.Get("MainVm_SecLoaders")), // not-prose: Mod.Class value
            "shaders" or "graphics" => (1, Loc.Get("MainVm_SecShaders")), // not-prose: Mod.Class values
            _ => (0, Loc.Get("MainVm_SecPlugins")),
        };
    }

    // Section key for a mod under the active Grouping. Rank drives top-to-bottom order; Label is the
    // divider text. "By class" uses the MP-safety class (both/sp/mp) we track, not a content category.
    private (int Rank, string Label) SectionOf(Mod m)
    {
        if (LooseRootSectionOf(m) is { } loose) return loose;
        if (Grouping == ModGrouping.Category)
        {
            // UE4SS framework mods aren't on CF/Nexus (no category to fetch) — give them their own
            // bucket so they don't pile into UNCATEGORIZED next to truly unidentified mods.
            if (m.Builtin) return (8000, Loc.Get("MainVm_SecUe4ssBuiltin"));
            var uncategorized = Loc.Get("MainVm_SecUncategorized");
            var c = string.IsNullOrWhiteSpace(m.Category) ? uncategorized : m.Category!.Trim().ToUpperInvariant();
            var rank = string.Equals(c, uncategorized, StringComparison.Ordinal) ? int.MaxValue : 0;
            return (rank, c);
        }
        if (Grouping == ModGrouping.Class)
            return (m.Class ?? "both").ToLowerInvariant() switch // not-prose: Mod.Class value
            {
                "both" => (0, Loc.Get("MainVm_SecWorksInMpSp")), // not-prose: Mod.Class value
                "sp" => (1, Loc.Get("MainVm_SecSinglePlayer")), // not-prose: Mod.Class value
                "mp" => (2, Loc.Get("MainVm_SecMultiplayer")), // not-prose: Mod.Class value
                _ => (3, Loc.Get("MainVm_SecUnclassified")),
            };
        return m.Loader != "ue4ss" ? (0, Loc.Get("MainVm_SecMods")) // not-prose: loader id
            : m.Builtin ? (2, Loc.Get("MainVm_SecBundled"))
            : (1, Loc.Get("MainVm_SecUe4ssScripts"));
    }

    // Order rows by the active grouping (stable OrderBy preserves variant adjacency within a section)
    // and stamp a divider on the first row of each block. Used by reload and the group-by toggle.
    private void OrderAndStampSections(IEnumerable<ModRowViewModel> rows)
    {
        // Stable OrderBy preserves variant adjacency within a section. The ThenBy keys every
        // non-loose row to "" (equal keys keep original order, so scanner rows are untouched) and
        // sorts loose-root rows by display name within their category — category-then-name.
        var ordered = rows
            .OrderBy(r => SectionOf(r.Mod).Rank)
            .ThenBy(r => LooseRootSectionOf(r.Mod) is null ? "" : r.DisplayName,
                StringComparer.OrdinalIgnoreCase)
            .ToList();
        string? prev = null;
        foreach (var r in ordered)
        {
            var label = SectionOf(r.Mod).Label;
            r.SectionHeader = label != prev ? label : null;
            prev = label;
        }
        _allRows = ordered;
        Mods = new ObservableCollection<ModRowViewModel>(FilterRows(ordered));
        RefreshHint();
    }

    // Find-by-name over the loaded rows (vibe-glow F-015). The predicate is Core (ModSearch).
    // THE RULE: Mods is the RENDER list; _allRows is the STATE list. Every write/safety/status
    // path (load order, play-vanilla step-aside, launch guard, enable-all, MP warnings,
    // loose-identify) reads _allRows — a typed filter must never narrow a file op.
    private IReadOnlyList<ModRowViewModel> _allRows = Array.Empty<ModRowViewModel>();

    [ObservableProperty] public partial string ModFilterText { get; set; } = "";

    partial void OnModFilterTextChanged(string value)
        => Mods = new ObservableCollection<ModRowViewModel>(FilterRows(_allRows));

    // The mod list's empty state (wave 8, item 4). F-059 named the query on a search miss and stopped
    // there, so TWO holes stayed open: a registered game with zero mods rendered a blank rectangle
    // with no words - the moment the app most needs to say "drop a zip here" - and wave 6's MP/SP
    // filter could empty the list with no search text at all, which reads as "the mods are gone"
    // because the control that emptied it is a VIEW control. ModListEmptyState decides all four.
    [ObservableProperty] public partial string FilterEmptyText { get; set; } = "";
    [ObservableProperty] public partial Visibility FilterEmptyVisibility { get; set; } = Visibility.Collapsed;

    private void RefreshEmptyState(int totalRows, int visibleRows)
    {
        var msg = ModListEmptyState.MessageFor(HasGame, totalRows, visibleRows, ModFilterText, ActiveMode,
            noModLane: _ctx is not null && ModListing.HasNoModLane(_ctx));
        FilterEmptyText = msg ?? "";
        FilterEmptyVisibility = msg is null ? Visibility.Collapsed : Visibility.Visible;
        // "Where do mods come from?" sits only under the true empty case (a game with no mods), never
        // under a filter miss, and never on a game that has no mod folder to put one in.
        ModListEmptyGuideVisibility = HasGame && totalRows == 0 && !(_ctx is not null && ModListing.HasNoModLane(_ctx))
            ? Visibility.Visible : Visibility.Collapsed;
    }

    [ObservableProperty] public partial Visibility ModListEmptyGuideVisibility { get; set; } = Visibility.Collapsed;

    private List<ModRowViewModel> FilterRows(IEnumerable<ModRowViewModel> rows)
    {
        var all = rows.ToList();
        // The mode segments are part of the FILTER now, not a file op. Classification.ModeFilter is
        // the same pure rule the old bulk apply used - reused, never reimplemented.
        var visible = all
            .Where(r => Classification.ModeFilter(ActiveMode ?? "all", r.Mod.Class ?? "both")) // not-prose: mode and class ids
            .Where(r => ModSearch.Matches(r.DisplayName, r.Mod.Author, r.FileTag, ModFilterText))
            .ToList();
        RefreshEmptyState(all.Count, visible.Count);
        // Re-stamp section dividers + the legend host over the VISIBLE sequence — a filtered-out
        // first row must not take its section header or the ? glossary button with it.
        string? prev = null;
        foreach (var r in visible)
        {
            var label = SectionOf(r.Mod).Label;
            r.SectionHeader = label != prev ? label : null;
            r.IsFirstSectionHeader = false;
            prev = label;
        }
        var first = visible.FirstOrDefault(m => !string.IsNullOrEmpty(m.SectionHeader));
        if (first is not null) first.IsFirstSectionHeader = true;
        return visible;
    }

    /// <summary>The single ban-risk enable gate every enable path consults. Resolves the active
    /// game's risk LIVE from the whole game (Steam id, manifest id, compiled floor) (so a feed raising risk protects an already-added game) and
    /// whether it's been acknowledged, then defers the policy to <see cref="BanRiskRules.ShouldGateEnable"/>.
    /// Returns true to proceed with the enable, false to abort (caller reverts the visual). On a
    /// high-risk, un-acked game it warns and waits for an explicit ack — it never auto-enables and
    /// never refuses (disabling is always one click away). Non-gated games proceed silently.</summary>
    private async Task<bool> GateBanRiskEnableAsync()
    {
        if (_ctx is null) return false;
        // The game the question is about. The answer is recorded for it, and for no other game on screen by then.
        var ctx = _ctx;
        var level = BanRiskCatalog.Effective(ctx.Game);
        var acked = BanRiskAckStore.IsAcked(ctx.DataDir, ctx.Game.Id);
        if (!BanRiskRules.ShouldGateEnable(level, acked)) return true;
        if (ConfirmBanRiskEnable is null) return true; // unwired -> no extra friction (Core decision still owns policy)

        // Build the safe-loader list: for each ban-safe loader that applies to this game, check if
        // it's already installed in the play folder (LauncherPath non-null) or just in the catalog
        // (LauncherPath null → "Get it here"). Pure File.Exists inside Detect — no extra I/O.
        var pf = DirectInjectService.PlayFolder(ctx.Game.GameRoot);
        var detected = LoaderScan.Detect(pf, ctx.Game)
            .ToDictionary(d => d.Loader.LoaderId, StringComparer.Ordinal);
        var options = LoaderScan.BanSafeFor(ctx.Game)
            .Select(l => new BanSafeLoaderOption(
                l.DisplayName,
                detected.TryGetValue(l.LoaderId, out var det) ? det.LauncherPath : null,
                l.GetUrl))
            .ToList();

        var (proceed, dontWarn) = await ConfirmBanRiskEnable(ctx.Game.GameName, options);
        if (!proceed || !StillOn(ctx)) return false;
        if (dontWarn) BanRiskAckStore.Ack(ctx.DataDir, ctx.Game.Id);
        return true;
    }

    /// <summary>The save-write gate for new changes to a save (the save-mod drop). Asks every time on a
    /// high-risk game until the user ticks "don't ask again" for this game's saves. Fixes and undo never
    /// come through here. Returns true to write.</summary>
    private async Task<bool> GateSaveWriteAsync()
    {
        if (_ctx is null) return false;
        var ctx = _ctx;
        if (!SaveWritePolicy.NeedsAcknowledgment(ctx.Game, ctx.DataDir)) return true;
        if (ConfirmSaveWrite is null) return false; // unwired -> nothing is written

        var (proceed, dontAsk) = await ConfirmSaveWrite(ctx.Game.GameName);
        if (!proceed || !StillOn(ctx)) return false;
        if (dontAsk) BanRiskAckStore.Ack(ctx.DataDir, ctx.Game.Id, BanRiskAck.WriteSaves);
        return true;
    }

    /// <summary>The loose-root loader-disable gate. The VM owns the policy trigger (disabling a
    /// loose-root row whose kind flagged it a loader — <see cref="Mod.IsLoader"/>); the view owns
    /// the dialog via <see cref="ConfirmLooseLoaderDisable"/>. Returns true to proceed with the
    /// disable, false to abort (caller reverts the visual, nothing touched disk). Unwired ->
    /// proceed (no extra friction). Warn-and-proceed, never a hard block.</summary>
    private async Task<bool> GateLooseLoaderDisableAsync(ModRowViewModel row)
    {
        if (ConfirmLooseLoaderDisable is null) return true;
        // Read the file at the moment of the click rather than trusting the row label. "version.dll"
        // was warned about as an ASI loader when the file reports DLSS Enabler - the label was derived
        // from the filename, and so was the consequence (A24). One version-resource read per click.
        var fileName = row.Mod.Files.FirstOrDefault() ?? row.Mod.Name;
        var folder = ModManager.Core.LooseMods.LooseRootListing.PlayFolder(_ctx?.Game.GameRoot)
                     ?? DirectInjectService.PlayFolder(_ctx?.Game.GameRoot ?? "")
                     ?? _ctx?.Game.GameRoot ?? "";
        var (product, _) = ModManager.Core.LooseMods.LoaderIdentity.ReadProduct(Path.Combine(folder, fileName));
        var consequence = ModManager.Core.LooseMods.LoaderIdentity.Consequence(fileName, product);
        return await ConfirmLooseLoaderDisable(row.DisplayName, consequence);
    }

    /// <summary>Toggle one mod. The reversible disable/enable lives in Scanner; on failure the
    /// switch reverts and the error surfaces (never a silent half-disable).</summary>
    public async Task ToggleAsync(ModRowViewModel row)
    {
        if (_ctx is null) return;
        if (row.IsBusy) return; // reentrancy guard — a mid-flight toggle ignores further flips (F-016)
        // Ban-risk gate: only when this toggle is turning a row ON. Disabling is never gated
        // (getting safer needs no friction). On cancel, revert the visual exactly like the catch.
        if (row.Enabled && !await GateBanRiskEnableAsync()) { row.Enabled = false; return; }
        // Loader-disable gate: turning OFF a loose-root loader row (the proxy DLL every ASI plugin
        // loads through) warns first — disabling it disables every plugin that injects through it.
        // Warn-and-proceed, never a hard block. On cancel, nothing touched disk; reload so the
        // switch rebuilds from actual state (mirrors the variant-family cancel path).
        if (!row.Enabled && LooseRootBacked && row.Mod.IsLoader && !await GateLooseLoaderDisableAsync(row))
        { row.Enabled = true; await ReloadModsAsync(); return; }
        // Same warning for a proxy-loader row on ANY engine. This one is a file 626 did not install -
        // REFramework, ReShade, an ASI loader - and every mod in the list may ride on it, so turning it
        // off is a bigger act than turning off a mod. Warn and proceed; never block.
        if (!row.Enabled && row.Mod.Location == ProxyLoaderRows.LocationTag
            && !await GateLooseLoaderDisableAsync(row))
        { row.Enabled = true; await ReloadModsAsync(); return; }
        // A manual toggle leaves "clean vanilla" — clear the stash so CurrentMode reverts to Modded and
        // the launch button stops claiming "Play vanilla" while a mod is live again.
        VanillaStashStore.Clear(_ctx.DataDir);
        row.IsBusy = true;
        try
        {
            // The lane is chosen in Core, in one place, shared with the agent-access MCP. Proxy-loader
            // and library rows are claimed first there, then the game's listing mechanism decides. An
            // idle library is the only library that reaches here - any other state leaves it ReadOnly
            // and the toggle is never offered. The gates above stay here: how to ask is the view's call.
            var outcome = await ModToggle.SetEnabledWithOutcomeAsync(_ctx, row.Mod, row.Enabled);
            if (row.Enabled && outcome.Applied) _justEnabledGameId = _ctx.Game.Id;
            // Warn when toggling an owned UE4SS mod — manifest flip succeeded, but the managing
            // tool may overwrite it on its next deploy (mirrors the config edit-with-warning rule).
            var wasOwnedLoader = row.Mod.ReadOnly && row.Mod.Loader is "ue4ss" or "bepinex"; // not-prose: loader ids
            await ReloadModsAsync();
            if (wasOwnedLoader && !string.IsNullOrEmpty(row.Mod.Managed))
            {
                var ownedName = row.Mod.Name;
                var manager = row.Mod.Managed.ToUpperInvariant();
                SetStatus(() => Loc.Format("MainVm_OwnedToggled", ownedName, manager));
            }
            // A skipped turn-on (target folder now owned by another tool, unreadable metadata) does not
            // throw. Without this the row just reloaded as off with no word why. The reason is a lowercase
            // clause from Core.
            if (row.Enabled && !outcome.Applied && !string.IsNullOrEmpty(outcome.Reason))
            {
                var modName = row.Mod.Name;
                var reason = outcome.Reason;
                AnswerFixedStatus(Loc.Format("MainVm_StillOff", modName, reason)); // fixed: the reason is a clause Core composed at toggle time, kept as text
            }
            // B4 stage two: a turn-on can succeed and still leave files in disabled-trees/<Mod> (under a
            // tree the game no longer declares). The mod is on, and the user is told where the rest is
            // rather than finding out on the next off. ExtraTreeLeftover gives the folder and whether it
            // could be read, which the outcome's warning text doesn't separate.
            else if (row.Enabled && outcome.Applied && outcome.Reason is not null
                && Scanner.ExtraTreeLeftover(_ctx, row.Mod.Name) is { } leftover)
            {
                var modName = row.Mod.Name;
                AnswerStatus(() => ModTreesText.LeftoverStatus(modName, leftover));
            }
            // Store build: a Plugins.txt edit that landed in the package's private copy never reaches the game.
            if (PluginsTxtWriteCheck.Redirected(_ctx)) SetStatus(() => PluginsTxtWriteCheck.RedirectedMessage);
        }
        catch (Exception e)
        {
            row.Enabled = !row.Enabled; // revert the visual
            SetStatus(() => ErrorRemedy.Describe(e));
        }
        finally { row.IsBusy = false; }
    }

    /// <summary>Toggle one level of a multi-variant family — enable/disable that specific variant's
    /// files via the same gated path as the single toggle, then reload to refresh the chips.</summary>
    public async Task ToggleVariantAsync(VariantOptionVM opt, bool enable)
    {
        if (_ctx is null) return;
        var owner = _allRows.FirstOrDefault(r => r.VariantOptions.Any(v => v.ModName == opt.ModName));
        if (owner?.IsBusy == true) return; // reentrancy guard (F-016) — chips share the row's busy state
        // Ban-risk gate before enabling a variant (the view already reflects the desired state; on
        // cancel we abort without touching files — the chip rebuild on the next reload corrects it).
        if (enable && !await GateBanRiskEnableAsync()) { await ReloadModsAsync(); return; }
        if (owner is not null) owner.IsBusy = true;
        try
        {
            if (enable)
            {
                // Single-select: only one level of a family runs at a time — turn the siblings off so
                // two levels never collide. (Turning the chosen one back off later leaves none active.)
                var list = await Scanner.BuildModListAsync(_ctx);
                var fam = VariantGroups.Group(list).FirstOrDefault(f => f.Members.Any(m => m.Name == opt.ModName));
                if (fam is not null)
                    foreach (var sib in fam.Members.Where(m => m.Name != opt.ModName && m.Enabled))
                        await Scanner.SetLoaderModEnabledAsync(sib.Name, false, _ctx);
            }
            await Scanner.SetLoaderModEnabledAsync(opt.ModName, enable, _ctx);
            await ReloadModsAsync();
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { if (owner is not null) owner.IsBusy = false; }
    }

    /// <summary>Toggle a variant family on or off. ON re-enables the LAST-active variant (remembered
    /// across rescans via <see cref="_familyLastActive"/>) or the first if none recorded. OFF disables
    /// every currently-enabled variant after recording which one was active. The variant CHIPS pick
    /// which variant is active when the family is on; this switch picks whether the family is on.</summary>
    public async Task ToggleFamilyAsync(ModRowViewModel row, bool on)
    {
        if (_ctx is null || !row.HasVariantOptions) return;
        if (row.IsBusy) return; // reentrancy guard (F-016) — same net as the single toggle
        // Ban-risk gate before turning a variant family ON (the family switch reflects the desired
        // state; on cancel we reload so the switch rebuilds from actual state — nothing enabled).
        if (on && !await GateBanRiskEnableAsync()) { await ReloadModsAsync(); return; }
        var familyKey = string.IsNullOrEmpty(row.Mod.BaseTitle) ? row.DisplayName : row.Mod.BaseTitle!;
        row.IsBusy = true;
        try
        {
            if (on)
            {
                if (row.VariantOptions.Any(v => v.Enabled)) return; // already on - no-op
                var target = _familyLastActive.TryGetValue(familyKey, out var remembered) ? remembered : null;
                target ??= row.VariantOptions.FirstOrDefault()?.ModName;
                if (target is null) return;
                await Scanner.SetLoaderModEnabledAsync(target, true, _ctx);
            }
            else
            {
                // Remember the active variant first so an off-then-on flip restores the user's choice.
                var active = row.VariantOptions.FirstOrDefault(v => v.Enabled);
                if (active is not null) _familyLastActive[familyKey] = active.ModName;
                foreach (var v in row.VariantOptions.Where(v => v.Enabled).ToList())
                    await Scanner.SetLoaderModEnabledAsync(v.ModName, false, _ctx);
            }
            await ReloadModsAsync();
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { row.IsBusy = false; }
    }

    // An uninstall's answer, plus a reload that failed after it: the uninstall did what its line says, and the
    // list on screen may be stale, so both are said rather than one hiding the other.
    private static Func<string> WithReloadFailure(Func<string>? status, Exception reloadFailure)
        => () => status is null
            ? ErrorRemedy.Describe(reloadFailure)
            : Loc.Format("MainVm_ReloadFailed", status(), ErrorRemedy.Describe(reloadFailure));

    // The family's variants as the listing reports them now, so the preview and the delete see the same mods.
    private static List<Mod> FamilyMembers(GameContext ctx, ModRowViewModel row)
    {
        var names = row.VariantOptions.Select(o => o.ModName).ToHashSet(StringComparer.Ordinal);
        return ModListing.Resolve(ctx.Game).Where(m => names.Contains(m.Name)).ToList();
    }

    /// <summary>What uninstalling this row will delete (its family's variants for a family row), for the
    /// confirm dialog: the same <see cref="ModUninstall.Preview(GameContext, IReadOnlyList{Mod})"/> the agent's
    /// uninstall_mod reads. Reads the disk: one directory walk per mod, before a modal, so on the UI thread.
    /// Null when there is no game or the preview refuses; a refusal is said in the status line.</summary>
    public UninstallPreview? PreviewUninstall(ModRowViewModel row)
    {
        if (_ctx is null) return null;
        try
        {
            return row.HasVariantOptions
                ? ModUninstall.Preview(_ctx, FamilyMembers(_ctx, row))
                : ModUninstall.Preview(_ctx, row.Mod);
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); return null; }
    }

    /// <summary>Permanently uninstall every variant in a family. Gated by a confirm dialog in the
    /// view that names the count. Also clears the family's last-active memory so a future variant
    /// add doesn't auto-enable into a stale slot.</summary>
    public async Task UninstallFamilyAsync(ModRowViewModel row)
    {
        if (_ctx is null || !row.HasVariantOptions) return;
        IsBusy = true;
        Func<string>? status = null;   // the answer's composer, said after the reload
        var familyKey = string.IsNullOrEmpty(row.Mod.BaseTitle) ? row.DisplayName : row.Mod.BaseTitle!;
        try
        {
            // One decision for the family, by the same rule as a single uninstall: every variant is
            // checked before any is deleted, so a refused member can't leave the family half-deleted.
            var ctx = _ctx;
            var members = FamilyMembers(ctx, row);
            await Task.Run(() => ModUninstall.RunAll(ctx, members));
            _familyLastActive.Remove(familyKey);
            var familyName = row.DisplayName;
            var variants = row.VariantOptions.Count;
            status = () => Loc.Format("MainVm_UninstalledFamily", familyName, Loc.Plural("MainVm_VariantCount", variants));
        }
        catch (HeldFolderLeftException e)
        {
            // The variants are gone; only some held files are left. Forget the family like a clean uninstall.
            _familyLastActive.Remove(familyKey);
            status = () => ErrorRemedy.Describe(e);
        }
        catch (Exception e) { status = () => ErrorRemedy.Describe(e); }
        finally
        {
            // Reload whatever happened, so the rows show what is really on disk after a partial failure, and
            // first, because it resets the status line to the enabled count.
            try { await ReloadModsAsync(); }
            catch (Exception e) { status = WithReloadFailure(status, e); }
            if (status is not null) SetStatus(status);
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task AllOn() => SetAllAsync(true);

    [RelayCommand]
    private Task AllOff() => SetAllAsync(false);

    private async Task SetAllAsync(bool on)
    {
        // Ban-risk gate ONCE before a bulk enable (never per-row, so no row can bypass it). A bulk
        // disable (on == false) is never gated — getting safer needs no friction.
        if (on && _ctx is not null && !await GateBanRiskEnableAsync()) return;

        // Save the set BEFORE the sweep. The files all move reversibly; what does not survive is
        // knowing which of them were on, and Enable all is not the undo for Disable all.
        var saved = await SnapshotBeforeBulkAsync(on ? "enable all" : "disable all"); // not-prose: profile name, persisted

        IReadOnlyList<ModToggle.BulkRefusal> directRefused = Array.Empty<ModToggle.BulkRefusal>();
        await BulkAsync(() =>
        {
            // A bulk enable/disable is a manual state change too — clear the vanilla stash so the mode
            // reverts to Modded (mirrors the single ToggleAsync clear). BulkAsync already null-checked _ctx.
            VanillaStashStore.Clear(_ctx!.DataDir);
            if (ConfigBacked) { _me2.SetAll(_ctx!.Game, on); return Task.CompletedTask; }
            if (DirectInjectBacked)
            {
                // The game's own files (Mod.IsBase, e.g. Elden Ring's regulation.bin) stay where they are: a bulk
                // turn-off skips them, like the scanner's bulk loops. Turning one ON is always fine.
                // One row's refusal (a held copy that can't come back over a live game file) must not stop the rest;
                // the refused ones are named in the status line below.
                directRefused = ModToggle.SetDirectInjectAll(_ctx!.Game, _allRows.Select(r => r.Mod), on);
                return Task.CompletedTask;
            }
            if (LooseRootBacked)
            {
                // Same per-row lane as direct-inject. CanToggle filters out the unrestorable
                // sentinel (nothing safe to restore); the explicit ReadOnly skip keeps a
                // Vortex/MO2-owned root untouched by bulk ops (read-only until takeover — the
                // scanner world's bulk guard, made explicit here). A bulk disable includes the
                // loader row WITHOUT the per-row loader warning: the user asked for everything
                // off, so "disabling the loader disables the plugins" is the requested outcome.
                foreach (var m in _allRows.Where(m => m.CanToggle && !m.Mod.ReadOnly && m.Enabled != on))
                    LooseRootService.SetEnabled(_ctx!.Game, m.Mod.Name, on);
                return Task.CompletedTask;
            }
            return Scanner.SetAllModsAsync(on, _ctx!);
        });
        if (saved is not null) { var profile = saved; SetStatus(() => BulkSnapshot.Reassurance(profile)); }
        // The rest went through; the ones that refused are named, with the reason 626 gave for each.
        if (directRefused.Count > 0)
        {
            var head = saved is not null ? Status : null;
            var refused = directRefused.ToList();
            var turningOn = on;
            // r.Error composes from the refusal's exception when read, so the reasons recompose too.
            SetStatusOver(() => CoreText.Sentences(head?.Compose() ?? "",
                turningOn
                    ? Loc.Format("MainVm_BulkRefusedOn", refused.Count, CoreText.Sentences([.. refused.Select(r => Loc.Format("MainVm_NameError", r.Name, r.Error))]))
                    : Loc.Format("MainVm_BulkRefusedOff", refused.Count, CoreText.Sentences([.. refused.Select(r => Loc.Format("MainVm_NameError", r.Name, r.Error))]))), head);
        }
    }

    /// <summary>Save the current enabled set before a bulk operation, and say where it went.
    ///
    /// <para>Every file a bulk op moves is reversible. The KNOWLEDGE is not: Disable all on a 200-mod
    /// install lands every file safely in holding, and the fact that 140 of them were on is gone —
    /// Enable all does not undo it, it turns on all 200. The launcher already had the fix and never
    /// connected it, because a profile saves exactly that set.</para>
    ///
    /// <para>Best-effort: a snapshot that fails must never block the operation the user asked for. It
    /// returns the name so the caller can put it in the status line — an undo nobody is told about is
    /// not an undo.</para></summary>
    private async Task<string?> SnapshotBeforeBulkAsync(string operation)
    {
        if (_ctx is null) return null;
        if (!_allRows.Any(r => r.Enabled)) return null;   // nothing on: nothing worth remembering
        try
        {
            var name = BulkSnapshot.NameFor(operation, DateTime.Now);
            await Scanner.SaveProfileAsync(name, _ctx);
            return name;
        }
        catch { return null; }
    }

    /// <summary>Apply a mode for real — the act the segments used to perform silently. Named, explicit,
    /// and it snapshots first. The ban-risk gate stays ahead of it, exactly where it was.</summary>
    public async Task ApplyModeExplicitAsync(string mode)
    {
        if (_ctx is null) return;
        // The engines the old code returned early on. Say so rather than doing nothing quietly.
        if (ConfigBacked || DirectInjectBacked || LooseRootBacked)
        {
            SetStatus(() => Loc.Get("MainVm_NoMpSpSet"));
            return;
        }
        if (!await GateBanRiskEnableAsync()) return;

        var saved = await SnapshotBeforeBulkAsync($"apply {mode.ToUpperInvariant()}"); // not-prose: profile name, persisted
        await BulkAsync(() => Scanner.ApplyModeAsync(mode, _ctx!));
        if (saved is not null) { var profile = saved; SetStatus(() => BulkSnapshot.Reassurance(profile)); }
    }

    /// <summary>All / MP / SP now FILTER the list. They no longer move a single file.
    ///
    /// <para>They used to call <c>Scanner.ApplyModeAsync</c>, which walks every mod and enables the ones
    /// matching the mode while disabling the ones that do not — a bulk file operation behind three
    /// segmented buttons, in a control shape that means "change what I see" in every other application.
    /// And it returned early as a cosmetic highlight on Mod Engine 2, direct-inject and loose-root games,
    /// so the same buttons were a redeployment on one game and nothing at all on the next.</para>
    ///
    /// <para>Safe by the rule already written at <see cref="FilterRows"/>: Mods is the RENDER list,
    /// <c>_allRows</c> is the STATE list, and every write, safety and status path reads the latter. A
    /// typed filter cannot narrow a file op. Filtering also works on EVERY engine, which fixes the
    /// inconsistency rather than papering over it.</para>
    ///
    /// <para>Applying a mode still exists — as an explicit, named action that says what it will change
    /// before it does it. See <see cref="ApplyModeExplicitAsync"/>.</para></summary>
    [RelayCommand]
    private Task SetMode(string mode)
    {
        ActiveMode = mode;
        Mods = new ObservableCollection<ModRowViewModel>(FilterRows(_allRows));
        return Task.CompletedTask;
    }

    // The one toolbar "Refresh": re-scan the mod list, then — when Nexus is connected — refresh Nexus
    // stats (endorsements / downloads / update flags). The Nexus step is skipped silently on Store or
    // when disconnected (guarded here so it doesn't surface a misleading "Nexus unavailable" status),
    // so Refresh is always useful on every flavor.
    [RelayCommand]
    private async Task Refresh()
    {
        await ReloadModsAsync();
        if (NexusUserFeaturesAvailable)
            await RefreshNexusStatsAsync();
    }

    // ---------------------------------------------------------------------------------------------
    // Patch Day (design 2026-10-16). Core decides (PatchDay.Evaluate); this is the wiring: detection on
    // reload, the automatic restore point, and the chip's buttons. Nothing here moves a file except from a
    // button press, apart from the restore-point capture, which writes only inside restore-points.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The feed's latest loader releases (already validated), mapped to what Patch Day reads.</summary>
    private static IReadOnlyList<LoaderRelease> FeedLoaderReleases()
        => Services.PatchDayDetector.FeedLoaderReleases();

    private async Task EvaluatePatchDayAsync(GameContext ctx, string? liveBuild, StaleLoaderReport liveReport)
    {
        var evaluation = await _patchDay.EvaluateAsync(ctx, liveBuild, liveReport);
        _patchDayReport = evaluation.Report;
        _patchDayLiveBuild = liveBuild;
        _patchDayVerdict = evaluation.Verdict;
        _patchDayVerdictGameId = ctx.Game.Id;
    }

    /// <summary>Re-derive the verdict from what the last reload read and the record as it is now, then redraw
    /// the strip. For after a chip action; no disk scan.</summary>
    private void RefreshPatchDayVerdict()
    {
        if (_ctx is null) return;
        var game = _ctx.Game;
        _patchDayVerdict = PatchDay.Evaluate(new PatchDayInput(
            game.LastKnownSteamBuildId, _patchDayLiveBuild, game.PatchDay, _patchDayReport,
            FeedLoaderReleases(), VanillaLaunch.CurrentMode(_ctx.DataDir)));
        _patchDayVerdictGameId = game.Id;
        RebuildStateChips();
    }

    private void PersistPatchDay(PatchDayRecord? record)
    {
        if (_ctx is null) return;
        _svc.SetPatchDay(_ctx.Game.Id, record);
        _ctx.Game.PatchDay = record;
    }

    /// <summary>The detector finished a restore point (any game): when it is the one on screen, take the
    /// record as stored now and redraw the chip.</summary>
    private void OnPatchDayRestorePointSettled(string gameId, PatchDayRecord? saved)
    {
        if (_ctx is null || !string.Equals(_ctx.Game.Id, gameId, StringComparison.OrdinalIgnoreCase)) return;
        _ctx.Game.PatchDay = saved;
        RefreshPatchDayVerdict();
    }

    /// <summary>Ask the Patch Day question for the game on screen when its verdict calls for it. Shared by
    /// Play and by the library hand-off. True when it asked (the answer has been routed), so the caller
    /// stops: nothing launches from here except through the chosen action.</summary>
    private async Task<bool> TryAskPatchDayAsync()
    {
        if (_ctx is null || !PatchDay.ShouldAskAtPlay(_patchDayVerdict) || AskPatchDayAtPlay is not { } ask
            || !string.Equals(_patchDayVerdictGameId, _ctx.Game.Id, StringComparison.Ordinal))
            return false;
        var ctx = _ctx;
        var pick = await ask(GameStateStrip.PatchDayChip(_patchDayVerdict!, ctx.Game.GameName));
        // The choice is for the game it was asked about: on another game it acts on nothing.
        if (pick is { } action && StillOn(ctx)) await RunPatchDayActionAsync(action);
        return true;
    }

    /// <summary>The library home opened this game from Play because a patch awaits a choice. The question is
    /// asked once the next load has computed the game's verdict; see <see cref="AskPatchDayIfPendingAsync"/>.</summary>
    public void AskPatchDayOnNextLoad(string gameId) => _pendingPatchDayAskGameId = gameId;

    private string? _pendingLaunchGameId;

    /// <summary>The library's Play handed this game off (<see cref="HomePlay"/>): run this view's Play once the next
    /// load has the game on screen, with every question and guard it carries.</summary>
    public void LaunchOnNextLoad(string gameId)
    {
        // One pending Play per load: the latest hand-off wins.
        _pendingLaunchGameId = gameId;
        _pendingPlayInMode = null;
    }

    private async Task LaunchIfPendingAsync()
    {
        var gameId = _pendingLaunchGameId;
        _pendingLaunchGameId = null;
        if (gameId is not null && _ctx is not null && string.Equals(_ctx.Game.Id, gameId, StringComparison.Ordinal))
            await Launch();

        // A desktop icon's request (spec 2026-12-29, section 2): the same game-id check, then this view's Play in that mode.
        var pending = _pendingPlayInMode;
        _pendingPlayInMode = null;
        if (pending is not { } play || _ctx is null || !string.Equals(_ctx.Game.Id, play.GameId, StringComparison.Ordinal)) return;
        await PlayInModeAsync(play.Mode);
    }

    /// <summary>Play this game in <paramref name="mode"/>, with every question and guard the Launch menu has. For a
    /// desktop icon (spec 2026-12-29, section 2). True when the game was started.</summary>
    public async Task<bool> PlayInModeAsync(LaunchMode mode)
    {
        // Never under another operation: a step-aside or restore in flight has not written its stash yet, so the mode
        // read below would be stale and a second step-aside would run on the same folder.
        if (_ctx is null || RefuseIfBusy()) return false;
        if (HasNoModLane || mode == CurrentLaunchMode) return await Launch();
        return mode == LaunchMode.Vanilla ? await StepAsideAndLaunchAsync() : await RestoreAndLaunchAsync();
    }

    private (string GameId, LaunchMode Mode)? _pendingPlayInMode;

    /// <summary>A desktop icon opened this game because its Play would ask: run <see cref="PlayInModeAsync"/> once the
    /// next load has the game on screen.</summary>
    public void PlayInModeOnNextLoad(string gameId, LaunchMode mode)
    {
        // One pending Play per load: the latest hand-off wins.
        _pendingPlayInMode = (gameId, mode);
        _pendingLaunchGameId = null;
    }

    /// <summary>True when the game on screen is <paramref name="gameId"/> and no load or reload is in flight, so a Play
    /// now acts on that game and no other.</summary>
    public bool IsSettledOn(string gameId)
        => !_loading && _reloadsInFlight == 0 && _ctx is not null && string.Equals(_ctx.Game.Id, gameId, StringComparison.Ordinal);

    private async Task AskPatchDayIfPendingAsync()
    {
        var gameId = _pendingPatchDayAskGameId;
        _pendingPatchDayAskGameId = null;
        // Not the game on screen, or no longer Patched with no choice: land in the game view, ask nothing.
        if (gameId is null || _ctx is null || !string.Equals(_ctx.Game.Id, gameId, StringComparison.Ordinal)) return;
        await TryAskPatchDayAsync();
    }

    /// <summary>The detail row's first button, routed by the chip's action key.</summary>
    public Task RunPatchDayPrimaryActionAsync()
        => ExpandedChip?.PrimaryPatchDayAction is { } key ? RunPatchDayActionAsync(key) : Task.CompletedTask;

    [RelayCommand]
    private Task RunPatchDaySecondaryAction()
        => ExpandedChip?.SecondaryPatchDayAction is { } key ? RunPatchDayActionAsync(key) : Task.CompletedTask;

    [RelayCommand]
    private Task RunPatchDayTertiaryAction()
        => ExpandedChip?.TertiaryPatchDayAction is { } key ? RunPatchDayActionAsync(key) : Task.CompletedTask;

    private async Task RunPatchDayActionAsync(PatchDayAction action)
    {
        if (_ctx is null) return;
        try
        {
            switch (action)
            {
                case PatchDayAction.PlayVanilla: await PatchDayPlayVanillaAsync(); break;
                case PatchDayAction.PlayModded: await PatchDayPlayModdedAsync(); break;
                case PatchDayAction.Snooze:
                    if (_ctx.Game.PatchDay is { } rec) PersistPatchDay(PatchDay.Snooze(rec));
                    RefreshPatchDayVerdict();
                    break;
                case PatchDayAction.BringBack: await PatchDayBringBackAsync(); break;
                case PatchDayAction.GetUpdate: OpenPatchDayUpdate(); break;
            }
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
    }

    /// <summary>Record the player's choice. Persisted first so the reload that follows a step-aside or a
    /// restore already shows the chip for it.</summary>
    private void RecordPatchDayChoice(PatchDayChoice choice)
    {
        if (_ctx?.Game.PatchDay is { } rec) PersistPatchDay(PatchDay.Choose(rec, choice));
    }

    private async Task PatchDayPlayVanillaAsync()
    {
        if (_ctx is null) return;
        if (CurrentLaunchMode == LaunchMode.Vanilla)
        {
            // Already stepped aside: stepping aside again would overwrite the stash with an empty set and lose
            // the record of what to bring back. Record the choice and launch.
            RecordPatchDayChoice(PatchDayChoice.Vanilla);
            RefreshPatchDayVerdict();
            var target = EffectiveLaunchTarget;
            if (target is not null) await LaunchTargetExplicit(target);
            else LaunchWithNoTarget();
            return;
        }
        await StepAsideAndLaunchAsync(afterStepAside: () => RecordPatchDayChoice(PatchDayChoice.Vanilla));
    }

    private async Task PatchDayPlayModdedAsync()
    {
        if (_ctx is null) return;
        if (CurrentLaunchMode == LaunchMode.Vanilla)
        {
            // Turning mods back on is an enable; RestoreAndLaunchAsync puts the ban-risk gate in front of it.
            await RestoreAndLaunchAsync(afterRestore: () => RecordPatchDayChoice(PatchDayChoice.Modded));
            return;
        }
        // Mods are already in place; this is the ordinary Play. Launch() is the existing modded path (required
        // launcher enforcement, state-aware target, auto-backup, launch verification).
        RecordPatchDayChoice(PatchDayChoice.Modded);
        RefreshPatchDayVerdict();
        await Launch();
    }

    private async Task PatchDayBringBackAsync()
    {
        if (_ctx is null || _ctx.Game.PatchDay is not { } rec) return;
        var ctx = _ctx;
        if (CurrentLaunchMode == LaunchMode.Vanilla)
        {
            if (!PlayGuard.MayMoveFiles(ctx.Game, _running))
            {
                var name = ctx.Game.GameName;
                SetStatus(() => Loc.Format("MainVm_GameRunningNothingMoved", name));
                return;
            }
            // Restoring re-enables the stashed set, so it passes the ban-risk gate like any enable.
            if (!await GateBanRiskEnableAsync()) return;
            if (!MayMoveNow(ctx)) return;
            IsBusy = true;
            try
            {
                var r = await VanillaLaunch.RestoreAsync(ctx.DataDir, BuildVanillaOps());
                if (!r.Success) { ShowFixedStatus(Loc.Format("MainVm_RestoreFailed", r.Error)); return; } // fixed: r.Error is a sentence the restore composed
            }
            finally { IsBusy = false; }
        }

        var back = PatchDay.BringBack(rec);
        // The spec moves the baseline to the CURRENT build. The live id the last reload read is that; the
        // record's build is only the fallback for a game whose live build is unknown.
        var liveKnown = string.Equals(_patchDayVerdictGameId, ctx.Game.Id, StringComparison.Ordinal)
                        && !string.IsNullOrEmpty(_patchDayLiveBuild);
        var baseline = liveKnown ? _patchDayLiveBuild! : back.BaselineBuildId;
        _svc.SetSteamBuildBaseline(ctx.Game.Id, baseline);
        ctx.Game.LastKnownSteamBuildId = baseline;
        PersistPatchDay(back.Record);
        await ReloadModsAsync();
        SetStatus(() => Loc.Get("MainVm_ModsBack"));
    }

    private void OpenPatchDayUpdate()
    {
        var url = _patchDayVerdict?.Release?.Url ?? _patchDayVerdict?.Loader?.Url;
        if (!SafeUrl.IsHttpUrl(url)) { SetStatus(() => Loc.Get("MainVm_NoReleasePage")); return; }
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url!) { UseShellExecute = true }); }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
    }

    [RelayCommand]
    private void DismissBuildWarning()
    {
        if (_ctx?.Game is null) return;
        _svc.SetSteamBuildBaseline(_ctx.Game.Id, _pendingSteamBuild);
        _ctx.Game.LastKnownSteamBuildId = _pendingSteamBuild;   // keep in-memory baseline in sync
        SteamBuildChanged = false;
    }

    /// <summary>The LOAD ORDER chip's Undo: strip 626's own prefixes back off this game's files. Reversible
    /// and never overwrites — a file whose original name is taken is left as is and named in the status.</summary>
    [RelayCommand]
    private async Task UndoLoadOrderPrefixesAsync()
    {
        if (_ctx is null) return;
        // The strip stays up in load-order mode. Undoing under an open arrangement would leave the bar
        // over a rebuilt full list, and Apply would then re-prefix everything, so close the mode first.
        IsLoadOrderMode = false;
        IsBusy = true;
        try
        {
            var result = await Scanner.ResetLoadOrderAsync(_ctx);
            await ReloadModsAsync();
            // A failed rename's error was composed when the undo ran, so a line that says one is fixed as a whole.
            if (result.HoldsComposedReasons) ShowFixedStatus(result.Describe()); // fixed: it says a rename error composed at undo time
            else SetStatus(() => result.Describe());
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    /// <summary>The BROKE ON UPDATE chip's action: turn the failed mods off through the same reversible toggle as their
    /// rows (moved to holding, nothing deleted), then reload. Only ever on the user's click.</summary>
    [RelayCommand]
    private async Task SetAsideBrokenModsAsync()
    {
        if (_ctx?.Game is null || _brokenMods.Count == 0) return;
        var names = _brokenMods.Select(b => b.RowName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows = _allRows.Select(r => r.Mod).Where(m => m.Enabled && names.Contains(m.Name)).ToList();
        var game = _ctx.Game;
        var refused = await Task.Run(() => ModToggle.SetDirectInjectAll(game, rows, on: false));
        await ReloadModsAsync();
        var done = rows.Count - refused.Count;
        // refused[0].Error composes from the refusal's exception when read.
        SetStatus(() => refused.Count == 0
            ? Loc.Plural("MainVm_SetAside", done)
            : Loc.Format("MainVm_SetAsideRefused", done, CoreText.List(refused.Select(r => r.Name), ListKind.Plain), refused[0].Error));
    }

    /// <summary>The LAST GOOD offer for <paramref name="ctx"/>, or null unless its last modded launch this session had a
    /// loader that did not run. Best effort: a torn known-good file or a listing error reads as no offer.</summary>
    private KnownGoodOffer? LastGoodOfferFor(GameContext ctx, DateTime? exeUtc)
    {
        if (!string.Equals(_loaderDidNotRunGameId, ctx.Game.Id, StringComparison.Ordinal)) return null;
        try { return KnownGood.Offer(KnownGood.Load(ctx.DataDir), ModListing.Resolve(ctx.Game), exeUtc); }
        catch { return null; }
    }

    /// <summary>The LAST GOOD chip's action: back to the last setup where every loader ran, through the same reversible
    /// toggles a loadout uses (turned off = moved to holding, nothing deleted), behind the ban-risk ask when it turns
    /// anything on. Only ever on the user's click.</summary>
    [RelayCommand]
    private async Task GoBackToKnownGoodAsync()
    {
        if (_ctx?.Game is null) return;
        var ctx = _ctx;
        var then = KnownGood.Load(ctx.DataDir);
        if (then is null) return;
        var plan = await Task.Run(() => KnownGood.BackPlan(then, ModListing.Resolve(ctx.Game)));
        if (plan.Count == 0) { LastGoodOffer = null; return; }
        if (plan.Any(p => p.Enable) && !await GateBanRiskEnableAsync()) return;
        var failed = await Scanner.ApplyProfilePlanAsync(plan, ctx);
        await ReloadModsAsync();
        var stamped = then.StampedUtc.ToLocalTime();
        var when = DisplayDates.MonthDay(stamped, System.Globalization.CultureInfo.CurrentCulture);
        var done = plan.Count - failed.Count;
        var planned = plan.Count;
        // The date is formatted inside the composer, so it follows the culture of the moment too.
        if (failed.Count == 0) SetStatus(() => Loc.Format("MainVm_BackToSetup", DisplayDates.MonthDay(stamped, System.Globalization.CultureInfo.CurrentCulture), Loc.Plural("MainVm_ChangeCount", done)));
        else ShowFixedStatus(Loc.Plural("MainVm_PartialBack", planned, done, when, CoreText.List(failed.Select(f => f.Mod.Name), ListKind.Plain), failed[0].Error)); // fixed: failed[0].Error is the message a toggle threw, kept as text
    }

    /// <summary>The EDITED chip's action: the edited copy moves to holding (kept, never deleted) and the game's stashed
    /// original swaps back in, the same turn-off a row does. Turning the row on brings the edited copy back. A turn-off
    /// toward the game's own file, so no ban-risk ask. Only ever on the user's click.</summary>
    [RelayCommand]
    private async Task PutGameOriginalBackAsync()
    {
        if (_ctx?.Game is null) return;
        var game = _ctx.Game;
        Func<string> status;
        try
        {
            var offer = await Task.Run(() => EditedGameFile.PutOriginalBack(game));
            var name = Path.GetFileName(offer.Entry);
            status = () => Loc.Format("MainVm_PutOriginalBack", name);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            status = () => CoreTextLog.Shown(ex);
        }
        await RefreshThenSayAsync(status);
    }

    /// <summary>The MISSING chip's action: the game's original goes back into the empty slot, and the held mod's record
    /// learns it, so turning the mod on later files the original away again. Toward the game's own file, so no ban-risk
    /// ask. Only ever on the user's click.</summary>
    [RelayCommand]
    private async Task PutMissingGameFileBackAsync()
    {
        if (_ctx?.Game is null) return;
        var game = _ctx.Game;
        Func<string> status;
        try
        {
            var offer = await Task.Run(() => MissingGameFile.PutOriginalBack(game));
            var entry = Path.GetFileName(offer.Entry);
            var modName = offer.ModName;
            status = () => Loc.Format("MainVm_PutMissingBack", entry, modName);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            status = () => CoreTextLog.Shown(ex);
        }
        await RefreshThenSayAsync(status);
    }

    /// <summary>The MISSING MASTER chip's action: turns on the 626 row that holds the master. The ordinary reversible
    /// toggle, only ever on the user's click.</summary>
    [RelayCommand]
    private async Task TurnOnMissingMasterAsync()
    {
        if (IsBusy || _ctx is null || _missingMasters is not { Count: > 0 } mm || mm[0].OffRow is not { } row) return;
        var master = mm[0].Master;
        IsBusy = true;
        try
        {
            // The app's one write path: the row's own listing entry when it has one, else the name alone.
            var mod = _allRows.FirstOrDefault(r => r.Mod.Name == row)?.Mod ?? new Mod { Name = row };
            var outcome = await ModToggle.SetEnabledWithOutcomeAsync(_ctx, mod, true);
            await ReloadModsAsync();
            if (PluginsTxtWriteCheck.Redirected(_ctx)) SetStatus(() => PluginsTxtWriteCheck.RedirectedMessage);
            else if (outcome.Applied) SetStatus(() => Loc.Format("MainVm_TurnedOn", master));
            else ShowFixedStatus(Loc.Format("MainVm_TurnOnFailed", master, outcome.Reason)); // fixed: the reason is a clause Core composed at toggle time
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private void MarkLoadersChecked()
    {
        if (_ctx?.Game is null || _staleLoaderExeUtc is not { } exeUtc) return;
        _svc.SetLoaderChecked(_ctx.Game.Id, exeUtc);
        _ctx.Game.LoaderCheckedExeUtc = exeUtc;   // keep the in-memory entry in sync
        StaleLoaderMessage = null;
    }

    /// <summary>Public reload hook for dialogs that change mod state (e.g. loading a profile).</summary>
    public Task RefreshAsync() => ReloadModsAsync();

    /// <summary>Reload, THEN show <paramref name="status"/>. The reload writes its own "Detected N mods" / "N of M
    /// enabled" line, so a message set before it is gone before anyone reads it: the EDITED chip's put-back line never
    /// showed on the real-game smoke (2026-12-03), and five other commands had the same order. Use this for any
    /// command whose result is a status line and a reload.</summary>
    public async Task RefreshThenSayAsync(Func<string> compose)
    {
        await ReloadModsAsync();
        SetStatus(compose);
    }

    /// <summary><see cref="RefreshThenSayAsync"/> for a sentence that cannot be composed again. Each call site says why,
    /// with a "// fixed:" comment.</summary>
    public async Task RefreshThenSayFixedAsync(string text)
    {
        await ReloadModsAsync();
        ShowFixedStatus(text); // fixed: the caller's reason stands
    }

    /// <summary>Apply a saved profile through the ban-risk gate. Loading a profile is a bulk enable
    /// (it can flip mods ON), so it goes through <see cref="GateBanRiskEnableAsync"/> ONCE before
    /// <see cref="Scanner.LoadProfileAsync"/> touches anything — on cancel nothing is enabled and the
    /// caller is told it didn't apply. Returns true if the profile was applied. The dialog routes
    /// here instead of calling Scanner directly so no profile-apply path bypasses the gate.</summary>
    public async Task<bool> LoadProfileAsync(string name)
    {
        if (_ctx is null) return false;
        // Plan first, then ask only if the plan turns something ON: disabling is never gated, so a
        // profile that only switches mods off must not be stopped by a cancelled ban-risk prompt. The
        // plan that was asked about is the plan that runs (no re-read between the two).
        var plan = Scanner.ProfilePlan(name, _ctx);
        if (plan.Any(p => p.Enable) && !await GateBanRiskEnableAsync()) return false; // un-acked high-risk + cancel -> enable nothing
        var failed = await Scanner.ApplyProfilePlanAsync(plan, _ctx);
        if (failed.Count > 0)
        {
            // What did land is real; the list must show it before the dialog reports the rest.
            await ReloadModsAsync();
            throw new IOException(Loc.Plural("MainVm_ApplyFailed", failed.Count,
                CoreText.List(failed.Select(f => Loc.Format("MainVm_NameError", f.Mod.Name, f.Error)), ListKind.Clauses)));
        }
        return true;
    }

    /// <summary>Public accessor for the active game's data dir — used by Tools dialogs to find
    /// <c>tools.json</c>. Returns an empty string when no game is bound (caller short-circuits).</summary>
    public string GameDataDirPublic() => _ctx?.DataDir ?? "";

    /// <summary>The active game context (null when no game). The App uses this for the on-block
    /// takeover dialog (to resolve a row's folder ownership). Read-only passthrough.</summary>
    public GameContext? ActiveContextPublic => _ctx;

    /// <summary>Every mod row, unfiltered. `Mods` is the FILTERED view - what the search box and the
    /// group picker left visible - and a save bundle has to carry the mods the save was actually made
    /// with, not the ones that happen to match a filter when the dialog opened.</summary>
    public IReadOnlyList<ModRowViewModel> AllModRowsPublic => _allRows;

    /// <summary>Take over one Vortex-owned folder, then rescan so its rows flip to managed.</summary>
    public async Task TakeOverFolderAsync(string folderAbs)
    {
        if (_ctx is null) return;
        IsBusy = true;
        try
        {
            var r = VortexTakeover.TakeOver(_ctx.DataDir, _ctx.GameRoot, folderAbs);
            var folder = System.IO.Path.GetFileName(folderAbs.TrimEnd('\\', '/'));
            if (r.Success) await RefreshThenSayAsync(() => Loc.Format("MainVm_TookOver", folder));
            else await RefreshThenSayFixedAsync(Loc.Format("MainVm_TakeOverFailed", r.Error)); // fixed: r.Error is a sentence the takeover composed
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    /// <summary>Take over every Vortex-owned (or re-deployed) location for the ACTIVE game.</summary>
    public async Task TakeOverGameAsync()
    {
        if (_ctx is null) return;
        IsBusy = true;
        try
        {
            var targets = OwnedLocations.Concat(ReDeployedLocations).Distinct().ToList();
            var results = VortexTakeover.TakeOverGame(_ctx.DataDir, _ctx.GameRoot, targets);
            var ok = results.Count(x => x.Success);
            var gameName = _ctx.Game.GameName;
            await RefreshThenSayAsync(() => Loc.Format("MainVm_TookOverGame", Loc.Plural("MainVm_FolderCount", ok), gameName));
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    // ---------- inline load-order mode ----------

    /// <summary>Enter load-order mode: show only enabled mods, in saved order, numbered + draggable.</summary>
    public async Task EnterLoadOrderAsync()
    {
        if (_ctx is null || IsLoadOrderMode) return;
        // One rule for "can 626 arrange this game's order", in Core under test. Direct-inject and
        // loose-root mods load independently; a Bethesda game's order lives in Plugins.txt, and renaming
        // a plugin there makes it a missing plugin. Scanner.ApplyLoadOrder asks the same rule again.
        var support = LoadOrderSupport.For(_ctx, ConfigBacked, DirectInjectBacked || LooseRootBacked);
        if (!support.Supported)
        {
            if (support.Reason is { } reason) ShowFixedStatus(reason); // fixed: the reason is a sentence the rule composed
            else SetStatus(() => LoadOrderSupport.IndependentReason);
            return;
        }
        List<ModRowViewModel> ordered;
        if (support.Mechanism == LoadOrderMechanism.Config)
        {
            // The config's array order IS the load order — keep enabled mods in their current order.
            ordered = _allRows.Where(m => m.Enabled).ToList();
        }
        else if (support.Mechanism == LoadOrderMechanism.PluginsTxt)
        {
            IReadOnlyList<Scanner.PluginOrderRow> pluginRows;
            try { pluginRows = await Scanner.GetPluginLoadOrderAsync(_ctx); }
            catch (ModManager.Core.Plugins.PluginsTxtException e) { SetStatus(() => CoreTextLog.Shown(e)); return; }
            catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); return; }
            var byKey = _allRows.Where(m => m.Enabled).GroupBy(m => m.Mod.Name).ToDictionary(g => g.Key, g => g.First());
            ordered = pluginRows.Where(r => byKey.ContainsKey(r.Key))
                .Select(r => { var row = byKey[r.Key]; row.PluginGroup = r.Group; return row; }).ToList();
        }
        else
        {
            IReadOnlyList<string> orderKeys;
            try { orderKeys = await Scanner.GetLoadOrderAsync(_ctx); }
            catch (ModManager.Core.Plugins.PluginsTxtException e)
            {
                SetStatus(() => CoreTextLog.Shown(e));
                return;
            }
            var byKey = _allRows.Where(m => m.Enabled)
                .GroupBy(m => m.Mod.Name).ToDictionary(g => g.Key, g => g.First());
            ordered = orderKeys.Where(byKey.ContainsKey).Select(k => byKey[k]).ToList();
        }
        foreach (var r in ordered) { r.InLoadOrder = true; r.IsFirstSectionHeader = false; }
        RegroupHeaders(ordered);
        Mods = new ObservableCollection<ModRowViewModel>(ordered);
        // Direct Mods assign bypasses FilterRows — drop any zero-match overlay so it can't sit
        // on top of the load-order list (B4.5 review catch).
        FilterEmptyText = "";
        FilterEmptyVisibility = Visibility.Collapsed;
        Renumber();
        IsLoadOrderMode = true;
        SetStatus(() => Loc.Get("MainVm_ReorderHint"));
    }

    /// <summary>Plugins.txt mode: "Masters" over the first master row and "Plugins" over the first plugin row.
    /// Re-run after every drag. The headers name groups; they don't move rows. A row dragged into the wrong
    /// group is refused at Apply with the reason.</summary>
    private static void RegroupHeaders(IReadOnlyList<ModRowViewModel> rows)
    {
        if (!rows.Any(r => r.PluginGroup is not null)) return;
        foreach (var r in rows) { r.SectionHeader = null; r.SectionAutomationId = ""; }
        if (rows.FirstOrDefault(r => r.PluginGroup == ModManager.Core.Plugins.PluginGroup.Masters) is { } m) { m.SectionHeader = Loc.Get("MainVm_SecMasters"); m.SectionAutomationId = "LoadOrderGroup.masters"; } // not-prose: automation id
        if (rows.FirstOrDefault(r => r.PluginGroup == ModManager.Core.Plugins.PluginGroup.Plugins) is { } p) { p.SectionHeader = Loc.Get("MainVm_SecPluginsList"); p.SectionAutomationId = "LoadOrderGroup.plugins"; } // not-prose: automation id
    }

    public async Task ApplyLoadOrderAsync()
    {
        if (_ctx is null) return;
        IsBusy = true;
        try
        {
            var order = Mods.Select(m => m.Mod.Name).ToList();
            var status = HeldText.From(() => Loc.Get("MainVm_LoadOrderApplied"));
            if (ConfigBacked) _me2.Reorder(_ctx.Game, order);
            else
            {
                // Says "applied" only when something was; otherwise what 626 left and why.
                var result = await Scanner.ApplyLoadOrderAsync(_ctx, order);
                if (result.Refusal is not null) { ShowFixedStatus(result.Refusal); return; } // fixed: the refusal is a sentence the apply composed
                // A mod left alone, or the rule's refusal, carries a reason composed when the apply ran: fixed as a whole then.
                status = result.HoldsComposedReasons ? HeldText.Fixed(result.Describe()) : HeldText.From(() => result.Describe()); // fixed: when it says a reason composed at apply time
                if (PluginsTxtWriteCheck.Redirected(_ctx)) status = HeldText.From(() => PluginsTxtWriteCheck.RedirectedMessage);
            }
            IsLoadOrderMode = false;
            await ReloadModsAsync();
            ShowStatus(status);
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    public async Task CancelLoadOrderAsync()
    {
        IsLoadOrderMode = false;
        await ReloadModsAsync();
    }

    /// <summary>Move a row to a 1-based position (type-to-jump) and renumber.</summary>
    public void MoveTo(ModRowViewModel row, int targetPosition)
    {
        var i = Mods.IndexOf(row);
        if (i < 0) return;
        var j = Math.Clamp(targetPosition - 1, 0, Mods.Count - 1);
        if (i == j) return;
        Mods.Move(i, j);
        Renumber();
    }

    /// <summary>Re-stamp 1-based positions after any reorder (drag or jump).</summary>
    public void Renumber()
    {
        for (var i = 0; i < Mods.Count; i++) Mods[i].OrderPosition = i + 1;
        // Plugins.txt mode: headers follow the group boundary after every drag. They bind OneWay and notify,
        // so the list is mutated in place. Swapping in a fresh collection here left the old containers'
        // bindings subscribed to the rows, and the next jump crashed the app writing into them.
        if (IsLoadOrderMode) RegroupHeaders(Mods.ToList());
    }

    /// <summary>The active game's launch targets (modded / alt-launcher / vanilla) for the dropdown.</summary>
    public IReadOnlyList<LaunchTarget> LaunchTargets => _ctx?.Game.LaunchTargets ?? Array.Empty<LaunchTarget>();

    /// <summary>True when any mod is enabled — the trigger for launch enforcement.</summary>
    public bool AnyModsEnabled => _allRows.Any(m => m.Enabled);

    /// <summary>The launch target the primary Launch button will fire — state- and mode-aware, decided in
    /// Core (<see cref="LaunchTargetPicker"/>). Modded with Seamless fully installed runs the Seamless launcher;
    /// vanilla never runs a mod launcher. The dropdown still exposes every target — this only picks the primary.</summary>
    public LaunchTarget? EffectiveLaunchTarget
        => _ctx is null ? null
            : LaunchTargetPicker.Pick(_ctx.Game, CurrentLaunchMode, _direct.SeamlessFullyInstalled(_ctx.Game));

    /// <summary>The Launch button's label. Leads with the MODE (vanilla vs modded) so the word always
    /// means what it says, then appends the mechanism in parens (Steam, or the alt-launcher's name like
    /// Seamless Co-op / Mod Engine 2). The target's own free-text Label is NOT used directly — a game
    /// definition can carry a legacy "Play vanilla (Steam)" target label that would otherwise make a
    /// MODDED launch read "vanilla". Mode is the source of truth; the target only supplies the how.</summary>
    public string LaunchButtonLabel
    {
        get
        {
            var t = EffectiveLaunchTarget;
            var how = LaunchMechanismLabel(t);   // the store name, a launcher exe name, or empty
            if (CurrentLaunchMode == LaunchMode.Vanilla)
                return string.IsNullOrEmpty(how) ? Loc.Get("MainVm_PlayVanilla") : Loc.Format("MainVm_PlayVanillaVia", how);
            // No mod lane: there is no "modded" to distinguish from vanilla — plain Play, always.
            if (HasNoModLane) return Loc.Get("MainVm_Play");
            return string.IsNullOrEmpty(how) ? Loc.Get("MainVm_PlayModded") : Loc.Format("MainVm_PlayModdedVia", how);
        }
    }

    /// <summary>The launch MECHANISM for a target, mode-agnostic: "Steam" for a steam:// target, else
    /// the alt-launcher's display name (Seamless Co-op / Mod Engine 2) when the target label names one,
    /// else the exe's file name. Never returns the legacy "vanilla" wording — that's a MODE, set above.</summary>
    private static string LaunchMechanismLabel(LaunchTarget? t)
    {
        if (t is null) return "";
        if (string.Equals(t.Kind, "steam", StringComparison.OrdinalIgnoreCase)) return Loc.Get("MainVm_LaunchSteam"); // not-prose: launch kind id
        // A direct start without anti-cheat (ACE COMBAT 8): say what it means, not the exe's name.
        if (t.SkipsAntiCheat) return Loc.Get("MainVm_LaunchOffline");
        // exe target — prefer a recognizable launcher name from the label, else the exe file name.
        var label = t.Label ?? "";
        if (label.Contains("Seamless", StringComparison.OrdinalIgnoreCase)) return Loc.Get("MainVm_LaunchSeamless"); // not-prose: product name matched by code
        if (label.Contains("Mod Engine", StringComparison.OrdinalIgnoreCase)) return Loc.Get("MainVm_LaunchModEngine"); // not-prose: product name matched by code
        try { return System.IO.Path.GetFileName(t.Target); } catch { return ""; }
    }

    /// <summary>Dropdown wording for a per-target item: "Launch via Steam" / "Launch via Seamless Co-op".
    /// The per-target list is the MECHANISM picker (which way to start) — vanilla/modded is the separate
    /// top item — so these never echo a target's legacy mode-named label ("Play vanilla (Steam)").</summary>
    public string LaunchTargetMenuLabel(LaunchTarget t)
    {
        if (t.SkipsAntiCheat) return Loc.Get("MainVm_LaunchNoAntiCheat");
        var how = LaunchMechanismLabel(t);
        return string.IsNullOrEmpty(how) ? (string.IsNullOrEmpty(t.Label) ? Loc.Get("MainVm_Launch") : t.Label) : Loc.Format("MainVm_LaunchVia", how);
    }

    /// <summary>The required launcher resolved to a runnable exe target, or null when not set, the
    /// path resolves outside GameRoot (bad/manual value), or the exe is missing.</summary>
    public LaunchTarget? RequiredLauncherTarget()
    {
        if (_ctx is null || string.IsNullOrEmpty(_ctx.Game.RequiredLauncher)) return null;
        var root = _ctx.Game.GameRoot;
        var rel = _ctx.Game.RequiredLauncher!.Replace('/', System.IO.Path.DirectorySeparatorChar);
        var abs = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, rel));
        var rootFull = System.IO.Path.GetFullPath(root).TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
        if (!abs.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)) return null; // escaped GameRoot
        if (!System.IO.File.Exists(abs)) return null;                                   // not installed
        return new LaunchTarget(System.IO.Path.GetFileName(abs), "exe", abs) { WorkingDir = System.IO.Path.GetDirectoryName(abs) }; // not-prose: target kind id
    }

    /// <summary>True when picking <paramref name="target"/> (a vanilla/steam launch) should confirm
    /// first because the game's required launcher is in force.</summary>
    public bool NeedsVanillaConfirm(LaunchTarget target)
        => _ctx is not null && LaunchGuard.NeedsVanillaConfirm(_ctx.Game, AnyModsEnabled, target);

    /// <summary>True when picking <paramref name="target"/> (a vanilla/steam launch) should step aside
    /// first because enabled direct-inject DLLs would load into it and crash the vanilla start.</summary>
    public bool NeedsDirectInjectStepAside(LaunchTarget target)
        => _ctx is not null && LaunchGuard.NeedsDirectInjectStepAside(target, _direct.AnyActiveProxyDll(_ctx.Game));

    /// <summary>The launch mode read from on-disk state (a vanilla-stash means we stepped aside).</summary>
    public LaunchMode CurrentLaunchMode => _ctx is null ? LaunchMode.Modded : VanillaLaunch.CurrentMode(_ctx.DataDir);

    /// <summary>Build the real reversible-mechanism ops from the App services for the active game.</summary>
    private VanillaLaunchOps BuildVanillaOps()
    {
        var ctx = _ctx!;
        return new VanillaLaunchOps
        {
            // A variant FAMILY collapses several mods (FasterShips10 / _B / aaUltraFastShips) onto one
            // row; the active variant lives in the option chips, NOT the row's representative Mod. Read
            // the enabled variant members by their REAL name so we step aside the file that's actually
            // loading — using the representative's name would miss the active variant's .pak entirely.
            ActiveModRows = () => _allRows.SelectMany(m => m.HasVariantOptions
                    ? m.VariantOptions.Where(v => v.Enabled && v.CanToggle)
                        .Select(v => new StashedModRow { Name = v.ModName, Location = m.Mod.Location })
                    : (m.Enabled && !m.Mod.ReadOnly && !m.Mod.IsBase)   // the game's own files stay where they are
                        ? new[] { new StashedModRow { Name = m.Mod.Name, Location = m.Mod.Location } }
                        : Enumerable.Empty<StashedModRow>())
                .ToList(),
            ActiveFrameworks = () => FrameworkRegistry.List(ctx.DataDir)
                .Where(f => !FrameworkRegistry.IsDisabled(ctx.DataDir, f.FrameworkId))
                .Select(f => f.FrameworkId).ToList(),
            ActiveDirectInjectProxies = () => _direct.ActiveProxyDlls(ctx.Game),
            // Every row goes through ModToggle's lane chooser, the same one a row toggle uses. Calling Scanner
            // by name silently no-ops for any row Scanner doesn't list: loose-root rows (decima) first, then
            // direct-inject rows (FromSoft), where a "vanilla" Elden Ring kept ERSS2 and ReShade in place
            // (2026-11-07 Patch Day smoke). The stash records each row's Location, so Restore replays through
            // the same lane. Loose-root still goes through LooseRootService, which the App wraps.
            DisableModRow = (name, location) =>
            {
                if (location == LooseRootListing.LooseRootLocation)
                { LooseRootService.SetEnabled(ctx.Game, name, false); return Task.FromResult(true); }
                return ModToggle.SetEnabledByNameAsync(ctx, name, location, false);
            },
            EnableModRow = (name, location) =>
            {
                if (location == LooseRootListing.LooseRootLocation)
                { LooseRootService.SetEnabled(ctx.Game, name, true); return Task.CompletedTask; }
                return ModToggle.SetEnabledByNameAsync(ctx, name, location, true);
            },
            DisableFramework = id => FrameworkRegistry.Disable(ctx.DataDir, id),
            EnableFramework = id => FrameworkRegistry.Enable(ctx.DataDir, id),
            DisableDirectInjectProxy = p => _direct.DisableProxy(ctx.Game, p),
            EnableDirectInjectProxy = p => _direct.EnableProxy(ctx.Game, p),
        };
    }

    /// <summary>Surface the needs-launcher hint when the required launcher is set but not found.</summary>
    public void NotifyLauncherMissing()
    {
        CoopLauncherMissing = true;
        SetStatus(() => Loc.Get("MainVm_LauncherMissing"));
    }

    /// <summary>The primary Play. True only when a launch started.</summary>
    [RelayCommand]
    private async Task<bool> Launch()
    {
        if (_ctx is null) return false;
        // Patch Day: a patched game with no choice recorded asks first. The answer goes through the chip's own
        // action path, which records it and (for modded) passes the ban-risk gate; nothing launches from here.
        // Once a choice is recorded ShouldAskAtPlay is false, so this falls straight through and launches the
        // state the choice left on disk (vanilla: mods already stepped aside; modded: mods in place).
        // The game on screen may be mid-load, its verdict not computed yet; the one on hand is the previous
        // game's, and asking from it would skip the question. Hold Play rather than launch unasked.
        if (PatchDay.PlayMustWait(_reloadsInFlight > 0, _patchDayVerdictGameId, _ctx.Game.Id))
        {
            SetStatus(() => Loc.Get("MainVm_StillChecking"));
            return false;
        }
        // A question was asked: whatever the answer launched is not this Play's launch.
        if (await TryAskPatchDayAsync()) return false;
        // Enforcement: with a required launcher and mods enabled, the launcher IS the default Play.
        if (LaunchGuard.RequiresLauncher(_ctx.Game, AnyModsEnabled))
        {
            var launcher = RequiredLauncherTarget();
            if (launcher is null) { NotifyLauncherMissing(); return false; } // never launch a non-existent exe
            return await LaunchTargetExplicit(launcher);
        }
        // Use the state-aware effective target (e.g. Seamless when fully installed) so the primary
        // Launch matches what the button label promised. Fall back to the legacy LauncherService.Launch
        // path for games with no registered targets at all (steam:// / LaunchExe).
        var target = EffectiveLaunchTarget;
        if (target is not null) return await LaunchTargetExplicit(target);
        return LaunchWithNoTarget();
    }

    /// <summary>The legacy no-target launch path (steam:// / LaunchExe) — for games with no registered
    /// LaunchTargets at all, including a <c>LaunchUrl</c>-only entry. Shared by the primary Launch
    /// button and the vanilla/modded launch methods, so a target-less game is never silently left
    /// un-launched by any of the three (F1): each falls back here exactly the way Launch() always did.</summary>
    private bool LaunchWithNoTarget(bool sayLaunched = true)
    {
        if (_ctx is null) return false;
        // Vanilla with no target means the picker found no way to start the game except a mod launcher. The
        // legacy path below would run the default target, which is exactly that launcher. Don't.
        if (CurrentLaunchMode == LaunchMode.Vanilla)
        {
            SetStatus(() => Loc.Get("MainVm_NoWayToStart"));
            return false;
        }
        AutoBackupBeforeLaunch();
        try
        {
            if (!_svc.Launch(_ctx.Game)) { SetStatus(() => Loc.Get("MainVm_NoLaunchTarget")); return false; }
            if (sayLaunched) { var gameName = _ctx.Game.GameName; var mode = CurrentLaunchMode; SetStatus(() => LaunchStatus.Launched(gameName, null, mode)); }
            StampLaunch();
            return true;
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); return false; }
    }

    /// <summary>Run a specific launch target (primary Launch button + dropdown both route here).
    /// Auto-backs up the save, then — for a Steam-DRM exe launcher with Steam closed — starts Steam
    /// and waits before launching, so the launch doesn't silently no-op (the DRM bootstrap needs the
    /// Steam client up). A steam:// target self-starts Steam, so it's not gated.</summary>
    /// <param name="sayLaunched">False for a caller that already wrote its own launching line (the vanilla step-aside,
    /// restore-and-play); otherwise a launch says what it started, rather than leave the last line up while the game runs.</param>
    public async Task<bool> LaunchTargetExplicit(LaunchTarget target, bool offerSaves = true, bool sayLaunched = true)
    {
        if (_ctx is null) return false;
        // The save-type offer: an empty save for this launch beside another mode's characters. Closed, or a copy
        // that failed, means nothing launches. A caller that already asked (the vanilla step-aside) passes false.
        if (offerSaves && !await OfferSaveCopyAsync(target, CurrentLaunchMode)) return false;
        // Steam awareness: an exe launcher (Seamless's ersc_launcher.exe) on a Steam-DRM game
        // silently no-ops if Steam is closed. Auto-start Steam and wait (off the UI thread), or
        // surface a clear message instead of a dead click.
        if (LaunchGuard.NeedsSteamRunning(_ctx.Game, target) && !_steam.IsReady())
        {
            var steamRunning = _steam.IsRunning();
            SetStatus(() => steamRunning ? Loc.Get("MainVm_SteamWaiting") : Loc.Get("MainVm_SteamStarting"));
            var up = await Task.Run(() => _steam.EnsureRunning(TimeSpan.FromSeconds(60)));
            if (!up) { var runningNow = _steam.IsRunning(); SetStatus(() => runningNow ? Loc.Get("MainVm_SteamNotSignedIn") : Loc.Get("MainVm_SteamNotStarted")); return false; }
        }
        AutoBackupBeforeLaunch();
        try
        {
            _svc.Launch(target, _ctx.Game.GameRoot);
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); return false; }
        // The game started. What follows is bookkeeping: a failure there is logged and never turns the launch into a
        // failed one.
        try
        {
            if (sayLaunched) { var gameName = _ctx.Game.GameName; var label = target.Label; var mode = CurrentLaunchMode; SetStatus(() => LaunchStatus.Launched(gameName, label, mode)); }
        }
        catch (Exception e) { Services.AppDiagnostics.Log("launch", e); } // not-prose: log category
        try { StampLaunch(); }
        catch (Exception e) { Services.AppDiagnostics.Log("launch", e); } // not-prose: log category
        try { WatchLaunch(); }
        catch (Exception e) { Services.AppDiagnostics.Log("launch-check", e); } // not-prose: log category
        return true;
    }

    // The launch check of the last launch this view watched, so a hidden start can wait for it before it exits.
    private TaskCompletionSource? _launchCheck;

    /// <summary>Completes when the last watched launch's check has finished, on every path. Already complete when no
    /// launch was watched.</summary>
    public Task LaunchCheckDone => _launchCheck?.Task ?? Task.CompletedTask;

    /// <summary>Watch the launch we just made and say whether the loaders actually ran (B5).
    ///
    /// <para>Fire and forget on purpose: the game is starting, the user is looking at it and not at us,
    /// and nothing here may delay or fail a launch. The status line updates when there is something
    /// worth saying and stays as it was when there is not — which is most launches.</para>
    ///
    /// <para>626 has always known exactly what it enabled and never found out whether any of it ran.
    /// That is the A13 class of bug, whose only witness was the user at the crash.</para></summary>
    private void WatchLaunch()
    {
        var ctx = _ctx;
        if (ctx is null) return;
        var launchedUtc = DateTime.UtcNow;
        var mode = CurrentLaunchMode;   // the mode this launch ran in, read before anything can change it
        // Before the verifier starts, so a hidden start never reads a finished check for this launch. Completed on
        // every path below, the catch included.
        var check = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _launchCheck = check;
        _ = Task.Run(async () =>
        {
            try { await WatchAndFinishAsync(); }
            catch (Exception e) { Services.AppDiagnostics.Log("launch-check", e); check.TrySetResult(); } // not-prose: log category
        });

        async Task WatchAndFinishAsync()
        {
            var (line, outcomes) = await new Services.LaunchVerifier().WatchWithOutcomesAsync(ctx, launchedUtc);
            KnownGoodOffer? offer = null;
            // "What broke", first slice: a modded launch where every loader ran is stamped as the last known good setup;
            // one where a loader did not run gets what changed since then on its status line. Read-only, best effort.
            try
            {
                var exeUtc = StaleLoaders.GameExecutable(ctx)?.Utc;
                if (KnownGood.ShouldStamp(outcomes, mode))
                {
                    KnownGood.Save(ctx.DataDir, KnownGood.Snapshot(ModListing.Resolve(ctx.Game), exeUtc, DateTime.UtcNow));
                    if (string.Equals(_loaderDidNotRunGameId, ctx.Game.Id, StringComparison.Ordinal)) _loaderDidNotRunGameId = null;
                }
                else
                {
                    line = KnownGood.Explain(line, outcomes, KnownGood.Load(ctx.DataDir), ModListing.Resolve(ctx.Game), exeUtc);
                    // Second slice: a modded launch where a loader did not run arms the LAST GOOD offer for this game.
                    if (mode == LaunchMode.Modded && outcomes is not null && outcomes.Any(o => o.Verdict == LoadVerdict.DidNotRun))
                        _loaderDidNotRunGameId = ctx.Game.Id;
                }
                offer = LastGoodOfferFor(ctx, exeUtc);
            }
            catch { /* the plain verifier line still shows */ }
            void Finish()
            {
                try
                {
                    // Only the game this launch was for: the user may have switched while it was watched.
                    if (ReferenceEquals(_ctx, ctx)) LastGoodOffer = offer;
                    if (!string.IsNullOrEmpty(line)) ShowFixedStatus(line); // fixed: the verifier and the known-good explanation compose this line off the UI thread from facts not kept
                }
                finally { check.TrySetResult(); }
            }
            // Back to the UI thread the same way every other background finisher here does. A queue that refuses the
            // work still ends the check.
            if (_dispatcherQueue is { } dq) { if (!dq.TryEnqueue(Finish)) check.TrySetResult(); }
            else Finish();
        }
    }

    /// <summary>Play vanilla: step every active loader aside (reversible), refresh rows, then launch clean.
    /// Refuses before any stash write when the game has no mod lane (F1) — there is nothing to step
    /// aside, and the menu item that reaches this is itself omitted for such a game; this is the
    /// defence-in-depth copy of that guard.</summary>
    public async Task<bool> StepAsideAndLaunchAsync(Action? afterStepAside = null)
    {
        if (_ctx is null) return false;
        // The game this Play is for. After each answer it must still be the one on screen (StillOn).
        var ctx = _ctx;
        if (!MayMoveNow(ctx)) return false;
        if (ModListing.HasNoModLane(ctx)) { SetStatus(() => ModListEmptyState.NoModLane); return false; }
        // The save-type offer goes BEFORE the step-aside: closing it must leave everything as it was, mods
        // included, not a stashed game with nothing running.
        var vanillaTarget = LaunchTargetPicker.Pick(ctx.Game, LaunchMode.Vanilla, _direct.SeamlessFullyInstalled(ctx.Game));
        if (vanillaTarget is not null && !await OfferSaveCopyAsync(vanillaTarget, LaunchMode.Vanilla)) return false;
        // The offer waited on the person: the game could have started, or the game on screen changed, meanwhile.
        if (!MayMoveNow(ctx)) return false;
        IsBusy = true;
        try
        {
            var r = await VanillaLaunch.StepAsideAsync(ctx.DataDir, BuildVanillaOps());
            if (!r.Success)
            {
                ShowFixedStatus(CoreText.Sentences(Loc.Format("MainVm_VanillaFailed", r.Error), CopiedNoteFor(_lastSaveOfferSnapshot))); // fixed: r.Error is a sentence the step-aside composed
                return false;
            }
            afterStepAside?.Invoke();   // Patch Day records its choice before the reload draws the strip
            await ReloadModsAsync();
            var snap = _lastSaveOfferSnapshot;
            SetStatus(() => CoreText.Sentences(Loc.Get("MainVm_VanillaLaunching"), CopiedDoneNoteFor(snap)));
            var target = EffectiveLaunchTarget;
            return target is not null
                ? await LaunchTargetExplicit(target, offerSaves: false, sayLaunched: false)
                : LaunchWithNoTarget(sayLaunched: false);
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); return false; }
        finally { IsBusy = false; }
    }

    /// <summary>
    /// Bring the stashed mods back without launching. During Patch Day this is the chip's own Bring my mods back
    /// (which also moves the build baseline); otherwise a plain restore. Passes the ban-risk gate like any enable.
    /// </summary>
    public async Task BringModsBackAsync()
    {
        if (_ctx is null || CurrentLaunchMode != LaunchMode.Vanilla) return;
        var ctx = _ctx;
        if (!MayMoveNow(ctx)) return;
        if (ModListing.HasNoModLane(ctx)) { SetStatus(() => ModListEmptyState.NoModLane); return; }
        if (ctx.Game.PatchDay is not null) { await PatchDayBringBackAsync(); return; }
        if (!await GateBanRiskEnableAsync()) return;
        if (!MayMoveNow(ctx)) return;
        IsBusy = true;
        try
        {
            var r = await VanillaLaunch.RestoreAsync(ctx.DataDir, BuildVanillaOps());
            if (!r.Success) { ShowFixedStatus(Loc.Format("MainVm_RestoreFailed", r.Error)); return; } // fixed: r.Error is a sentence the restore composed
            await ReloadModsAsync();
            SetStatus(() => Loc.Get("MainVm_ModsBackNothingLaunched"));
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    /// <summary>Play modded: restore exactly the stashed set, refresh rows, then launch with mods.
    /// Refuses before any restore when the game has no mod lane (F1) — see <see cref="StepAsideAndLaunchAsync"/>.</summary>
    public async Task<bool> RestoreAndLaunchAsync(Action? afterRestore = null)
    {
        if (_ctx is null) return false;
        // The game this Play is for. After each answer it must still be the one on screen (StillOn).
        var ctx = _ctx;
        if (!MayMoveNow(ctx)) return false;
        if (ModListing.HasNoModLane(ctx)) { SetStatus(() => ModListEmptyState.NoModLane); return false; }
        // Restoring re-enables the stashed set, so it is an enable like any other: on a ban-risk game the
        // player acknowledges first. Every caller (the Launch menu's "Play modded (restore mods)", Patch Day's
        // Play modded anyway) comes through here, so the gate lives here once rather than at each call site.
        if (!await GateBanRiskEnableAsync()) return false;
        // The save-type offer before anything is restored, like the step-aside: closing it leaves mods where they are.
        var moddedTarget = LaunchTargetPicker.Pick(ctx.Game, LaunchMode.Modded, _direct.SeamlessFullyInstalled(ctx.Game));
        if (moddedTarget is not null && !await OfferSaveCopyAsync(moddedTarget, LaunchMode.Modded)) return false;
        // The gate and the offer waited on the person: the game could have started, or the game on screen changed.
        if (!MayMoveNow(ctx)) return false;
        IsBusy = true;
        try
        {
            var r = await VanillaLaunch.RestoreAsync(ctx.DataDir, BuildVanillaOps());
            if (!r.Success) { ShowFixedStatus(CoreText.Sentences(Loc.Format("MainVm_RestoreFailed", r.Error), CopiedNoteFor(_lastSaveOfferSnapshot))); return false; } // fixed: r.Error is a sentence the restore composed
            afterRestore?.Invoke();
            await ReloadModsAsync();
            var snap = _lastSaveOfferSnapshot;
            SetStatus(() => CoreText.Sentences(Loc.Get("MainVm_ModdedLaunching"), CopiedDoneNoteFor(snap)));
            var target = EffectiveLaunchTarget;
            return target is not null
                ? await LaunchTargetExplicit(target, offerSaves: false, sayLaunched: false)
                : LaunchWithNoTarget(sayLaunched: false);
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); return false; }
        finally { IsBusy = false; }
    }

    /// <summary>True while <paramref name="ctx"/>'s game is still the one on screen. A question waits on the person, and
    /// the game on screen can change before the answer comes (final review C1): the answer then acts on nothing, and
    /// the status line says so. Compared by game id: every reload builds a new context for the same game.</summary>
    private bool StillOn(GameContext ctx)
    {
        if (_ctx is { } now && string.Equals(now.Game.Id, ctx.Game.Id, StringComparison.Ordinal)) return true;
        var name = ctx.Game.GameName;
        SetStatus(() => Loc.Format("MainVm_GameChangedNothingMoved", name));
        return false;
    }

    /// <summary>True when 626 may move <paramref name="ctx"/>'s files now: its game is still on screen and is not
    /// running. Asked on entry and again right before a move, since a question in between can take any time.</summary>
    private bool MayMoveNow(GameContext ctx)
    {
        if (!StillOn(ctx)) return false;
        if (PlayGuard.MayMoveFiles(ctx.Game, _running)) return true;
        var name = ctx.Game.GameName;
        SetStatus(() => Loc.Format("MainVm_GameRunningNothingMoved", name));
        return false;
    }

    // The snapshot the last save-type copy took, so a launch that then fails can still point at the undo.
    private string? _lastSaveOfferSnapshot;

    // After a successful copy the launch status replaces the "Copied…" line, so it carries the undo pointer along.
    // Static over the snapshot it reads, so a status composer captures the value and never the field.
    private static string CopiedDoneNoteFor(string? snapshot) => snapshot is { } snap
        ? Loc.Format("MainVm_SaveCopiedUndo", snap)
        : "";

    private static string CopiedNoteFor(string? snapshot) => snapshot is { } snap
        ? Loc.Format("MainVm_SaveAlreadyCopiedUndo", snap)
        : "";

    /// <summary>
    /// The save-type offer before a launch (spec 2026-11-07-save-type-offer-design). True to go on launching.
    /// The probe runs off the UI thread (Elden Ring's save is about 28 MB) and never blocks a launch by failing.
    /// A copy snapshots the save folder first when the target exists, passes the save-write gate on a high-risk
    /// game, and never writes the source.
    /// </summary>
    private async Task<bool> OfferSaveCopyAsync(LaunchTarget target, LaunchMode mode)
    {
        _lastSaveOfferSnapshot = null;
        if (_ctx is null || AskSaveOffer is not { } ask) return true;
        var ctx = _ctx;
        var game = ctx.Game;
        var dir = ctx.SaveDir;
        // The dismissal as stored, not as loaded: the Saves dialog's "Offer again" edits the registry through its own
        // fresh copy of this game, and this window's copy wouldn't see it until the next reload.
        try { game.SaveOfferDismissed = _svc.LoadRegistry().Games.FirstOrDefault(g => g.Id == game.Id)?.SaveOfferDismissed; }
        catch { /* keep the in-memory value */ }
        SaveOfferPlan? plan;
        try { plan = await Task.Run(() => SaveOfferProbe.For(game, dir, mode, target)); }
        catch { return true; }
        if (plan is null || string.IsNullOrEmpty(dir)) return true;

        var answer = await ask(plan, game.GameName);
        // The answer is for the game it was asked about: on another game it copies nothing and launches nothing.
        if (answer is not null && !StillOn(ctx)) return false;
        switch (answer?.Choice)
        {
            case null:
                SetStatus(() => Loc.Get("MainVm_NothingLaunched"));
                return false;
            case SaveOfferChoice.PlayWithout:
                return true;
            case SaveOfferChoice.DontAsk:
                try
                {
                    _svc.DismissSaveOffer(game.Id, plan.Target.Extension);
                    game.SaveOfferDismissed = (game.SaveOfferDismissed ?? Array.Empty<string>()).Append(plan.Target.Extension).ToList();
                }
                catch { /* a dismissal that didn't save just asks again next time */ }
                return true;
        }

        if (answer.Source is not { } source) return true;
        // The probe already refused to offer on a game whose saves 626 must not write; checked again here, at the write.
        if (SaveWritePolicy.Refusal(game) is not null) { SetStatus(() => SaveWritePolicy.Refusal(game) ?? ""); return false; }
        if (!await GateSaveWriteAsync()) { SetStatus(() => Loc.Get("MainVm_NothingCopied")); return false; }
        try
        {
            var (snapshot, _) = SaveOfferCopy.Run(dir, ctx.SavesDir, plan, source);
            _lastSaveOfferSnapshot = snapshot.FileName;
            var from = source.Type.Label;
            var to = plan.Target.Label;
            var file = snapshot.FileName;
            SetStatus(() => Loc.Format("MainVm_SaveCopied", from, to, from, file));
            return true;
        }
        catch (Exception e)
        {
            SetStatus(() => Loc.Format("MainVm_SaveCopyFailed", ErrorRemedy.Describe(e)));
            return false;
        }
    }

    // When the game opts in, snapshot the save (auto) and prune before launching. Best-effort —
    // a backup failure surfaces but never blocks play.
    private void AutoBackupBeforeLaunch()
    {
        if (_ctx is null || !_ctx.Game.AutoBackupOnLaunch) return;
        var dir = _ctx.SaveDir;
        if (string.IsNullOrEmpty(dir) || !System.IO.Directory.Exists(dir)) return;
        try
        {
            SaveManager.Backup(dir, _ctx.SavesDir, "before-launch", auto: true); // not-prose: snapshot label, persisted
            SaveManager.Prune(_ctx.SavesDir, _ctx.Game.SaveAutoKeep ?? int.MaxValue);
        }
        catch (Exception e) { SetStatus(() => Loc.Format("MainVm_AutoBackupFailed", ModManager.Core.Text.CoreTextArg.MessageOf(e))); }
    }

    // Stamp the recency signal after a successful launch: GameEntry.LastLaunchedUtc + an append to the
    // own-launch log (LauncherService.StampLaunch). Never touches the launch mechanism itself, and a
    // stamping failure is non-fatal — recency just degrades to the Steam source next load.
    private void StampLaunch()
    {
        if (_ctx is null) return;
        try { _svc.StampLaunch(_ctx.Game.Id); }
        catch { /* recency degrades to Steam; never block or report on a launch that already happened */ }
    }

    /// <summary>The verified launch options for the active game (internal + external), for the dialog.</summary>
    public IReadOnlyList<LaunchOption> ActiveLaunchOptions => LaunchOptions.For(_ctx?.Game.SteamAppId);

#if FULL
    // FULL flavor only — the EAC-disable toggle is stripped from the sealed Store SKU. AntiCheat (the
    // Core mechanism) is absent from the Store Core binary, and LaunchOptions.For filters the toggle
    // option out for Store, so these call sites compile out cleanly.
    /// <summary>Current anti-cheat state for a toggle option on the active game.</summary>
    public AntiCheatState AntiCheatStateOf(LaunchOption opt)
    {
        var folder = DirectInjectService.PlayFolder(_ctx?.Game.GameRoot);
        return folder is null || opt.Bootstrapper is null
            ? AntiCheatState.Unsupported
            : AntiCheat.State(folder, opt.Bootstrapper);
    }

    /// <summary>Flip a game's anti-cheat (reversible swap); returns the resulting state.</summary>
    public AntiCheatState SetAntiCheat(LaunchOption opt, bool turnOn)
    {
        var folder = DirectInjectService.PlayFolder(_ctx?.Game.GameRoot);
        if (folder is null || opt.Bootstrapper is null || opt.RealExe is null) return AntiCheatState.Unsupported;
        try
        {
            if (turnOn) AntiCheat.Enable(folder, opt.Bootstrapper);
            else AntiCheat.Disable(folder, opt.Bootstrapper, opt.RealExe);
            var on = turnOn;
            SetStatus(() => on
                ? Loc.Get("MainVm_AcOnline")
                : Loc.Get("MainVm_AcOffline"));
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        return AntiCheatStateOf(opt);
    }
#endif

    /// <summary>Run an internal launch option (the app starts the real exe directly).</summary>
    public async Task RunInternalOption(LaunchOption opt)
    {
        if (_ctx is null || opt.Exe is null) return;
        // Built by Core so it carries the option's environment and anti-cheat flag, as the scanned target does.
        // ACE COMBAT 8 run without SteamAppId exits mid-init.
        await LaunchTargetExplicit(LaunchScan.TargetFor(opt, _ctx.Game.GameRoot, opt.Title));
    }

    [RelayCommand]
    private async Task FetchMetadata()
    {
        if (_ctx is null) return;
        IsBusy = true;
        try
        {
            // CF name-search over the installed mods. Nexus md5 identification can't run here: Nexus
            // matches the published-archive md5, and installed mods are already extracted (the archive
            // is gone) — Nexus identifies at DROP time instead (Md5IdentifyArchivesAsync on intake).
            // Vortex-deployed mods ARE identifiable here: their deployment manifest records the Nexus
            // modId, so we can fetch by id without needing the original archive.
            var r = await Scanner.RefreshMetadataByNameAsync(_ctx, _svc.CurseForge);
            var vtx = 0;
            if (_nexus.IsConnected)
            {
                try { vtx = (await Scanner.IdentifyVortexNexusAsync(_ctx, NexusSource)).Matched; }
                catch { /* best-effort; CF result still stands */ }
            }
            await ReloadModsAsync();
            var resolved = r.GameId is not null;
            var matched = r.Matched;
            var total = r.Total;
            var vortex = vtx;
            SetStatus(() => !resolved
                ? (vortex > 0 ? Loc.Plural("MainVm_FilledVortex", vortex) : Loc.Get("MainVm_CfNotResolved"))
                : vortex > 0 ? Loc.Format("MainVm_CfMatchedVortex", matched, total, vortex)
                : Loc.Format("MainVm_CfMatched", matched, total));
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    // ---------- Nexus connection ----------

    public bool NexusConnected => _nexus.IsConnected;

    /// <summary>The loaded Nexus mod source from the shared <see cref="ModSourceRegistry"/> — the plugin's
    /// <see cref="IModSource"/> when the FULL flavor loaded one, null on the STORE flavor / zero-plugins
    /// path. Every user-facing Nexus action (endorse heart, "Refresh Nexus stats", the update poll) routes
    /// through this instead of Core's <c>NexusClient</c>, as does scan-time md5-identify (<c>Scanner</c>'s
    /// <c>Md5Identify*</c> / <c>IdentifyVortexNexusAsync</c> + <c>Ue4ssLuaInstaller.IdentifyMetadataAsync</c>,
    /// rewired in B2a). When null the surfaces are absent and identify no-ops — the app stays a complete
    /// product without them (the zero-plugins invariant).
    /// <para>As of B2b-1 every read also routes here: the library-wide endorse-heart sync + windowed
    /// update poll (<c>NexusRefresh.RefreshAllAsync</c>) and the manual-URL match all go through this
    /// <c>IModSource</c>. Core's <c>NexusClient</c> has zero live callers left.</para></summary>
    private IModSource? NexusSource => _sources.ById("nexus"); // not-prose: source id

    /// <summary>True when the user-facing Nexus surfaces should be shown: a Nexus source is loaded AND the
    /// account is connected. Drives the "Refresh Nexus stats" menu item visibility and the endorse heart.
    /// On the STORE flavor the registry is empty, so this is false and the surfaces are absent.</summary>
    public bool NexusActionsAvailable => NexusSource is not null && _nexus.IsConnected;
    public Visibility NexusActionsVisibility => NexusActionsAvailable ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The dark-window gate for USER-SCOPED Nexus features (endorse, md5 identify/backfill,
    /// refresh-stats, loose-identify apply). False when the OAuth client_id hasn't been delivered yet
    /// (secure sign-in not finalized) or the account isn't connected. The unauthenticated GraphQL
    /// search (loose-identify propose) is never routed through this — it stays available regardless.</summary>
    public bool NexusUserFeaturesAvailable =>
        NexusAuthGate.CanUseUserScopedFeatures(_oauth.Config.IsConfigured, _nexus.IsConnected);

    /// <summary>True once the OAuth client_id has been delivered (secure sign-in configured). False = the
    /// dark window — the Settings "Connect Nexus account" button is disabled with a "finalizing" note.</summary>
    public bool NexusSignInConfigured => _oauth.Config.IsConfigured;

    /// <summary>
    /// The one line for "you are not signed in to Nexus".
    ///
    /// <para>Three different phrasings shipped, and they did not merely differ in wording — they
    /// gave different DIRECTIONS. Four sites said "(toolbar -> Nexus)" and the only place a user can
    /// actually connect is the Settings dialog's "Connect Nexus account" button, so following that
    /// message led somewhere with nothing to click. A remedy that names the wrong place is worse
    /// than no remedy: it spends the user's trust before it fails them.</para>
    ///
    /// <para>One constant, so a pre-check and the operation it guards cannot drift apart — the
    /// property those two must agree on is now that they are the same string.</para>
    /// </summary>
    private static string NexusNotConnectedMessage => Loc.Get("MainVm_NexusNotConnected");

    /// <summary>Status message for a gated user-scoped action — distinguishes the dark window
    /// ("finalizing sign-in") from a plain disconnected state so the copy never tells the user to
    /// "connect" when connecting isn't yet possible.</summary>
    private static string NexusUnavailableMessageFor(bool configured) =>
        !configured
            ? Loc.Get("MainVm_NexusFinalizing")
            : Loc.Get("MainVm_NexusConnectFirst");

    /// <summary>True when the launcher discarded a pre-OAuth API key on load — the shell shows a one-time
    /// reconnect notice on startup.</summary>
    public bool NexusLegacyKeyDiscarded => _nexus.LegacyKeyWasDiscarded;

    /// <summary>Whether the active game resolves a Nexus domain (stored, or by Steam app id). The
    /// window consults this before running loose-identify so the no-domain case gets a clear
    /// message dialog instead of a silent no-op.</summary>
    public bool ActiveGameHasNexusDomain =>
        _ctx is not null && !string.IsNullOrWhiteSpace(NexusDomains.Effective(_ctx.Game));

    /// <summary>Catalog browse is available on the FULL build when the loaded Nexus source supports
    /// IModCatalog and the active game resolves a Nexus domain. On STORE / no-plugin / older plugin the
    /// source isn't IModCatalog, so this is false and the menu item is absent. The capability check IS the
    /// flavor gate — no #if FULL.</summary>
    public bool CatalogAvailable =>
        NexusActionsAvailable && NexusSource is IModCatalog && ActiveGameHasNexusDomain;
    public Visibility CatalogVisibility => CatalogAvailable ? Visibility.Visible : Visibility.Collapsed;

    // Wave 8, item 3. CatalogVisibility alone made the button VANISH whenever browsing was
    // unavailable, collapsing three unrelated situations into the same nothing: not signed in, plugin
    // missing, and "Nexus has no page for this game". The first two are one step from working, and
    // saying nothing about either is what made the app present as though the in-app storefront had
    // never been built. ModBrowseRules decides; this only publishes it.
    /// <summary>
    /// Remove a framework the launcher installed, reversing its own install from the recorded
    /// manifest (wave 9).
    ///
    /// <para>This lived in the Settings inventory and nowhere else, so moving that inventory out
    /// without bringing it along would have removed something the user can do. It is scoped to the
    /// ACTIVE game here, where the Settings copy walked every sibling game directory - Settings is
    /// global and the tools row is not, and per-game is what "uninstall this chip" actually means.</para>
    /// </summary>
    public string UninstallFramework(string frameworkId)
    {
        if (_ctx is null) return Loc.Get("MainVm_NoActiveGame");
        try
        {
            var match = FrameworkRegistry.List(_ctx.DataDir).FirstOrDefault(m => m.FrameworkId == frameworkId);
            if (match is null) return Loc.Format("MainVm_FrameworkNotInstalled", frameworkId);
            FrameworkRegistry.Uninstall(_ctx.DataDir, frameworkId, match.InstallPath);
            return Loc.Format("MainVm_FrameworkUninstalled", match.DisplayName);
        }
        catch (Exception ex) { return Loc.Format("MainVm_FrameworkUninstallFailed", frameworkId, ModManager.Core.Text.CoreTextArg.MessageOf(ex)); }
    }

    /// <summary>
    /// Point the launcher at a direct-inject mod's real config file (wave 9). The per-game override
    /// store is unchanged - only where the user reaches it moved, from a Settings catalog browser onto
    /// the mod row.
    /// </summary>
    public string SetDirectInjectConfigOverride(string modId, string relativePath, string absolutePath)
    {
        if (_ctx is null) return Loc.Get("MainVm_NoActiveGame");
        try
        {
            var current = ModManager.Core.Catalog.DirectInjectConfigOverrides.Load(_ctx.DataDir);
            var map = current.OverridesByModId.ToDictionary(kv => kv.Key, kv => new Dictionary<string, string>(kv.Value));
            if (!map.TryGetValue(modId, out var forMod))
            {
                forMod = new Dictionary<string, string>();
                map[modId] = forMod;
            }
            forMod[relativePath] = absolutePath;
            ModManager.Core.Catalog.DirectInjectConfigOverrides.Save(
                _ctx.DataDir,
                new ModManager.Core.Catalog.DirectInjectConfigOverrides(map));
            return Loc.Format("MainVm_ConfigPathSet", absolutePath);
        }
        catch (Exception ex) { return Loc.Format("MainVm_OverrideFailed", ModManager.Core.Text.CoreTextArg.MessageOf(ex)); }
    }

    private BrowseAffordance Browse => ModBrowseRules.For(
        connected: NexusActionsAvailable,
        catalogCapable: NexusSource is IModCatalog,
        hasDomain: ActiveGameHasNexusDomain);

    public Visibility BrowseButtonVisibility =>
        HasGame && Browse.Show ? Visibility.Visible : Visibility.Collapsed;
    public string BrowseButtonLabel => Browse.Label;
    public string BrowseButtonDetail => Browse.Detail;
    /// <summary>True when pressing it opens the storefront; false when it opens the remedy instead.</summary>
    public bool BrowseCanAct => Browse.CanBrowse;
    public BrowseRemedy BrowseRemedyNeeded => Browse.Remedy;

    private void NotifyBrowse()
    {
        OnPropertyChanged(nameof(BrowseButtonVisibility));
        OnPropertyChanged(nameof(BrowseButtonLabel));
        OnPropertyChanged(nameof(BrowseButtonDetail));
        OnPropertyChanged(nameof(BrowseCanAct));
    }

    /// <summary>Adult-excluded Nexus catalog search for the active game. Self-timeouts (~10s) so a hung
    /// request can't wedge the dialog; never throws (empty list on any failure). Adult exclusion is
    /// server-side in the plugin — the launcher receives only clean hits.</summary>
    public async Task<IReadOnlyList<SourceSearchHit>> SearchCatalogAsync(string query)
    {
        if (_ctx is null || NexusSource is not IModCatalog catalog) return System.Array.Empty<SourceSearchHit>();
        var domain = NexusDomains.Effective(_ctx.Game);
        // A blank query is intentional: it's the default catalog view (the plugin returns the game's
        // most-endorsed listing). Only a missing domain short-circuits to empty.
        if (string.IsNullOrWhiteSpace(domain))
            return System.Array.Empty<SourceSearchHit>();
        try
        {
            var search = catalog.SearchCatalogAsync(domain, query);
            var done = await Task.WhenAny(search, Task.Delay(TimeSpan.FromSeconds(10))).ConfigureAwait(false);
            if (done != search) return System.Array.Empty<SourceSearchHit>();
            var hits = await search.ConfigureAwait(false);
            // Growth is free (design intent, Task 7's ModNameIndexSource.Grow) — these hits were
            // already fetched for the search view; fold them into the per-game name index so a later
            // discovery sweep can identify an extracted copy without a network round-trip.
            if (hits.Count > 0 && _ctx is { } ctx) _nameIndex.Grow(ctx.DataDir, hits);
            return hits;
        }
        catch { return System.Array.Empty<SourceSearchHit>(); }
    }

    /// <summary>Rich catalog browse (cards, sort views, category filter, paging, per-user badges) —
    /// available when the loaded plugin implements the Phase 1 capability. Older plugins fall back to the
    /// simpler <see cref="CatalogAvailable"/> path, and STORE/no-plugin leaves both false.</summary>
    public bool CatalogBrowseAvailable =>
        NexusActionsAvailable && NexusSource is IModCatalogBrowse && ActiveGameHasNexusDomain;
    public Visibility CatalogBrowseVisibility => CatalogBrowseAvailable ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Fetch one catalog page for the active game. Self-timeouts (~10s) so a hung request can't
    /// wedge the view; never throws (empty page on any failure).</summary>
    public async Task<CatalogPage> BrowseCatalogAsync(
        string? text, CatalogSort sort, string? category, int offset, int count = 20)
    {
        if (_ctx is null || NexusSource is not IModCatalogBrowse browse) return CatalogPage.Empty;
        var domain = NexusDomains.Effective(_ctx.Game);
        if (string.IsNullOrWhiteSpace(domain)) return CatalogPage.Empty;
        try
        {
            var call = browse.BrowseCatalogAsync(new CatalogQuery(domain!, text, sort, category, offset, count));
            var done = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(10))).ConfigureAwait(false);
            if (done != call) return CatalogPage.Empty;
            var page = await call.ConfigureAwait(false);
            // Growth is free — these hits were already fetched for the browse view; fold them into the
            // per-game name index so a later discovery sweep can identify an extracted copy for free.
            if (page.Hits.Count > 0 && _ctx is { } ctx) _nameIndex.Grow(ctx.DataDir, page.Hits);
            return page;
        }
        catch { return CatalogPage.Empty; }
    }

    /// <summary>Mod detail (description, art, stats, requirements, viewer state) is available when the
    /// loaded plugin implements the Phase 2 capability. Older plugins (Phase 1 browse-only, or none) leave
    /// this false, so a card click on those builds simply doesn't try to open a dead dialog.</summary>
    public bool CatalogDetailAvailable => NexusActionsAvailable && NexusSource is IModCatalogDetail;
    public Visibility CatalogDetailVisibility => CatalogDetailAvailable ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Endorse/track are available when the loaded plugin implements the Phase 2 actions
    /// capability. Both mutate the user's real Nexus account — <see cref="SetEndorsedAsync"/> and
    /// <see cref="SetTrackedAsync"/> below are plain pass-throughs meant to fire only from an explicit UI
    /// click, never from an init/refresh/reload path.</summary>
    public bool CatalogActionsAvailable => NexusActionsAvailable && NexusSource is IModCatalogActions;
    public Visibility CatalogActionsVisibility => CatalogActionsAvailable ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Fetch one mod's detail for the active game. Self-timeouts (~10s) so a hung request can't
    /// wedge the dialog; never throws (null on any failure).</summary>
    public async Task<CatalogDetail?> GetModDetailAsync(int gameId, int modId)
    {
        if (NexusSource is not IModCatalogDetail detail) return null;
        try
        {
            var call = detail.GetModDetailAsync(gameId, modId);
            var done = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(10))).ConfigureAwait(false);
            return done == call ? await call.ConfigureAwait(false) : null;
        }
        catch { return null; }
    }

    /// <summary>Endorse/un-endorse a mod on the user's real Nexus account. A plain pass-through to the
    /// plugin — call only in direct response to an explicit UI click, never from an init/refresh/reload
    /// path. Never throws (false on any failure, so the UI can revert its optimistic toggle).</summary>
    public async Task<bool> SetEndorsedAsync(string uid, bool endorsed)
    {
        if (NexusSource is not IModCatalogActions actions) return false;
        try { return await actions.SetEndorsedAsync(uid, endorsed).ConfigureAwait(false); }
        catch { return false; }
    }

    /// <summary>Track/untrack a mod on the user's real Nexus account. A plain pass-through to the plugin —
    /// call only in direct response to an explicit UI click, never from an init/refresh/reload path. Never
    /// throws (false on any failure, so the UI can revert its optimistic toggle).</summary>
    public async Task<bool> SetTrackedAsync(string uid, bool tracked)
    {
        if (NexusSource is not IModCatalogActions actions) return false;
        try { return await actions.SetTrackedAsync(uid, tracked).ConfigureAwait(false); }
        catch { return false; }
    }

#if FULL
    /// <summary>The off-Store plugin feed, stashed on wire-up so <see cref="ConnectNexusAsync"/> can trigger
    /// the consented first-install fetch after an OAuth connect without reaching back into the DI container.
    /// FULL-only — the type itself is absent from the STORE build.</summary>
    private PluginFeedSource? _feed;

    /// <summary>Subscribe to the off-Store feed's hot-load signal so the first-ever Nexus connect lights
    /// up the Nexus surfaces immediately. Without this, <see cref="NexusActionsAvailable"/> was evaluated
    /// while the registry was still empty (no plugin) and stayed false until the next rescan / game switch.
    /// The event fires on a background thread, so the handler marshals to the UI thread (the same
    /// <see cref="DispatcherQueue"/> the VM uses elsewhere) before re-notifying + reloading rows. Wired
    /// from the MainWindow ctor — keeps the shared ctor untouched and absent from the STORE build.</summary>
    public void WirePluginFeed(PluginFeedSource feed)
    {
        _feed = feed;
        _hooks.Add(_hooks.Guard((_, _) =>
        {
            async void Apply()
            {
                // async void (DispatcherQueue callback) — never let an exception escape the UI thread.
                try
                {
                    OnPropertyChanged(nameof(NexusActionsAvailable));
                    OnPropertyChanged(nameof(NexusActionsVisibility));
                    OnPropertyChanged(nameof(CatalogAvailable));
                    OnPropertyChanged(nameof(CatalogVisibility));
        NotifyBrowse();
                    NotifyBrowse();
            NotifyBrowse();
                    OnPropertyChanged(nameof(CatalogBrowseAvailable));
                    OnPropertyChanged(nameof(CatalogBrowseVisibility));
                    OnPropertyChanged(nameof(CatalogDetailAvailable));
                    OnPropertyChanged(nameof(CatalogDetailVisibility));
                    OnPropertyChanged(nameof(CatalogActionsAvailable));
                    OnPropertyChanged(nameof(CatalogActionsVisibility));
                    // Re-detect + reload rows so per-row Nexus state reflects the now-loaded plugin.
                    // RedetectActiveAsync re-runs the scan with the registered source; it calls
                    // ReloadModsAsync internally (which fires the auto-check poll).
                    await RedetectActiveAsync();
                    // Re-identify what CAN be identified post-install: Vortex-deployed Nexus mods carry the
                    // modId in their manifest (no archive needed). This backfills the ids so the stats sweep
                    // below fills their hearts on hot-load — without it, mods that predate the plugin (and so
                    // were never identified through a then-null source) would stay dark until the next manual
                    // backfill. Best-effort. (Mods raw-dropped before the plugin existed have no recoverable
                    // md5 — the archive is gone — so those genuinely need the manual "Fetch metadata" or a
                    // re-drop; that's an inherent limit of post-extract identify, not a bug.)
                    if (_ctx is not null && NexusSource is { } src)
                    {
                        try { await Scanner.IdentifyVortexNexusAsync(_ctx, src); } catch { /* best-effort identify */ }
                    }
                    // RefreshNexusStatsAsync runs the full RefreshAllAsync sweep — including the one
                    // bulk GetUserEndorsementsAsync → ApplyEndorsements pass that fills hearts — then reloads.
                    // Not debounced: the hot-load event fires exactly once per install and the hearts must be
                    // live immediately, not gated behind 24h.
                    await RefreshNexusStatsAsync();
                }
                catch (Exception ex) { SetStatus(() => ErrorRemedy.Describe(ex)); }
            }
            if (_dispatcherQueue is { } dq) dq.TryEnqueue(Apply);
            else Apply();
        }), h => feed.PluginLoaded += h, h => feed.PluginLoaded -= h);
    }
#endif

    /// <summary>Status dot for the Nexus toolbar button — accent-green when connected, danger-red
    /// when disconnected. The dot IS the affordance now (no separate ACCOUNT section label), so the
    /// state has to read at a glance. Resource-backed brushes so theme switches propagate via
    /// ThemeService.Set's in-place color mutation.</summary>
    public Brush NexusStatusBrush => NexusConnected
        ? ((Brush)Application.Current.Resources["ThemeAccent"]) // not-prose: theme resource key
        : ((Brush)Application.Current.Resources["ThemeDanger"]); // not-prose: theme resource key

    public string? NexusUser => _nexus.ConnectedUser;
    public bool NexusPremium => _nexus.ConnectedPremium;

    /// <summary>Label for the title-bar account chip. It deliberately does NOT say "Nexus" while
    /// connected: the Browse Nexus action button sits in the same bar, and two controls both reading
    /// "Nexus" (one a status jump-link, one a browse action) reads as a repeat. Connected, the chip is
    /// about WHO you are signed in as, so it shows the account name. Disconnected, it is a call to
    /// action — and the Browse button is hidden in that state, so nothing is duplicated either way.</summary>
    public string NexusChipLabel =>
        !_nexus.IsConnected ? Loc.Get("MainVm_NexusChipConnect")
        : string.IsNullOrWhiteSpace(_nexus.ConnectedUser) ? Loc.Get("MainVm_NexusChipAccount")
        : _nexus.ConnectedUser!;

    /// <summary>Tooltip for the account chip — carries the Premium/Free tag the compact label drops.</summary>
    public string NexusChipTooltip =>
        !_nexus.IsConnected
            ? Loc.Get("MainVm_NexusTipConnect")
            : Loc.Format("MainVm_NexusTipSignedIn", NexusAccountLine);

    /// <summary>The connected account line, with a Premium/Free tag — null when not connected.</summary>
    public string? NexusAccountLine => NexusAccountLineFor(_nexus.IsConnected, _nexus.ConnectedPremium, _nexus.ConnectedUser);

    // Static over the account's facts, so a status composer captures them and never the service.
    private static string? NexusAccountLineFor(bool connected, bool premium, string? user) =>
        !connected ? null : (premium ? Loc.Format("MainVm_NexusAccountPremium", user) : Loc.Format("MainVm_NexusAccountFree", user));

    /// <summary>Re-fetch the connected account's identity (name + premium) under the current OAuth bearer,
    /// offline-safe. NOT the token-refresh delegate (<see cref="NexusService.RefreshAsync"/>, which takes a
    /// refresh token) — this re-hits validate.json to refresh the display name + premium tag.</summary>
    public Task RefreshNexusAsync() => _oauth.RefreshIdentityAsync();

    /// <summary>Precondition check for the downloads-folder backfill, run BEFORE the folder picker
    /// opens. Mirrors <see cref="BackfillNexusAsync"/>'s own chain in the same order and with the
    /// same wording — a check that drifts from the operation it guards is worse than no check,
    /// because the user is told one thing and then fails on another. Writes the reason and returns
    /// false when the operation cannot run; the caller simply returns. The first check is deliberately
    /// narrow (source null only) because disconnected and dark-window states have more accurate messages
    /// on the next line via <see cref="NexusUserFeaturesAvailable"/>.</summary>
    public bool CanBackfillFromDownloads()
    {
        if (NexusSource is null) { SetStatus(() => NexusNotConnectedMessage); return false; }
        if (!NexusUserFeaturesAvailable) { var nexusConfigured = _oauth.Config.IsConfigured; SetStatus(() => NexusUnavailableMessageFor(nexusConfigured)); return false; }
        if (!ActiveGameHasNexusDomain) { SetStatus(() => Loc.Get("MainVm_NoNexusDomain")); return false; }
        return true;
    }

    /// <summary>Backfill metadata for already-installed mods by md5-matching the user's downloaded
    /// Nexus ARCHIVES (the only thing with the hash Nexus indexes). Each archive's match fills the
    /// metadata for every installed mod that came from it.</summary>
    public async Task BackfillNexusAsync(IReadOnlyList<string> archives)
    {
        if (_ctx is null) return;
        if (NexusSource is not { } source) { SetStatus(() => NexusNotConnectedMessage); return; }
        if (!NexusUserFeaturesAvailable) { var nexusConfigured = _oauth.Config.IsConfigured; SetStatus(() => NexusUnavailableMessageFor(nexusConfigured)); return; }
        if (string.IsNullOrWhiteSpace(NexusDomains.Effective(_ctx.Game))) { SetStatus(() => Loc.Get("MainVm_NoNexusDomain")); return; }
        if (archives.Count == 0) { SetStatus(() => Loc.Get("MainVm_NoArchivesInFolder")); return; }
        IsBusy = true;
        try
        {
            var n = (await Scanner.Md5IdentifyArchivesAsync(_ctx, source, archives)).Matched;
            var archiveCount = archives.Count;
            await RefreshThenSayAsync(() => n > 0
                ? Loc.Plural("MainVm_Backfilled", n, Loc.Plural("MainVm_NexusArchiveCount", archiveCount))
                : Loc.Plural("MainVm_ScannedNoMatches", archiveCount));
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    /// <summary>Manual "Refresh Nexus stats": poll Nexus <em>by mod id</em> (no archive needed) over
    /// every identified mod in the active game — refreshing endorsements / downloads / availability and
    /// capturing the upstream current version (which drives the UPDATE chip). The installed version is
    /// preserved (it's the "what you have" side of the compare).
    ///
    /// <para><b>Routes through the loaded Nexus <see cref="IModSource"/> plugin</b> (resolved from the
    /// shared <see cref="ModSourceRegistry"/>) — not Core's <c>NexusClient</c>. The whole sweep is
    /// delegated to <see cref="NexusRefresh.RefreshAllAsync"/>, which fetches each identified mod by id
    /// (selective <c>Overlay</c> — stats + upstream version only, never the manual match's title), then
    /// runs <em>one</em> bulk <see cref="IModSource.GetUserEndorsementsAsync"/> to sync hearts
    /// library-wide (so an endorsement made on the website reflects here, not just the ones toggled in
    /// the launcher). The selective overlay preserves the persisted heart; the bulk sync is the only
    /// writer and is best-effort. A small inter-call delay throttles the sweep; a 429 stops it and
    /// reports partial progress (the rate-limit note). When no plugin is loaded (STORE flavor /
    /// zero-plugins) the source is null and the action is absent.</para></summary>
    public async Task RefreshNexusStatsAsync()
    {
        if (_ctx is null) return;
        if (NexusSource is not { } source) { SetStatus(() => NexusNotConnectedMessage); return; }
        if (!NexusUserFeaturesAvailable) { var nexusConfigured = _oauth.Config.IsConfigured; SetStatus(() => NexusUnavailableMessageFor(nexusConfigured)); return; }
        var domain = NexusDomains.Effective(_ctx.Game);
        if (string.IsNullOrWhiteSpace(domain)) { SetStatus(() => Loc.Get("MainVm_NoNexusDomain")); return; }

        // key -> meta for the rows we can resolve a Nexus id for. RefreshAllAsync skips the rest with
        // no network call; we map results back to keys by re-resolving the (deterministic) id below.
        var byKey = Scanner.LoadMetadata(_ctx);
        var identified = byKey.Where(kv => NexusRefresh.ResolveModId(kv.Value) is not null).ToList();
        if (identified.Count == 0) { SetStatus(() => Loc.Get("MainVm_NoIdentifiedToRefresh")); return; }

        IsBusy = true;
        try
        {
            // Small inter-call delay, well under the burst ceiling; RefreshAllAsync applies it between
            // (not before) calls so a one-item sweep pays nothing. The sweep also runs the one bulk
            // GetUserEndorsementsAsync -> ApplyEndorsements pass that syncs hearts library-wide.
            var result = await NexusRefresh.RefreshAllAsync(
                identified.Select(kv => kv.Value), domain!, source,
                throttle: () => System.Threading.Tasks.Task.Delay(120));

            if (result.Updated.Count > 0)
            {
                // Re-resolve each refreshed meta's id back to its on-disk key (id-resolution is
                // deterministic and identity fields survive the refresh, so the lookup is exact).
                var keyById = new Dictionary<int, string>();
                foreach (var kv in identified)
                    if (NexusRefresh.ResolveModId(kv.Value) is { } id)
                        keyById[id] = kv.Key;

                var writes = new List<(string, ModMeta)>();
                foreach (var meta in result.Updated)
                    if (NexusRefresh.ResolveModId(meta) is { } id && keyById.TryGetValue(id, out var key))
                        writes.Add((key, meta));

                Scanner.WriteManyMeta(_ctx, writes);
                await ReloadModsAsync();
            }

            var rateLimited = result.RateLimited;
            var refreshed = result.Refreshed;
            var updates = result.UpdatesAvailable;
            SetStatus(() => rateLimited
                ? Loc.Get("MainVm_NexusRateLimit")
                : Loc.Format("MainVm_Refreshed", Loc.Plural("MainVm_ModCount", refreshed), Loc.Plural("MainVm_UpdateCount", updates)));
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    /// <summary>The Advanced menu's entry into <see cref="FillMissingDetailsAsync"/> — it owns the
    /// busy ring, the Stop button, and the cancellation source, which the unified identify run owns
    /// for itself when it composes the same pass. The pass itself lives in one place only.</summary>
    public async Task EnrichMetadataAsync()
    {
        if (_ctx is null) return;
        var ctx = _ctx!;

        using var cts = new CancellationTokenSource();
        if (!TryBeginLongOp(cts, Loc.Get("MainVm_OpGettingDetails"))) return;
        try { await FillMissingDetailsAsync(ctx, cts.Token); }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { EndLongOp(); }
    }

    /// <summary>
    /// Fill in descriptions and cover art for rows we identified but never fully described.
    ///
    /// <para>Needed because the two paths that PRODUCE an identification both leave these holes: a
    /// name search returns no full description, and once a row is identified nothing revisits it —
    /// <c>LooseIdentify.Candidates</c> skips identified rows by design, and the background update
    /// poll only ever looks at mods with a NEW FILE upstream. A three-year-old mod would sit named
    /// and blank forever. This sweep asks Nexus by mod id, which returns the full metadata, and
    /// <c>NexusRefresh.Overlay</c> fills only the holes — anything already known is kept.</para>
    ///
    /// <para>NEVER PRODUCES A REVIEWABLE ROW, and that is the point. Every row it touches already
    /// resolves to a Nexus mod id, so this is detail about an identity that is already established,
    /// not a claim about WHICH mod something is. It runs unconditionally inside the unified run and
    /// reports only through the status line — nothing it does reaches
    /// <see cref="ReviewIdentifyRun"/>. Returns the number of rows filled so a caller can say so.</para>
    /// </summary>
    private async Task<int> FillMissingDetailsAsync(GameContext ctx, CancellationToken ct)
    {
        if (NexusSource is not { } source) { SetStatus(() => NexusNotConnectedMessage); return 0; }
        if (!_nexus.IsConnected) { SetStatus(() => NexusNotConnectedMessage); return 0; }
        var domain = NexusDomains.Effective(ctx.Game);
        if (string.IsNullOrWhiteSpace(domain)) { SetStatus(() => Loc.Get("MainVm_NoNexusDomain")); return 0; }

        var byKey = Scanner.LoadMetadata(ctx);
        var candidates = NexusRefresh.SelectEnrichmentCandidates(byKey.Values);
        if (candidates.Count == 0) { SetStatus(() => Loc.Get("MainVm_AllHaveDetails")); return 0; }

        var progress = new Progress<NexusRefreshProgress>(p =>
            AmbientStatus(() => Loc.Format("MainVm_GettingDetailsProgress", p.Completed, p.Total)));

        var result = await NexusRefresh.RefreshAllAsync(
            candidates, domain!, source, throttle: () => Task.Delay(120), progress: progress, ct: ct);

        // Map each refreshed meta back to its on-disk key by re-resolving the (deterministic)
        // id — identity fields survive the refresh, so the lookup is exact. Same route the
        // background poll uses; never a second persistence path.
        var keyById = new Dictionary<int, string>();
        foreach (var kv in byKey)
            if (NexusRefresh.ResolveModId(kv.Value) is { } id)
                keyById[id] = kv.Key;

        var writes = new List<(string, ModMeta)>();
        foreach (var meta in result.Updated)
            if (NexusRefresh.ResolveModId(meta) is { } id && keyById.TryGetValue(id, out var key))
                writes.Add((key, meta));

        if (writes.Count > 0)
        {
            Scanner.WriteManyMeta(ctx, writes);
            await ReloadModsAsync();
        }

        var limited = result.RateLimited;
        var stopped = ct.IsCancellationRequested;
        var written = writes.Count;
        var of = candidates.Count;
        SetStatus(() => (limited, stopped) switch
        {
            (true, _) => Loc.Format("MainVm_DetailsRateLimited", written, of),
            (_, true) => Loc.Format("MainVm_DetailsStopped", written, of),
            _ when written == 0 => Loc.Get("MainVm_NoExtraDetails"),
            _ => Loc.Plural("MainVm_FilledDetails", written),
        });
        return writes.Count;
    }

    /// <summary>Name-search identify, step 1 of 2 (review-first): gather the unidentified rows in
    /// ANY location — not just loose-root (<see cref="LooseIdentify.Candidates"/> — loaders, manual
    /// matches, and already-identified rows are excluded), name-search Nexus per row via the loaded
    /// <see cref="IModTextSearch"/> source, and return the proposals for the review dialog. This is
    /// the pass itself, minus the busy/Stop bookkeeping, so a composing caller can run it under its
    /// own token. Null = gated out (the status line explains, including "no loose mods need
    /// identifying"). NOTHING is written here — the only write path is
    /// <see cref="ApplyLooseIdentifyAsync"/> with the rows the user checked.
    /// <paramref name="progress"/> is supplied by the caller so each entry point can word its own
    /// progress line; build it on the UI thread (Progress&lt;T&gt; captures the current
    /// SynchronizationContext, which is what keeps StatusText a UI-thread-only write while the
    /// search workers run concurrently).</summary>
    /// <summary>
    /// Give the swept candidates the same name search the existing rows get.
    ///
    /// <para>Returns the proposal list with every unidentified, non-loader candidate that matched
    /// upgraded from <see cref="AdoptionEvidence.None"/> to <see cref="AdoptionEvidence.NameSearch"/>.
    /// A miss leaves the proposal exactly as it was — still adoptable, still listed, because visible
    /// and unnamed beats invisible.</para>
    ///
    /// <para>Gated exactly like the row search: no source, no connection, or no domain means the
    /// proposals come back untouched rather than annotated with a guess.</para>
    /// </summary>
    private async Task<DiscoveryNameSearchResult?> NameSweptCandidatesAsync(
        IReadOnlyList<AdoptionProposal> proposals, GameContext ctx, int cap, CancellationToken ct)
    {
        if (!AdoptionProposal.WorthSearching(proposals).Any()) return null;
        if (NexusSource is not IModTextSearch search || !_nexus.IsConnected) return null;
        var domain = NexusDomains.Effective(ctx.Game);
        if (string.IsNullOrWhiteSpace(domain)) return null;

        // Built here, on the UI thread, so each report lands back on it (the workers run concurrently).
        var progress = new Progress<LooseIdentifyProgress>(p =>
            AmbientStatus(() => Loc.Format("MainVm_NamingProgress", p.Completed, p.Total)));
        // The index is NOT grown here: these are guesses until the user approves them, and a rejected
        // guess grown now would come back next sweep as a stronger, call-free NameIndex proposal.
        // ApplyDiscoveriesAsync grows it with what was approved.
        return await DiscoveryNameSearch.NameAsync(
            proposals, SearchWithTimeout(search, domain!), cap, LooseIdentify.DefaultConcurrency, progress, ct);
    }

    /// <summary>The search a name pass hands to Core: one call, given up on after ~10s rather than
    /// stalling a worker forever. The abandoned call's fault is observed on
    /// completion so a late failure never surfaces as an unobserved-task exception. Cancellation
    /// stops new queries at once; ones in flight finish or time out, so Stop settles within ~10s.</summary>
    private static Func<string, Task<IReadOnlyList<SourceSearchHit>>> SearchWithTimeout(IModTextSearch search, string domain)
        => async query =>
        {
            var call = search.SearchAsync(domain, query);
            if (await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(10))) == call)
                return await call;
            _ = call.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            // Thrown, not "no hits": an empty page would send the ladder on to its next rung, so a
            // hung Nexus cost three timeouts per mod; and a mod we never heard back about must not
            // be counted as one Nexus has no match for. Core marks the row failed and moves on.
            throw new TimeoutException(Loc.Get("MainVm_NexusTimeout"));
        };

    private async Task<(IReadOnlyList<LooseIdentifyProposal>? Found, bool RateLimited)> SearchUnnamedRowsAsync(
        GameContext ctx, IProgress<LooseIdentifyProgress> progress, CancellationToken ct)
    {
        if (NexusSource is not IModTextSearch search) { SetStatus(() => NexusNotConnectedMessage); return (null, false); }
        if (!_nexus.IsConnected) { SetStatus(() => NexusNotConnectedMessage); return (null, false); }
        var domain = NexusDomains.Effective(ctx.Game);
        if (string.IsNullOrWhiteSpace(domain)) { SetStatus(() => Loc.Get("MainVm_NoNexusDomain")); return (null, false); }

        var candidates = LooseIdentify.Candidates(_allRows.Select(r => r.Mod).ToList(), Scanner.LoadMetadata(ctx));
        if (candidates.Count == 0) { SetStatus(() => Loc.Get("MainVm_NoLooseToIdentify")); return (null, false); }

        // The search self-timeouts per call (SearchWithTimeout). Core's CleanQuery passes through
        // untouched — that's NameMatch's contract, not noise for the App to re-clean.
        var rateLimited = false;
        var proposals = await LooseIdentify.ProposeAsync(candidates, SearchWithTimeout(search, domain!),
            LooseIdentify.DefaultConcurrency, progress, ct, onRateLimited: () => rateLimited = true);

        if (rateLimited)
        {
            // Say WHY. Every row we never reached would otherwise be listed as "no confident match",
            // which reads as a finding about those mods rather than a fact about the connection.
            var found = proposals.Count;
            var of = candidates.Count;
            SetStatus(() => found == 0
                ? Loc.Get("MainVm_SearchRateLimitedEarly")
                : Loc.Format("MainVm_SearchRateLimited", found, of));
            return (proposals.Count == 0 ? null : proposals, true);
        }

        if (proposals.Count == 0)
        {
            // Stopped before anything finished — say so rather than opening an empty dialog.
            var stoppedEarly = ct.IsCancellationRequested;
            SetStatus(() => stoppedEarly
                ? Loc.Get("MainVm_StoppedBeforeSearch")
                : Loc.Get("MainVm_NoNexusMatches"));
            return (null, false);
        }

        if (ct.IsCancellationRequested)
        {
            var found = proposals.Count;
            var of = candidates.Count;
            SetStatus(() => Loc.Format("MainVm_SearchStopped", found, of));
        }
        return (proposals, false);
    }

    /// <summary>Loose-root name-search identify, step 2 of 2: persist ONLY the user-approved pairs.
    /// Each approved hit merges over the row's existing metadata entry via
    /// <see cref="Scanner.MergeMeta"/> — hit wins per field, existing enrichment (InstalledUtc,
    /// description, image, downloads) survives, and a manual match locks and comes back untouched —
    /// then the whole batch lands in one atomic <see cref="Scanner.WriteManyMeta"/> write. Never a
    /// raw overwrite: <see cref="LooseIdentify.ToMeta"/> returns a fresh ModMeta, so replacing the
    /// entry would wipe unrelated fields.
    ///
    /// <para>Returns the number of rows actually written — 0 for every refusal (no context, the
    /// user-features gate, an empty batch, a throw). A composing caller needs that to tell "named 7
    /// mods" from "the write was refused and the reason is already on the status line"; it must not
    /// infer success from the size of the batch it handed in.</para></summary>
    public async Task<int> ApplyLooseIdentifyAsync(IReadOnlyList<(string ModKey, SourceSearchHit Hit)> approved, int proposalCount)
    {
        if (_ctx is null) return 0;
        // Search/propose stays open (unauthenticated GraphQL), but WRITING the identification is a
        // user-scoped action — gate the apply so the dark window never commits a match.
        if (!NexusUserFeaturesAvailable) { var nexusConfigured = _oauth.Config.IsConfigured; SetStatus(() => NexusUnavailableMessageFor(nexusConfigured)); return 0; }
        if (approved.Count == 0) { SetStatus(() => Loc.Get("MainVm_NoneApproved")); return 0; }
        // Save/restore for the same reason ReloadModsAsync does it: this apply is the tail of the
        // unified identify run, which raised the ring itself. A nested callee must not lower a ring
        // it did not raise.
        var wasBusy = IsBusy;
        IsBusy = true;
        try
        {
            var existing = Scanner.LoadMetadata(_ctx);
            var writes = approved
                .Select(a => (a.ModKey, Scanner.MergeMeta(existing.GetValueOrDefault(a.ModKey) ?? new ModMeta(), LooseIdentify.ToMeta(a.Hit))))
                .ToList();
            Scanner.WriteManyMeta(_ctx, writes);
            await ReloadModsAsync();
            var approvedCount = approved.Count;
            var looseCount = proposalCount;
            SetStatus(() => Loc.Format("MainVm_IdentifiedLoose", approvedCount, Loc.Plural("MainVm_LooseModCount", looseCount)));
            return writes.Count;
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); return 0; }
        finally { IsBusy = wasBusy; }
    }

    /// <summary>
    /// The whole identify ladder behind one action. Passes run best-evidence-first; only identity
    /// claims reach the review dialog.
    ///
    /// <para>APPLY ORDER IS LOAD-BEARING. Adoptions land first because an archive resolved by md5 is
    /// an exact match, and its real write keys are only known after approval
    /// (<c>Scanner.ArchiveModKeysFor</c>) — so a name-search proposal for the same row clears every
    /// propose-time filter. Applying md5 first and filtering the name-search results through
    /// <see cref="LooseIdentify.ExcludeKeys"/> is what stops a guess from overwriting a hash.</para>
    /// </summary>
    public async Task IdentifyMyModsAsync(string? downloadsFolder)
    {
        if (_ctx is null) return;

        // Nowhere to write an identification to: say why, before the folder sweep or any md5 read.
        // MainWindow's OnIdentifyMyMods guards the same slot before the downloads-folder prompt even
        // shows; this is the defence-in-depth copy for any other caller of this method (F2).
        if (ModListing.HasNoModLane(_ctx)) { SetStatus(() => ModListEmptyState.NoModLane); return; }

        // The longest run in the app, behind a menu item nothing disables — the busy ring is 18px and
        // easy to miss, so a second click is the expected mistake, not the exotic one. Two runs in
        // flight would hand Stop only the second one's token, let the second's finally clear the busy
        // and Stop state out from under the first, and end with both reaching ShowAsync — where the
        // second throws "Only a single ContentDialog can be open at any time" and a whole run's
        // proposals are discarded silently. Refuse the second run instead. Not a lock: this is the UI
        // thread, and the only writer.
        var ctx = _ctx!;

        using var cts = new CancellationTokenSource();
        if (!TryBeginLongOp(cts, Loc.Get("MainVm_OpIdentify"))) return;
        try
        {
            // Pass 1 + 2: sweep the game folder and md5 what it found. Already tiered internally.
            SetStatus(() => Loc.Get("MainVm_LookingThroughFolder"));
            var adoptions = await BuildDiscoveryProposalsAsync(ctx, cts.Token);

            // Pass 2b: the downloads folder the user pointed us at, if any. Exact matches.
            // Its own outcome comes back as a note rather than a status write, because four more
            // passes will overwrite the status line before the user reads any of it — a user who
            // took the trouble to pick a folder has to be told what it contributed, at the end.
            HeldText? downloadsNote = null;
            HeldText? sweptNote = null;   // what the name searches left undone: cap, stop, throttle (B2)
            if (!string.IsNullOrWhiteSpace(downloadsFolder) && !cts.IsCancellationRequested)
            {
                SetStatus(() => Loc.Get("MainVm_MatchingDownloads"));
                (adoptions, downloadsNote) =
                    await AddDownloadsFolderMatchesAsync(adoptions, downloadsFolder!, ctx, cts.Token);
            }

            // Pass 3: fill blanks on rows we already identified. NOT reviewable — we already know
            // which mod these are; this only retrieves detail about it. It writes its partial batch
            // on cancellation, so `filled` is carried into EVERY terminal line below, cancelled or
            // not — a run that filled eight rows and then stopped must never report "nothing".
            var filled = 0;
            if (!cts.IsCancellationRequested) filled = await FillMissingDetailsAsync(ctx, cts.Token);

            // Pass 4: name-search whatever is still unnamed. Called directly at the pass level
            // (SearchUnnamedRowsAsync), under THIS run's own token — a wrapper that owned its own
            // busy/Stop state would void this run's busy ring for everything after it and steer
            // Stop at a token this run never checks.
            var searchProgress = new Progress<LooseIdentifyProgress>(p =>
                AmbientStatus(() => Loc.Format("MainVm_SearchingNames", p.Completed, p.Total)));
            IReadOnlyList<LooseIdentifyProposal> identifications = Array.Empty<LooseIdentifyProposal>();
            // Null means the pass gated out or found nothing, and it has already written the SPECIFIC
            // reason (not connected / no domain / no loose mods need identifying / no matches). Keep
            // those words: the run must not answer "why is my list unchanged?" with "everything is
            // already identified", a claim it never got far enough to test.
            HeldText? searchNote = null;
            if (!cts.IsCancellationRequested)
            {
                var (found, rowsThrottled) = await SearchUnnamedRowsAsync(ctx, searchProgress, cts.Token);
                if (rowsThrottled) sweptNote = Status;   // the throttle, said; kept past the final line
                else if (found is null) searchNote = Status;
                if (found is not null) identifications = found;

                // Swept files are not rows yet, so the pass above — which searches _allRows — never
                // sees them. Without this they are proposed as "not identified", adopted, become
                // rows, and only a SECOND run names them, with nothing telling the user that a
                // second run was worth doing. Same tier, same ladder, same review gate. Not after a
                // throttle: the next call would only meet it again.
                if (!cts.IsCancellationRequested && !rowsThrottled
                    && await NameSweptCandidatesAsync(adoptions, ctx, DiscoveryNameSearch.RequestedCap, cts.Token) is { } swept)
                {
                    adoptions = swept.Proposals;
                    // Note is null when the search left nothing to say: no held text then, as before.
                    { var s = swept; sweptNote = DiscoveryNameSearch.Note(s, auto: false) is null ? null : HeldText.From(() => DiscoveryNameSearch.Note(s, auto: false) ?? ""); }
                }
            }

            var stopped = cts.IsCancellationRequested;

            if (adoptions.Count == 0 && identifications.Count == 0)
            {
                var filledNow = filled;
                var stoppedNow = stopped;
                var downloads = downloadsNote;
                var swept = sweptNote;
                var nothing = searchNote;
                SetStatusOver(() => IdentifyRunReport.Summarize(new IdentifyRunOutcome
                {
                    Filled = filledNow,
                    Stopped = stoppedNow,
                    DownloadsNote = downloads?.Compose(),
                    NameSearchNote = swept?.Compose(),
                    NothingHappenedLine = nothing?.Compose(),
                }), downloads, swept, nothing);
                return;
            }

            if (ReviewIdentifyRun is null) return; // unwired view -> nothing written

            // Stop pressed mid-sweep still opens the review — whatever settled is real and worth
            // approving — but the line behind the dialog must not still read "Stopping…".
            if (stopped)
                SetStatus(() => Loc.Get("MainVm_StoppedEarly"));

            adoptions = await ResolveAdoptionReachAsync(adoptions, ctx);
        var (approvedAdoptions, approvedIdentifications) = await ReviewIdentifyRun(adoptions, identifications);

            // Strongest first — see the apply-order note above.
            var written = await ApplyDiscoveriesAsync(approvedAdoptions, adoptions.Count, ctx);

            // Approvals went in and no key came out. The apply distinguishes three different reasons
            // for that (the archive maps to nothing installed yet / every key was already identified
            // / neither) and has put the right one on the status line. Capture it — the zero-key case
            // is the downloads-folder NORM, so a user who just approved "Adopt 3 mods" would
            // otherwise be told "Nothing was changed." with the explanation deleted.
            HeldText? adoptionNote = null;
            if (approvedAdoptions.Count > 0 && written.Count == 0) adoptionNote = Status;

            var safeIdentifications = LooseIdentify.ExcludeKeys(approvedIdentifications, written);
            var dropped = approvedIdentifications.Count - safeIdentifications.Count;

            // Only call the name-search apply when it has something to write. Standalone it reports
            // "No matches approved — nothing written." on an empty batch, which is right for the
            // Advanced entry but would overwrite the adoption result the user just earned here.
            HeldText? identifyNote = null;
            var named = 0;
            if (safeIdentifications.Count > 0)
            {
                named = await ApplyLooseIdentifyAsync(safeIdentifications, identifications.Count);
                // Same shape as the adoption capture above: a batch went in and nothing came out, so
                // the apply refused (signed out, or it threw) and its reason is the useful part.
                // Carried into the summary rather than returned early — bailing here would drop the
                // adoptions and fills this run already wrote, which breaks the very rule the
                // composer exists to enforce.
                if (named == 0) identifyNote = Status;
            }

            // Copied after their last write: the composer says this run's numbers again, never a later run's.
            var adopted = written.Count;
            var namedNow = named;
            var filledFinal = filled;
            var droppedNow = dropped;
            var stoppedFinal = stopped;
            var downloadsHeld = downloadsNote;
            var adoptionHeld = adoptionNote;
            var identifyHeld = identifyNote;
            var sweptHeld = sweptNote;
            SetStatusOver(() => IdentifyRunReport.Summarize(new IdentifyRunOutcome
            {
                Adopted = adopted,
                Named = namedNow,
                Filled = filledFinal,
                DroppedNameMatches = droppedNow,
                Stopped = stoppedFinal,
                AdoptionNote = adoptionHeld?.Compose(),
                IdentifyNote = identifyHeld?.Compose(),
                DownloadsNote = downloadsHeld?.Compose(),
                NameSearchNote = sweptHeld?.Compose(),
            }), downloadsHeld, adoptionHeld, identifyHeld, sweptHeld);
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { EndLongOp(); }
    }

    /// <summary>Pass 2b of the unified run: md5 the archives in a user-chosen downloads folder
    /// against Nexus and fold the exact matches into the adoption proposals. Exact evidence, so
    /// these ride the same reviewable path as the sweep's own md5 tier — nothing is written here.
    ///
    /// <para>The candidate's <c>RelativePath</c> carries the archive's ABSOLUTE path on purpose: a
    /// downloads folder normally sits outside the game root (often on another drive), so there is no
    /// relative form to give it. Both places that resolve a candidate back to disk —
    /// <c>DiscoveryScanService.Md5Of</c> and <see cref="DiscoveryWriteKeysAsync"/> — go through
    /// <c>Path.Combine(root, RelativePath)</c>, which hands back an already-rooted second argument
    /// unchanged. These candidates never reach <c>DiscoverySweep</c>, whose skip/mod-path matching is
    /// the only code that actually requires the relative form.</para></summary>
    private async Task<(IReadOnlyList<AdoptionProposal> Proposals, HeldText? Note)> AddDownloadsFolderMatchesAsync(
        IReadOnlyList<AdoptionProposal> existing, string folder, GameContext ctx, CancellationToken ct)
    {
        // Same gate as the sweep's tier 1: no plugin, signed out, or no domain all collapse to
        // "md5 unavailable". Report it as a note and leave the other passes to carry the run.
        var domain = NexusDomains.Effective(ctx.Game);
        if (NexusSource is not { } source || !_nexus.IsConnected || string.IsNullOrWhiteSpace(domain))
            return (existing, HeldText.From(() => Loc.Get("MainVm_DownloadsSkipped")));

        // Never throws: the folder was picked by the user and can be gone, unreadable, or on a drive
        // that went away between the picker and here. An empty list reads as "nothing to match" and
        // the rest of the run stands, which is what this pass's whole degrade-gracefully shape is for.
        var archives = EnumerateDownloadArchives(folder);
        if (archives.Count == 0)
            return (existing, HeldText.From(() => Loc.Get("MainVm_NoReadableArchives")));

        // Never propose the same archive twice. A downloads folder pointed INSIDE the game root was
        // already walked by pass 1, and the sweep's own copy carries the relative path the review
        // dialog reads better. Filename is the right identity — it is the same file either way.
        var seen = existing.Select(p => p.Candidate.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = new List<AdoptionProposal>();
        var checkedCount = 0;
        // Set from the cap BREAK, never from "folder size > cap". Duplicates already claimed by the
        // game-folder sweep are skipped below without charging the budget, so a 400-archive folder
        // sitting inside the game root can run to completion having checked 40 — telling that user
        // to "check the rest" would point at a rest that does not exist.
        var truncated = false;
        foreach (var path in archives)
        {
            if (ct.IsCancellationRequested) break;
            if (checkedCount >= DownloadsMd5Cap) { truncated = true; break; }

            var fileName = Path.GetFileName(path);
            if (!seen.Add(fileName)) continue;
            checkedCount++;

            var done = checkedCount;
            var of = Math.Min(archives.Count, DownloadsMd5Cap);
            AmbientStatus(() => Loc.Format("MainVm_MatchingDownloadsProgress", done, of));
            var candidate = new DiscoveryCandidate(path, fileName, DiscoveryKind.Archive);
            var md5 = await Task.Run(() => _discovery.Md5Of(ctx.GameRoot, candidate));
            if (md5 is null) continue;

            try
            {
                var identify = await source.IdentifyByHashAsync(domain!, md5);
                if (identify is not null) added.Add(AdoptionProposal.FromMd5(candidate, identify));
            }
            catch { /* a miss / outage never blocks the run — the other passes still stand */ }
        }

        // Wording and every "should we even say this" branch live in Core behind tests — see
        // IdentifyRunReport.DownloadsFolderNote.
        // Held as its data, so the note says itself again in a new language. Null when there is nothing to add, as before.
        var found = archives.Count;
        var checkedNow = checkedCount;
        var matched = added.Count;
        var cut = truncated;
        var stoppedNow = ct.IsCancellationRequested;
        string? Note() => IdentifyRunReport.DownloadsFolderNote(
            archivesFound: found, checkedCount: checkedNow, matched: matched,
            truncated: cut, stopped: stoppedNow);
        var note = Note() is null ? null : HeldText.From(() => Note() ?? "");

        return (added.Count == 0 ? existing : existing.Concat(added).ToList(), note);
    }

    /// <summary>The archives inside a user-chosen downloads folder. One implementation, shared by
    /// the unified run's downloads pass and the Advanced "match against my downloads folder" entry
    /// in the window, so the two can never disagree about what counts as an archive.
    ///
    /// <para>Never throws. The folder came from a picker and can be deleted, unmounted, or
    /// permission-denied by the time we walk it; both callers treat an empty list as "nothing to
    /// match" and carry on, and one of them is an <c>async void</c> event handler where an escaping
    /// exception would take the process down.</para></summary>
    public static IReadOnlyList<string> EnumerateDownloadArchives(string folder)
    {
        try
        {
            // Recurse — a downloads folder usually nests archives in per-mod subfolders.
            // IgnoreInaccessible so one locked subfolder can't throw away everything already
            // found — the same posture DiscoveryScanService.Walk takes on the game folder.
            var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
            return Directory.GetFiles(folder, "*.*", options)
                .Where(f => f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) // not-prose: archive extension
                         || f.EndsWith(".7z", StringComparison.OrdinalIgnoreCase) // not-prose: archive extension
                         || f.EndsWith(".rar", StringComparison.OrdinalIgnoreCase)) // not-prose: archive extension
                .ToList();
        }
        // The ROOT being gone / unreadable / malformed still throws past IgnoreInaccessible.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Array.Empty<string>();
        }
    }

    // Nexus md5 lookups are network calls against a per-day budget (2500/day). A pathological
    // Downloads-folder-in-the-game-root case could otherwise turn one sweep into hundreds of calls;
    // cap the archive md5 tier per run regardless of trigger (auto or manual) — candidates past the
    // cap simply fall to tier 2 (name index) / tier 3 (unidentified), never blocked or dropped.
    private const int DiscoveryMd5TierCap = 25;

    // The unified run's downloads-folder pass is the same archive-md5 tier against the same day
    // budget, so it caps too — "regardless of trigger" above means this one as well. It gets a
    // bigger number because the gesture is different: the sweep stumbles onto whatever archives
    // happen to sit in a game folder, while here the user deliberately pointed at a folder OF
    // archives and expects them checked. 100 is ~4% of the day budget per click. The cap is never
    // silent — AddDownloadsFolderMatchesAsync reports how many of how many it actually checked,
    // because a truncated run that says nothing reads as a complete one.
    private const int DownloadsMd5Cap = 100;

    /// <summary>Sweep this game's folder for mods the launcher didn't install, identify what we can,
    /// and offer them for adoption. READ-ONLY until the user approves — adoption writes METADATA
    /// ONLY, never a file (the first move is the user's first toggle, through the existing
    /// move-to-holding path). Best evidence first: an archive candidate's Nexus md5 (exact,
    /// authoritative) beats a per-game name-index hit, which beats "found, unidentified" — still
    /// listed and adoptable, because visible-but-unnamed beats invisible. Never re-proposes a mod
    /// the launcher already manages and already identified (manual match, a Nexus id, or any prior
    /// source confidence) — the feature promises mods the launcher didn't install, not a second
    /// opinion on the ones it did.
    /// <paramref name="auto"/> true = the silent first-add run (says nothing when it finds nothing);
    /// false = the "Find existing mods" menu item, which always reports back.</summary>
    public async Task DiscoverExistingModsAsync(bool auto)
    {
        if (_ctx is null) return;
        var ctx = _ctx!;

        // Nowhere to adopt a find into: never sweep the folder at all (F2) — this is the path
        // AddGameAsync's silent first-add sweep reaches for every new game, EA curated ones included,
        // so without this guard adding an EA game would md5-read C:\Program Files\EA Games\... on the
        // very next line. Auto stays silent, same as its "found nothing" convention, so "Added
        // {name}." survives; an explicit ask (auto: false, if a menu item ever reaches this) says why.
        if (ModListing.HasNoModLane(ctx))
        {
            if (!auto) SetStatus(() => ModListEmptyState.NoModLane);
            return;
        }

        // The long-op slot, from the sweep through the review (B2 review). The sweep now makes real
        // network calls (md5, then the live name search), so it gets the busy ring and a Stop button
        // like every other long run, and while it holds the slot "Identify my mods" can't start a
        // second review dialog inside it (WinUI allows one ContentDialog at a time). The silent
        // add-game sweep never contends for the slot: if something else holds it, it stays out.
        using var cts = new CancellationTokenSource();
        if (auto && _longOp.IsHeld) return;
        if (!TryBeginLongOp(cts, Loc.Get("MainVm_OpFindingExisting"))) return;

        // What the line said before the sweep ("Added {name}." on the add-game path). The search's
        // progress ticker writes over it, and the silent sweep must leave it as it found it.
        var before = Status;
        HeldText? searchNote = null;
        IReadOnlyList<AdoptionProposal> proposals;
        DiscoveryReviewOutcome outcome;
        try
        {
            // BuildDiscoveryProposalsAsync sets StatusText itself for every "nothing found" reason,
            // gated on auto exactly as this method used to gate it inline before the split.
            proposals = await BuildDiscoveryProposalsAsync(ctx, cts.Token, auto);
            if (proposals.Count == 0) return;

            // Tier 2b (B2): what the name index couldn't place gets a live name search, capped. The
            // silent add-game sweep honours the same "check Nexus automatically" preference the index
            // seed does, and searches fewer: it stands between the user and their new game.
            if ((!auto || _appSettings.AutoCheckModUpdates) && !cts.IsCancellationRequested)
            {
                var cap = auto ? DiscoveryNameSearch.AutoCap : DiscoveryNameSearch.RequestedCap;
                if (await NameSweptCandidatesAsync(proposals, ctx, cap, cts.Token) is { } swept)
                {
                    proposals = swept.Proposals;
                    // Note is null when the search left nothing to say: no held text then, as before.
                    { var s = swept; var a = auto; searchNote = DiscoveryNameSearch.Note(s, a) is null ? null : HeldText.From(() => DiscoveryNameSearch.Note(s, a) ?? ""); }
                }
            }
            if (auto) ShowStatus(before);

            if (ReviewDiscoveries is null) return; // unwired view -> nothing adopted, but the sweep itself still ran
            proposals = await ResolveAdoptionReachAsync(proposals, ctx);
            outcome = await ReviewDiscoveries(proposals);
        }
        finally { EndLongOp(); }

        // Said after whatever the rest of this run puts on the status line, never instead of it.
        void SayWhatTheSearchLeft()
        {
            if (searchNote is null) return;
            var prior = Status;
            var note = searchNote;
            SetStatusOver(() =>
            {
                var p = prior.Compose();
                return string.IsNullOrWhiteSpace(p) ? note.Compose() : CoreText.Sentences(p, note.Compose());
            }, prior, note);
        }

        // Install, not adopt. The user picked the action that matches what these files actually
        // are — downloads that were never deployed — and it routes through the ordinary intake
        // path, ban-risk gate and all. Adoption is skipped entirely: the same sweep will offer
        // these again once they ARE installed, and then it will have something to attach to.
        if (outcome.ToInstall.Count > 0)
        {
            var paths = outcome.ToInstall
                .Select(p => Path.Combine(ctx.GameRoot, p.Candidate.RelativePath))
                .ToList();
            await AddModsAsync(paths);
            SayWhatTheSearchLeft();
            return;
        }

        var approved = outcome.Approved;

        // ApplyDiscoveriesAsync sets StatusText itself for the write outcome, same auto gating.
        await ApplyDiscoveriesAsync(approved, proposals.Count, ctx, auto);
        SayWhatTheSearchLeft();
    }

    /// <summary>Sweep + classify + tier-match, stopping BEFORE review. Split out of
    /// <see cref="DiscoverExistingModsAsync"/> so the unified identify run can compose discovery
    /// with the other passes behind a single review dialog. Writes nothing.
    /// <paramref name="auto"/> mirrors <see cref="DiscoverExistingModsAsync"/>'s parameter of the
    /// same name and gates the same "nothing found" status lines below; it defaults to false so a
    /// caller composing a bigger run (with no "auto" concept of its own, e.g. the unified identify
    /// run) always gets the status line instead of silent no-ops.</summary>
    private async Task<IReadOnlyList<AdoptionProposal>> BuildDiscoveryProposalsAsync(
        GameContext ctx, CancellationToken ct, bool auto = false)
    {
        // Skip the launcher's own holding folders plus anything another manager has taken over.
        // ctx.TakenOver is already the resolved, loaded set (Scanner.GameContext loads it once from
        // taken-over.json) — reuse it instead of re-reading the file. It's ABSOLUTE paths
        // (TakenOverStore.Add(dataDir, folderAbs)), but DiscoverySweep's skip-matching is RELATIVE to
        // the swept root, so each entry is rebased against GameRoot via DiscoverySweep.RelativeToRoot (also
        // drops a path that resolves outside the root, or onto another drive entirely).
        var skipFolders = new List<string> { "_626mods", "loose-disabled", "disabled" }; // not-prose: folder names
        foreach (var takenOverAbs in ctx.TakenOver)
            if (DiscoverySweep.RelativeToRoot(takenOverAbs, ctx.GameRoot) is { } rel)
                skipFolders.Add(rel);

        var options = new DiscoverySweepOptions(
            // EVERY location the mod list reads, resolved the way the scanner resolves it — not the
            // raw registration, which a game-definition correction can leave pointing at a folder the
            // launcher never lists from (B2). See DiscoverySweep.ModPathsFor.
            ModPaths: DiscoverySweep.ModPathsFor(ctx),
            // Not a preset lookup and not ctx.Exts: the manifest ships per-game overrides (e.g.
            // Cyberpunk 2077 -> ["archive"], not the "custom" preset's ["pak"]), and ctx.Exts is
            // normalized empty->["pak"] and regex-escaped (Scanner.cs), which would make EngineShaped
            // fire wrongly for fromsoft's genuinely-empty, folder-based extension list.
            // ctx.DeclaredExts is the exact value ctx.FileRe (and therefore Scanner.ModKeyFor) is
            // built from — the stored registration value with a manifest correction already applied.
            // The RAW ctx.Game.FileExtensions is NOT that value once a correction lands: a stale
            // Cyberpunk registration still reads ["pak"] while the scanner lists .archive mods, so
            // the sweep would refuse to call a single one of them engine-shaped and "Identify my
            // mods" would go blind on exactly the install this feature exists to rescue.
            EngineExtensions: ctx.DeclaredExts,
            SkipFolders: skipFolders);

        // DiscoveryScanService.Sweep walks the whole game folder synchronously — keep it off the UI
        // thread so a large, years-old install can't freeze the window.
        var candidates = await Task.Run(() => _discovery.Sweep(ctx.GameRoot, options));
        if (candidates.Count == 0)
        {
            if (!auto) SetStatus(() => Loc.Get("MainVm_NoUnmanaged"));
            return Array.Empty<AdoptionProposal>();
        }

        // Never re-propose a candidate whose best-guess key is already identified (manual match, a
        // Nexus id, or any prior source confidence) — mirrors LooseIdentify.Candidates' exact rule
        // for exactly the same reason: a name-index hit on an already md5-identified row would
        // downgrade SourceConfidence from "md5" to "nameSearch" and could point endorse/update-check
        // at the wrong mod page. The pre-filter key is a best guess (the real archive-contents key
        // isn't known until identify + ArchiveModKeysFor below), which is fine — it only needs to
        // catch the common EngineShaped case; a false negative here just means the tier logic below
        // re-derives the same "already identified" outcome a step later, never a wrong write.
        // File space -> mod-key space. The sweep finds FILES; the launcher lists MODS, and one mod
        // is routinely several files (a UE mod ships pak + ucas + utoc, which Scanner folds onto a
        // single key — see the outMap/mod.Files.Add grouping in Scanner's pak scan). Collapsing
        // here is what makes the review dialog's "Adopt N mods" count mods instead of files.
        candidates = DiscoverySweep.Deduplicate(candidates, c => DiscoveryBestGuessKey(c, ctx));

        // Never re-offer a mod the launcher ALREADY lists. Adoption's promise is "this lists it so
        // you can turn it on and off"; for a row that already exists and already toggles, that
        // promise is met, and re-proposing it made a years-old install look like the sweep wanted
        // to re-add the whole mod list. Naming an already-listed-but-unnamed row is a real job, but
        // it belongs to LooseIdentify — which now reaches these rows on every game shape.
        //
        // EngineShaped ONLY, deliberately: its key IS Scanner.ModKeyFor, the exact formula behind
        // Mod.Base, so the comparison is exact. An Archive's pre-filter key is a weak guess at its
        // own filename (its real keys come from its CONTENTS at write time), so excluding archives
        // on a stem collision would throw away the md5 tier's shot at an exact identification — the
        // strongest evidence we have — to prevent a duplicate that IsAlreadyIdentified already
        // catches at write time.
        var rowKeys = _allRows.Select(r => r.Mod.Base).Where(k => !string.IsNullOrWhiteSpace(k));
        var engineShaped = candidates.Where(c => c.Kind == DiscoveryKind.EngineShaped).ToList();
        var keptEngineShaped = DiscoverySweep
            .ExcludeKnownKeys(engineShaped, c => DiscoveryBestGuessKey(c, ctx), rowKeys)
            .ToHashSet();
        candidates = candidates
            .Where(c => c.Kind != DiscoveryKind.EngineShaped || keptEngineShaped.Contains(c))
            .ToList();
        if (candidates.Count == 0)
        {
            if (!auto) SetStatus(() => Loc.Get("MainVm_AllAlreadyListed"));
            return Array.Empty<AdoptionProposal>();
        }

        // Pre-dialog snapshot for the PRE-FILTER only — deliberately not threaded into
        // ApplyDiscoveriesAsync's own LoadMetadata read below. See that call's comment for why the
        // two reads are intentionally separate rather than one shared snapshot.
        var existing = Scanner.LoadMetadata(ctx);
        var unmanaged = candidates.Where(c => !IsAlreadyIdentified(existing, DiscoveryBestGuessKey(c, ctx))).ToList();
        if (unmanaged.Count == 0)
        {
            if (!auto) SetStatus(() => Loc.Get("MainVm_NoUnmanaged"));
            return Array.Empty<AdoptionProposal>();
        }

        var domain = NexusDomains.Effective(ctx.Game);
        var source = NexusSource;

        // Ensure the per-game name index is warm BEFORE tier 2 reads it. MaybeSeedAsync is ALSO
        // fired fire-and-forget from ReloadModsAsync's tail on every game load (general index
        // freshness for catalog browse / a later manual run), but that race can't be trusted to
        // finish before THIS run needs it — a brand-new game's index file doesn't exist yet, so an
        // unseeded Load() would leave tier 2 dead on the very first, flagship auto-run. Awaited and
        // non-fatal: MaybeSeedAsync already swallows its own failures, so a seed miss here just
        // means tier 2 degrades to its already-supported "index empty" case.
        await _nameIndex.MaybeSeedAsync(ctx.DataDir, ctx.Game.Id, domain, _nexus.IsConnected, _appSettings.AutoCheckModUpdates, source);
        var index = _nameIndex.Load(ctx.DataDir);

        // Degrade gracefully: no plugin loaded, signed out, or no Nexus domain for this game all
        // collapse to "md5 tier unavailable" — the sweep still runs and falls to the name index /
        // unidentified tiers below, never silently doing nothing.
        var md5Available = _nexus.IsConnected && source is not null && !string.IsNullOrWhiteSpace(domain);
        var md5Attempts = 0;

        var proposals = new List<AdoptionProposal>(unmanaged.Count);
        foreach (var candidate in unmanaged)
        {
            if (ct.IsCancellationRequested) break;

            AdoptionProposal? proposal = null;

            // Tier 1: archive md5 — Nexus hashes the PUBLISHED archive, so this only ever applies to
            // Archive candidates (Md5Of returns null for anything else). Pass the FULL identify
            // result into FromMd5 — AdoptionProposal.ToMeta() routes it through
            // SourceMetadataMapper.FromIdentify so Version (and everything else that mapper
            // populates) survives; hand-copying a subset here would leave Version null and light a
            // false UPDATE chip on every md5-adopted mod.
            if (md5Available && candidate.Kind == DiscoveryKind.Archive && md5Attempts < DiscoveryMd5TierCap)
            {
                md5Attempts++;
                var md5 = await Task.Run(() => _discovery.Md5Of(ctx.GameRoot, candidate));
                if (md5 is not null)
                {
                    try
                    {
                        var identify = await source!.IdentifyByHashAsync(domain!, md5);
                        if (identify is not null) proposal = AdoptionProposal.FromMd5(candidate, identify);
                    }
                    catch { /* a miss / outage never blocks the sweep — fall through to tier 2 */ }
                }
            }

            // Tier 2: per-game name index — the load-bearing tier for extracted mods.
            if (proposal is null)
            {
                var hit = index.Match(candidate.FileName);
                proposal = hit is not null ? AdoptionProposal.FromIndex(candidate, hit) : AdoptionProposal.Unidentified(candidate);
            }

            proposals.Add(proposal);
        }

        return proposals;
    }

    /// <summary>Persist approved adoptions. Returns the mod keys actually written, so the unified
    /// run can stop a weaker later pass from overwriting them (see LooseIdentify.ExcludeKeys).
    /// <paramref name="auto"/> mirrors <see cref="DiscoverExistingModsAsync"/>'s parameter of the
    /// same name and gates the same "nothing adopted" status lines below; it defaults to false so a
    /// caller composing a bigger run (with no "auto" concept of its own) always gets the status
    /// line.</summary>
    private async Task<IReadOnlyList<string>> ApplyDiscoveriesAsync(
        IReadOnlyList<AdoptionProposal> approved, int proposalCount, GameContext ctx, bool auto = false)
    {
        if (approved.Count == 0)
        {
            if (!auto) SetStatus(() => Loc.Get("MainVm_NothingAdopted"));
            return Array.Empty<string>();
        }

        // Adoption is metadata-only — no file is moved, renamed, or deleted. One atomic batch write
        // through Scanner.WriteManyMeta, the same route ApplyLooseIdentifyAsync uses above; never a
        // second persistence path. MergeMeta(existing, hit) — the proposal wins per field, existing
        // enrichment (InstalledUtc, image, downloads…) survives, and a manual match still locks.
        //
        // A single proposal can expand to MULTIPLE write keys: an md5-identified archive's metadata
        // belongs to whatever mod keys ITS CONTENTS install under (Scanner.ArchiveModKeysFor — same
        // derivation Scanner.Md5IdentifyArchivesAsync uses), never the archive's own download
        // filename (a real Nexus download like "FasterShips-42-1-0-1699999.zip" would never match
        // the installed file's key). When an identified archive's contents don't map to any known
        // mod key, it expands to zero writes rather than a wrong or inert fallback key.
        //
        // Read AFTER review, not carried over from the propose phase (BuildDiscoveryProposalsAsync
        // has its own, earlier LoadMetadata call for its pre-filter only — see there). Before this
        // method existed, one `existing` snapshot taken pre-dialog was reused for this same
        // already-identified re-check post-dialog, so the guard couldn't see anything written while
        // the review dialog sat open on the UI dispatcher. Re-reading here narrows that window on
        // purpose: the guard now sees anything written during the dialog, including — the reason
        // this matters — an earlier pass of the same unified identify run (md5 adoptions apply
        // before name-search matches; the name-search guard must observe what md5 just wrote, or
        // LooseIdentify.ExcludeKeys' whole reason for existing is defeated). This is an intentional,
        // signed-off behavior narrowing versus the pre-split code, not an equivalent refactor.
        var existing = Scanner.LoadMetadata(ctx);
        var writes = new List<(string ModKey, ModMeta Meta)>();
        // Tracked separately so the "nothing happened" status line (below) can say WHY instead of
        // reusing one caption for two different outcomes: an archive whose contents don't map to
        // any known mod key vs. every resolved key turning out to already be identified.
        var anyZeroKeyProposal = false;
        var anyAlreadyIdentifiedDrop = false;
        foreach (var p in approved)
        {
            var meta = p.ToMeta();
            // The keys the review showed (resolved with its reach), so the dialog and the write agree
            // and the archive is not read twice. Unresolved there: resolve here, as before.
            var keys = p.WriteKeys ?? await DiscoveryWriteKeysAsync(p, ctx);
            if (keys.Count == 0) { anyZeroKeyProposal = true; continue; }
            foreach (var key in keys)
            {
                // The candidate-level pre-filter above can't see this key for an archive proposal —
                // ArchiveModKeysFor only resolves it here, at write time. Re-check it before writing:
                // a stale leftover archive (an old v1.0 download still sitting next to a correctly
                // identified, updated v2.0 install) would otherwise md5-identify successfully and
                // overwrite the row's Version with the stale one (SourceMetadataMapper.FromIdentify
                // sets Version = the archive's own version, and MergeMeta lets the "new" hit win),
                // planting a permanent false UPDATE chip on a row that was correct before the sweep.
                if (IsAlreadyIdentified(existing, key)) { anyAlreadyIdentifiedDrop = true; continue; }
                writes.Add((key, Scanner.MergeMeta(existing.GetValueOrDefault(key) ?? new ModMeta(), meta)));
            }
        }

        if (writes.Count == 0)
        {
            if (!auto)
            {
                var zeroKey = anyZeroKeyProposal;
                var alreadyIdentified = anyAlreadyIdentifiedDrop;
                SetStatus(() => zeroKey && !alreadyIdentified
                    ? Loc.Get("MainVm_NothingToAdoptNoFile")
                    : alreadyIdentified && !zeroKey
                        ? Loc.Get("MainVm_NothingToAdoptIdentified")
                        : Loc.Get("MainVm_NothingToAdopt"));
            }
            return Array.Empty<string>();
        }

        Scanner.WriteManyMeta(ctx, writes);

        // Names the user approved from a live search grow this game's index, so the next sweep places
        // those mods with no call (the spec's "grow"). Approved only: a rejected guess must not come
        // back as index evidence. Off the UI thread: Grow loads and atomically rewrites the index file.
        var approvedHits = approved.Where(p => p.Evidence == AdoptionEvidence.NameSearch && p.Hit is not null)
            .Select(p => p.Hit!).ToList();
        if (approvedHits.Count > 0)
        {
            var dataDir = ctx.DataDir;
            await Task.Run(() => _nameIndex.Grow(dataDir, approvedHits));
        }

        var adoptedCount = writes.Select(w => w.ModKey).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        await RefreshThenSayAsync(() => Loc.Plural("MainVm_Adopted", adoptedCount));

        return writes.Select(w => w.ModKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>True when <paramref name="key"/> already has an identity the sweep must never
    /// overwrite — a manual match, a Nexus id, or any prior source confidence. Mirrors
    /// <see cref="LooseIdentify.Candidates"/>'s exact predicate for the exact same reason: a weaker
    /// tier (name-index or "found, unidentified") must never downgrade a stronger existing match.</summary>
    private static bool IsAlreadyIdentified(IReadOnlyDictionary<string, ModMeta> existing, string key)
        => AdoptionReachRules.IsAlreadyIdentified(existing, key);

    /// <summary>The best-guess metadata key for a raw candidate BEFORE any tier has run — used only to
    /// pre-filter already-identified rows out of the proposal list. An EngineShaped candidate's real
    /// key is knowable up front (<see cref="Scanner.ModKeyFor"/>); everything else (Signature,
    /// Archive) falls back to the extension-stripped filename, which is good enough for this filter's
    /// job (a false negative here just costs a redundant tier-2/3 proposal, never a wrong write —
    /// see <see cref="DiscoveryWriteKeysAsync"/> for the write-time key, which is authoritative).</summary>
    private static string DiscoveryBestGuessKey(DiscoveryCandidate candidate, GameContext ctx)
        => candidate.Kind == DiscoveryKind.EngineShaped
            ? Scanner.ModKeyFor(candidate.FileName, ctx)
            : Path.GetFileNameWithoutExtension(candidate.FileName);

    /// <summary>The metadata key(s) an APPROVED proposal writes to. Computed at write time (not
    /// propose time) so a from-md5 archive proposal can resolve its real content-derived keys only
    /// for the rows the user actually approved. An <see cref="DiscoveryKind.EngineShaped"/> hit goes
    /// through <see cref="Scanner.ModKeyFor"/> so the adopted title/author land on the exact row the
    /// regular scan builds for that file. An md5-identified <see cref="DiscoveryKind.Archive"/> goes
    /// through <see cref="Scanner.ArchiveModKeysFor"/> — the archive's CONTENTS, never its own
    /// filename — and can legitimately return zero or several keys. Everything else (Signature, or an
    /// Archive that only cleared tier 2/3) has no scanned row to align with yet, so it keys off the
    /// extension-stripped filename as harmless bookkeeping.</summary>
    /// <summary>Work out what adoption will actually do for each proposal, BEFORE the review dialog
    /// opens, so the dialog can say it instead of a status line saying it afterwards (A14).
    ///
    /// <para>The cost is the same key resolution the apply already does, moved earlier: for an
    /// md5-identified archive that is a central-directory read, no decompression. Measured on the
    /// thirteen Monster Hunter Wilds downloads that produced this entry — 482 entries across all
    /// thirteen, 22 ms. The propose phase already md5s those same archives (164 ms) and makes a Nexus
    /// round-trip for each, so this is a fraction of a cost already paid.</para>
    ///
    /// <para><b>Known limit.</b> <see cref="DiscoveryWriteKeysAsync"/> only reads an archive's CONTENTS
    /// when md5 identified it; an archive that only cleared tier 2/3 falls back to its own
    /// extension-stripped download filename, which resolves to a key no installed mod has. That write
    /// is bookkeeping the apply already treats as harmless, and it reads here as NamesAMod. Changing it
    /// would change what adoption WRITES, which is beyond an entry about what it SAYS — filed rather
    /// than fixed in passing.</para></summary>
    private async Task<IReadOnlyList<AdoptionProposal>> ResolveAdoptionReachAsync(
        IReadOnlyList<AdoptionProposal> proposals, GameContext ctx)
    {
        if (proposals.Count == 0) return proposals;
        var existing = Scanner.LoadMetadata(ctx);
        var resolved = new List<AdoptionProposal>(proposals.Count);
        foreach (var p in proposals)
        {
            IReadOnlyList<string> keys;
            // A proposal we cannot resolve leaves Reach null rather than guessing — the dialog then
            // says nothing about reach, which is the honest fallback.
            try { keys = await DiscoveryWriteKeysAsync(p, ctx); }
            catch { resolved.Add(p); continue; }
            resolved.Add(p with { Reach = AdoptionReachRules.For(keys, existing), WriteKeys = keys });
        }
        return resolved;
    }

    private async Task<IReadOnlyList<string>> DiscoveryWriteKeysAsync(AdoptionProposal p, GameContext ctx)
    {
        // EVERY archive resolves from its CONTENTS, not only an md5-identified one. An archive's
        // metadata belongs to the mods it installs; its own download filename is a name no installed
        // mod has. Restricting this to the md5 tier is what made A14 miss the case it was filed about:
        // on Monster Hunter Wilds all thirteen downloads are name-matched or unidentified, so every one
        // of them resolved to a stem key, read as "will write something", and kept the old copy and the
        // inflated count (A29).
        if (p.Candidate.Kind == DiscoveryKind.Archive)
        {
            var abs = Path.Combine(ctx.GameRoot, p.Candidate.RelativePath);
            return await Task.Run(() => Scanner.ArchiveModKeysFor(abs, ctx));
        }
        if (p.Candidate.Kind == DiscoveryKind.EngineShaped)
            return new[] { Scanner.ModKeyFor(p.Candidate.FileName, ctx) };

        return new[] { Path.GetFileNameWithoutExtension(p.Candidate.FileName) };
    }

    /// <summary>One-click endorse ⇄ abstain for a Nexus-identified row — the give-back half of the
    /// Nexus loop, honors-the-builders and never automatic (one user click per write). Picks the
    /// direction from the row's current <see cref="Mod.Endorsed"/> (endorsed → abstain, else endorse),
    /// version-stamps the POST with the installed version (falling back to the upstream latest), and
    /// only flips the heart + persists when Nexus accepts the write — a refusal (not downloaded / too
    /// soon / any other precondition) surfaces the friendly reason in the status line and leaves the
    /// row honest (no optimistic flip). A 429 / network failure degrades to a refusal line; nothing
    /// throws to the UI.
    ///
    /// <para><b>Routes through the loaded Nexus <see cref="IModSource"/> plugin</b> (resolved from the
    /// shared <see cref="ModSourceRegistry"/>) via <see cref="IModSource.SetEndorsedAsync"/> — not Core's
    /// <c>NexusClient</c>. The plugin degrades every non-2xx (preconditions, 429, offline) to
    /// <c>Refused = true</c> with a message, so this path never sees a throw from the write. When no
    /// plugin is loaded the heart is absent (the row gates on <c>NexusActionsAvailable</c>).</para></summary>
    public async Task ToggleEndorseAsync(ModRowViewModel row)
    {
        if (_ctx is null) return;
        if (NexusSource is not { } source) { SetStatus(() => NexusNotConnectedMessage); return; }
        if (!NexusUserFeaturesAvailable) { var nexusConfigured = _oauth.Config.IsConfigured; SetStatus(() => NexusUnavailableMessageFor(nexusConfigured)); return; }
        var domain = NexusDomains.Effective(_ctx.Game);
        if (string.IsNullOrWhiteSpace(domain)) { SetStatus(() => Loc.Get("MainVm_NoNexusDomain")); return; }

        // The endorse key is the Nexus mod id. The in-memory Mod doesn't carry it (it lives in the
        // ModMeta entry), so resolve it off the row's metadata via the same deterministic resolver the
        // refresh sweep uses — and reuse that meta instance for the write so all other enrichment is
        // preserved.
        var meta = Scanner.LoadMetadata(_ctx).TryGetValue(row.Mod.Name, out var existing) ? existing : null;
        if (meta is null || NexusRefresh.ResolveModId(meta) is not int modId)
        {
            SetStatus(() => Loc.Get("MainVm_ModNotIdentified"));
            return;
        }

        var endorse = row.Mod.Endorsed != true; // endorsed -> abstain, else endorse
        var version = row.Mod.Version ?? row.Mod.NexusLatestVersion ?? "";
        var name = row.DisplayName;
        var modRef = new SourceModRef(SourceId: source.Id, GameDomain: domain!, ModId: modId, Version: version);

        IsBusy = true;
        try
        {
            var result = await source.SetEndorsedAsync(modRef, endorse);
            if (!result.Ok)
            {
                // The row stays honest — no flip on a refusal; surface the friendly reason.
                if (result.Message is { } message) ShowFixedStatus(message); // fixed: the reason is a sentence the Nexus source composed
                else SetStatus(() => Loc.Get("MainVm_EndorseDeclined"));
                return;
            }

            // Persist Endorsed onto the existing metadata entry (mutate-in-place) so the rest of the
            // mod's enrichment — title, credit, NexusModId — survives the write. Endorsed is persisted
            // user intent, so it must outlive a rescan. Trust the source's reported NowEndorsed when set,
            // else the direction we asked for.
            row.Mod.Endorsed = result.NowEndorsed ?? endorse;
            meta.Endorsed = row.Mod.Endorsed;
            Scanner.WriteOneMeta(_ctx, row.Mod.Name, meta);
            row.NotifyEndorseChanged();

            var nowEndorsed = result.NowEndorsed ?? endorse;
            SetStatus(() => nowEndorsed
                ? Loc.Format("MainVm_Endorsed", name)
                : Loc.Format("MainVm_EndorseRetracted", name));
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    /// <summary>Manual-match escape hatch: user pastes a Nexus or CurseForge URL for a row whose
    /// auto-identify didn't land. Parse → fetch metadata from the named provider → write it against
    /// this mod's key with IsManual=true so future rescans can't clobber it. Result via StatusText.</summary>
    public async Task<bool> ManualMatchAsync(ModRowViewModel row, string url)
    {
        if (_ctx is null) return false;
        var parts = ModSiteUrl.Parse(url);
        if (parts is null)
        {
            SetStatus(() => Loc.Get("MainVm_NotAModUrl"));
            return false;
        }

        try
        {
            ModMeta? hit = null;
            switch (parts.Provider)
            {
                case ModSiteProvider.Nexus:
                    if (!_nexus.IsConnected)
                    {
                        SetStatus(() => NexusNotConnectedMessage);
                        return false;
                    }
                    if (NexusSource is not { } nexusSource)
                    {
                        SetStatus(() => NexusNotConnectedMessage);
                        return false;
                    }
                    // Manual match is identity-authoritative: the user told us exactly which mod this is.
                    // SourceMetadataMapper.Apply (NOT NexusRefresh.Overlay) is right here — it writes the
                    // identity/credit fields, with NexusModId pinned from the parsed URL.
                    var modId = int.Parse(parts.ModRef);
                    var dto = await nexusSource.FetchMetadataAsync(new SourceModRef("nexus", parts.GameKey, modId, "")); // not-prose: source id
                    if (dto is not null)
                    {
                        // Apply maps dto.LatestVersion -> NexusLatestVersion and never writes the installed
                        // Version (Version is owned by the identify path's file context). A manual match has
                        // no file context, so seed Version from LatestVersion up front — Apply never touches
                        // Version, so it survives. Without this, Version=null + NexusLatestVersion=<v> lights
                        // a false UPDATE chip on a freshly matched mod (UpdateAvailable = latest != installed).
                        hit = SourceMetadataMapper.Apply(new ModMeta { NexusModId = modId, Version = dto.LatestVersion }, dto);
                    }
                    break;

                case ModSiteProvider.CurseForge:
                    // The CF client needs a numeric gameId. Use the active game's registered CF id.
                    // If the game has no CurseforgeGameId yet, the user has to set it in Add Game /
                    // Settings first — we don't try to resolve a slug → gameId without the registry hint.
                    if (_ctx.Game.CurseforgeGameId is not int gameId)
                    {
                        SetStatus(() => Loc.Get("MainVm_NoCfId"));
                        return false;
                    }
                    hit = await Scanner.LookupCurseForgeSlugAsync(_svc.CurseForge, gameId, parts.ModRef);
                    break;
            }

            if (hit is null)
            {
                var provider = parts.Provider;
                SetStatus(() => Loc.Format("MainVm_ModNotFoundOn", provider));
                return false;
            }
            hit.IsManual = true;
            Scanner.WriteOneMeta(_ctx, row.Mod.Name, hit);
            await ReloadModsAsync();
            var rowName = row.DisplayName;
            var title = hit.Title;
            SetStatus(() => Loc.Format("MainVm_MatchedTo", rowName, title ?? Loc.Get("MainVm_PastedUrl")));
            return true;
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); return false; }
    }

    /// <summary>Connect the user's Nexus account via the loopback PKCE OAuth flow (system browser). No key
    /// is ever pasted or baked — <see cref="NexusOAuthService.ConnectAsync"/> owns the browser round-trip and
    /// hands the tokens to <see cref="NexusService"/> (DPAPI) on success. On success, re-notify the Nexus
    /// surfaces and kick off the consented first-install plugin fetch (FULL only). On failure/dark-window,
    /// the reason lands in the status line.</summary>
    public async Task ConnectNexusAsync()
    {
        try
        {
            var r = await _oauth.ConnectAsync(CancellationToken.None);
            if (r.Ok)
            {
                var connected = _nexus.IsConnected;
                var premium = _nexus.ConnectedPremium;
                var user = _nexus.ConnectedUser;
                SetStatus(() => Loc.Format("MainVm_NexusConnected", NexusAccountLineFor(connected, premium, user)));
                RaiseNexusStateChanged();
#if FULL
                // First-ever install is consent-gated inside MaybeFetchOnConnectAsync (the shell's dialog);
                // a switch-account (plugin already installed) is a silent debounced re-check. Fire-and-forget.
                if (_feed is { } feed) _ = feed.MaybeFetchOnConnectAsync();
#endif
            }
            else if (r.Error is { } error) ShowFixedStatus(error); // fixed: the reason is a sentence the sign-in flow composed
            else SetStatus(() => Loc.Get("MainVm_NexusSignInIncomplete"));
        }
        catch (Exception e) { SetStatus(() => Loc.Format("MainVm_NexusConnectFailed", ModManager.Core.Text.CoreTextArg.MessageOf(e))); }
    }

    public void DisconnectNexus()
    {
        _nexus.Disconnect();
        SetStatus(() => Loc.Get("MainVm_NexusDisconnected"));
        RaiseNexusStateChanged();
    }

    /// <summary>Re-notify every Nexus-derived surface after a connect/disconnect: the toolbar dot, the
    /// action availability (hearts / refresh / identify), the account line + premium tag, and the
    /// dark-window user-features gate. One place so connect and disconnect can't drift apart.</summary>
    private void RaiseNexusStateChanged()
    {
        OnPropertyChanged(nameof(NexusConnected));
        OnPropertyChanged(nameof(NexusStatusBrush));
        OnPropertyChanged(nameof(NexusActionsAvailable));
        OnPropertyChanged(nameof(NexusActionsVisibility));
        OnPropertyChanged(nameof(NexusUserFeaturesAvailable));
        OnPropertyChanged(nameof(CatalogAvailable));
        OnPropertyChanged(nameof(CatalogVisibility));
        NotifyBrowse();
        OnPropertyChanged(nameof(CatalogBrowseAvailable));
        OnPropertyChanged(nameof(CatalogBrowseVisibility));
        OnPropertyChanged(nameof(CatalogDetailAvailable));
        OnPropertyChanged(nameof(CatalogDetailVisibility));
        OnPropertyChanged(nameof(CatalogActionsAvailable));
        OnPropertyChanged(nameof(CatalogActionsVisibility));
        OnPropertyChanged(nameof(NexusUser));
        OnPropertyChanged(nameof(NexusPremium));
        OnPropertyChanged(nameof(NexusAccountLine));
        OnPropertyChanged(nameof(NexusChipLabel));
        OnPropertyChanged(nameof(NexusChipTooltip));
    }

    /// <summary>Intake dropped/picked paths, then attach metadata (fingerprint, then name-search fallback).
    ///
    /// <para><b>The ban-risk gate runs here, once for the whole batch.</b> Every path that turns a mod ON
    /// consulted <see cref="GateBanRiskEnableAsync"/> — the row toggle, enable-all, the loadout apply,
    /// the variant chips — and intake did not, while <c>Scanner.ExecuteIntake</c> copies into the live
    /// mod folder. A dropped zip therefore installed ENABLED on a high-risk game with no warning and no
    /// acknowledgment (A22). Drag-and-drop is the first thing a new user reaches for, so this is the
    /// user with no mods yet on a game the app itself flags, taking the most obvious action available.</para>
    ///
    /// <para>Once per BATCH, not per file: a ten-file drop is one decision. And it sits above every
    /// branch below, so framework, tool, UE4SS-Lua and save-mod installs are covered too — a loader
    /// going live is the thing anti-cheat actually sees.</para>
    ///
    /// <para>Refusing here writes nothing at all, which is the validate-then-extract order anyway: the
    /// gate is above the first branch that touches disk.</para></summary>
    public async Task AddModsAsync(IReadOnlyList<string> paths)
    {
        if (_ctx is null || paths.Count == 0) return;

        // Nowhere for a mod to go: say why, before any gate or extraction. Nothing is written.
        // (DropRouter.Plan reports the same check as Blocked, for the agent's dry run.)
        if (ModListing.HasNoModLane(_ctx))
        {
            SetStatus(() => ModListEmptyState.NoModLane);
            return;
        }

        if (!await GateBanRiskEnableAsync())
        {
            // The user performed a gesture and it did nothing — say so. Silence after a drop reads
            // as a bug, and the gate is a decision the user just made, not a failure.
            SetStatus(() => Loc.Get("MainVm_NothingInstalled"));
            return;
        }

        // Pre-check 0 (engine-agnostic): framework intake. KnownFramework.Classify scopes by
        // engine + SteamAppId internally, so this is a no-op for games whose engine doesn't
        // ship any catalog-recognized framework. Catalog match -> confirmation dialog -> install
        // via FrameworkInstaller (game root, with backup snapshot). Looks-like-framework ->
        // feedback nudge then fall through to the engine-specific intake (or cancel).
        // Every route is decided here, by the same router the agent's dry_run_intake and intake use
        // (E1, fourth slice), and nothing is written by deciding. The steps below ask their questions and
        // then act on the plan, so a dry run describes this drop rather than a guess at it. It reads the
        // dropped archives, so off the UI thread; the intake plan is made later, over what the user kept.
        var archiveReader = new SharpCompressArchiveReader();
        var ctxForPlan = _ctx;
        var dropped = paths;
        var plan = await Task.Run(() => DropRouter.Plan(ctxForPlan, dropped, archiveReader, planIntake: false));
        var routeOf = plan.Items.GroupBy(i => i.Path).ToDictionary(g => g.Key, g => g.First());
        DropRoute RouteOf(string p) => routeOf.TryGetValue(p, out var item) ? item.Route : DropRoute.Mod;

        var frameworkOutcome = await TryInstallFrameworksAsync(plan);
        paths = frameworkOutcome.Remaining;
        if (paths.Count == 0)
        {
            // Everything dropped was a framework (or got cancelled). Surface results + return.
            // Reload first, or its enabled count replaces this outcome as soon as it is shown.
            if (frameworkOutcome.AnyInstalled) await ReloadModsAsync();
            if (frameworkOutcome.StatusParts.Count > 0)
                ShowFixedStatus(CoreText.Sentences([.. frameworkOutcome.StatusParts])); // fixed: the parts include problems and errors a classifier or installer composed
            return;
        }

        if (plan.Lane == DropLane.ModEngine2)
        {
            // ME2 mods are folders registered in the config — drop-to-install isn't wired yet.
            SetStatus(() => DropRouter.ModEngine2DropNotice);
            return;
        }
        if (plan.Lane == DropLane.DirectInject)
        {
            // Direct-inject: plan the drop, confirm any collisions (replace keeps the old version,
            // revertible), then execute into the game's exe folder. Re-detect so a newly-installed
            // launcher (Seamless / Mod Engine 2) surfaces its Play button immediately — no manual
            // re-scan. "Just install them" made literal.
            IsBusy = true;
            try
            {
                var diPlan = _direct.Plan(_ctx.Game, paths);
                var chosen = await ConfirmReplacementsAsync(diPlan);
                if (chosen is null) { SetStatus(() => Loc.Get("MainVm_UpdateCancelled")); return; }
                var r = _direct.Execute(_ctx.Game, diPlan, chosen);
                if (r.Added.Count > 0 || r.Updated.Count > 0) _svc.Redetect(_ctx.Game.Id); // pick up mod folders + launchers
                await ReloadModsAsync();                                                    // rebuilds context: refreshed list + Play targets

                // Identify what just got installed — same chain the regular intake branch uses. Direct-inject
                // mods are named from DirectInject.Catalog (e.g. "Seamless Co-op"); Md5IdentifyArchivesAsync's
                // fromsoft branch maps the archive's md5 → Nexus → those catalog names. Best-effort: a Nexus
                // miss / outage / unreachable CF proxy never breaks the install that already succeeded.
                var identified = 0;
                var nexusIdentified = 0;
                if (r.Added.Count > 0 || r.Updated.Count > 0)
                {
                    try { identified = (await Scanner.FingerprintIdentifyAsync(_ctx, _svc.CurseForge, r.Added.Concat(r.Updated))).Matched; }
                    catch { }
                    try { if (_nexus.IsConnected) nexusIdentified = (await Scanner.Md5IdentifyArchivesAsync(_ctx, NexusSource, paths)).Matched; }
                    catch { }
                    try { await Scanner.RefreshMetadataByNameAsync(_ctx, _svc.CurseForge); }
                    catch { }
                    if (identified > 0 || nexusIdentified > 0) await ReloadModsAsync();
                }

                var updated = r.Updated.Count;
                var added = r.Added.Count;
                var skipped = r.Skipped.Count;
                var cfNamed = identified;
                var nexusNamed = nexusIdentified;
                var missing = StripMissingFrameworks.FirstOrDefault();
                SetStatus(() => CoreText.Sentences(DropCountsSentence(updated, added, skipped),
                    DropIdentifiedSentence(cfNamed, nexusNamed), MissingFrameworkDropSuffixFor(missing)));
            }
            catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
            finally { IsBusy = false; }
            return;
        }
        IsBusy = true;
        try
        {
            // Pre-check 1: save/world-mod drops. Routes detected zips to SaveModFlow and carves
            // them out so the regular intake doesn't try to classify their non-pak contents.
            var remaining = paths.ToList();
            var savedCount = 0;
            var saveSkipReasons = new List<string>();
            if (!string.IsNullOrEmpty(_ctx.SaveDir))
            {
                // A save mod writes into the save folder. For a game whose saves are not the launcher's
                // to write (EA cloud sync), Core still recognises the drop, so regular intake never
                // classifies it, and turns it away with the reason.
                var saveWriteRefusal = SaveWritePolicy.Refusal(_ctx.Game);
                var saveTypeExts = GameSaveTypesCatalog.Resolve(_ctx.Game)
                    .SaveTypes.Select(t => t.Extension).ToList();
                IReadOnlyList<SaveModDropVerdict> verdicts = SaveModFlow.TryHandleDrops(
                    remaining.Where(p => RouteOf(p) == DropRoute.SaveMod).ToList(), saveTypeExts,
                    saveProfilesDir: _ctx.SaveDir!,
                    snapshotsDir: _ctx.SavesDir,
                    dataDir: _ctx.DataDir,
                    saveModPath: _ctx.Game.SaveModPath,
                    forbidden: _ctx.Game.SaveModForbidden,
                    writeAllowed: !SaveWritePolicy.NeedsAcknowledgment(_ctx.Game, _ctx.DataDir),
                    writeRefusal: saveWriteRefusal);

                var needAck = verdicts.Where(v => v.Outcome == SaveModDropOutcome.NeedsAcknowledgment).ToList();
                if (needAck.Count > 0)
                {
                    if (await GateSaveWriteAsync())
                    {
                        var rerun = SaveModFlow.TryHandleDrops(
                            needAck.Select(v => v.SourcePath), saveTypeExts,
                            saveProfilesDir: _ctx.SaveDir!,
                            snapshotsDir: _ctx.SavesDir,
                            dataDir: _ctx.DataDir,
                            saveModPath: _ctx.Game.SaveModPath,
                            forbidden: _ctx.Game.SaveModForbidden,
                            writeAllowed: true,
                            writeRefusal: saveWriteRefusal);
                        verdicts = verdicts.Where(v => v.Outcome != SaveModDropOutcome.NeedsAcknowledgment).Concat(rerun).ToList();
                    }
                    else
                    {
                        // Still carved out of `remaining`: they ARE save mods, and regular intake must not try
                        // to classify their contents.
                        foreach (var v in needAck)
                        {
                            saveSkipReasons.Add(Loc.Format("MainVm_SaveNotInstalled", Path.GetFileName(v.SourcePath)));
                            remaining.Remove(v.SourcePath);
                        }
                        verdicts = verdicts.Where(v => v.Outcome != SaveModDropOutcome.NeedsAcknowledgment).ToList();
                    }
                }

                foreach (var v in verdicts)
                {
                    if (v.Outcome == SaveModDropOutcome.Installed) { savedCount++; remaining.Remove(v.SourcePath); }
                    else if (v.Outcome is SaveModDropOutcome.Failed or SaveModDropOutcome.AlreadyInstalled or SaveModDropOutcome.WorldExists)
                    // A save-mod reason is a whole sentence ending in a period, so the line joins it as is.
                    { saveSkipReasons.Add(Loc.Format("MainVm_NameError", Path.GetFileName(v.SourcePath), v.Reason)); remaining.Remove(v.SourcePath); }
                }
            }

            // Pre-check 2: UE4SS Lua-mod drops. When the launcher OWNS the UE4SS install (it's in the
            // framework registry), install the mod into ue4ss\Mods — validate-then-extract, reversible,
            // re-rooting a version-wrapped archive. When UE4SS isn't ours (e.g. Vortex owns it, or it
            // isn't installed), fall back to clear guidance instead of writing into a folder we don't own.
            // Either way the matched archives are carved out so regular intake doesn't skip every Lua entry.
            var luaInstalled = new List<string>();    // installed into ue4ss\Mods (we own UE4SS)
            var luaInstalledSources = new List<(string ArchivePath, string ModName)>(); // for post-install metadata identify
            var luaNeedsManual = new List<string>();   // detected but not ours to install
            var luaFailures = new List<string>();
            // Read now, not from the plan: a UE4SS installed by this same drop's framework step is where
            // its Lua mods go.
            var ue4ssModsDir = DropRouter.OwnedUe4ssModsDir(_ctx.DataDir);
            remaining = remaining.Where(p =>
            {
                if (RouteOf(p) != DropRoute.Ue4ssLua) return true;   // not a Lua mod — leave for the next step
                if (ue4ssModsDir is not null)
                {
                    try
                    {
                        var res = Ue4ssLuaInstaller.Install(p, ue4ssModsDir, archiveReader);
                        luaInstalled.Add(res.ModName);
                        // Remember the source archive so we can md5-identify metadata for it after the
                        // loop (the sync Where-lambda can't await). The archive is still on disk here.
                        luaInstalledSources.Add((p, res.ModName));
                    }
                    catch (Exception ex) { luaFailures.Add(Loc.Format("MainVm_NameError", Path.GetFileName(p), ModManager.Core.Text.CoreTextArg.MessageOf(ex))); }
                }
                else luaNeedsManual.Add(routeOf[p].LuaModFolder ?? Path.GetFileNameWithoutExtension(p));
                return false; // carved out of regular intake
            }).ToList();

            // Identify metadata for each just-installed Lua mod by md5-matching its source archive against
            // Nexus, bound under the mod-folder key the row uses. Lua mods are carved out before the regular
            // intake's identify pass (which is pak-keyed), so this is where they get their title/author/links
            // — no manual backfill needed. Best-effort: a miss or no-Nexus connection just leaves the row bare.
            if (luaInstalledSources.Count > 0 && _nexus.IsConnected)
                foreach (var (src, modName) in luaInstalledSources)
                {
                    try { await Ue4ssLuaInstaller.IdentifyMetadataAsync(_ctx, NexusSource, src, modName); }
                    catch { /* best-effort; install already succeeded */ }
                }

            // Pre-check 3: tool drops. ToolDetector.Classify routes recognized utility archives
            // (e.g. WSE save editor) through ToolIntake — extracted under <DataDir>/tools/<id>/ and
            // registered in tools.json. Mod-shape archives short-circuit back to Mod and stay in
            // `remaining`; tool installs are carved out so PlanIntake doesn't classify their .exe /
            // .ps1 contents as mods. The Tools collection itself lands in Task 8.
            var installedTools = new List<ToolEntry>();
            var ambiguousRunnables = new Dictionary<string, IReadOnlyList<string>>();
            var toolFailures = new List<string>();
            remaining = remaining.Where(p =>
            {
                if (RouteOf(p) != DropRoute.Tool) return true;
                var item = routeOf[p];
                if (item.Problem is not null)
                {
                    toolFailures.Add(Loc.Format("MainVm_NameError", Path.GetFileName(p), item.Problem));
                    return false; // classification failed; don't fall back to mod intake for an exe-only zip
                }
                try
                {
                    var result = ToolIntake.Install(p, _ctx.DataDir, item.Tool);
                    installedTools.Add(result.Entry);
                    if (result.Candidates.Count > 0)
                        ambiguousRunnables[result.Entry.ToolId] = result.Candidates;
                }
                catch (Exception ex) { toolFailures.Add(Loc.Format("MainVm_NameError", Path.GetFileName(p), ModManager.Core.Text.CoreTextArg.MessageOf(ex))); }
                return false; // carved out — don't run through mod intake
            }).ToList();

            // Re-planned over what is left: the drop plan's intake also covered archives the user may have
            // just turned away at the looks-like-a-framework question.
            var intakePlan = Scanner.PlanIntake(remaining, _ctx);
            var chosen = await ConfirmReplacementsAsync(intakePlan);
            if (chosen is null) { SetStatus(() => Loc.Get("MainVm_UpdateCancelled")); return; }
            var r = Scanner.ExecuteIntake(intakePlan, chosen, _ctx);
            var identified = 0;
            var nexusIdentified = 0;
            if (r.Added.Count > 0)
            {
                // Exact match first — CF fingerprint, then Nexus md5 (catches Nexus-only / repacked
                // files the CF fingerprint misses) — then a name-search fallback. Exact wins over fuzzy.
                try { identified = (await Scanner.FingerprintIdentifyAsync(_ctx, _svc.CurseForge, r.Added)).Matched; }
                catch { /* best-effort; intake already succeeded */ }
                // Nexus matches the published-ARCHIVE md5 — hash the dropped zip(s), not the extracted files.
                try { if (_nexus.IsConnected) nexusIdentified = (await Scanner.Md5IdentifyArchivesAsync(_ctx, NexusSource, remaining)).Matched; }
                catch { /* best-effort; a Nexus miss / outage never fails intake */ }
                try { await Scanner.RefreshMetadataByNameAsync(_ctx, _svc.CurseForge); }
                catch { /* best-effort */ }
            }

            // Assemble a single status line that surfaces every outcome - save-mod installs first,
            // any save-mod failures with their reasons, UE4SS Lua detections second, tool installs
            // third, then the regular intake's add/update/skip counts.
            var statusParts = new List<string>();
            if (savedCount > 0) statusParts.Add(Loc.Plural("MainVm_SaveModWorlds", savedCount));
            foreach (var reason in saveSkipReasons) statusParts.Add(reason);
            if (luaInstalled.Count > 0)
                statusParts.Add(Loc.Format("MainVm_LuaInstalled", CoreText.List(luaInstalled, ListKind.Plain)));
            foreach (var fail in luaFailures) statusParts.Add(Loc.Format("MainVm_LuaFailed", fail));
            if (luaNeedsManual.Count > 0)
                statusParts.Add(Loc.Plural("MainVm_LuaManual", luaNeedsManual.Count, CoreText.List(luaNeedsManual, ListKind.Plain)));
            foreach (var t in installedTools)
                statusParts.Add(Loc.Format("MainVm_ToolInstalled", t.DisplayName, _ctx.Game.GameName));
            foreach (var fail in toolFailures) statusParts.Add(Loc.Format("MainVm_ToolFailed", fail));
            statusParts.Add(DropCountsSentence(r.Updated.Count, r.Added.Count, r.Skipped.Count));
            statusParts.Add(DropIdentifiedSentence(identified, nexusIdentified));
            statusParts.Add(MissingFrameworkDropSuffix());
            // Reload first: it resets the status line to the enabled count, which would replace this
            // drop's outcome the moment it was shown (the direct-inject branch already reloads first).
            await ReloadModsAsync();
            ShowFixedStatus(CoreText.Sentences([.. statusParts])); // fixed: the parts include skip reasons and failures the intake composed
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    /// <summary>Launch a registered tool. When the tool edits saves, take an explicit (non-auto)
    /// snapshot FIRST — a snapshot failure (no save folder, disk full, etc.) blocks the launch so
    /// we never run an editor against unprotected saves. The status line surfaces the snapshot
    /// label on exit so the user can find it in Saves → Snapshots if they need to revert.</summary>
    public async Task LaunchToolAsync(ToolEntry entry)
    {
        var toolName = entry.DisplayName;
        try
        {
            ToolLauncher.Launch(
                entry,
                snapshot: entry.EditsSaves ? () => SnapshotSavesForTool(entry) : null,
                onExit: snapLabel =>
                {
                    // Process.Exited fires on a thread-pool thread — direct property writes here
                    // would crash the UI. Marshal back to the dispatcher captured at VM ctor.
                    void Update()
                    {
                        SetStatus(() => snapLabel is null
                            ? Loc.Format("MainVm_ToolClosed", toolName)
                            : Loc.Format("MainVm_ToolClosedSnapshot", toolName, snapLabel));
                    }
                    if (_dispatcherQueue is not null) _dispatcherQueue.TryEnqueue(Update);
                    else Update();
                });

            var editsSaves = entry.EditsSaves;
            SetStatus(() => editsSaves
                ? Loc.Format("MainVm_ToolSnapshotting", toolName)
                : Loc.Format("MainVm_Launching", toolName));
        }
        catch (Exception ex)
        {
            SetStatus(() => Loc.Format("MainVm_LaunchFailed", toolName, ModManager.Core.Text.CoreTextArg.MessageOf(ex)));
        }
        await Task.CompletedTask;
    }

    /// <summary>Launch a detected mod loader (Mod Engine 2, Seamless Co-op, …) via its own launcher
    /// exe. Read-only Process.Start — the loader decides what to do with the game; we only start it.
    /// No save snapshot needed: loaders don't touch save files directly (the loader itself is the
    /// entry point, not a save editor). Status line updates on launch; any OS-level refusal surfaces
    /// via the catch so the user knows something went wrong instead of a silent no-op.</summary>
    public async Task LaunchLoaderAsync(DetectedLoaderRow row)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = row.LauncherPath,
                UseShellExecute = true,
                WorkingDirectory = System.IO.Path.GetDirectoryName(row.LauncherPath) ?? "",
            };
            System.Diagnostics.Process.Start(psi);
            var loaderName = row.DisplayName;
            SetStatus(() => Loc.Format("MainVm_Launching", loaderName));
        }
        catch (Exception ex) { var failedName = row.DisplayName; SetStatus(() => Loc.Format("MainVm_LaunchFailed", failedName, ModManager.Core.Text.CoreTextArg.MessageOf(ex))); }
        await Task.CompletedTask;
    }

    /// <summary>Open a file picker for a tool archive and route it through the regular drop pipeline.
    /// ToolDetector.Classify carves tool archives out of the mod intake path automatically, so the
    /// same <see cref="AddModsAsync"/> entry-point handles tool installs just like a drag-drop.</summary>
    public async Task PromptAddToolAsync()
    {
        var window = App.MainWindow;
        if (window is null)
        {
            SetStatus(() => Loc.Get("MainVm_NoPicker"));
            return;
        }

        var picker = new Windows.Storage.Pickers.FileOpenPicker();
        picker.FileTypeFilter.Add(".zip"); // not-prose: file type filter
        picker.FileTypeFilter.Add(".7z"); // not-prose: file type filter
        picker.FileTypeFilter.Add(".rar"); // not-prose: file type filter
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(window));
        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            await AddModsAsync(new[] { file.Path });
        }
    }

    /// <summary>Snapshot the active save folder before a save-editing tool starts. Uses the same
    /// SaveManager primitive as the Saves dialog (non-auto label so the user can find it), labelled
    /// with the tool's display name + a wall-clock stamp.</summary>
    private string SnapshotSavesForTool(ToolEntry tool)
    {
        if (_ctx is null) throw new InvalidOperationException(Loc.Get("MainVm_NoActiveGame"));
        if (string.IsNullOrEmpty(_ctx.SaveDir))
            throw new InvalidOperationException(Loc.Get("MainVm_NoSaveFolder"));
        var label = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"before-{tool.DisplayName.Replace(' ', '-')}-{DateTime.Now:yyyy-MM-dd-HHmm}"); // not-prose: snapshot label, persisted
        var snap = SaveManager.Backup(_ctx.SaveDir, _ctx.SavesDir, label, auto: false);
        return snap.Label;
    }

    /// <summary>What <see cref="TryInstallFrameworksAsync"/> returns: the list of paths NOT
    /// consumed by framework intake (caller's existing branches handle these), the status-line
    /// snippets to surface, and whether anything was actually installed (so the caller can
    /// trigger a reload).</summary>
    private sealed record FrameworkPrecheckOutcome(
        IReadOnlyList<string> Remaining,
        IReadOnlyList<string> StatusParts,
        bool AnyInstalled);

    /// <summary>
    /// Drop-pipeline Pre-check 0: install catalog-known frameworks before the engine-specific intake.
    /// <see cref="DropRouter"/> already classified each path; here the app asks: the confirmation dialog
    /// on a framework, the unrecognized-nudge on looks-like-framework. Everything else is left for the
    /// caller's branches.
    /// </summary>
    private async Task<FrameworkPrecheckOutcome> TryInstallFrameworksAsync(DropPlan plan)
    {
        if (_ctx is null) return new FrameworkPrecheckOutcome(plan.Items.Select(i => i.Path).ToList(), Array.Empty<string>(), false);
        var remaining = new List<string>();
        var statusParts = new List<string>();
        bool anyInstalled = false;

        foreach (var item in plan.Items)
        {
            var src = item.Path;
            if (item.Route == DropRoute.Framework && item.Framework is { } fw)
            {
                // The router resolved the symbolic InstallRoot ("PlayFolder", "GameRoot", a UE4SS
                // project folder) to the absolute path the installer will use, so the dialog shows the
                // truth about where files land and the overwrite list was checked in that same place.
                if (item.Problem is not null || item.FrameworkInstallRoot is null)
                {
                    statusParts.Add(item.Problem ?? Loc.Format("MainVm_FrameworkInstallFailed", fw.DisplayName));
                    continue;
                }
                var relPaths = _ctx.Game.ModLocations.Select(l => l.Path).ToList();
                var dlg = new FrameworkInstallDialog(fw, item.FrameworkFiles ?? Array.Empty<string>(),
                    item.FrameworkOverwrites ?? Array.Empty<string>(), item.FrameworkInstallRoot)
                { XamlRoot = App.MainWindow!.Content.XamlRoot };
                var result = await dlg.ShowAsync();
                if (result != Microsoft.UI.Xaml.Controls.ContentDialogResult.Primary)
                {
                    statusParts.Add(Loc.Format("MainVm_FrameworkSkipped", fw.DisplayName));
                    continue;
                }

                try
                {
                    var r = FrameworkInstaller.Install(src, fw, _ctx.GameRoot, _ctx.DataDir, relPaths);
                    // Report the real install location, not a hardcoded "game root" — UE4SS lands under
                    // <project>/Binaries/Win64, and saying "game root" there is a lie.
                    statusParts.Add(Loc.Plural("MainVm_FrameworkInstalled", r.InstalledFiles.Count, fw.DisplayName, r.InstallPath));
                    anyInstalled = true;
                }
                catch (Exception ex)
                {
                    statusParts.Add(Loc.Format("MainVm_FrameworkInstallError", fw.DisplayName, ModManager.Core.Text.CoreTextArg.MessageOf(ex)));
                }
                continue;
            }

            if (item.LooksLikeFramework)
            {
                var nudge = new FrameworkUnrecognizedNudgeDialog(Path.GetFileName(src))
                { XamlRoot = App.MainWindow!.Content.XamlRoot };
                var result = await nudge.ShowAsync();
                if (result == Microsoft.UI.Xaml.Controls.ContentDialogResult.None)
                {
                    // Cancel — drop this archive entirely.
                    statusParts.Add(Loc.Format("MainVm_ArchiveSkipped", Path.GetFileName(src)));
                    continue;
                }
                // Primary ("Continue as mod") or Secondary ("Open feedback link") — fall through
                // to the regular mod intake. Secondary already launched the URL via the dialog.
                remaining.Add(src);
                continue;
            }

            remaining.Add(src);
        }

        return new FrameworkPrecheckOutcome(remaining, statusParts, anyInstalled);
    }

    /// <summary>Show the collision prompt for a plan and return the rel-paths to replace; null means
    /// the user cancelled. No collisions → replace nothing (adds-only); no view wired → same.</summary>
    private async Task<ISet<string>?> ConfirmReplacementsAsync(IntakePlan plan)
    {
        if (plan.Collisions.Count == 0) return new HashSet<string>();
        if (ConfirmReplacements is null) return new HashSet<string>();
        return await ConfirmReplacements(plan);
    }

    /// <summary>Register a new game from the wizard, make it active, and load it. When the wizard already
    /// resolved a save folder (the "Add with AI" flow), <paramref name="resolvedSaveDir"/> is used directly
    /// instead of re-running detection. <paramref name="sweep"/> gates the silent first-add discovery
    /// sweep — default on for the single-game paths; the batch add-game branch passes false so adding
    /// N games from one Steam batch doesn't turn into N sequential recursive sweeps and up to N modal
    /// review dialogs stacked under one busy state with no cancel. Batch callers should point the user
    /// at More -> Find existing mods per game instead.</summary>
    public async Task AddGameAsync(GameInput input, string? resolvedSaveDir = null, bool sweep = true)
    {
        IsBusy = true;
        try
        {
            var entry = _svc.AddGame(input, out var alreadyRegistered);

            // The install was already registered: AddGame switched to it instead of adding a second
            // copy. Say so by name — a silent "Added X." here would make the guard invisible and a
            // repeat add indistinguishable from a real one. No save-folder re-detection (it would
            // overwrite a folder the user may have set by hand) and no first-add sweep — this is not
            // a first add.
            if (alreadyRegistered)
            {
                await LoadAsync();
                var known = entry.GameName;
                SetStatus(() => Loc.Format("MainVm_AlreadyInLibrary", known));
                return;
            }

            // Prefer the wizard's already-resolved save folder; else find it (Ludusavi by Steam id, then heuristics).
            var saveDir = !string.IsNullOrEmpty(resolvedSaveDir)
                ? resolvedSaveDir
                : await SaveLocator.DetectAsync(_ludu, entry, _steam.CurrentUserId64());
            if (saveDir is not null) _svc.SetSaveDir(entry.Id, saveDir);
            await LoadAsync();
            var addedName = entry.GameName;
            SetStatus(() => Loc.Format("MainVm_GameAdded", addedName));

            // Silent first-add sweep: LoadAsync just made the new game active (AddGame sets
            // ActiveGameId), so _ctx is already this game's context. Auto = says nothing when it
            // finds nothing; the review dialog (if anything wired it) still gates every write.
            // DiscoverExistingModsAsync only overwrites StatusText when it actually has something to
            // report (found-nothing and nothing-adopted stay silent under auto), so "Added {name}."
            // above survives unless there's genuinely new information to show.
            if (sweep) await DiscoverExistingModsAsync(auto: true);
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    /// <summary>Re-scan the active game for mod folders + launchers (Mod Engine 2 / Seamless Co-op).
    /// For games added before detection existed, or after a mod launcher was installed.</summary>
    public async Task RedetectActiveAsync()
    {
        if (ActiveGame is null) return;
        IsBusy = true;
        try
        {
            var g = _svc.Redetect(ActiveGame.Id);
            await ReloadModsAsync();
            var found = g?.LaunchTargets.Count ?? 0;
            var me2 = g?.ModEngineConfig is not null;
            SetStatus(() => found == 0 ? Loc.Get("MainVm_RescanNone")
                : me2 ? Loc.Plural("MainVm_RescanMe2", found)
                : Loc.Plural("MainVm_Rescan", found));
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    /// <summary>Remove the active game from the launcher. Gated by a confirm dialog in the view.</summary>
    public async Task RemoveActiveGameAsync()
    {
        if (ActiveGame is null) return;
        IsBusy = true;
        try
        {
            _svc.RemoveGame(ActiveGame.Id);
            await LoadAsync();
            SetStatus(() => Loc.Get("MainVm_GameRemoved"));
        }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }

    /// <summary>Apply a registration edit, then reload. The service owns the ordering that makes a
    /// failure recoverable; this method owns only the busy state and the status line.
    ///
    /// <para>The service arrives as a PARAMETER rather than a constructor dependency or a service-
    /// locator lookup. This constructor already takes 14 concrete services and is the reason nothing
    /// here can be tested; a fifteenth would make that worse, and a locator call would hide the
    /// dependency entirely. MainWindow has already resolved it — let it hand it over.</para></summary>
    /// <returns>True when the edit saved.</returns>
    public async Task<bool> SaveRegistrationAsync(
        Services.RegistrationRepairService repair, GameEntry stored, GameEntry proposed, bool moveDataDir)
    {
        // A move runs for minutes behind an apparently-idle window with no Stop, so re-clicking is
        // exactly what someone will do — and a second run's first act is to delete the first run's
        // staging folder (the path is deterministic), which fails run #1 with a verify error. Nothing
        // is lost, but it is a baffling failure on the one operation that cannot be stopped.
        if (RefuseIfBusy()) return false;
        IsBusy = true;
        try
        {
            // Per-file ticks, no Stop: a data-dir move must not be interruptible mid-flight, and the
            // staging-then-swap design is exactly what makes that safe.
            var progress = new Progress<(int Copied, int Total)>(p =>
                AmbientStatus(() => Loc.Plural("MainVm_MovingData", p.Total, p.Copied)));

            var outcome = await repair.SaveAsync(stored, proposed, moveDataDir, progress);
            // Reload FIRST, answer SECOND. LoadAsync ends in UpdateStatus, which assigns StatusText
            // directly, and the answer hold only defers AmbientStatus callers — not direct assignment.
            // Answering first means "Saved." is erased by "N of M enabled" before it can be read, on
            // the longest and riskiest operation in the app. RemoveActiveGameAsync orders it this way
            // for the same reason. Only a save that happened reloads; the failure paths answer without
            // one, which is why their message survives already.
            if (outcome.Saved) await LoadAsync();
            AnswerFixedStatus(outcome.Message); // fixed: the outcome is a sentence the registration service composed
            return outcome.Saved;
        }
        catch (Exception e) { AnswerStatus(() => ErrorRemedy.Describe(e)); return false; }
        finally { IsBusy = false; }
    }

    /// <summary>Permanently uninstall a mod (deletes files). Gated by a confirm dialog in the view.</summary>
    public async Task UninstallAsync(ModRowViewModel row)
    {
        if (_ctx is null) return;
        IsBusy = true;
        Func<string>? status = null;   // the answer's composer, said after the reload
        try
        {
            // The same rule and the same deletes as the agent's uninstall_mod (ModUninstall).
            var ctx = _ctx;
            await Task.Run(() => ModUninstall.Run(ctx, row.Mod));
            var modName = row.DisplayName;
            status = () => Loc.Format("MainVm_ModUninstalled", modName);
        }
        catch (Exception e) { status = () => ErrorRemedy.Describe(e); }
        finally
        {
            // Reload whatever happened, so the row shows what is really on disk after a partial failure, and
            // first, because it resets the status line to the enabled count, which would replace the answer.
            try { await ReloadModsAsync(); }
            catch (Exception e) { status = WithReloadFailure(status, e); }
            if (status is not null) SetStatus(status);
            IsBusy = false;
        }
    }

    // ---------- config cockpit ----------

    public sealed record CockpitConfigFile(string FileName, string Path, IReadOnlyList<ConfigEntry> Entries);

    public (IReadOnlyList<CockpitConfigFile> Configs, IReadOnlyList<LuaKeyBind> Keybinds, IReadOnlyList<LuaConsoleCommand> Commands)
        BuildCockpit(string modFolderAbs)
    {
        var configs = ModConfig.Discover(modFolderAbs)
            .Select(p => new CockpitConfigFile(System.IO.Path.GetFileName(p), p, ModConfig.ReadFile(p)))
            .ToList();
        var (binds, cmds) = LuaScan.ScanFolder(modFolderAbs);
        return (configs, binds, cmds);
    }

    /// <summary>Remap a Lua-hardcoded keybind: back up the source .lua, rewrite the one key token,
    /// write atomically. No-op (with a status note) if the rewrite finds no confident match.</summary>
    public async Task RemapKeyBindAsync(LuaKeyBind bind, string newKey)
    {
        if (_ctx is null || string.IsNullOrEmpty(bind.SourceFile) || string.IsNullOrWhiteSpace(newKey)) return;
        var bound = bind.Key;
        try
        {
            var lua = System.IO.File.ReadAllText(bind.SourceFile);
            var updated = LuaScan.RemapKeyBind(lua, bind.Key, bind.Modifiers, newKey.Trim());
            if (updated == lua) { SetStatus(() => Loc.Format("MainVm_RemapMissing", bound)); return; }
            await Scanner.WriteModConfigAsync(bind.SourceFile, updated, _ctx); // reuse: backup-to-data-dir + atomic
            var shownKey = newKey.Trim().ToUpperInvariant();
            SetStatus(() => Loc.Format("MainVm_Remapped", bound, shownKey));
        }
        catch (Exception e) { SetStatus(() => Loc.Format("MainVm_RemapFailed", bound, ModManager.Core.Text.CoreTextArg.MessageOf(e))); }
    }

    public async Task SaveConfigValueAsync(string configPath, string? section, string key, string value)
    {
        var savedKey = key;
        var fileName = System.IO.Path.GetFileName(configPath);
        try
        {
            var content = System.IO.File.ReadAllText(configPath);
            var updated = ModConfig.SetValue(content, section, key, value);
            await Scanner.WriteModConfigAsync(configPath, updated, _ctx!);
            SetStatus(() => Loc.Format("MainVm_ConfigSaved", savedKey, fileName));
        }
        catch (Exception e) { SetStatus(() => Loc.Format("MainVm_ConfigSaveFailed", savedKey, ModManager.Core.Text.CoreTextArg.MessageOf(e))); }
    }

    /// <summary>Slug a display name into a filesystem-safe id (used as the INI-history bucket
    /// directory name). Lowercases, replaces non-alphanumerics with '-', collapses dashes, trims.</summary>
    private static string Slugify(string name)
    {
        var chars = name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-');
        var s = new string(chars.ToArray());
        while (s.Contains("--")) s = s.Replace("--", "-");
        return s.Trim('-');
    }

    private async Task BulkAsync(Func<Task> op)
    {
        if (_ctx is null) return;
        IsBusy = true;
        try { await op(); await ReloadModsAsync(); }
        catch (Exception e) { SetStatus(() => ErrorRemedy.Describe(e)); }
        finally { IsBusy = false; }
    }
}
