using ModManager.Core;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every sentence the hydrator composes comes back wrapped: proof it reads
/// CoreStrings, not a literal. Data (a game name, a mod name) is not wrapped on its own, only the sentence around it.
/// <see cref="OffBoardingSheetEnglishTests"/> pins the English; this pins where it comes from.</summary>
public class OffBoardingReadsTheTableTests
{
    private const string Root = @"D:\Games\Fixture";

    private static GameArchive Archive(string endState = "vanilla", IReadOnlyList<LaunchTarget>? targets = null,
        string? launcher = null, IReadOnlyList<FrameworkArchive>? frameworks = null,
        IReadOnlyList<LoaderModState>? loaderMods = null, IReadOnlyList<OwnedModNote>? owned = null,
        IReadOnlyList<ArchivedMod>? mods = null, IReadOnlyList<ClearedMod>? cleared = null,
        IReadOnlyList<ClearSkip>? skips = null, IReadOnlyList<MovedFile>? remainder = null,
        IReadOnlyList<InPlaceNote>? inPlace = null)
        => new("fixture", "Fixture Game", Root, endState, targets ?? Array.Empty<LaunchTarget>(), launcher,
            frameworks ?? Array.Empty<FrameworkArchive>(), loaderMods ?? Array.Empty<LoaderModState>(),
            owned ?? Array.Empty<OwnedModNote>(), Array.Empty<MovedFile>(), mods ?? Array.Empty<ArchivedMod>(), null,
            SaveLocation: null, SaveBackupCount: 0, TurnedOffByClear: cleared, TurnOffSkipped: skips,
            DataDir: null, HeldCopies: null, VanillaRemainder: remainder, LeftInPlace: inPlace);

    private static GameArchive Counted(int off, int active, int items, int moved)
    {
        var cleared = Enumerable.Range(1, off).Select(i => new ClearedMod($"Off{i}", "mods"))
            .Concat(Enumerable.Range(1, active).Select(i => new ClearedMod($"Active{i}", "mods"))).ToList();
        return Archive(cleared: cleared,
            skips: Enumerable.Range(1, active).Select(i => new ClearSkip($"Active{i}", "Locked.")).ToList(),
            remainder: Enumerable.Range(1, moved).Select(i => new MovedFile($"mods/swept{i}.lua", 10, "00")).ToList(),
            inPlace: Enumerable.Range(1, items).Select(i => new InPlaceNote($"Item{i}", RestorePointEngine.BasePakRowNote)).ToList());
    }

    private const string Tail = "Some files are still in place (listed under STILL IN PLACE), so the game may not be fully vanilla. "
        + "Launch it the way you normally would (e.g. from Steam).";

    private static string Head(int off, int active, bool items) => (off, active) switch
    {
        (0, 0) => "626 didn't turn off any mods here",
        (0, 1) => "626 didn't turn off any mods here: 1 mod is still active",
        (0, 2) => "626 didn't turn off any mods here: 2 mods are still active",
        (1, 0) => items ? "626 turned off the 1 mod it could tell was a mod" : "626 turned off all 1 mod it found",
        (2, 0) => items ? "626 turned off the 2 mods it could tell were mods" : "626 turned off all 2 mods it found",
        (1, 1) => "626 turned off 1 of 2 mods; 1 is still active",
        (2, 3) => "626 turned off 2 of 5 mods; 3 are still active",
        _ => throw new ArgumentOutOfRangeException(),
    };

    public static IEnumerable<object[]> Branches()
    {
        foreach (var (off, active) in new[] { (0, 0), (0, 1), (0, 2), (1, 0), (2, 0), (1, 1), (2, 3) })
            foreach (var items in new[] { 0, 1, 2 })
                foreach (var moved in new[] { 0, 1, 2 })
                    yield return [off, active, items, moved];
    }

    [Theory]
    [MemberData(nameof(Branches))]
    public void WhatHappened_reads_the_table_one_sentence_at_a_time(int off, int active, int items, int moved)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var first = Head(off, active, items > 0)
            + (moved == 0 ? "" : $", and moved {moved} other file{(moved == 1 ? "" : "s")} from the mod folders into your restore point")
            + ".";
        var expected = PseudoText.Sentences("[" + first + "]",
            items == 0 ? "" : items == 1 ? "[1 item 626 can't tell from the game's own files is still in place.]"
                : $"[{items} items 626 can't tell from the game's own files are still in place.]",
            "[" + Tail + "]");

        Assert.Equal(expected, OffBoardingHydrator.WhatHappened(Counted(off, active, items, moved)));
    }

    [Fact]
    public void The_launch_lines_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var fully = OffBoardingHydrator.Hydrate(Archive(remainder: Array.Empty<MovedFile>(), inPlace: Array.Empty<InPlaceNote>(),
            skips: Array.Empty<ClearSkip>()), "rp").LaunchLines;
        Assert.Equal(["[Your game has been returned to vanilla — launch it the way you normally would (e.g. from Steam).]"], fully);

        var unswept = OffBoardingHydrator.Hydrate(Archive(), "rp").LaunchLines;
        Assert.Equal(["[626 turned off the mods it manages. Files it doesn't manage may still be in the game's mod folders, "
            + "so the game may not be fully vanilla. Launch it the way you normally would (e.g. from Steam).]"], unswept);

        var plain = OffBoardingHydrator.Hydrate(Archive("modsActive"), "rp").LaunchLines;
        Assert.Equal(["[Your mods are still active. Launch the game the way you normally do.]"], plain);

        var launcher = OffBoardingHydrator.Hydrate(Archive("modsActive",
            targets: [new LaunchTarget("Play (Co-op)", "exe", @"Game\sc\launch.exe") { IsDefault = true }], launcher: "seamlesscoop"), "rp").LaunchLines;
        Assert.Equal(["[Your mods are still active. Launch with: Play (Co-op) — Game\\sc\\launch.exe]",
            "[This game needs its mod launcher (seamlesscoop) while mods are installed — don't launch vanilla from Steam.]"], launcher);
    }

    [Fact]
    public void A_framework_line_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var report = OffBoardingHydrator.Hydrate(Archive("modsActive",
            frameworks: [new FrameworkArchive("elm", "Elden Mod Loader", "TechieW", Root, ["dinput8.dll"], null)]), "rp");
        Assert.Equal(["[Elden Mod Loader (by TechieW)]"], report.Frameworks);
    }

    [Fact]
    public void The_notes_the_hydrator_writes_itself_read_the_table_and_keep_their_English_beside_them()
    {
        var mods = new[] { new ArchivedMod("Owned", true, null, null, null), new ArchivedMod("Loaded", true, null, null, null),
                           new ArchivedMod("Swept", true, null, null, null) };
        var ga = Archive(mods: mods, cleared: [new ClearedMod("Toggled", "mods")],
            owned: [new OwnedModNote("Owned", "Vortex")], loaderMods: [new LoaderModState("Loaded", "bepinex", true, "mods")]);

        var english = OffBoardingHydrator.Hydrate(ga, "rp").Mods.ToDictionary(m => m.Name);
        Assert.Equal("managed by Vortex — 626 didn't touch it", english["Owned"].StateNote);
        Assert.Equal("its loader was turned off", english["Loaded"].StateNote);
        Assert.Equal("taken out with the game's mod files (in your restore point)", english["Swept"].StateNote);

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var shown = OffBoardingHydrator.Hydrate(ga, "rp").Mods.ToDictionary(m => m.Name);
        foreach (var (name, said) in new[] { ("Owned", "managed by Vortex — 626 didn't touch it"),
                     ("Loaded", "its loader was turned off"),
                     ("Swept", "taken out with the game's mod files (in your restore point)") })
        {
            var line = shown[name];
            Assert.NotNull(line.StateNoteText);
            Assert.Equal("[" + said + "]", line.StateNoteText!.ShowOr(line.StateNote!));
        }
    }

    private static string Sheet(OffBoardingReport r) => OffBoardingSheet.Render(r).Replace("\r\n", "\n");

    private static OffBoardingReport Bare(string name = "Pin Game") => new(name, @"D:\rp", Array.Empty<string>(),
        Array.Empty<string>(), Array.Empty<OffBoardingModLine>(), Array.Empty<OffBoardingOwnedMod>());

    [Fact]
    public void The_sheets_sentences_and_headings_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var report = Bare() with
        {
            SaveLocation = @"C:\Saves", SaveBackupCount = 2, TurnedOffCount = 3, InDataFolder = 2, Proxies = 1, InConfig = 0,
            CopiedToRestorePoint = 1, HeldInDataDir = @"D:\held", RemainderMoved = 1, KeptTurnedOff = true,
            Frameworks = ["Fw"], StillInPlace = [new InPlaceNote("p", "r")],
            Mods = [new("T", "https://x/t", "md5", "2026-01-01")],
            OwnedMods = [new("O", "Vortex")],
        };
        var expected =
            "[How to launch Pin Game after resetting 626 Mod Launcher]\n"
            + new string('=', "[How to launch Pin Game after resetting 626 Mod Launcher]".Length) + "\n"
            + "[Your mods are preserved. The full setup is saved in your restore point:]\n"
            + @"  D:\rp" + "\n\n"
            + "[YOUR SAVES]\n"
            + "  [Your game saves were not touched by this reset — they stay exactly where the game keeps them.]\n"
            + @"  [Location:  C:\Saves]" + "\n"
            + "  [Plus 2 save backups the launcher made are preserved in your restore point.]\n\n"
            + "[HOW TO START THE GAME]\n"
            + "  [Launch the game the way you normally do.]\n\n"
            + "[MODS TURNED OFF]\n"
            + "  [626 turned off 3 mods.]\n"
            + "  [2 held in its data folder:]\n"
            + @"    D:\held" + "\n"
            + "  [A copy of 1 of them is saved in your restore point. Keep that folder until you restore: it is the only copy of the other 1.]\n"
            + "  [1 loader DLL stepped aside into the game's _626\\vanilla-proxy folder.]\n"
            + "  [Restoring this setup turns exactly those 3 back on.]\n\n"
            + "[ALSO MOVED TO YOUR RESTORE POINT]\n"
            + "  [1 other file in the game's mod folders (loose scripts, plugins, sidecars no mod row claims) was moved into your restore point. Restoring puts it back.]\n\n"
            + "[STILL IN PLACE]\n"
            + "  [p — r]\n\n"
            + "[YOUR MODS (KEPT, TURNED OFF)]\n"
            + "  [Frameworks:  Fw]\n"
            + "  [Mods (1), with where to find each again:]\n"
            + "    [T — source: https://x/t   (installed 2026-01-01)]\n"
            + "  [Managed by Vortex (1): O — clean these up in Vortex.]\n\n"
            + "[TO RESTORE THIS SETUP]\n"
            + "  [Open 626 Mod Launcher and choose \"Restore a previous setup\", or\n"
            + "  Settings -> Restore points.]\n";
        Assert.Equal(expected, Sheet(report));
    }

    [Fact]
    public void The_branches_the_first_sheet_skips_read_the_table_too()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var one = Sheet(Bare() with { SaveBackupCount = 1, TurnedOffCount = 1, CopiedToRestorePoint = 1, RemainderMoved = 1 });
        Assert.Contains("  [Plus 1 save backup the launcher made are preserved in your restore point.]\n", one);
        Assert.Contains("  [626 turned off 1 mod.]\n  [1 held in its data folder:]\n", one);
        Assert.Contains("  [A copy of it is saved in your restore point too, so restoring works from that folder or, if it's gone, from the restore point.]\n", one);
        Assert.Contains("  [Restoring this setup turns exactly that 1 back on.]\n", one);
        Assert.Contains("[1 other file in the game's mod folders", one);

        var many = Sheet(Bare() with { TurnedOffCount = 2, InDataFolder = 2, CopiedToRestorePoint = 2, Proxies = 2, InConfig = 3, RemainderMoved = 4 });
        Assert.Contains("  [A copy of each of them is saved in your restore point too, so restoring works from that folder or, if it's gone, from the restore point.]\n", many);
        Assert.Contains("  [2 loader DLLs stepped aside into the game's _626\\vanilla-proxy folder.]\n", many);
        Assert.Contains("  [3 switched off in Mod Engine 2's config.]\n", many);
        Assert.Contains("[4 other files in the game's mod folders (loose scripts, plugins, sidecars no mod row claims) were moved into your restore point. Restoring puts them back.]", many);

        var none = Sheet(Bare() with { TurnedOffCount = 2, InDataFolder = 2 });
        Assert.Contains("  [Keep that folder until you restore: it is where they are.]\n", none);

        var plain = Sheet(Bare());
        Assert.Contains("[WHAT'S STILL INSTALLED]\n  [Frameworks:  (none)]\n  [Mods (0):]\n", plain);

        var mods = new OffBoardingModLine[]
        {
            new("T", "https://x/t", "md5", null, State: OffBoardingModState.TurnedOff),
            new("S", "https://x/s", "md5", null, State: OffBoardingModState.StillActive),
            new("L", "https://x/l", "nameSearch", null, State: OffBoardingModState.LeftAlone),
            new("O", "https://x/o", "md5", null, State: OffBoardingModState.AlreadyOff),
            new("N", null, null, null),
        };
        var split = Sheet(Bare() with { Mods = mods, KeptTurnedOff = true, TurnOffSkips = [new ClearSkip("S", "Locked.")] });
        foreach (var line in new[] { "[YOUR MODS]", "  [Turned off by 626 (restoring turns these back on) (1):]",
                     "  [Still active (626 left these on) (1):]", "  [Left alone (626 didn't touch these) (1):]",
                     "  [Already off before the reset (1):]", "  [Other mods (1):]",
                     "    [L — likely source: https://x/l]", "    [N — source not recorded — sideloaded; you'll need to find it again]",
                     "  [S is still active: 626 couldn't turn it off. Locked.]" })
            Assert.Contains("\n" + line + "\n", "\n" + split);
    }

    [Fact]
    public void A_note_with_stored_text_prints_the_table_and_one_without_prints_its_english_verbatim()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var stored = StoredText.Of("OffBoarding_LoaderTurnedOff");
        var report = Bare() with
        {
            KeptTurnedOff = true,
            Mods =
            [
                new("WithText", "https://x/a", "md5", null, State: OffBoardingModState.TurnedOff, StateNote: "OLD ENGLISH", StateNoteText: stored),
                new("NoText", "https://x/b", "md5", null, State: OffBoardingModState.TurnedOff, StateNote: "OLD ENGLISH"),
                new("BadKey", "https://x/c", "md5", null, State: OffBoardingModState.TurnedOff, StateNote: "OLD ENGLISH",
                    StateNoteText: StoredText.Of("No_Such_Key")),
            ],
            TurnOffSkips = [new ClearSkip("A", "stored skip english", StoredText.Of("OffBoarding_TakenOutWithGameFiles")),
                            new ClearSkip("B", "stored skip english")],
            StillInPlace = [new InPlaceNote("p1", "stored note english", StoredText.Of("OffBoarding_LoaderTurnedOff")),
                            new InPlaceNote("p2", "stored note english")],
        };
        var sheet = Sheet(report);
        Assert.Contains("    [[WithText — source: https://x/a] — [its loader was turned off]]\n", sheet);
        Assert.Contains("    [[NoText — source: https://x/b] — OLD ENGLISH]\n", sheet);
        Assert.Contains("    [[BadKey — source: https://x/c] — OLD ENGLISH]\n", sheet);
        Assert.Contains("  [A is still active: 626 couldn't turn it off. [taken out with the game's mod files (in your restore point)]]\n", sheet);
        Assert.Contains("  [B is still active: 626 couldn't turn it off. stored skip english]\n", sheet);
        Assert.Contains("  [p1 — [its loader was turned off]]\n", sheet);
        Assert.Contains("  [p2 — stored note english]\n", sheet);
    }
}
