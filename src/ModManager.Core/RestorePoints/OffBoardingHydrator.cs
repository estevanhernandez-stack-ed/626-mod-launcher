using ModManager.Core.Text;

namespace ModManager.Core.RestorePoints;

/// <summary>Builds the off-boarding report from a captured GameArchive — SELF-CONTAINED (no live
/// registry / LaunchScan): the launch instructions come from the sealed LaunchTargets/RequiredLauncher/
/// EndState, so the sheet is correct even after the clear deleted games.json and moved launchers out.</summary>
public static class OffBoardingHydrator
{
    public static OffBoardingReport Hydrate(GameArchive ga, string restorePointPath)
        => new(
            GameName: ga.GameName,
            RestorePointPath: restorePointPath,
            LaunchLines: LaunchLinesFrom(ga),
            Frameworks: ga.Frameworks.Select(f => CoreText.Format("OffBoarding_Framework", f.DisplayName, f.Author)).ToList(),
            Mods: ga.Mods.Select(m =>
            {
                var how = HowTurnedOff(ga, m);
                return new OffBoardingModLine(
                    m.Name, m.SourceUrl, m.SourceConfidence, FormatDate(m.InstalledUtc), StateOf(ga, m), how.English, how.Text);
            }).ToList(),
            OwnedMods: ga.OwnedMods.Select(o => new OffBoardingOwnedMod(o.Name, o.ManagedBy)).ToList(),
            SaveLocation: ga.SaveLocation,
            SaveBackupCount: ga.SaveBackupCount,
            TurnedOffCount: TurnedOffCount(ga),
            HeldInDataDir: ga.TurnedOffByClear is null ? null : ga.DataDir,
            TurnOffSkips: ga.TurnOffSkipped,
            InDataFolder: TurnedOff(ga).Count(m => !IsProxy(m) && !IsConfig(m)),
            Proxies: TurnedOff(ga).Count(IsProxy),
            InConfig: TurnedOff(ga).Count(IsConfig),
            CopiedToRestorePoint: TurnedOff(ga).Count(m => !IsProxy(m) && !IsConfig(m)
                && (ga.HeldCopies ?? Array.Empty<HeldCopy>()).Any(h => string.Equals(h.Name, m.Name, StringComparison.OrdinalIgnoreCase))),
            KeptTurnedOff: IsVanilla(ga) && ga.TurnedOffByClear is not null,
            RemainderMoved: ga.VanillaRemainder?.Count ?? 0,
            StillInPlace: ga.LeftInPlace);

    // Where a mod stands after a vanilla reset (round 8): turned off by 626, left active, or already off before.
    // Null outside a vanilla sheet with a turn-off record, which keeps one plain list.
    //
    // "Still active" is decided by EVIDENCE only (review r8, I-1): a refused turn-off, or a row the clear named
    // as left in place. Every other mod that was on went off with the clear, by whatever route: the toggle,
    // its loader's manifest (BepInEx / UE4SS mods are flipped off, never toggled), the vanilla moves or a
    // framework uninstall. Restore brings each of those back by its own record, so "turned off" is true.
    private static string? StateOf(GameArchive ga, ArchivedMod m)
    {
        if (!IsVanilla(ga) || ga.TurnedOffByClear is null) return null;
        if (!m.Enabled) return OffBoardingModState.AlreadyOff;
        if (LeftAloneWhy(ga, m.Name).English is not null) return OffBoardingModState.LeftAlone;
        return LeftOn(ga, m.Name) ? OffBoardingModState.StillActive : OffBoardingModState.TurnedOff;
    }

    // Why vanilla never touched this row because of WHERE it is: another tool's folder (the capture's owned
    // list, so archives from before the per-row notes are honest too), a system folder, a location with no
    // folder. English null when that isn't the case. Text is the stored sentence when the note carries one.
    private static (string? English, StoredText? Text) LeftAloneWhy(GameArchive ga, string name)
    {
        if (ga.OwnedMods.FirstOrDefault(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)) is { } owned)
        {
            // The sentence the clear's own writers store for a tool-owned row (Remainder_LeftAlone_ManagedBy): composed
            // here from the owned list, so an archive from before the per-row notes reads the same.
            var managed = StoredText.Of("Remainder_LeftAlone_ManagedBy", owned.ManagedBy);
            return (managed.English(), managed);
        }
        foreach (var n in (ga.LeftInPlace ?? Array.Empty<InPlaceNote>())
                     .Where(n => string.Equals(n.Path, name, StringComparison.OrdinalIgnoreCase)))
        {
            var text = InPlaceKinds.LeftAloneWhy(n, out var why);
            if (why is not null) return (why, text);
        }
        return (null, null);
    }

    private static bool LeftOn(GameArchive ga, string name)
        => (ga.TurnOffSkipped ?? Array.Empty<ClearSkip>()).Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
           || (ga.LeftInPlace ?? Array.Empty<InPlaceNote>()).Any(n => string.Equals(n.Path, name, StringComparison.OrdinalIgnoreCase)
               && InPlaceKinds.LeavesItOn(n));

    // Why a turned-off mod went off, when it wasn't the toggle: said on its line, so the list explains itself.
    private static (string? English, StoredText? Text) HowTurnedOff(GameArchive ga, ArchivedMod m)
    {
        if (StateOf(ga, m) == OffBoardingModState.LeftAlone) return LeftAloneWhy(ga, m.Name);
        if (StateOf(ga, m) != OffBoardingModState.TurnedOff) return (null, null);
        if (TurnedOff(ga).Any(c => string.Equals(c.Name, m.Name, StringComparison.OrdinalIgnoreCase))) return (null, null);
        if (ga.LoaderMods.Any(l => string.Equals(l.Name, m.Name, StringComparison.OrdinalIgnoreCase)))
            return Said("OffBoarding_LoaderTurnedOff");
        return Said("OffBoarding_TakenOutWithGameFiles");
    }

    // A note the hydrator writes itself: its English (for the record and the fallback) and the key to show it by.
    private static (string? English, StoredText? Text) Said(string key)
    {
        var text = StoredText.Of(key);
        return (text.English(), text);
    }

    private static bool IsVanilla(GameArchive ga) => string.Equals(ga.EndState, "vanilla", StringComparison.OrdinalIgnoreCase); // not-prose: EndState value matched on disk

    /// <summary>True only when the clear can honestly say the game is vanilla: the mod folders were swept
    /// (a remainder record exists), nothing was left in place, no turn-off refused, and no other tool's mods
    /// remain. An archive from before the sweep never qualifies: its mod folders were never cleared.</summary>
    public static bool FullyVanilla(GameArchive ga)
        => IsVanilla(ga) && ga.VanillaRemainder is not null
           && (ga.LeftInPlace?.Count ?? 0) == 0
           && (ga.TurnOffSkipped?.Count ?? 0) == 0
           && ga.OwnedMods.Count == 0;

    private static bool IsProxy(ClearedMod m) => m.Location == ProxyLoaderRows.LocationTag;
    private static bool IsConfig(ClearedMod m) => m.Location == "mod engine 2"; // not-prose: matched against manifests on disk

    // The sealed set minus the turn-offs that refused (those are still active).
    private static IReadOnlyList<ClearedMod> TurnedOff(GameArchive ga)
    {
        if (ga.TurnedOffByClear is null) return Array.Empty<ClearedMod>();
        var refused = new HashSet<string>((ga.TurnOffSkipped ?? Array.Empty<ClearSkip>()).Select(s => s.Name),
            StringComparer.OrdinalIgnoreCase);
        return ga.TurnedOffByClear.Where(m => !refused.Contains(m.Name)).ToList();
    }

    // What actually went off: the sealed set minus the turn-offs that refused (those are still active).
    private static int TurnedOffCount(GameArchive ga)
    {
        if (ga.TurnedOffByClear is null) return 0;
        var refused = new HashSet<string>((ga.TurnOffSkipped ?? Array.Empty<ClearSkip>()).Select(s => s.Name),
            StringComparer.OrdinalIgnoreCase);
        return ga.TurnedOffByClear.Count(m => !refused.Contains(m.Name));
    }

    // Launch guidance reflects the POST-CLEAR state. Vanilla: mod launchers were moved out -> launch
    // normally. modsActive: launchers are still installed -> point at the (default) launch target.
    private static IReadOnlyList<string> LaunchLinesFrom(GameArchive ga)
    {
        var lines = new List<string>();
        if (IsVanilla(ga))
        {
            if (FullyVanilla(ga))
                lines.Add(CoreText.Get("OffBoarding_LaunchVanilla"));
            else if (ga.VanillaRemainder is not null)
                lines.Add(WhatHappened(ga));
            else
                lines.Add(CoreText.Get("OffBoarding_LaunchVanillaPartial"));
            return lines;
        }
        // modsActive — mods + their launchers are still installed.
        var def = ga.LaunchTargets.FirstOrDefault(t => t.IsDefault) ?? ga.LaunchTargets.FirstOrDefault();
        if (def is not null && string.Equals(def.Kind, "exe", StringComparison.OrdinalIgnoreCase)) // not-prose: launch-target kind matched on disk
            lines.Add(CoreText.Format("OffBoarding_LaunchModsActiveWith", def.Label, def.Target));
        else
            lines.Add(CoreText.Get("OffBoarding_LaunchModsActive"));
        if (!string.IsNullOrEmpty(ga.RequiredLauncher))
            lines.Add(CoreText.Format("OffBoarding_LaunchNeedsLauncher", ga.RequiredLauncher));
        return lines;
    }

    // The head's families by how many files were swept: none, one, several. Full keys, so the key test sees them.
    private static readonly string[] StillActiveKeys =
        ["OffBoarding_WhatHappened_StillActive", "OffBoarding_WhatHappened_StillActive_MovedOne", "OffBoarding_WhatHappened_StillActive_MovedMany"];
    private static readonly string[] AllOffKeys =
        ["OffBoarding_WhatHappened_AllOff", "OffBoarding_WhatHappened_AllOff_MovedOne", "OffBoarding_WhatHappened_AllOff_MovedMany"];
    private static readonly string[] SureOffKeys =
        ["OffBoarding_WhatHappened_SureOff", "OffBoarding_WhatHappened_SureOff_MovedOne", "OffBoarding_WhatHappened_SureOff_MovedMany"];
    private static readonly string[] SomeOffKeys =
        ["OffBoarding_WhatHappened_SomeOff", "OffBoarding_WhatHappened_SomeOff_MovedOne", "OffBoarding_WhatHappened_SomeOff_MovedMany"];

    /// <summary>
    /// The vanilla launch line when the game isn't fully vanilla, in counts: how many mods went off, how many
    /// are still active, how many leftover files went into the restore point. Never "turned off its mods"
    /// when it turned off none, or only some (round 5).
    /// </summary>
    public static string WhatHappened(GameArchive ga)
    {
        var off = TurnedOff(ga).Count;
        var notes = ga.LeftInPlace ?? Array.Empty<InPlaceNote>();
        // Mods still active: named mods 626 left on (it replaced a game file), and turn-offs that refused.
        // Everything else left on is an ITEM 626 can't tell from the game's own files (a row in Data, a base
        // pak): never called a mod, and each name counted once (review r5, m-c).
        var activeMods = notes.Where(n => InPlaceKinds.KindOf(n) == InPlaceKind.ReplacedGameFile).Select(n => n.Path)
            .Concat((ga.TurnOffSkipped ?? Array.Empty<ClearSkip>()).Select(s => s.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var items = notes.Where(n => InPlaceKinds.KindOf(n) is InPlaceKind.CantTellRow or InPlaceKind.BasePakRow
                                         or InPlaceKind.BaseFileRow or InPlaceKind.UnprovenGameFile)
            .Select(n => n.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var moved = ga.VanillaRemainder?.Count ?? 0;
        // One whole-sentence key per branch, the head repeated. The first sentence is the head, plus the swept files
        // when there are any; the count the head turns on goes through Plural. The swept count's one-versus-many is
        // the key's suffix, chosen here (L6: a language that needs more than two forms for "moved N files" needs the
        // _Moved* families widened, the head's count is already a plural family).
        var swept = moved == 0 ? 0 : moved == 1 ? 1 : 2;
        var first = (off, activeMods) switch
        {
            (0, 0) => moved == 0 ? CoreText.Get("OffBoarding_WhatHappened_NoneOff")
                : CoreText.Plural("OffBoarding_WhatHappened_NoneOff_Moved", moved),
            (0, _) => Counted(StillActiveKeys, activeMods),
            (_, 0) => items == 0 ? Counted(AllOffKeys, off) : Counted(SureOffKeys, off),
            // "N of M mods": the total is never below 2 here, so only the still-active count turns the sentence.
            _ => Counted(SomeOffKeys, activeMods, off, off + activeMods),
        };
        string Counted(string[] keys, long n, params object[] more) => CoreText.Plural(keys[swept], n, [.. more, moved]);

        var sentences = new List<string> { first };
        if (items > 0) sentences.Add(CoreText.Plural("OffBoarding_WhatHappened_Unknown", items));
        sentences.Add(CoreText.Get("OffBoarding_WhatHappened_Tail"));
        return CoreText.Sentences([.. sentences]);
    }

    private static string? FormatDate(string? iso)
        => string.IsNullOrEmpty(iso) ? null
           : (DateTimeOffset.TryParse(iso, null, System.Globalization.DateTimeStyles.RoundtripKind, out var d)
               ? d.ToString("yyyy-MM-dd") : null);
}

/// <summary>What a stored <see cref="InPlaceNote"/> says about its row, at the grain the sheet needs.</summary>
internal enum InPlaceKind
{
    /// <summary>Anything else: a link, an unreadable file, a folder 626 can't tell, a tool's folder.</summary>
    Other,
    /// <summary>A mod left on because installing it put aside a file that was already there.</summary>
    ReplacedGameFile,
    BasePakRow,
    BaseFileRow,
    UnprovenGameFile,
    /// <summary>An item in a folder 626 can't read: not necessarily a mod.</summary>
    CantTellRow,
    /// <summary>Never touched because of where it is.</summary>
    LeftAlone,
}

/// <summary>How a stored <see cref="InPlaceNote"/> is classified. A note with <see cref="InPlaceNote.Text"/> whose
/// key this build knows is decided by that key, against the table below; an older note, which has only its English,
/// and a note whose key this build has never heard of (a newer build wrote it), by the frozen English matchers on
/// <see cref="RestorePointEngine"/>. Every question goes through <see cref="KindOf"/>, so the key path and the
/// English path can't disagree.</summary>
internal static class InPlaceKinds
{
    // The keys the writers store, and what each says. Keys not here but in the table (a link, a folder 626 can't
    // tell) are Other. The left-alone keys are the WHY that follows the prefix.
    private static readonly Dictionary<string, InPlaceKind> KeyKinds = new(StringComparer.Ordinal)
    {
        ["Remainder_ReplacedGameFile"] = InPlaceKind.ReplacedGameFile,
        ["Remainder_BasePakRow"] = InPlaceKind.BasePakRow,
        ["Remainder_BaseFileRow"] = InPlaceKind.BaseFileRow,
        ["Remainder_UnprovenGameFile"] = InPlaceKind.UnprovenGameFile,
        ["Remainder_CantTellRow"] = InPlaceKind.CantTellRow,
        ["Remainder_CantTellRowLink"] = InPlaceKind.CantTellRow,
        ["Remainder_LeftAlone_DriveNoFolder"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_ManagedBy"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_SystemFolder_ContainsGame"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_SystemFolder_WholeDrive"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_SystemFolder_UserProfile"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_SystemFolder_AppData"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_SystemFolder_Documents"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_SystemFolder_Desktop"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_SystemFolder_Windows"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_SystemFolder_WindowsSystem"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_SystemFolder_ProgramFiles"] = InPlaceKind.LeftAlone,
        ["Remainder_LeftAlone_SystemFolder_ProgramData"] = InPlaceKind.LeftAlone,
    };

    public static InPlaceKind KindOf(InPlaceNote n)
    {
        if (n.Text is { } t && t.Key is not null) // a keyless text ("text": {}) reads by its English
        {
            if (KeyKinds.TryGetValue(t.Key, out var kind)) return kind;
            if (CoreText.Has(t.Key) || CoreText.Has(t.Key + "_other")) return InPlaceKind.Other;
            // A key this build has never heard of: the English on the note says what it is, as for an old note.
        }
        return KindByEnglish(n.Reason);
    }

    private static InPlaceKind KindByEnglish(string reason)
        => reason == RestorePointEngine.ReplacedGameFileNote ? InPlaceKind.ReplacedGameFile
         : reason == RestorePointEngine.BasePakRowNote ? InPlaceKind.BasePakRow
         : reason == RestorePointEngine.BaseFileRowNote ? InPlaceKind.BaseFileRow
         : reason.EndsWith(RestorePointEngine.UnprovenGameFileSuffix, StringComparison.Ordinal) ? InPlaceKind.UnprovenGameFile
         : reason.StartsWith(RestorePointEngine.CantTellRowPrefix, StringComparison.Ordinal) ? InPlaceKind.CantTellRow
         : reason.StartsWith(RestorePointEngine.LeftAlonePrefix, StringComparison.Ordinal) ? InPlaceKind.LeftAlone
         : InPlaceKind.Other;

    /// <summary>True when the note says 626 left this row on.</summary>
    public static bool LeavesItOn(InPlaceNote n) => KindOf(n) is not (InPlaceKind.Other or InPlaceKind.LeftAlone);

    /// <summary>The note's "left alone because of where it is" sentence: the stored text (when the note has a key
    /// that says so) and the English that goes with it. Both null when it is not that kind of note. An older note
    /// has English only, so the text is null and the English is set.</summary>
    public static StoredText? LeftAloneWhy(InPlaceNote n, out string? englishWhy)
    {
        if (KindOf(n) != InPlaceKind.LeftAlone) { englishWhy = null; return null; }
        englishWhy = n.Reason.StartsWith(RestorePointEngine.LeftAlonePrefix, StringComparison.Ordinal)
            ? n.Reason[RestorePointEngine.LeftAlonePrefix.Length..] : n.Reason;
        return n.Text is { } t && KeyKinds.ContainsKey(t.Key) ? t : null;
    }
}
