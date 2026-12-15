using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>How much a condition costs. Drives both the ordering and how loudly it renders.</summary>
public enum GameStateSeverity
{
    /// <summary>Something is lost or broken: an account, or mods that will not load.</summary>
    Danger,
    /// <summary>Something may be wrong, or affects someone else.</summary>
    Warning,
    /// <summary>True and worth knowing. Costs nothing.</summary>
    Info,
}

/// <summary>
/// The colour a chip renders in. Separate from <see cref="GameStateSeverity"/> on purpose.
///
/// <para>Colour used to follow severity, so every Danger chip was red. That put BAN RISK, LAUNCH
/// OPTION and FRAMEWORK in the same alarm red side by side, and the one condition that can cost an
/// account stopped standing out from two that a click fixes. Severity still decides order and which
/// sentence stays open; tone only decides colour, and red is reserved for the account.</para>
/// </summary>
public enum GameStateTone
{
    /// <summary>Red. Only for a cost that lands outside this machine.</summary>
    Danger,
    /// <summary>Amber. Something to set before mods will load.</summary>
    Caution,
    /// <summary>Blue. Something to install before some mods will load.</summary>
    Notice,
    /// <summary>The theme accent. The default for anything that may be wrong.</summary>
    Accent,
    /// <summary>Soft ink. True, worth knowing, costs nothing.</summary>
    Quiet,
}

/// <summary>Stable keys for the PATCH DAY chip's buttons. Labels may be reworded; the App routes on these.</summary>
public enum PatchDayAction { PlayVanilla, PlayModded, Snooze, BringBack, GetUpdate }

/// <summary>One thing that is true about this game right now.</summary>
/// <param name="Id">Stable and kebab-case — a harness keys on it, so it outlives any label change.</param>
/// <param name="Label">The chip's face. Short enough to sit in a row of them.</param>
/// <param name="Detail">The sentence it expands to. Says the CONSEQUENCE, not the definition — the
/// pattern the LOADER and BAN RISK copy already prove works on someone who has never modded.</param>
/// <param name="ActionLabel">What the button says, when there is one to press.</param>
/// <param name="Dismissible">Whether the user may put it away for the session.</param>
public sealed record GameStateChip(
    string Id,
    GameStateSeverity Severity,
    string Label,
    string Detail,
    string? ActionLabel,
    bool Dismissible,
    string? SecondaryActionLabel = null,
    string? TertiaryActionLabel = null,
    PatchDayAction? PrimaryPatchDayAction = null,
    PatchDayAction? SecondaryPatchDayAction = null,
    PatchDayAction? TertiaryPatchDayAction = null)
{
    /// <summary>The colour this chip renders in. See <see cref="GameStateTone"/> for why it is not
    /// simply the severity.</summary>
    public GameStateTone Tone => Id switch
    {
        "ban-risk" => GameStateTone.Danger,
        "launch-options" => GameStateTone.Caution,
        "patch-day" => GameStateTone.Caution,
        // Patch Day's other finding: mods that broke on the update. Amber like it, not the accent OLD LOADER uses.
        "broke-on-update" => GameStateTone.Caution,
        "last-good" => GameStateTone.Caution,
        // An offer, not a fault: the user may well have edited the file on purpose.
        "edited-game-file" => GameStateTone.Notice,
        // The game can't start, but nothing outside this machine is at stake: amber, red stays the account's.
        "missing-game-file" => GameStateTone.Caution,
        // The game will quietly switch the plugin off: amber, like the other "this won't load" chips.
        "missing-master" => GameStateTone.Caution,
        "framework-missing" => GameStateTone.Notice,
        _ => Severity == GameStateSeverity.Info ? GameStateTone.Quiet : GameStateTone.Accent,
    };
}

/// <summary>What holds true for a game, as the view-model already knows it.</summary>
public sealed record GameStateConditions
{
    public bool BanRisk { get; init; }
    public bool LaunchOptionsNeeded { get; init; }
    /// <summary>True in vanilla mode (<see cref="VanillaLaunch.CurrentMode"/>): the mods are set aside on purpose,
    /// so a chip that says mods will not load is describing the choice, not a fault.</summary>
    public bool SteppedAside { get; init; }
    /// <summary>Non-empty when a framework this game needs is missing or half-installed — the sentence
    /// A13 taught the launcher to say, e.g. "UE4SS — loader present, runtime missing".</summary>
    public string? MissingFrameworks { get; init; }
    public bool SetupDrift { get; init; }
    public bool SteamUpdated { get; init; }
    public string? SteamMessage { get; init; }
    /// <summary>Non-empty when a version-locked loader is older than the game's executable and the user
    /// has not marked it checked against this build (<see cref="StaleLoaders.Summary"/>).</summary>
    public string? StaleLoader { get; init; }
    /// <summary>Non-empty when live DLL mods logged a failure to start after the game's last update
    /// (<see cref="BrokenModLogs.Summary"/>).</summary>
    public string? BrokenOnUpdate { get; init; }
    /// <summary>Set after a modded launch where a loader did not run, when going back to the last setup where every
    /// loader ran would change something (<see cref="KnownGood.Offer"/>).</summary>
    public KnownGoodOffer? LastGood { get; init; }
    /// <summary>Set when a game file 626 replaced was since changed in place under the same Steam build, and the game's
    /// original is still kept (<see cref="EditedGameFile.Offer"/>).</summary>
    public EditedGameFileOffer? EditedGameFile { get; init; }

    /// <summary>A game file a held mod owns is missing from the game folder (an old turn-off left it empty), so the game
    /// can't start (<see cref="MissingGameFile.Offer"/>).</summary>
    public MissingGameFileOffer? MissingGameFile { get; init; }
    /// <summary>Plugins that name a master which isn't turned on, active ones and ones the game already switched off for
    /// it (<see cref="Scanner.FindMissingMastersAsync"/>).</summary>
    public IReadOnlyList<Plugins.MissingMaster>? MissingMasters { get; init; }
    public bool CoopLauncherMissing { get; init; }
    /// <summary>Non-empty when files in this game's mod folders carry a load-order prefix 626 wrote
    /// (<see cref="LoadOrderUndoPlan.Describe"/>), e.g. "3 plugins carry a load-order prefix from 626.".</summary>
    public string? LoadOrderPrefixed { get; init; }
    /// <summary>True when those prefixes break the game rather than order it: on a plugin game a prefixed
    /// plugin is a missing plugin (<see cref="LoadOrderSupport.IsPluginGame"/>).</summary>
    public bool LoadOrderPrefixBreaks { get; init; }
    /// <summary>True when Undo can take none of those prefixes off (<see cref="LoadOrderUndoPlan.Stuck"/>).
    /// The chip can then never be acted away, so it becomes dismissible instead of nagging forever.</summary>
    public bool LoadOrderPrefixStuck { get; init; }
    /// <summary>Non-empty when enabled mods may desync co-op.</summary>
    public string? MpWarning { get; init; }
    public bool VortexReDeployed { get; init; }
    public bool VortexManaged { get; init; }

    /// <summary>The game's display name, for chips that name it (PATCH DAY).</summary>
    public string? GameName { get; init; }

    /// <summary>The Patch Day verdict (<see cref="PatchDay.Evaluate"/>). Null or Quiet: no chip, and the
    /// UPDATED and OLD LOADER chips speak for themselves as before.</summary>
    public PatchDayVerdict? PatchDay { get; init; }

    /// <summary>Non-empty when a profile backup is being held for this game: the chip's whole sentence, from
    /// <c>PendingRestore.StripDetail</c> ("12 mod files and 79 save files from an earlier backup are waiting ..."). Set once the game is registered here, which is the
    /// first moment there is anywhere to put it.</summary>
    public string? HeldBackup { get; init; }
}

/// <summary>
/// One place for what is true about this game, in one order.
///
/// <para><b>Why this is in Core.</b> The app used to say these things in two registers and eight
/// places: four full-width banners stacked above the mod list in DECLARATION ORDER, and four inline
/// warnings squeezed into the command bar's right cluster. So the weights ran backwards against
/// consequence — the warning that can cost someone their account rendered as a
/// <c>Border Padding="8,2"</c> beside the theme picker, while "another tool has files in a folder"
/// took a full-width bar and pushed the mods down the screen.</para>
///
/// <para>The ranking is the part worth arguing about, so it lives here under test rather than being
/// re-decided by whatever order someone happened to add markup in.</para>
///
/// <para><b>The principle:</b> what breaks, and how far outside this machine the damage reaches.
/// Account first. Then "nothing loads". Then "some things do not load". Then "this may be stale".
/// Then "other people". Then "another tool owns this".</para>
/// </summary>
public static class GameStateStrip
{
    public static IReadOnlyList<GameStateChip> For(GameStateConditions? c)
    {
        var chips = new List<GameStateChip>();
        if (c is null) return chips;

        // Patch Day replaces UPDATED and OLD LOADER while it is in play, snoozed or not: they are the same
        // two facts under older names, and a snooze means "tell me when it's fixed", not "show it again
        // as something else".
        var patchDay = c.PatchDay is { State: not PatchDayState.Quiet } v ? v : null;

        // 1. The only one whose cost lands outside this machine.
        //
        // It said "This game uses anti-cheat" for every flagged game, which is a claim about a
        // MECHANISM that the manifest never tells us. Palworld is the counter-example: Pocketpair's
        // own mod guideline bans mods on official servers under threat of suspension, and the game
        // ships no anti-cheat at all. Telling a Palworld player their game "uses anti-cheat" invites
        // them to disbelieve the one warning in this app that can cost them an account.
        //
        // What we actually know is the RISK, not its enforcement. So the sentence says only that.
        if (c.BanRisk)
            chips.Add(new GameStateChip("ban-risk", GameStateSeverity.Danger, CoreText.Get("StateStrip_BanRiskLabel"),
                CoreText.Get("StateStrip_BanRiskDetail"),
                null, Dismissible: false));

        // 1b. A game updated and its version-locked loader didn't. Amber, never red: red is the account.
        // Snooze is NOT Dismissible: dismiss is session-only (it comes back next launch), snooze is
        // persisted in the record until something changes. So the chip stays non-dismissible and carries
        // snooze as a third action key the App routes to PatchDay.Snooze. A hidden verdict emits nothing.
        if (patchDay is { Hidden: false })
            chips.Add(PatchDayChip(patchDay, c.GameName));

        // 1c. The game itself can't start: a file it ships is missing, left empty by an old turn-off. Shown in vanilla mode
        // too (the game needs it either way) and not dismissible: putting the chip away would not put the file back.
        if (c.MissingGameFile is { } missing)
            chips.Add(new GameStateChip("missing-game-file", GameStateSeverity.Danger, CoreText.Get("StateStrip_MissingLabel"),
                missing.Detail, missing.ActionLabel, Dismissible: false));

        // 1d. An active plugin names a master that isn't on. The game doesn't crash: it switches the plugin
        // off at startup without a word (measured on Skyrim SE, 2026-12-08), so this is the only place it shows.
        if (c.MissingMasters is { Count: > 0 } missingMasters)
        {
            var first = missingMasters[0];
            var more = missingMasters.Count - 1;
            var detail = first.TurnedOffByGame
                ? CoreText.Format("StateStrip_MissingMasterTurnedOff", first.Plugin, first.Master)
                : CoreText.Format("StateStrip_MissingMasterWillTurnOff", first.Plugin, first.Master);
            if (more > 0) detail = CoreText.Sentences(detail, CoreText.Plural("StateStrip_MissingMasterMore", more));
            chips.Add(new GameStateChip("missing-master", GameStateSeverity.Warning, CoreText.Get("StateStrip_MissingMasterLabel"), detail,
                first.OffRow is null ? null : CoreText.Format("StateStrip_MissingMasterAction", first.Master), Dismissible: false));
        }

        // 2. Nothing loads at all until this is set.
        // Not while stepped aside: in vanilla mode no mod is meant to load, and Seamless Co-op reads as not
        // installed because it is in holding (Elden Ring, 2026-11-09 smoke).
        if (c.LaunchOptionsNeeded && !c.SteppedAside)
            chips.Add(new GameStateChip("launch-options", GameStateSeverity.Danger, CoreText.Get("StateStrip_LaunchOptionLabel"),
                CoreText.Get("StateStrip_LaunchOptionDetail"),
                CoreText.Get("StateStrip_LaunchOptionAction"), Dismissible: false));

        // 3. The mods that need it do not load. Until this wave, this state had no surface at all —
        // the summary was computed on every reload and bound in no XAML file.
        if (!string.IsNullOrWhiteSpace(c.MissingFrameworks))
            chips.Add(new GameStateChip("framework-missing", GameStateSeverity.Danger, CoreText.Get("StateStrip_FrameworkLabel"),
                CoreText.Format("StateStrip_FrameworkDetail", c.MissingFrameworks!.Trim()),
                CoreText.Get("StateStrip_FrameworkAction"), Dismissible: false));

        // 4. The launcher is looking somewhere the mods are not.
        if (c.SetupDrift)
            chips.Add(new GameStateChip("setup-drift", GameStateSeverity.Warning, CoreText.Get("StateStrip_SetupLabel"),
                CoreText.Get("StateStrip_SetupDetail"),
                CoreText.Get("StateStrip_SetupAction"), Dismissible: true));

        // 5. What worked yesterday may not today.
        if (c.SteamUpdated && patchDay is null)
            chips.Add(new GameStateChip("steam-updated", GameStateSeverity.Warning, CoreText.Get("StateStrip_UpdatedLabel"),
                string.IsNullOrWhiteSpace(c.SteamMessage)
                    ? CoreText.Get("StateStrip_UpdatedDetail")
                    : c.SteamMessage!.Trim(),
                // An ACTION, not a dismissal: it re-records the baseline. Keeping the distinction is
                // why the strip can state one dismiss rule and still keep this button.
                CoreText.Get("StateStrip_UpdatedAction"), Dismissible: false));

        // 5b. The same question asked of the loader: it hooks the game's own code, and it is older than
        // the binary it hooks. Below UPDATED because that one is a fact (Steam changed the build) and this
        // one is an inference from file dates.
        if (!string.IsNullOrWhiteSpace(c.StaleLoader) && patchDay is null)
            chips.Add(new GameStateChip("stale-loader", GameStateSeverity.Warning, CoreText.Get("StateStrip_OldLoaderLabel"),
                c.StaleLoader!.Trim(),
                // An ACTION like UPDATED's: it records the executable it was checked against, so the next
                // patch brings it back. A session dismissal would bring it back every launch instead.
                CoreText.Get("StateStrip_OldLoaderAction"), Dismissible: false));

        // 5b2. Mods whose own logs say they failed after the game's update: a fact read off disk, beside the inference
        // above. Amber like it. The action sets them aside through the reversible toggle; nothing happens unasked.
        if (!string.IsNullOrWhiteSpace(c.BrokenOnUpdate))
            chips.Add(new GameStateChip("broke-on-update", GameStateSeverity.Warning, CoreText.Get("StateStrip_BrokeOnUpdateLabel"),
                c.BrokenOnUpdate!.Trim(), CoreText.Get("StateStrip_BrokeOnUpdateAction"), Dismissible: true));

        // 5b3. What broke, second slice: a loader did not run on the last launch, and the last setup where every one ran
        // is a few toggles away. Amber like the other "may not load" findings. Not while stepped aside: the mods are set
        // aside on purpose then. The action is the loadout path's reversible toggles, on the user's click only.
        if (c.LastGood is { } lastGood && !c.SteppedAside)
            chips.Add(new GameStateChip("last-good", GameStateSeverity.Warning, CoreText.Get("StateStrip_LastGoodLabel"),
                lastGood.Detail, lastGood.ActionLabel, Dismissible: true));

        // 5b4. A game file 626 replaced, edited in place since (regulation.bin by a param editor). An offer rather than a
        // fault, so Info: the way back to the game's original, which the row's refusal otherwise leaves no road to. Not
        // while stepped aside, when the strip is about getting the mods back.
        if (c.EditedGameFile is { } edited && !c.SteppedAside)
            chips.Add(new GameStateChip("edited-game-file", GameStateSeverity.Info, CoreText.Get("StateStrip_EditedLabel"),
                edited.Detail, edited.ActionLabel, Dismissible: true));

        // 5c. 626's own load-order renames, on a game where a renamed file is a missing one (a Bethesda
        // plugin). Mods that will not load, so it sits with the other "may not work" warnings, and it is
        // not dismissible while Undo can fix it: putting the chip away would not put the plugins back.
        // Once only blocked files remain, Undo cannot clear it either, so then it may be put away.
        if (!string.IsNullOrWhiteSpace(c.LoadOrderPrefixed) && c.LoadOrderPrefixBreaks)
            chips.Add(LoadOrderPrefixChip(c.LoadOrderPrefixed!, GameStateSeverity.Warning, dismissible: c.LoadOrderPrefixStuck));

        // 6. Co-op specifically is broken.
        if (c.CoopLauncherMissing)
            chips.Add(new GameStateChip("coop-launcher", GameStateSeverity.Warning, CoreText.Get("StateStrip_CoopLabel"),
                CoreText.Get("StateStrip_CoopDetail"),
                CoreText.Get("StateStrip_CoopAction"), Dismissible: false));

        // 7. Affects other people rather than this install.
        if (!string.IsNullOrWhiteSpace(c.MpWarning))
            chips.Add(new GameStateChip("mp-desync", GameStateSeverity.Warning, CoreText.Get("StateStrip_MpRiskLabel"),
                c.MpWarning!.Trim(), null, Dismissible: false));

        // 7b. The same renames where they are the load order working as asked (Unreal paks). True and
        // worth knowing, because it is the only way to see how to take them off again; costs nothing.
        if (!string.IsNullOrWhiteSpace(c.LoadOrderPrefixed) && !c.LoadOrderPrefixBreaks)
            chips.Add(LoadOrderPrefixChip(c.LoadOrderPrefixed!, GameStateSeverity.Info, dismissible: true));

        // 8. The good news case, and the only chip here that is not about something being wrong:
        // somebody rebuilt a machine, reinstalled a game, and their mods are already on the disk
        // waiting. It sits below everything that is actually broken - reinstalling a game is exactly
        // when a framework goes missing, so these turn up together more often than either alone.
        if (!string.IsNullOrWhiteSpace(c.HeldBackup))
            chips.Add(new GameStateChip("backup-waiting", GameStateSeverity.Info, CoreText.Get("StateStrip_BackupLabel"),
                c.HeldBackup!.Trim(),
                CoreText.Get("StateStrip_BackupAction"), Dismissible: true));

        // 9. A takeover was undone behind the user's back — worse than never having taken over.
        if (c.VortexReDeployed)
            chips.Add(new GameStateChip("vortex-redeployed", GameStateSeverity.Warning, CoreText.Get("StateStrip_VortexLabel"),
                CoreText.Get("StateStrip_VortexRedeployedDetail"),
                CoreText.Get("StateStrip_VortexRedeployedAction"), Dismissible: false));

        // 10. True, worth knowing, costs nothing.
        else if (c.VortexManaged)
            chips.Add(new GameStateChip("vortex-managed", GameStateSeverity.Info, CoreText.Get("StateStrip_VortexLabel"),
                CoreText.Get("StateStrip_VortexManagedDetail"),
                CoreText.Get("StateStrip_VortexManagedAction"), Dismissible: true));

        return chips;
    }

    /// <summary>The PATCH DAY chip for a verdict. Public so the App's Play dialog shows the chip's own
    /// sentence and button labels instead of a second copy that could drift. <paramref name="zone"/> is the
    /// zone the "updated on" date is read in (default: this machine's); the stamp is UTC, and an evening patch
    /// in the Americas is already tomorrow in UTC.</summary>
    public static GameStateChip PatchDayChip(PatchDayVerdict v, string? gameName, TimeZoneInfo? zone = null)
    {
        var game = string.IsNullOrWhiteSpace(gameName) ? CoreText.Get("PatchDay_ThisGame") : gameName.Trim();
        string detail;
        (string Label, PatchDayAction Key) primary;
        (string Label, PatchDayAction Key)? secondary = null, tertiary = null;

        var bringBackLabel = CoreText.Get("PatchDay_BringBack");
        var vanillaLabel = CoreText.Get("PatchDay_PlayVanilla");

        switch (v.State)
        {
            case PatchDayState.PlayingVanilla:
                detail = CoreText.Get("PatchDay_VanillaDetail");
                primary = (bringBackLabel, PatchDayAction.BringBack);
                break;
            case PatchDayState.UpdateAvailable:
                detail = CoreText.Format("PatchDay_UpdateAvailableDetail", v.Loader?.Name ?? CoreText.Get("PatchDay_YourLoader"));
                primary = (CoreText.Get("PatchDay_GetUpdate"), PatchDayAction.GetUpdate);
                secondary = (bringBackLabel, PatchDayAction.BringBack);
                break;
            case PatchDayState.LoaderUpdated:
                detail = CoreText.Get("PatchDay_LoaderUpdatedDetail");
                primary = (bringBackLabel, PatchDayAction.BringBack);
                break;
            default: // Patched
                if (v.Choice == PatchDayChoice.Modded)
                {
                    detail = CoreText.Format("PatchDay_ModdedDetail", game);
                    primary = (vanillaLabel, PatchDayAction.PlayVanilla);
                    break;
                }
                var when = (v.GameExeUtc ?? v.Record?.DetectedUtc) is { } stamp
                    ? DisplayDates.MonthDay(
                        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(stamp, DateTimeKind.Utc), zone ?? TimeZoneInfo.Local),
                        System.Globalization.CultureInfo.CurrentCulture)
                    : null;
                detail = CoreText.Sentences(when is null ? CoreText.Format("PatchDay_Updated", game) : CoreText.Format("PatchDay_UpdatedOn", game, when),
                    CoreText.Get("PatchDay_LoaderBeforeUpdate"));
                // 626 can't intercept a launch from Steam; say so once, before a choice is made.
                if (v.Choice == PatchDayChoice.None)
                    detail = CoreText.Sentences(detail, CoreText.Get("PatchDay_SteamLaunchNote"));
                primary = (vanillaLabel, PatchDayAction.PlayVanilla);
                secondary = (CoreText.Get("PatchDay_PlayModded"), PatchDayAction.PlayModded);
                tertiary = (CoreText.Get("PatchDay_Snooze"), PatchDayAction.Snooze);
                break;
        }

        if (!string.IsNullOrWhiteSpace(v.Record?.RestorePointError))
        {
            // The key beside the stored English reads in the UI language; an older record shows its English as stored.
            var error = v.Record!.RestorePointErrorText?.ShowOr(v.Record.RestorePointError!) ?? v.Record.RestorePointError!;
            detail = CoreText.Sentences(detail, CoreText.Format("PatchDay_RestorePointFailed", error.Trim()));
        }

        return new GameStateChip("patch-day", GameStateSeverity.Warning, CoreText.Get("PatchDay_Label"), detail,
            primary.Label, Dismissible: false,
            secondary?.Label, tertiary?.Label, primary.Key, secondary?.Key, tertiary?.Key);
    }

    // One id in both places: a harness keys on the fact (626 renamed files here), not on how bad it is.
    // Undo is reversible and restores the original names, so it is an ordinary action, never a danger one.
    private static GameStateChip LoadOrderPrefixChip(string sentence, GameStateSeverity severity, bool dismissible)
        => new("load-order-prefix", severity, CoreText.Get("StateStrip_LoadOrderLabel"), sentence.Trim(),
            CoreText.Get("StateStrip_LoadOrderAction"), dismissible);

    /// <summary>The chip that reads as a full sentence without anyone tapping anything: the first
    /// one, which by the ordering above is the most consequential thing true about this game.
    ///
    /// <para>This deliberately does NOT gate on <see cref="GameStateSeverity.Danger"/>. It did at
    /// first, and the rig showed what that costs: Windrose's only news is "Steam updated this game",
    /// which used to be a full-width banner carrying its sentence AND a one-click <i>Mark as
    /// rechecked</i>. Behind a severity gate it collapsed to a four-letter chip reading UPDATED, with
    /// the sentence and the button both a tap away. Fewer surfaces has to mean less clutter, never
    /// less information — a state that was legible before must stay legible after.</para>
    ///
    /// <para>So severity decides ORDER (and <see cref="GameStateChip.Tone"/> decides colour). Neither
    /// decides whether the user is told.</para></summary>
    public static GameStateChip? LeadFor(IReadOnlyList<GameStateChip>? chips)
        => chips is null || chips.Count == 0 ? null : chips[0];

    /// <summary>
    /// Which chip should be showing its sentence, given what the user last had open.
    ///
    /// <para>Keeping the open chip across a rebuild is right: a toggle or a rescan should not yank the
    /// sentence someone is reading. But it must NOT outrank a condition that has just appeared and is
    /// worse than the one they were reading.</para>
    ///
    /// <para><b>Found on the rig, not in a test.</b> Uninstalling UE4SS from Windrose made
    /// <c>framework-missing</c> (Danger) appear while <c>steam-updated</c> (Warning) was open — and the
    /// Warning kept the sentence, so the app quietly acquired a Danger-level condition and went on
    /// showing the milder one. That is this whole strip's thesis inverted, and it is the SECOND time
    /// this mechanism produced it: the first was carrying an expansion across a game switch, which is
    /// why the sameGame check exists at the call site. A convenience that preserves state has to be
    /// told what outranks it.</para>
    ///
    /// <para>So: keep the previous chip only while it is still at least as severe as the lead.</para>
    /// </summary>
    public static GameStateChip? ExpandedFor(IReadOnlyList<GameStateChip>? chips, string? previouslyExpandedId)
    {
        if (chips is null || chips.Count == 0) return null;

        var lead = chips[0];
        if (previouslyExpandedId is null) return lead;

        var kept = chips.FirstOrDefault(c => c.Id == previouslyExpandedId);
        if (kept is null) return lead;

        // Danger < Warning < Info by enum order, so "at least as severe" is <=.
        return kept.Severity <= lead.Severity ? kept : lead;
    }
}
