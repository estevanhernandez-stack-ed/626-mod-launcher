using ModManager.Core.Text;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModManager.App.Services;
using ModManager.App.Text;
using ModManager.Core;
using ModManager.Core.Discovery;

namespace ModManager.App;

/// <summary>
/// What this game's registration claims, next to what the launcher actually found — and, behind an
/// expander, the fields to change it.
///
/// <para>Diagnosis first, on purpose. The common outcome is that NOTHING is wrong: a game whose mods
/// load by a route the registration does not describe is normal (Elden Ring's eleven mods load by
/// direct-inject while it declares a Mod Engine 2 folder that does not exist). A surface that opened
/// straight into editable fields would imply something needed editing.</para>
///
/// <para>One dialog rather than two because WinUI 3 permits one ContentDialog per XamlRoot; chaining
/// diagnose to edit to confirm would be two nested hand-offs. This leaves exactly one, for the
/// move-or-pin confirm.</para>
/// </summary>
public sealed partial class GameSetupDialog : ContentDialog
{
    private readonly GameEntry _game;
    private readonly RegistrationRepairService _repair;
    private readonly GameShape _shape;

    // Owner window handle — the folder picker needs it, exactly as AddGameDialog does.
    private readonly IntPtr _hwnd;

    public GameSetupDialog(IntPtr hwnd, GameEntry game, RegistrationRepairService repair)
    {
        InitializeComponent();
        _hwnd = hwnd;
        _game = game;
        _repair = repair;
        _shape = repair.Shape(game);
        DialogTheming.Apply(this);   // popup-scope theme brushes

        // Built before SeedFields so a field handler can never reach a null timer.
        _previewTimer = DispatcherQueue.CreateTimer();
        _previewTimer.Interval = TimeSpan.FromMilliseconds(250);
        _previewTimer.IsRepeating = false;
        _previewTimer.Tick += (_, _) => RenderPreview();
        Closed += (_, _) => _previewTimer.Stop();   // never walk the disk for a dialog that is gone

        RenderDiagnosis();
        SeedFields();
    }

    private void RenderDiagnosis()
    {
        ModsFoundText.Text = _shape.ModCount == 0
            ? Loc.Get("GameSetup_ModsNone")
            : Loc.Plural("GameSetup_ModCount", _shape.ModCount);

        // A loader explains why sibling mods load from a folder the registration never mentions —
        // without it named, the drift below reads as misconfiguration with no cause.
        var hasLoaders = _shape.Loaders.Count > 0;
        LoadedByLabel.Visibility = hasLoaders ? Visibility.Visible : Visibility.Collapsed;
        LoadedByText.Visibility = hasLoaders ? Visibility.Visible : Visibility.Collapsed;
        LoadedByText.Text = CoreText.List(_shape.Loaders, ListKind.Plain);

        var roots = _shape.ContentRoots
            .Select(r => string.IsNullOrEmpty(r.RelativePath) ? Loc.Get("GameSetup_TheGameFolder") : r.RelativePath)
            .ToList();
        LivingInLabel.Visibility = roots.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LivingInText.Visibility = roots.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LivingInText.Text = CoreText.List(roots, ListKind.Plain);

        // This row is never collapsed, unlike the loader/content-root rows above: an empty
        // declared-location list is exactly the condition this dialog exists to surface — a
        // registration with nothing declared at all. Hiding the row would go silent on the case a
        // caller reaching for this dialog is more likely than average to be looking at. "None
        // declared." states the fact plainly; GameShape.Notes is the only place that gets to say
        // whether it's a problem. (No Visibility assignment needed — Visible is the XAML default and
        // nothing here ever collapses it.)
        //
        // A DERIVED location is marked as such. Scanner.GameContext appends the launcher's own
        // ue4ss\Mods folder when the launcher owns a UE4SS install; it is not something the
        // registration declares, there is no field for it in the editor below, and listing it plainly
        // under "Set to look in" attributes a launcher-owned folder to the user's setup. Windrose is
        // exactly this shape.
        DeclaredText.Text = _shape.DeclaredLocations.Count > 0
            ? CoreText.List(_shape.DeclaredLocations.Select(Describe), ListKind.Plain)
            : Loc.Get("GameSetup_NoneDeclared");

        // A location the game's definition corrected is still the registration's own: it shows the
        // path the launcher actually looks in, and says what the registration stored (B1 - it used to
        // read as "added by the launcher", which it never was).
        static string Describe(DeclaredLocation d)
        {
            // One whole-sentence key per branch: not declared, or declared and corrected or not, each with or
            // without the missing-folder clause. A corrected location is always a declared one.
            if (!d.Declared)
                return d.Exists
                    ? Loc.Format("GameSetup_LocationAdded", d.Path)
                    : Loc.Format("GameSetup_LocationAddedMissing", d.Path);
            if (d.CorrectedFrom is { } was)
                return d.Exists
                    ? Loc.Format("GameSetup_LocationCorrected", d.Path, was)
                    : Loc.Format("GameSetup_LocationCorrectedMissing", d.Path, was);
            return d.Exists
                ? d.Path
                : Loc.Format("GameSetup_LocationMissing", d.Path);
        }

        // Rendered verbatim: GameShape already states whether drift is a problem, and re-wording it
        // here would let the dialog and the MCP tool tell the user two different stories.
        VerdictText.Text = CoreText.Sentences([.. _shape.Notes]);
    }

    /// <summary>The edited entry, or null when the user closed without saving. Read by MainWindow.</summary>
    public GameEntry? Proposed { get; private set; }

    /// <summary>Set when saving implies a data-dir move the user must decide about. MainWindow shows
    /// the move-or-pin confirm AFTER this dialog closes — WinUI 3 forbids a nested ContentDialog.
    ///
    /// <para>internal, not public, and it has to stay that way. The XAML type-info generator walks the
    /// PUBLIC properties of every x:Class type and emits a parameterless activator for each property's
    /// type; <see cref="DataDirMovePlan"/> is all-required-members by design, so a public property here
    /// fails the build in generated code (CS9035 in XamlTypeInfo.g.cs) with no mention of this file.
    /// MainWindow lives in this assembly, so nothing downstream notices the difference.</para></summary>
    internal DataDirMovePlan? MoveDataDirRequested { get; private set; }

    private bool _seeding;

    private void SeedFields()
    {
        _seeding = true;   // suppress the live preview while we populate
        NameBox.Text = _game.GameName;
        FolderBox.Text = _game.GameRoot;
        // One box, possibly several locations. ModLocator.Detect adds every candidate folder that
        // exists ("mods", "mods2", "mods3"…), and games really do carry three — Windrose declares
        // ~mods, LogicMods, and the UE4SS folder, all holding mods. Each location keeps its own typed
        // path, and a picker says which one the box is editing (A6: only the first was editable, so a
        // wrong second folder had no repair path short of hand-editing games.json).
        _locationPaths = _game.ModLocations.Select(l => l.Path).ToArray();
        _locationIndex = 0;
        ModPathBox.Text = _locationPaths.Length > 0 ? _locationPaths[0] : "";
        if (_game.ModLocations.Count > 1)
        {
            ModPathLabel.Text = Loc.Format("GameSetup_ModPathLabelMany", _game.ModLocations.Count);
            ModLocationBox.ItemsSource = _game.ModLocations.Select(l => Loc.Format("GameSetup_LocationItem", l.Label, l.Name)).ToList();
            ModLocationBox.SelectedIndex = 0;
            ModLocationBox.Visibility = Visibility.Visible;
        }
        ExtensionsBox.Text = string.Join(", ", _game.FileExtensions);
        GroupingBox.Text = _game.GroupingRule;
        SteamBox.Text = _game.SteamAppId ?? "";
        LauncherBox.Text = _game.RequiredLauncher ?? "";

        EngineBox.ItemsSource = EnginePresets.Presets
            .Select(p => new EngineOption(p.Key, p.Value.Label)).ToList();
        EngineBox.SelectedItem = ((List<EngineOption>)EngineBox.ItemsSource)
            .FirstOrDefault(o => string.Equals(o.Key, _game.Engine, StringComparison.OrdinalIgnoreCase));
        _seeding = false;
    }

    private sealed record EngineOption(string Key, string Label);

    // One typed path per declared location, and which one the box is showing.
    private string[] _locationPaths = Array.Empty<string>();
    private int _locationIndex;

    private void OnModLocationChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_seeding || ModLocationBox.SelectedIndex < 0 || _locationPaths.Length == 0) return;
        _locationPaths[_locationIndex] = ModPathBox.Text;   // keep what was typed for the one we leave
        _locationIndex = ModLocationBox.SelectedIndex;
        _seeding = true;                                    // showing a value is not an edit
        ModPathBox.Text = _locationPaths[_locationIndex];
        _seeding = false;
    }

    private void OnFieldChanged(object sender, TextChangedEventArgs e) => Preview();

    // Unlike AddGameDialog, changing the engine here must NOT rewrite the mod-path box. Auto-filling a
    // field the user did not type makes RegistrationChange read it as their choice; the Core planner
    // drops preset-equal values on an engine change to defend against exactly that, and there is no
    // reason to hand it the problem in the first place.
    private void OnEngineChanged(object sender, SelectionChangedEventArgs e) => Preview();

    private async void OnBrowse(object sender, RoutedEventArgs e)
    {
        var picker = new Windows.Storage.Pickers.FolderPicker();
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
        var folder = await picker.PickSingleFolderAsync();
        // No explicit Preview() — assigning Text raises TextChanged, which is already wired to it.
        // Calling both ran the plan twice, and a plan is a directory walk (see _previewTimer).
        if (folder is not null) FolderBox.Text = folder.Path;
    }

    private GameEntry BuildProposed()
    {
        var exts = ExtensionsBox.Text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        // CLONE, THEN ASSIGN THE EIGHT EDITED FIELDS. An object initialiser naming all 27 properties
        // was correct the day it was written and unmaintainable the day after: the 28th field added to
        // GameEntry would be silently dropped from every registration edit, so a rename would quietly
        // clear this game's nexusGameDomain or its autoBackupOnLaunch, with no compiler error and no
        // failing test. GameEntry.CloneShallow is MemberwiseClone, so a new field carries itself.
        //
        // Id in particular is IMMUTABLE across an edit — it is half the key the data-dir path derives
        // from, so re-slugging it on a rename would orphan every disabled mod, profile, and installed
        // tool. The clone carries it; nothing below touches it.
        var p = _game.CloneShallow();
        p.GameName = NameBox.Text.Trim();
        p.Engine = (EngineBox.SelectedItem as EngineOption)?.Key ?? _game.Engine;
        p.GameRoot = FolderBox.Text.Trim();
        p.FileExtensions = exts;
        p.GroupingRule = GroupingBox.Text.Trim();
        p.SteamAppId = string.IsNullOrWhiteSpace(SteamBox.Text) ? null : SteamBox.Text.Trim();
        p.RequiredLauncher = string.IsNullOrWhiteSpace(LauncherBox.Text) ? null : LauncherBox.Text.Trim();

        // EDIT EACH LOCATION BY INDEX, CARRY THE REST — and with none stored, a blank box proposes none.
        // Rebuilding the list here reshaped it twice before (3 → 1 for a multi-location game, 0 → 1
        // for "None declared."), and the planner rightly reads a reshape as a stated choice: a rename
        // pinned modLocations and opted the game out of every future mod-path correction. The rule
        // lives in Core, behind tests that assert on the reshape.
        if (_locationPaths.Length > 0) _locationPaths[_locationIndex] = ModPathBox.Text;
        p.ModLocations = RegistrationChange.EditLocations(_game.ModLocations,
            _locationPaths.Length > 0 ? _locationPaths : new[] { ModPathBox.Text });

        return p;
    }

    /// <summary>
    /// Coalesce keystrokes before re-planning.
    ///
    /// <para>A preview is not cheap. <c>RegistrationChange.Plan</c> plans the data-dir move whenever
    /// the game root has changed, and <c>DataDirMove.Plan</c> does a <c>Directory.GetFiles</c> over
    /// <c>AllDirectories</c> plus a <c>FileInfo.Length</c> per file — on the UI thread. Once the user
    /// corrects the folder, "the root has changed" stays true for the rest of the session, so an
    /// undebounced keystroke in ANY of the seven boxes re-walks <c>disabled\</c>,
    /// <c>direct-disabled\</c>, <c>frameworks\*\disabled-proxy\</c> and <c>tools\</c> — thousands of
    /// files and gigabytes for a well-used game.</para>
    ///
    /// <para>The debounce makes the walk rarer; <see cref="_walks"/> makes it happen once. Both stay:
    /// the field diff still runs per keystroke, and that is cheap only because it is coalesced.</para>
    /// </summary>
    private readonly DispatcherQueueTimer _previewTimer;

    /// <summary>
    /// This dialog's own memory of the data-dir walk, so previews after the first reuse it, and so
    /// does <see cref="OnSave"/>: Save and the preview the user just read must agree. It dies with the
    /// dialog. A remembered size can be stale, so it never decides a move — the save re-plans fresh in
    /// <c>RegistrationRepairService.SaveAsync</c>, and a refusal found there is reported, not skipped.
    /// </summary>
    private readonly DataDirWalkCache _walks = new();

    private void Preview()
    {
        if (_seeding) return;
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    private void RenderPreview() => RenderPlan(_repair.Preview(_game, BuildProposed(), _walks));

    private void RenderPlan(RegistrationChangePlan plan)
    {
        var lines = new List<string>();

        // THE LOCK-IN VERB BELONGS TO FieldsToPin, NOT FieldsChanged. The two answer different
        // questions and FieldsToPin can be SHORTER: on an engine change Core drops a changed field
        // whose value equals the newly-picked preset's own default, because that is the preset
        // speaking rather than the user. Binding the promise to FieldsChanged makes this panel state
        // the opposite of what saving does — repair a Skyrim registration added as "custom" by
        // picking bethesda and typing that preset's own Data / esp,esl,esm,bsa, and both fields are
        // reported as locked in while Core locks in neither.
        //
        // A field that was ALREADY pinned before this edit is not locked in BY this edit either; it
        // was locked in whenever the user last set it. It changed, and it saves.
        var pinning = new HashSet<string>(plan.FieldsToPin, StringComparer.OrdinalIgnoreCase);
        var alreadyPinned = new HashSet<string>(
            _game.UserSet ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);

        foreach (var f in plan.FieldsChanged)
            lines.Add(pinning.Contains(f) && !alreadyPinned.Contains(f)
                ? LockInLine(f)
                : UpdateLine(f));

        // Kept a separate loop over a separate list on purpose: OtherChanges is what merely saves,
        // FieldsChanged is what can get locked in. Merging them would lose that distinction.
        foreach (var f in plan.OtherChanges)
            lines.Add(UpdateLine(f));

        if (plan.DataDir is { } move)
            lines.Add(Loc.Plural("GameSetup_MoveData", move.FileCount, move.From));

        var hasLines = lines.Count > 0;
        ConsequencesHeading.Visibility = hasLines ? Visibility.Visible : Visibility.Collapsed;
        ConsequencesText.Visibility = hasLines ? Visibility.Visible : Visibility.Collapsed;
        ConsequencesText.Text = hasLines ? "• " + string.Join("\n• ", lines) : "";

        // Notes are advisories about the edit, not consequences of saving, and they arrive as full
        // sentences — bulleted under "Saving will:" they produced "Saving will: • Changing the engine
        // from 'custom' to 'bethesda' changes which defaults…", which is not a sentence.
        var hasNotes = plan.Notes.Count > 0;
        NotesHeading.Visibility = hasNotes ? Visibility.Visible : Visibility.Collapsed;
        NotesText.Visibility = hasNotes ? Visibility.Visible : Visibility.Collapsed;
        NotesText.Text = CoreText.Sentences([.. plan.Notes]);

        ConsequencesPanel.Visibility = hasLines || hasNotes ? Visibility.Visible : Visibility.Collapsed;

        BlockerText.Text = CoreText.Sentences([.. plan.Blockers]);
        BlockerText.Visibility = plan.Blockers.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        // Nothing to save is as good a reason to disable Save as a blocker is.
        IsPrimaryButtonEnabled = plan.CanSave
            && (plan.FieldsChanged.Count > 0 || plan.OtherChanges.Count > 0 || plan.DataDir is not null);
    }

    // One whole sentence per field: the field's name is written into each, never spliced, so a language that
    // inflects "the mod folder" can. A field with no name of its own reads as its identifier.
    private static string UpdateLine(string field) => field switch
    {
        GameEntry.UserSetFileExtensions => Loc.Get("GameSetup_UpdateFileExtensions"),
        GameEntry.UserSetGroupingRule => Loc.Get("GameSetup_UpdateGroupingRule"),
        GameEntry.UserSetModLocations => Loc.Get("GameSetup_UpdateModFolder"),
        GameEntry.UserSetGameRoot => Loc.Get("GameSetup_UpdateGameFolder"),
        GameEntry.FieldGameName => Loc.Get("GameSetup_UpdateGameName"),
        GameEntry.FieldEngine => Loc.Get("GameSetup_UpdateEngine"),
        GameEntry.FieldSteamAppId => Loc.Get("GameSetup_UpdateSteamAppId"),
        GameEntry.FieldRequiredLauncher => Loc.Get("GameSetup_UpdateRequiredLauncher"),
        _ => Loc.Format("GameSetup_Update", field),
    };

    private static string LockInLine(string field) => field switch
    {
        GameEntry.UserSetFileExtensions => Loc.Get("GameSetup_LockInFileExtensions"),
        GameEntry.UserSetGroupingRule => Loc.Get("GameSetup_LockInGroupingRule"),
        GameEntry.UserSetModLocations => Loc.Get("GameSetup_LockInModFolder"),
        GameEntry.UserSetGameRoot => Loc.Get("GameSetup_LockInGameFolder"),
        GameEntry.FieldGameName => Loc.Get("GameSetup_LockInGameName"),
        GameEntry.FieldEngine => Loc.Get("GameSetup_LockInEngine"),
        GameEntry.FieldSteamAppId => Loc.Get("GameSetup_LockInSteamAppId"),
        GameEntry.FieldRequiredLauncher => Loc.Get("GameSetup_LockInRequiredLauncher"),
        _ => Loc.Format("GameSetup_LockIn", field),
    };

    // Set the outputs and let the dialog close. The move-or-pin confirm and the save itself happen in
    // MainWindow AFTER this returns — a second ContentDialog cannot open while this one is up.
    //
    // BuildProposed() is called fresh here rather than reusing whatever Preview() last built: the save
    // path hands the instance to RegistrationRepairService, which assigns DataDir and UserSet ONTO it,
    // so a cached instance would preview differently on a second attempt after a failed save.
    private void OnSave(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var proposed = BuildProposed();
        var plan = _repair.Preview(_game, proposed, _walks);
        if (!plan.CanSave)
        {
            // Keep the dialog open, typed edits intact — and SAY why. The target-occupied check runs
            // live, so it can refuse here after the last preview passed; cancelling without rendering
            // left Save doing nothing at all.
            _previewTimer.Stop();
            RenderPlan(plan);
            args.Cancel = true;
            return;
        }
        Proposed = proposed;
        MoveDataDirRequested = plan.DataDir;
    }
}
