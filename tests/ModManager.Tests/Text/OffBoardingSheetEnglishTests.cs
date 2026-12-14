using ModManager.Core;
using ModManager.Core.RestorePoints;

namespace ModManager.Tests.Text;

/// <summary>
/// The off-boarding sheet and the hydrator's summary line, pinned in today's English before L2 PR 3a moves their
/// text into CoreStrings.resx. Behavior-preserving: this file and its golden stay unedited through the conversion,
/// and a red here is a conversion bug. Fixtures are in-memory archives with fixed paths and fixed UTC dates.
/// Regenerate the golden only on a deliberate copy change, with MMB_UPDATE_GOLDEN=1 for that one command.
/// </summary>
public class OffBoardingSheetEnglishTests
{
    private const string Root = @"D:\Games\Fixture";
    private const string Data = @"D:\626\data\fixture";
    private const string Rp = @"D:\626\restore-points\20261213-120000";

    private static string GoldenPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "tests", "ModManager.Tests", "Text", "offboarding-sheet-english.golden.txt");
    }

    private static GameArchive Archive(string endState = "vanilla", string name = "Fixture Game",
        IReadOnlyList<LaunchTarget>? targets = null, string? launcher = null,
        IReadOnlyList<FrameworkArchive>? frameworks = null, IReadOnlyList<LoaderModState>? loaderMods = null,
        IReadOnlyList<OwnedModNote>? owned = null, IReadOnlyList<ArchivedMod>? mods = null,
        string? saves = null, int backups = 0, IReadOnlyList<ClearedMod>? cleared = null,
        IReadOnlyList<ClearSkip>? skips = null, string? dataDir = null, IReadOnlyList<HeldCopy>? held = null,
        IReadOnlyList<MovedFile>? remainder = null, IReadOnlyList<InPlaceNote>? inPlace = null)
        => new("fixture", name, Root, endState, targets ?? Array.Empty<LaunchTarget>(), launcher,
            frameworks ?? Array.Empty<FrameworkArchive>(), loaderMods ?? Array.Empty<LoaderModState>(),
            owned ?? Array.Empty<OwnedModNote>(), Array.Empty<MovedFile>(), mods ?? Array.Empty<ArchivedMod>(), null,
            SaveLocation: saves, SaveBackupCount: backups, TurnedOffByClear: cleared, TurnOffSkipped: skips,
            DataDir: dataDir, HeldCopies: held, VanillaRemainder: remainder, LeftInPlace: inPlace);

    private static MovedFile F(string rel) => new(rel, 10, "00");
    private static HeldCopy Held(string mod) => new(mod, [F($"{mod}/{mod}.pak")]);
    private static ArchivedMod M(string name, string? url = "https://www.nexusmods.com/game/mods/1", string? conf = "fingerprint",
        string? date = "2026-03-04T12:00:00Z", bool on = true) => new(name, on, url, conf, date);

    // (a) modsActive: the launcher is still installed, saves and backups named, three source shapes.
    private static GameArchive ModsActive() => Archive("modsActive", name: "Elden Ring",
        targets: [new LaunchTarget("Play (Seamless Co-op)", "exe", @"Game\sc\launch.exe") { IsDefault = true }],
        launcher: "seamlesscoop",
        frameworks: [new FrameworkArchive("elm", "Elden Mod Loader", "TechieW", Root, ["dinput8.dll"], null),
                     new FrameworkArchive("sc", "Seamless Co-op", "LukeYui", Root, ["ersc.dll"], null)],
        mods: [M("Fingerprinted Mod"), M("Guessed Mod", "https://www.nexusmods.com/game/mods/2", "nameSearch", "2026-04-05T09:30:00Z"),
               M("Sideloaded Mod", null, null, null), M("Undated Mod", date: null)],
        saves: @"C:\Users\fixture\AppData\Roaming\EldenRing\1234", backups: 2);

    // (b) fully vanilla: a clean sweep, one mod turned off with its held copy.
    private static GameArchive FullyVanilla() => Archive(name: "Elden Ring",
        mods: [M("Solo Mod")], saves: @"C:\Users\fixture\AppData\Roaming\EldenRing\1234", backups: 1,
        cleared: [new ClearedMod("Solo Mod", "mods")], dataDir: Data, held: [Held("Solo Mod")],
        remainder: Array.Empty<MovedFile>(), inPlace: Array.Empty<InPlaceNote>(), skips: Array.Empty<ClearSkip>());

    // (c) vanilla, not clean: every lane, a refusal, a sweep, every frozen kind of still-in-place note, held copies.
    private static GameArchive VanillaPartial()
    {
        var sys = $"{RestorePointEngine.LeftAlonePrefix}it sits in C:\\Windows, which is not a mod folder (the Windows folder), so 626 didn't touch it";
        return Archive(name: "Fixture Game",
            frameworks: [new FrameworkArchive("ue4ss", "UE4SS", "Okaetsu", Root, ["UE4SS.dll"], null)],
            loaderMods: [new LoaderModState("Loader Mod", "ue4ss", true, "ue4ss")],
            owned: [new OwnedModNote("Tool Owned Mod", "Vortex")],
            mods:
            [
                M("Alpha Mod"), M("Beta Mod", "https://www.nexusmods.com/game/mods/3", "nameSearch", "2026-02-01T00:00:00Z"),
                M("Gamma Mod", null, null, null), M("Proxy Loader"), M("Config Mod"), M("Loader Mod"), M("Swept Mod"),
                M("Off Mod", on: false), M("Replaced Mod"), M("Base Pak Mod"), M("Base File Mod"), M("Unproven Mod"),
                M("Cant Tell Mod"), M("System Folder Mod"), M("Tool Owned Mod"), M("Other Tool Mod"), M("Drive Only Mod"),
            ],
            saves: @"C:\Users\fixture\AppData\Roaming\Fixture", backups: 0,
            cleared:
            [
                new ClearedMod("Alpha Mod", "mods"), new ClearedMod("Beta Mod", "mods"), new ClearedMod("Gamma Mod", "mods"),
                new ClearedMod("Proxy Loader", ProxyLoaderRows.LocationTag), new ClearedMod("Config Mod", "mod engine 2"),
            ],
            skips: [new ClearSkip("Gamma Mod", "The file is in use by another program.")],
            dataDir: Data, held: [Held("Alpha Mod")],
            remainder: [F("mods/loose.lua"), F("mods/sidecar.json"), F("scripts/extra.txt")],
            inPlace:
            [
                new("Replaced Mod", RestorePointEngine.ReplacedGameFileNote),
                new("Base Pak Mod", RestorePointEngine.BasePakRowNote),
                new("Base File Mod", RestorePointEngine.BaseFileRowNote),
                new("Unproven Mod", RestorePointEngine.UnprovenGameFileNote("regulation.bin")),
                new("Cant Tell Mod", RestorePointEngine.CantTellRowPrefix + @"D:\Games\Fixture\Data, which 626 can't read as a mod folder"),
                new("System Folder Mod", sys),
                new("Other Tool Mod", RestorePointEngine.LeftAlonePrefix + "managed by Mod Organizer 2 — 626 didn't touch it"),
                new("Drive Only Mod", RestorePointEngine.LeftAlonePrefix + "its location names a drive but no folder, so 626 didn't touch it"),
                new(@"C:\Windows", "not a mod folder: the Windows folder, so 626 left it alone"),
                new("Data", string.Format(RestorePointEngine.CantTellNote, "Data", 191)),
            ]);
    }

    // (d) an older archive: vanilla, but written before the turn-off record and the sweep existed.
    private static GameArchive OlderNoTurnOffRecord() => Archive(name: "Old Game",
        frameworks: [new FrameworkArchive("elm", "Elden Mod Loader", "TechieW", Root, ["dinput8.dll"], null)],
        mods: [M("Legacy Mod"), M("Legacy Off Mod", on: false)]);

    // (e) owned mods: another tool's rows, grouped by tool.
    private static GameArchive OwnedMods() => Archive("modsActive", name: "Skyrim Special Edition",
        owned: [new OwnedModNote("USSEP", "Vortex"), new OwnedModNote("SkyUI", "vortex"), new OwnedModNote("Frostfall", "Mod Organizer 2")],
        mods: [M("My Own Mod")]);

    // Extras: the branches the five above don't reach.
    private static GameArchive ModsActiveSteamTarget() => Archive("modsActive", name: "Plain Game",
        targets: [new LaunchTarget("Steam", "steam", "steam://rungameid/1")], saves: Root + @"\Saves");

    private static GameArchive ModsActiveNothing() => Archive("modsActive", name: "Empty Game");

    private static GameArchive VanillaAllCopiedMany() => Archive(name: "Fixture Game",
        mods: [M("One"), M("Two")], cleared: [new ClearedMod("One", "mods"), new ClearedMod("Two", "mods")],
        dataDir: Data, held: [Held("One"), Held("Two")],
        remainder: [F("mods/a.lua")], inPlace: Array.Empty<InPlaceNote>(), skips: Array.Empty<ClearSkip>());

    private static GameArchive VanillaNoneCopied() => Archive(name: "Fixture Game",
        mods: [M("One"), M("Two")], cleared: [new ClearedMod("One", "mods"), new ClearedMod("Two", "mods")],
        dataDir: Data, remainder: Array.Empty<MovedFile>(), inPlace: Array.Empty<InPlaceNote>());

    private static GameArchive VanillaOnlyRefusals() => Archive(name: "Fixture Game",
        mods: [M("Stuck Mod")], cleared: [new ClearedMod("Stuck Mod", "mods")],
        skips: [new ClearSkip("Stuck Mod", "A copy is already held.")], dataDir: Data,
        remainder: Array.Empty<MovedFile>(), inPlace: Array.Empty<InPlaceNote>());

    private static GameArchive VanillaNothingToTurnOff() => Archive(name: "Fixture Game",
        cleared: Array.Empty<ClearedMod>(), dataDir: Data, remainder: Array.Empty<MovedFile>(),
        inPlace: Array.Empty<InPlaceNote>());

    private static GameArchive VanillaOneLaneEach() => Archive(name: "Fixture Game",
        mods: [M("Held One"), M("Proxy One"), M("Config One")],
        cleared: [new ClearedMod("Held One", "mods"), new ClearedMod("Proxy One", ProxyLoaderRows.LocationTag),
                  new ClearedMod("Config One", "mod engine 2")],
        dataDir: Data, held: [Held("Held One")], remainder: [F("mods/a.lua")],
        inPlace: [new("Base Pak Mod", RestorePointEngine.BasePakRowNote)]);

    private static IEnumerable<(string Name, GameArchive Archive)> Fixtures()
    {
        yield return ("a-mods-active", ModsActive());
        yield return ("b-fully-vanilla", FullyVanilla());
        yield return ("c-vanilla-partial", VanillaPartial());
        yield return ("d-older-no-turn-off-record", OlderNoTurnOffRecord());
        yield return ("e-owned-mods", OwnedMods());
        yield return ("x1-mods-active-steam-target", ModsActiveSteamTarget());
        yield return ("x2-mods-active-nothing", ModsActiveNothing());
        yield return ("x3-vanilla-all-copied-many", VanillaAllCopiedMany());
        yield return ("x4-vanilla-none-copied", VanillaNoneCopied());
        yield return ("x5-vanilla-only-refusals", VanillaOnlyRefusals());
        yield return ("x6-vanilla-nothing-to-turn-off", VanillaNothingToTurnOff());
        yield return ("x7-vanilla-one-lane-each", VanillaOneLaneEach());
    }

    private static string Everything()
        => string.Concat(Fixtures().Select(f =>
            $"===== {f.Name} =====\n"
            + OffBoardingSheet.Render(OffBoardingHydrator.Hydrate(f.Archive, Rp)).Replace("\r\n", "\n")));

    [Fact]
    public void The_off_boarding_sheet_says_exactly_what_it_said_before_L2_PR3a()
    {
        var actual = Everything();
        var path = GoldenPath();
        if (Environment.GetEnvironmentVariable("MMB_UPDATE_GOLDEN") == "1")
        {
            File.WriteAllText(path, actual);
            return;
        }
        Assert.True(File.Exists(path), $"Golden file missing: {path}. Generate it with MMB_UPDATE_GOLDEN=1.");
        Assert.Equal(File.ReadAllText(path).Replace("\r\n", "\n"), actual);
    }

    // ---- WhatHappened: head x sweep x unknown clauses --------------------------------------------------------------

    private const string Tail = ". Some files are still in place (listed under STILL IN PLACE), so the game may not be fully vanilla. "
        + "Launch it the way you normally would (e.g. from Steam).";

    private static string Head(int off, int active, bool items) => (off, active) switch
    {
        (0, 0) => "626 didn't turn off any mods here",
        (0, 1) => "626 didn't turn off any mods here: 1 mod is still active",
        (0, 2) => "626 didn't turn off any mods here: 2 mods are still active",
        (0, 3) => "626 didn't turn off any mods here: 3 mods are still active",
        (1, 0) => items ? "626 turned off the 1 mod it could tell was a mod" : "626 turned off all 1 mod it found",
        (2, 0) => items ? "626 turned off the 2 mods it could tell were mods" : "626 turned off all 2 mods it found",
        (3, 0) => items ? "626 turned off the 3 mods it could tell were mods" : "626 turned off all 3 mods it found",
        (1, 1) => "626 turned off 1 of 2 mods; 1 is still active",
        (1, 2) => "626 turned off 1 of 3 mods; 2 are still active",
        (1, 3) => "626 turned off 1 of 4 mods; 3 are still active",
        (2, 1) => "626 turned off 2 of 3 mods; 1 is still active",
        (2, 2) => "626 turned off 2 of 4 mods; 2 are still active",
        (2, 3) => "626 turned off 2 of 5 mods; 3 are still active",
        (3, 1) => "626 turned off 3 of 4 mods; 1 is still active",
        (3, 2) => "626 turned off 3 of 5 mods; 2 are still active",
        (3, 3) => "626 turned off 3 of 6 mods; 3 are still active",
        _ => throw new ArgumentOutOfRangeException(),
    };

    private static readonly string[] Sweeps =
    [
        "",
        ", and moved 1 other file from the mod folders into your restore point",
        ", and moved 2 other files from the mod folders into your restore point",
        ", and moved 3 other files from the mod folders into your restore point",
    ];

    private static readonly string[] Unknowns =
    [
        "",
        ". 1 item 626 can't tell from the game's own files is still in place",
        ". 2 items 626 can't tell from the game's own files are still in place",
        ". 3 items 626 can't tell from the game's own files are still in place",
    ];

    private static GameArchive Counted(int off, int active, int items, int moved)
    {
        var cleared = Enumerable.Range(1, off).Select(i => new ClearedMod($"Off{i}", "mods"))
            .Concat(Enumerable.Range(1, active).Select(i => new ClearedMod($"Active{i}", "mods"))).ToList();
        return Archive(cleared: cleared,
            skips: Enumerable.Range(1, active).Select(i => new ClearSkip($"Active{i}", "Locked.")).ToList(),
            remainder: Enumerable.Range(1, moved).Select(i => F($"mods/swept{i}.lua")).ToList(),
            inPlace: Enumerable.Range(1, items).Select(i => new InPlaceNote($"Item{i}", RestorePointEngine.BasePakRowNote)).ToList());
    }

    public static IEnumerable<object[]> Matrix()
    {
        for (var off = 0; off <= 3; off++)
            for (var active = 0; active <= 3; active++)
                for (var items = 0; items <= 3; items++)
                    for (var moved = 0; moved <= 3; moved++)
                        yield return [off, active, items, moved];
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void WhatHappened_reads_the_same_across_every_branch(int off, int active, int items, int moved)
    {
        var expected = Head(off, active, items > 0) + Sweeps[moved] + Unknowns[items] + Tail;
        Assert.Equal(expected, OffBoardingHydrator.WhatHappened(Counted(off, active, items, moved)));
    }

    [Fact]
    public void WhatHappened_counts_each_active_name_and_each_item_path_once_whatever_made_it_so()
    {
        var ga = Archive(
            cleared: [new ClearedMod("On", "mods"), new ClearedMod("Refused", "mods")],
            skips: [new ClearSkip("Refused", "Locked."), new ClearSkip("Replaced One", "Locked.")],
            inPlace:
            [
                new("Replaced One", RestorePointEngine.ReplacedGameFileNote),     // same name as a skip: one mod
                new("replaced two", RestorePointEngine.ReplacedGameFileNote),
                new("Pak", RestorePointEngine.BasePakRowNote),
                new("pak", RestorePointEngine.BaseFileRowNote),                   // same path, other kind: one item
                new("Unproven", RestorePointEngine.UnprovenGameFileNote("regulation.bin")),
                new("Hidden", RestorePointEngine.CantTellRowPrefix + "Data"),
                new("Alone", RestorePointEngine.LeftAlonePrefix + "elsewhere"),   // neither a mod nor an item
            ],
            remainder: [F("a")]);
        Assert.Equal(
            "626 turned off 1 of 4 mods; 3 are still active, and moved 1 other file from the mod folders into your restore point"
            + ". 3 items 626 can't tell from the game's own files are still in place" + Tail,
            OffBoardingHydrator.WhatHappened(ga));
    }

    [Fact]
    public void An_archive_with_no_sweep_record_counts_none_moved()
    {
        var ga = Archive(cleared: [new ClearedMod("A", "mods")]);
        Assert.Equal("626 turned off all 1 mod it found" + Tail, OffBoardingHydrator.WhatHappened(ga));
    }
}
