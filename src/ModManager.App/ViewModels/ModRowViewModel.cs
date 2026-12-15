using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using ModManager.App.Text;
using ModManager.Core;

namespace ModManager.App.ViewModels;

/// <summary>
/// One mod row. Wraps a Core <see cref="Mod"/> for binding: prominent name, quiet description,
/// a first-class-but-calm author credit line (honor the builders), and capsule chips. The
/// toggle is owned by the row but the actual enable/disable is delegated to the parent VM.
/// </summary>
public sealed partial class ModRowViewModel : ObservableObject
{
    public Mod Mod { get; }

    // Set programmatically during reload without triggering a disk write (parent guards on this).
    // Notifies ToggleIsOn so the "revert the visual" writes in ToggleAsync's gate/catch paths
    // actually move the switch (vibe-glow F-016 — previously a silent no-op).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToggleIsOn))]
    [NotifyPropertyChangedFor(nameof(ToggleAutomationName))]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    [NotifyPropertyChangedFor(nameof(GameFileTooltip))]
    public partial bool Enabled { get; set; }

    // Screen-reader names carry the mod's identity — 27 rows must never announce as 27
    // identical "toggle switch" / "uninstall" controls (vibe-glow F-034).
    public string ToggleAutomationName => BaseLocked
        ? Loc.Format("ModRow_ToggleLockedName", DisplayName)
        : ToggleIsOn ? Loc.Format("ModRow_DisableName", DisplayName) : Loc.Format("ModRow_EnableName", DisplayName);
    public string EndorseAutomationName => Loc.Format("ModRow_EndorseName", DisplayName);
    public string ReadmeAutomationName => Loc.Format("ModRow_ReadmeName", DisplayName);
    public string ConfigAutomationName => Loc.Format("ModRow_ConfigureName", DisplayName);
    public string IniAutomationName => Loc.Format("ModRow_IniName", DisplayName);
    public string UninstallAutomationName => Loc.Format("ModRow_UninstallName", DisplayName);
    public string ChipGlossaryAutomationName => Loc.Format("ModRow_ChipGlossaryName", DisplayName);
    public string MpCompatAutomationName => Loc.Format("ModRow_MpCompatName", DisplayName);
    public string ModUrlAutomationName => Loc.Format("ModRow_ModUrlName", ModUrlLabel, DisplayName);
    public string SourceAutomationName => Loc.Format("ModRow_SourceName", DisplayName);
    public string DonateAutomationName => Loc.Format("ModRow_DonateName", DisplayName);
    public string MissingFrameworkAutomationName => Loc.Format("ModRow_MissingFrameworkName", DisplayName);

    /// <summary>Stable automation id for this row. Keyed on <c>Mod.Name</c> — the on-disk name — and
    /// deliberately NOT on <see cref="DisplayName"/>, which is a title that Nexus metadata can rewrite
    /// underneath a running app. A harness that pinned itself to the pretty name would go red the
    /// first time an identify pass improved a title, which is the opposite of a regression.</summary>
    public string RowAutomationId => $"ModRow.{Mod.Name}"; // not-prose: automation id
    // Busy disables the toggle while the file move + rescan runs; WinUI's disabled visual state
    // carries the dimming (vibe-glow F-016). CanInteract folds in the static CanToggle gate.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    public partial bool IsBusy { get; set; }

    public bool CanInteract => CanToggle && !IsBusy && !BaseLocked;

    // The game's own files (Core marks the row, BaseGameFiles decides): an ON game file can't be switched off,
    // so its switch is disabled. A HELD game file (moved aside by an older build) stays switchable, because
    // turning it back on is always allowed and is how the game gets its file back.
    public bool IsBase => Mod.IsBase;
    private bool BaseLocked => Mod.IsBase && Enabled;
    public Visibility GameFileChipVisibility => Mod.IsBase ? Visibility.Visible : Visibility.Collapsed;
    public string GameFileChipAutomationId => $"GameFileChip.{Mod.Name}"; // not-prose: automation id
    public string GameFileChipAutomationName => Loc.Format("ModRow_GameFileName", DisplayName);
    public string GameFileTooltip => Enabled
        ? Loc.Get("ModRow_GameFileTipOn")
        : Mod.HeldOverOriginal
            ? Loc.Get("ModRow_GameFileTipHeld")
            : Loc.Get("ModRow_GameFileTipMoved");

    // Load-order mode: show the position number (editable), hide the normal row controls/art.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OrderVisibility))]
    [NotifyPropertyChangedFor(nameof(NormalVisibility))]
    [NotifyPropertyChangedFor(nameof(ManageVisibility))]
    [NotifyPropertyChangedFor(nameof(MonogramVisibility))]
    [NotifyPropertyChangedFor(nameof(ThumbnailVisibility))]
    [NotifyPropertyChangedFor(nameof(ToggleVisibility))]
    [NotifyPropertyChangedFor(nameof(VariantOptionsVisibility))]
    public partial bool InLoadOrder { get; set; }

    // Toggling and uninstall are granted separately. Direct-inject mods can be toggled (reversible
    // move) but not uninstalled here — we never delete loose files in the game's exe folder.
    private readonly bool _canToggle;
    private readonly bool _canUninstall;
    public bool CanToggle => _canToggle;
    // Family rows get a family-scope uninstall (deletes every variant, gated by a confirm naming the
    // count). The single-mod uninstall handler branches on HasVariantOptions in MainWindow.xaml.cs.
    public Visibility ManageVisibility => !InLoadOrder && _canUninstall ? Visibility.Visible : Visibility.Collapsed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OrderValue))]
    public partial int OrderPosition { get; set; }

    public double OrderValue => OrderPosition;
    public Visibility OrderVisibility => InLoadOrder ? Visibility.Visible : Visibility.Collapsed;
    public Visibility NormalVisibility => InLoadOrder ? Visibility.Collapsed : Visibility.Visible;

    public ModRowViewModel(Mod mod, bool canToggle = true, bool canUninstall = true)
    {
        Mod = mod;
        Enabled = mod.Enabled;   // no change hook and no subscribers yet: the notify goes nowhere
        _canToggle = canToggle;
        _canUninstall = canUninstall;
    }

    /// <summary>Re-raise the endorse-affordance bindings after a toggle wrote a new <see cref="Mod.Endorsed"/>
    /// state — the heart flips in place without a full reload. Raised by name (string literals, not
    /// <c>nameof</c>) so this method is independent of the Task 7 display members that land later; the
    /// OneWay bindings pick the change up live once they exist.</summary>
    public void NotifyEndorseChanged()
    {
        OnPropertyChanged("IsEndorsed"); // not-prose: property name
        OnPropertyChanged("EndorseGlyph"); // not-prose: property name
        OnPropertyChanged("EndorseTooltip"); // not-prose: property name
    }

    // A multi-variant family row shows the BASE title (e.g. "Faster Ships"); the per-level distinction
    // lives in the inline option chips, not the title.
    public string DisplayName => HasVariantOptions && !string.IsNullOrEmpty(Mod.BaseTitle)
        ? Mod.BaseTitle
        : (string.IsNullOrEmpty(Mod.DisplayName) ? Mod.Name : Mod.DisplayName);

    // When metadata renames the mod, surface the underlying file key so two same-titled mods (e.g.
    // FasterShips vs aaUltraFastShips, both "Faster Ships") are distinguishable at a glance. Hidden on
    // a variant-family row (the option chips carry the distinction).
    public string FileTag => HasVariantOptions || string.Equals(DisplayName, Mod.Name, StringComparison.OrdinalIgnoreCase) ? "" : Mod.Name;
    public Visibility FileTagVisibility => string.IsNullOrEmpty(FileTag) ? Visibility.Collapsed : Visibility.Visible;

    public string? Description => Mod.Description;
    public bool HasDescription => !string.IsNullOrEmpty(Mod.Description);
    public Visibility DescriptionVisibility => HasDescription ? Visibility.Visible : Visibility.Collapsed;

    // Captured-at-intake readme file for this mod (set by the parent, which holds the GameContext).
    // The "Readme" affordance shows when a captured readme OR a CurseForge description exists.
    public string? ReadmeFilePath { get; init; }
    // Readme shows only when a real readme file exists — a description-only mod repeating the
    // row text in a modal is a false promise, not a document (vibe-glow F-017).
    public Visibility ReadmeVisibility => ReadmeFilePath is not null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The markdown to show: captured readme file -> CurseForge description -> empty state.</summary>
    public string GetReadmeMarkdown()
    {
        if (ReadmeFilePath is not null)
        {
            try { var t = System.IO.File.ReadAllText(ReadmeFilePath); if (!string.IsNullOrWhiteSpace(t)) return t; }
            catch { /* fall through to the description / empty state */ }
        }
        return string.IsNullOrWhiteSpace(Mod.Description) ? Loc.Get("ModRow_NoReadme") : Mod.Description!;
    }

    // Author credit line — visible, clickable attribution (honor the builders). Each link opens
    // in the browser via HyperlinkButton.NavigateUri; SafeUrl guards to http(s) only.
    public string AuthorText => string.IsNullOrEmpty(Mod.Author) ? "" : Loc.Format("ModRow_Author", Mod.Author);
    public Visibility AuthorVisibility => string.IsNullOrEmpty(Mod.Author) ? Visibility.Collapsed : Visibility.Visible;

    public Uri? ModUri => SafeUrl.IsHttpUrl(Mod.ModUrl) ? new Uri(Mod.ModUrl!) : null;
    public Visibility ModUrlVisibility => ModUri is null ? Visibility.Collapsed : Visibility.Visible;

    // The page-link label reflects the ACTUAL host, not a hardcoded "CurseForge".
    public string ModUrlLabel
    {
        get
        {
            var host = ModUri?.Host ?? "";
            if (host.Contains("nexusmods", StringComparison.OrdinalIgnoreCase)) return Loc.Get("ModRow_HostNexus"); // not-prose: host name matched by code
            if (host.Contains("curseforge", StringComparison.OrdinalIgnoreCase)) return Loc.Get("ModRow_HostCurseForge"); // not-prose: host name matched by code
            return Loc.Get("ModRow_HostOther");
        }
    }

    public Uri? SourceUri => SafeUrl.IsHttpUrl(Mod.Source) ? new Uri(Mod.Source!) : null;
    public Visibility SourceVisibility => SourceUri is null ? Visibility.Collapsed : Visibility.Visible;

    public Uri? DonateUri => SafeUrl.IsHttpUrl(Mod.Donate) ? new Uri(Mod.Donate!) : null;
    public Visibility DonateVisibility => DonateUri is null ? Visibility.Collapsed : Visibility.Visible;

    public string DownloadsText => Mod.Downloads is > 0 ? Loc.Format("ModRow_Downloads", Mod.Downloads) : "";
    public Visibility DownloadsVisibility => Mod.Downloads is > 0 ? Visibility.Visible : Visibility.Collapsed;

    public string EndorsementsText => Mod.EndorsementCount is > 0 ? Loc.Format("ModRow_Endorsements", Mod.EndorsementCount) : "";
    public Visibility EndorsementsVisibility => Mod.EndorsementCount is > 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility RemovedFromNexusVisibility => Mod.Available == false ? Visibility.Visible : Visibility.Collapsed;

    private bool HasAnyCredit => !string.IsNullOrEmpty(Mod.Author) || ModUri is not null
        || SourceUri is not null || DonateUri is not null || Mod.Downloads is > 0
        || Mod.EndorsementCount is > 0 || Mod.Available == false;
    public Visibility CreditVisibility => Mod.HasMeta && HasAnyCredit ? Visibility.Visible : Visibility.Collapsed;

    // MP-safety: effective = the user's override (if any) over the class-inferred risk. The badge
    // doubles as the set-override affordance, so it's always shown (faint "MP?" when we make no claim).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MpBadge))]
    [NotifyPropertyChangedFor(nameof(MpBadgeBrush))]
    [NotifyPropertyChangedFor(nameof(MpBadgeOpacity))]
    [NotifyPropertyChangedFor(nameof(MpBadgeTooltip))]
    public partial MpRisk? MpOverride { get; set; }

    // Readme/description claim outranks the class hint ("unless the readme says otherwise"); a
    // user override (set after testing) outranks both. Silence stays honest at "MP?".
    public MpRisk EffectiveMp => MpCompat.Effective(MpCompat.InferAll(Mod.Class, Mod.Description), MpOverride);
    public string MpBadge => EffectiveMp switch
    {
        MpRisk.Safe => Loc.Get("Main_ChipMpSafe"),
        MpRisk.Risky => Loc.Get("Main_ChipMpRisky"),
        MpRisk.SpOnly => Loc.Get("ModRow_BadgeSpOnly"),
        _ => Loc.Get("Main_ChipMpUnknown"),
    };
    public Brush? MpBadgeBrush => EffectiveMp switch
    {
        MpRisk.Safe => Res("ThemeAccent"), // not-prose: theme resource key
        MpRisk.Risky or MpRisk.SpOnly => Res("ThemeDanger"), // not-prose: theme resource key
        _ => Res("ThemeInkSoft"), // not-prose: theme resource key
    };
    public double MpBadgeOpacity => EffectiveMp == MpRisk.Unknown ? 0.5 : 1.0;
    private static Brush? Res(string key) => Application.Current.Resources.TryGetValue(key, out var v) ? v as Brush : null;

    // Part of a multi-variant family (same mod page / _Nx base) — members sit adjacent + show a chip.
    public bool InVariantGroup { get; init; }
    public Visibility VariantGroupVisibility => InVariantGroup ? Visibility.Visible : Visibility.Collapsed;

    // A multi-variant family is collapsed onto THIS single row; each level is an inline toggle chip.
    public IReadOnlyList<VariantOptionVM> VariantOptions { get; init; } = System.Array.Empty<VariantOptionVM>();
    public bool HasVariantOptions => VariantOptions.Count > 0;
    public Visibility VariantOptionsVisibility => !InLoadOrder && HasVariantOptions ? Visibility.Visible : Visibility.Collapsed;
    // The family row keeps its on/off switch — flipping OFF disables every variant (the parent VM
    // remembers the active one); flipping ON restores the last-active variant. The variant CHIPS
    // pick WHICH one is active when the family is on; the SWITCH picks whether the family is on at all.
    public Visibility ToggleVisibility => !InLoadOrder ? Visibility.Visible : Visibility.Collapsed;
    // What the ToggleSwitch.IsOn binds to: for family rows, ANY variant enabled means the family is on;
    // for single-mod rows, it's just the underlying mod's Enabled. Evaluated at row construction;
    // the row VM is recreated whenever the list rebuilds, so this stays fresh without a notify.
    public bool ToggleIsOn => HasVariantOptions ? VariantOptions.Any(v => v.Enabled) : Enabled;

    // Section divider rendered ABOVE this row — set by the parent on the first row of each list
    // section (e.g. "UE4SS SCRIPTS"), null otherwise. Lets the flat list show sections without grouping.
    // Observable because Plugins.txt load-order mode moves the headers after every drag or jump, in place.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SectionHeaderVisibility), nameof(FirstSectionHelpVisibility))]
    public partial string? SectionHeader { get; set; }

    /// <summary>Load-order mode on a Plugins.txt game: which group this row sits in.</summary>
    public ModManager.Core.Plugins.PluginGroup? PluginGroup { get; set; }

    /// <summary>The section header's automation id: LoadOrderGroup.masters / LoadOrderGroup.plugins in
    /// Plugins.txt load-order mode, empty everywhere else.</summary>
    [ObservableProperty]
    public partial string SectionAutomationId { get; set; } = "";
    public Visibility SectionHeaderVisibility => string.IsNullOrEmpty(SectionHeader) ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>True for the topmost row that carries a SectionHeader. Drives the one-time chip-legend
    /// affordance — only the first header shows the "?" button to avoid noise across group-by views.</summary>
    public bool IsFirstSectionHeader { get; set; }
    public Visibility FirstSectionHelpVisibility =>
        IsFirstSectionHeader && !string.IsNullOrEmpty(SectionHeader) ? Visibility.Visible : Visibility.Collapsed;

    // Ships with UE4SS (framework mod) — shown with a quiet built-in badge, described from the catalog.
    public bool IsBuiltin => Mod.Builtin;
    public Visibility BuiltinVisibility => Mod.Builtin ? Visibility.Visible : Visibility.Collapsed;

    // The DLL mod loader (dinput8.dll) — shown distinguished with a LOADER chip; its toggle cascades
    // the whole stack (loader + every hosted mods\ DLL) off/on reversibly, not a single-file toggle.
    public bool IsLoader => Mod.IsLoader;
    public Visibility LoaderChipVisibility => Mod.IsLoader ? Visibility.Visible : Visibility.Collapsed;

    // A newer version exists on Nexus (a by-mod-id poll fetched NexusLatestVersion != the installed
    // Version). Surfaced as an UPDATE chip. Computed in Core (Mod.UpdateAvailable); the chip is purely
    // display. OneTime is correct — the row VM is rebuilt on every rescan, so this never goes stale.
    public Visibility UpdateAvailableVisibility => Mod.UpdateAvailable ? Visibility.Visible : Visibility.Collapsed;
    public string UpdateTooltip => Loc.Format("ModRow_UpdateTip", Mod.NexusLatestVersion, Mod.Version);

    // Another tool (e.g. Vortex) manages this mod's folder — we surface it read-only with a badge
    // so the picture is complete, but the toggle is disabled and there's no uninstall (honor the law).
    public bool IsManaged => !string.IsNullOrEmpty(Mod.Managed);
    public Visibility ManagedVisibility => IsManaged ? Visibility.Visible : Visibility.Collapsed;
    public string ManagedBadge => string.IsNullOrEmpty(Mod.Managed) ? "" : Mod.Managed.ToUpperInvariant();

    /// <summary>What this row says about its files in the game's other mod folders (B4 stage two): which
    /// of them turn on and off with it, which stay put and why, or, while it is off, which are held.
    /// Worded in Core (<see cref="ModTreesText"/>) from the toggle's own selection, so the row never
    /// promises a move the toggle won't make.</summary>
    public ModTreesText AlsoIn { get; init; } = ModTreesText.None;

    public Visibility AlsoInVisibility => AlsoIn.Visible ? Visibility.Visible : Visibility.Collapsed;

    public string AlsoInText => AlsoIn.Line;

    public string AlsoInTooltip => AlsoIn.Tooltip;

    // Capsule chips (uppercase, tracked in XAML).
    public string LocationChip => Mod.Location;
    public bool HasVariant => !string.IsNullOrEmpty(Mod.Variant);
    public Visibility VariantVisibility => HasVariant ? Visibility.Visible : Visibility.Collapsed;
    public string VariantChip => Mod.Variant ?? "";
    public string ClassChip => (Mod.Class ?? "both").ToUpperInvariant(); // not-prose: Mod.Class value, shown as the chip

    /// <summary>Human-friendly explainer for the class chip (BOTH/SP/MP). Used as a hover tooltip;
    /// the chip text itself stays terse. Switch is on the chip's literal value, which the VM derives
    /// from the mod's loadout membership. No notify is wired because Mod.Class is immutable
    /// post-construction (the whole row VM is replaced on rescan) - the default x:Bind OneTime
    /// mode picks up the right value at first render and never goes stale.</summary>
    public string ClassChipTooltip => ClassChip switch
    {
        "BOTH" => Loc.Get("ModRow_ClassBoth"), // not-prose: Mod.Class value
        "SP"   => Loc.Get("ModRow_ClassSp"), // not-prose: Mod.Class value
        "MP"   => Loc.Get("ModRow_ClassMp"), // not-prose: Mod.Class value
        // Loose-root / direct-inject rows carry the detector's KIND in Class — nature, not loadout.
        "PLUGIN"   => Loc.Get("ModRow_ClassPlugin"), // not-prose: Mod.Class value
        "SHADERS"  => Loc.Get("ModRow_ClassShaders"), // not-prose: Mod.Class value
        "LOADER"   => Loc.Get("ModRow_ClassLoader"), // not-prose: Mod.Class value
        "GRAPHICS" => Loc.Get("ModRow_ClassGraphics"), // not-prose: Mod.Class value
        _      => Loc.Format("ModRow_ClassOther", ClassChip),
    };

    /// <summary>Human-friendly explainer for the MP-safety badge. Switches on the effective risk, not on the
    /// badge text, which is now read from the table. Replaces the previous static "click to set" line
    /// with state-aware help. The old fifth arm ("Multiplayer safety — click to set.") was dead: the badge
    /// always reads one of the four.</summary>
    public string MpBadgeTooltip => EffectiveMp switch
    {
        MpRisk.Safe => Loc.Get("ModRow_MpSafeTip"),
        MpRisk.Risky => Loc.Get("ModRow_MpRiskyTip"),
        MpRisk.SpOnly => Loc.Get("ModRow_MpSpOnlyTip"),
        _ => Loc.Get("ModRow_MpUnknownTip"),
    };

    /// <summary>Display name of the framework this mod's engine is missing ("UE4SS"); empty when
    /// nothing's missing. Set by the parent VM from <see cref="MainViewModel.MissingFrameworks"/>.</summary>
    public string MissingFrameworkName { get; init; } = "";

    /// <summary>Get-link URL for the missing framework. Opened via HyperlinkButton.NavigateUri
    /// (SafeUrl guards to https only).</summary>
    public string? MissingFrameworkUrl { get; init; }

    /// <summary>One-sentence why-it-matters for the tooltip.</summary>
    public string MissingFrameworkNote { get; init; } = "";

    public bool HasMissingFramework => !string.IsNullOrEmpty(MissingFrameworkName);
    public Visibility MissingFrameworkVisibility => HasMissingFramework ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>True when the loader hint is conditional rather than required — the row's mod brings
    /// its own proxy (Seamless, ReShade), so the loader is optional. Drives the softer amber
    /// "MAY NEED" framing instead of the assertive red "NEEDS". Set by the parent VM.</summary>
    public bool LoaderHintIsSoft { get; init; }

    /// <summary>Chip label: "NEEDS UE4SS" (required) or "MAY NEED ELDEN MOD LOADER" (conditional).
    /// Uppercased to match the existing chip convention.</summary>
    public string MissingFrameworkChip => HasMissingFramework
        ? (LoaderHintIsSoft
            ? Loc.Format("ModRow_MayNeedChip", MissingFrameworkName.ToUpperInvariant())
            : Loc.Format("ModRow_NeedsChip", MissingFrameworkName.ToUpperInvariant()))
        : "";

    /// <summary>Chip color: amber (warning) for a conditional hint, red (danger) for a required one.</summary>
    public Brush? MissingFrameworkBrush => Res(LoaderHintIsSoft ? "ThemeWarning" : "ThemeDanger"); // not-prose: theme resource keys

    public Uri? MissingFrameworkUri => SafeUrl.IsHttpUrl(MissingFrameworkUrl) ? new Uri(MissingFrameworkUrl!) : null;

    /// <summary>Stable id for the chip, keyed on the on-disk name for the same reason
    /// <see cref="RowAutomationId"/> is.</summary>
    public string MissingFrameworkAutomationId => $"ModNeeds.{Mod.Name}"; // not-prose: automation id

    // ---- Direct-inject config override (wave 9) --------------------------------------------------
    // This lived in Settings as a catalog browser: every KnownDirectInjectMod with a config path,
    // listed whether or not the user had the mod. It is per-MOD configuration, so it belongs on the
    // mod - which also means it now appears only for mods that are actually installed.

    /// <summary>Catalog mod id when this row IS a known direct-inject mod; empty otherwise.</summary>
    public string DirectInjectModId { get; init; } = "";

    /// <summary>The config paths the catalog DECLARES for it, existing or not. Not the resolved ones:
    /// overriding is what you reach for when the file is NOT where the catalog says.</summary>
    public IReadOnlyList<string> DirectInjectConfigRelPaths { get; init; } = Array.Empty<string>();

    public bool HasConfigOverride => DirectInjectModId.Length > 0 && DirectInjectConfigRelPaths.Count > 0;
    public Visibility ConfigOverrideVisibility => HasConfigOverride ? Visibility.Visible : Visibility.Collapsed;
    public string ConfigOverrideAutomationId => $"ModConfigOverride.{Mod.Name}"; // not-prose: automation id
    public string ConfigOverrideAutomationName => Loc.Format("ModRow_ConfigOverrideName", DisplayName);

    /// <summary>What the chip offers when pressed (wave 8, item 5). It was a HyperlinkButton to a
    /// GitHub releases page - so the app's answer to "you need UE4SS" was a list of files a first-time
    /// modder cannot choose between, which is where the round table's new modder closed the app. The
    /// launcher can install it from a file the user already has; this is what says so.</summary>
    public FrameworkOffer MissingFrameworkOffer =>
        FrameworkOfferRules.For(MissingFrameworkName, MissingFrameworkUrl, LoaderHintIsSoft);

    // Cockpit (config + Lua surfacing). Built on demand by the parent VM, which holds the GameContext.
    public string ModFolderAbs { get; init; } = "";   // set by parent: the mod's folder (for folder mods)
    public bool HasCockpit => Mod.IsFolder && !string.IsNullOrEmpty(ModFolderAbs);

    /// <summary>Absolute paths to .ini files inside this mod's folder. Capped at 20 hits at row build
    /// time. Drives the pencil-icon affordance — surfaces .ini editing without forcing the user to
    /// open the cockpit (which is folder-only and config-cockpit-style). Empty when the mod has no
    /// INIs or isn't a folder mod.</summary>
    public IReadOnlyList<string> IniFiles { get; init; } = Array.Empty<string>();

    /// <summary>Stable id for this mod row, used as the namespace key for INI history backups
    /// (<c>&lt;DataDir&gt;/.ini-history/&lt;ModId&gt;/...</c>). Derived from the family display name
    /// at row build time so two same-titled mods from different sources don't share a snapshot bucket.</summary>
    public string ModId { get; init; } = "";

    public bool HasIniFiles => IniFiles.Count > 0;
    public Visibility IniIconVisibility => HasIniFiles ? Visibility.Visible : Visibility.Collapsed;

    public string OwnedConfigWarning =>
        Mod.ReadOnly && !string.IsNullOrEmpty(Mod.Managed)
            ? Loc.Format("ModRow_ManagedWarning", Mod.Managed!.ToUpperInvariant())
            : "";
    public Visibility OwnedConfigWarningVisibility =>
        string.IsNullOrEmpty(OwnedConfigWarning) ? Visibility.Collapsed : Visibility.Visible;
    public Visibility CockpitVisibility => HasCockpit ? Visibility.Visible : Visibility.Collapsed;

    // Row graphic: the builder's CurseForge art when we have it (honor them), else a monogram.
    private ImageSource? _thumb;
    private bool _thumbResolved;
    public ImageSource? Thumbnail
    {
        get
        {
            if (!_thumbResolved)
            {
                _thumbResolved = true;
                if (SafeUrl.IsHttpUrl(Mod.Image)) _thumb = new BitmapImage(new Uri(Mod.Image!));
            }
            return _thumb;
        }
    }

    public Visibility ThumbnailVisibility => !InLoadOrder && Thumbnail is not null ? Visibility.Visible : Visibility.Collapsed;
    public Visibility MonogramVisibility => !InLoadOrder && Thumbnail is null ? Visibility.Visible : Visibility.Collapsed;
    public string Initial => DisplayName.Length > 0 ? DisplayName[..1].ToUpperInvariant() : "?";

    // ---------- endorse affordance (the heart) ----------
    // Whether the user-facing Nexus actions are available — a Nexus IModSource plugin is loaded AND the
    // account is connected — threaded in by the parent VM at row construction (rows are rebuilt on every
    // rescan, so this stays fresh without a notify). The heart only makes sense when we have a resolved
    // Nexus mod id (the endorse key), an account to endorse from, AND a source to endorse through (absent
    // on the STORE flavor / zero-plugins path).
    public bool NexusConnected { get; init; }

    /// <summary>The Nexus mod id for this row, resolved by the parent VM from the mod's metadata at row
    /// build time — the same key the endorse write uses. The in-memory <see cref="Mod"/> doesn't carry it
    /// (it lives on the persisted <c>ModMeta</c>), so the parent passes it in. Null = not Nexus-identified.</summary>
    public int? NexusModId { get; init; }

    /// <summary>The heart shows only on Nexus-identified rows (a resolved mod id) while Nexus is
    /// connected — there's nothing to endorse otherwise, and no account to endorse from.</summary>
    public Visibility EndorseVisibility =>
        NexusModId is not null && NexusConnected ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>True only when the user has actively endorsed (persisted intent). null/false = outline heart.</summary>
    public bool IsEndorsed => Mod.Endorsed == true;

    /// <summary>Segoe MDL2 heart: filled (HeartFill, U+EB52) when endorsed, outline (Heart, U+EB51)
    /// otherwise. Bound OneWay so the glyph flips in place after a toggle writes a new
    /// <see cref="Mod.Endorsed"/>. C# escapes keep the PUA codepoints portable in source.</summary>
    public string EndorseGlyph => IsEndorsed ? "\uEB52" : "\uEB51"; // not-prose: Segoe MDL2 glyph codepoints

    /// <summary>Hover copy — terse, builder-to-builder. Bound OneWay to track the toggle.</summary>
    public string EndorseTooltip => IsEndorsed ? Loc.Get("ModRow_EndorsedTip") : Loc.Get("ModRow_EndorseTip");
}
