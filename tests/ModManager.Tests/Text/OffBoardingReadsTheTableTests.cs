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
        var expected = "[" + first + "]"
            + (items == 0 ? "" : items == 1 ? " [1 item 626 can't tell from the game's own files is still in place.]"
                : $" [{items} items 626 can't tell from the game's own files are still in place.]")
            + " [" + Tail + "]";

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
}
