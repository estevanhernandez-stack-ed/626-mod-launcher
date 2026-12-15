using System.Globalization;
using ModManager.Core;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>L2 PR 3a, Task 3: every manifest writer stores a key beside its English, and the English is what it always
/// was. Each path runs under de-DE with the pseudo table and a German number format, so a reason built from the
/// localized table, or a count formatted in German, comes back different from today's literal.</summary>
public class ManifestReasonsStayEnglishTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-manifest-reasons-");
    private readonly IDisposable _table = CoreText.UseTable(new PseudoTable());
    private readonly UiCultureScope _ui = new("de-DE");
    private readonly CultureInfo _was = CultureInfo.CurrentCulture;

    public ManifestReasonsStayEnglishTests() => CultureInfo.CurrentCulture = new CultureInfo("de-DE");

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _was;
        _ui.Dispose();
        _table.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private static void Put(string abs, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
        File.WriteAllText(abs, content);
    }

    private GameEntry Game(string id, string engine, string root, string[] exts, params ModLocation[] locations)
    {
        var data = Path.Combine(_root, "data-" + id);
        Directory.CreateDirectory(data);
        return new GameEntry { Id = id, GameName = id, Engine = engine, GameRoot = root, DataDir = data, FileExtensions = exts, ModLocations = locations };
    }

    /// <summary>Every note carries a key; its reason is English (with the left-alone prefix where it is one); the
    /// hydrator reads it the same with the key as without it.</summary>
    private static void AssertKeyed(IEnumerable<InPlaceNote> notes)
    {
        var all = notes.ToList();
        Assert.NotEmpty(all);
        foreach (var n in all)
        {
            Assert.NotNull(n.Text);
            Assert.True(CoreText.Has(n.Text!.Key) || CoreText.Has(n.Text.Key + "_other"), n.Text.Key);
            var english = n.Text.English();
            Assert.Equal(InPlaceKinds.KindOf(n) == InPlaceKind.LeftAlone ? RestorePointEngine.LeftAlonePrefix + english : english, n.Reason);
            Assert.DoesNotContain("[", n.Reason);
            Assert.Equal(InPlaceKinds.KindOf(n with { Text = null }), InPlaceKinds.KindOf(n));
        }
    }

    // ---------- the writers, run for real ----------

    [Fact]
    public void A_Bethesda_Data_folder_records_the_base_file_the_row_and_the_folder_with_a_plural_count()
    {
        var root = Path.Combine(_root, "sk");
        Put(Path.Combine(root, "Data", "Skyrim.esm"), "M");
        Put(Path.Combine(root, "Data", "MyMod.esp"), "X");
        Put(Path.Combine(root, "Data", "readme.txt"), "R");
        var g = Game("sk", "bethesda", root, ["esp", "esm", "bsa"], new ModLocation("mods", "Mods", "Data"));

        var plan = RestorePointEngine.PlanVanillaRemainder(Scanner.GameContext(g), Array.Empty<ClearSkip>());

        AssertKeyed(plan.LeftInPlace);
        Assert.Equal(RestorePointEngine.BaseFileRowNote, plan.LeftInPlace.Single(n => n.Path == "Skyrim").Reason);
        Assert.Equal("Remainder_BaseFileRow", plan.LeftInPlace.Single(n => n.Path == "Skyrim").Text!.Key);
        Assert.Equal("still active: it sits in Data, where 626 can't tell the game's own files from mods",
            plan.LeftInPlace.Single(n => n.Path == "MyMod").Reason);
        var folder = plan.LeftInPlace.Single(n => n.Path == "Data");
        Assert.Equal("626 can't tell the game's own files from mods in Data; 1 file no mod claims is still in place", folder.Reason);
        Assert.Equal("Remainder_CantTellFolder", folder.Text!.Key);
        Assert.Equal(1, folder.Text.Count);
        Assert.Equal(new[] { "Data" }, folder.Text.Args);
    }

    [Fact]
    public void A_folder_with_a_thousand_unclaimed_files_still_counts_in_plain_digits()
    {
        var root = Path.Combine(_root, "sk2");
        Put(Path.Combine(root, "Data", "Skyrim.esm"), "M");
        for (var i = 0; i < 1200; i++) File.WriteAllText(EnsureDir(Path.Combine(root, "Data", $"f{i}.txt")), "x");
        var g = Game("sk2", "bethesda", root, ["esp", "esm"], new ModLocation("mods", "Mods", "Data"));

        var folder = RestorePointEngine.PlanVanillaRemainder(Scanner.GameContext(g), Array.Empty<ClearSkip>()).LeftInPlace.Single(n => n.Path == "Data");

        Assert.Equal("626 can't tell the game's own files from mods in Data; 1200 files no mod claims are still in place", folder.Reason);
        Assert.Equal(1200, folder.Text!.Count);
    }

    private static string EnsureDir(string file) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); return file; }

    [Fact]
    public void A_location_outside_the_game_records_the_any_branch()
    {
        var root = Path.Combine(_root, "out-game");
        Put(Path.Combine(root, "game.exe"), "E");
        var outside = Path.Combine(_root, "elsewhere");
        Put(Path.Combine(outside, "a.pak"), "A");
        var g = Game("out", "custom", root, ["pak"], new ModLocation("mods", "Mods", outside));

        var plan = RestorePointEngine.PlanVanillaRemainder(Scanner.GameContext(g), Array.Empty<ClearSkip>());

        AssertKeyed(plan.LeftInPlace);
        var folder = plan.LeftInPlace.Single(n => n.Path == outside);
        Assert.Equal($"626 can't tell the game's own files from mods in {outside}; any files no mod claims are still in place", folder.Reason);
        Assert.Equal("Remainder_CantTellFolderAny", folder.Text!.Key);
        Assert.Null(folder.Text.Count);
        Assert.Equal($"still active: it sits in {outside}, where 626 can't tell the game's own files from mods",
            plan.LeftInPlace.Single(n => n.Path == "a").Reason);
    }

    [Fact]
    public void Another_tools_folder_records_managed_by_and_its_left_alone_why()
    {
        var root = Path.Combine(_root, "mc");
        Put(Path.Combine(root, "mods", "a.jar"), "A");
        var g = Game("mc", "minecraft", root, ["jar"], new ModLocation("mods", "Mods", "mods") { Managed = "vortex" });

        var plan = RestorePointEngine.PlanVanillaRemainder(Scanner.GameContext(g), Array.Empty<ClearSkip>());

        AssertKeyed(plan.LeftInPlace);
        Assert.Equal("managed by vortex — clean it up there", plan.LeftInPlace.Single(n => n.Path == "mods").Reason);
        var row = plan.LeftInPlace.Single(n => n.Path == "a");
        Assert.Equal("left alone: managed by vortex — 626 didn't touch it", row.Reason);
        Assert.Equal("Remainder_LeftAlone_ManagedBy", row.Text!.Key);
        Assert.Equal(new[] { "vortex" }, row.Text.Args);
        // The hydrator prints the why from the key, and the key's English is the stored English after the prefix.
        Assert.Same(row.Text, InPlaceKinds.LeftAloneWhy(row, out var why));
        Assert.Equal("managed by vortex — 626 didn't touch it", why);
    }

    [Fact]
    public void A_drive_without_a_folder_records_both_sentences()
    {
        var root = Path.Combine(_root, "drv");
        Put(Path.Combine(root, "game.exe"), "E");
        var g = Game("drv", "custom", root, ["pak"], new ModLocation("mods", "Mods", "C:mods"));

        var plan = RestorePointEngine.PlanVanillaRemainder(Scanner.GameContext(g), Array.Empty<ClearSkip>());

        AssertKeyed(plan.LeftInPlace);
        Assert.Equal("this location names a drive but no folder (it would mean whatever folder is current), so 626 ignored it",
            plan.LeftInPlace.Single(n => n.Text!.Key == "Remainder_DriveNoFolder").Reason);
    }

    [WindowsFact]
    public void A_system_folder_records_its_own_whole_sentence()
    {
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var root = Path.Combine(_root, "sysgame");
        Put(Path.Combine(root, "game.exe"), "E");
        var g = Game("sys", "custom", root, ["zzz"], new ModLocation("mods", "Mods", docs));

        var plan = RestorePointEngine.PlanVanillaRemainder(Scanner.GameContext(g), Array.Empty<ClearSkip>());

        AssertKeyed(plan.LeftInPlace);
        var note = plan.LeftInPlace.Single(n => n.Text!.Key == "Remainder_SystemFolder_Documents");
        Assert.Equal("not a mod folder: it is your Documents folder, so 626 left it alone", note.Reason);
        Assert.StartsWith(RestorePointEngine.SystemFolderPrefix, note.Reason);
    }

    [Fact]
    public void An_ancestor_of_the_game_records_the_system_folder_note_and_the_left_alone_row()
    {
        var common = Path.Combine(_root, "steamapps", "common");
        var root = Path.Combine(common, "TheGame");
        Put(Path.Combine(root, "game.exe"), "EXE");
        Put(Path.Combine(common, "loose.pak"), "L");
        var g = Game("anc", "custom", root, ["pak"], new ModLocation("mods", "Mods", common));

        var plan = RestorePointEngine.PlanVanillaRemainder(Scanner.GameContext(g), Array.Empty<ClearSkip>());

        AssertKeyed(plan.LeftInPlace);
        var note = plan.LeftInPlace.Single(n => n.Text!.Key == "Remainder_SystemFolder_ContainsGame");
        Assert.Equal("not a mod folder: it contains the game folder itself, so 626 left it alone", note.Reason);
        var row = plan.LeftInPlace.Single(n => n.Path == "loose" && n.Text!.Key == "Remainder_LeftAlone_SystemFolder_ContainsGame");
        Assert.Equal($"left alone: it sits in {common}, which is not a mod folder (it contains the game folder itself), so 626 didn't touch it", row.Reason);
        Assert.Equal(new[] { common }, row.Text!.Args);
    }

    [Fact]
    public void The_play_folder_of_a_direct_inject_game_records_its_note()
    {
        var root = Path.Combine(_root, "ELDEN RING");
        var play = Path.Combine(root, "Game");
        Put(Path.Combine(play, "reshade-shaders", "shader.fx"), "fx");
        Put(Path.Combine(play, "ReShadePreset.ini"), "preset");
        Put(Path.Combine(play, "eldenring.exe"), "game");
        var g = Game("er", "fromsoft", root, []);

        var plan = RestorePointEngine.PlanVanillaRemainder(Scanner.GameContext(g), Array.Empty<ClearSkip>());

        AssertKeyed(plan.LeftInPlace);
        Assert.Contains(plan.LeftInPlace, n => n.Text!.Key == "Remainder_PlayFolderLeft"
            && n.Reason == "626 moved the mods it recognises there; it can't tell any other file there from the game's own, so it left them");
    }

    [Fact]
    public void The_sweep_records_gone_changed_and_couldnt_be_moved()
    {
        var root = Path.Combine(_root, "mc2");
        foreach (var f in new[] { "gone", "changed", "stuck" }) Put(Path.Combine(root, "mods", f + ".txt"), f);
        var g = Game("mc2", "minecraft", root, ["jar"], new ModLocation("mods", "Mods", "mods"));
        var c = Scanner.GameContext(g);
        var plan = RestorePointEngine.PlanVanillaRemainder(c, Array.Empty<ClearSkip>());
        Assert.Equal(3, plan.Files.Count);

        RestorePointEngine.BeforeRemainderMoveForTests = src => { if (src.EndsWith("gone.txt")) File.Delete(src); };
        RestorePointEngine.AfterRemainderMoveForTests = dest =>
        {
            if (dest.EndsWith("changed.txt")) File.WriteAllText(dest, "different");
            if (dest.EndsWith("stuck.txt")) { File.Delete(dest); throw new CoreIOException("CoreText_ProbeError", ["stuck.txt"]); }
        };
        IReadOnlyList<InPlaceNote> stayed;
        try { stayed = RestorePointEngine.SweepRemainder(c, plan.Files, Path.Combine(_root, "arch")); }
        finally { RestorePointEngine.BeforeRemainderMoveForTests = null; RestorePointEngine.AfterRemainderMoveForTests = null; }

        AssertKeyed(stayed);
        Assert.Equal("it was gone before 626 could move it", stayed.Single(n => n.Path.EndsWith("gone.txt")).Reason);
        Assert.Equal("it changed while 626 was moving it, so it was left in place", stayed.Single(n => n.Path.EndsWith("changed.txt")).Reason);
        var stuck = stayed.Single(n => n.Path.EndsWith("stuck.txt"));
        Assert.Equal("couldn't be moved (Couldn't probe stuck.txt.)", stuck.Reason);
        Assert.Equal("Remainder_CouldntBeMoved", stuck.Text!.Key);
        Assert.Equal(new[] { "Couldn't probe stuck.txt." }, stuck.Text.Args);
    }

    // ---------- the turn-off skips ----------

    [Fact]
    public void A_turn_off_refused_with_a_keyed_error_stores_its_key_and_its_English()
    {
        var skip = RestorePointEngine.TurnOffSkip("bravo", new CoreInvalidOperationException("CoreText_ProbeError", ["bravo"]));

        Assert.Equal("Couldn't probe bravo.", skip.Reason);
        Assert.Equal("CoreText_ProbeError", skip.Text!.Key);
        Assert.Equal(new[] { "bravo" }, skip.Text.Args);
        Assert.Equal(skip.Reason, skip.Text.English());
    }

    [Fact]
    public void A_turn_off_refused_with_a_plain_error_stores_no_key()
    {
        var skip = RestorePointEngine.TurnOffSkip("x", new IOException("plain"));
        Assert.Equal("plain", skip.Reason);
        Assert.Null(skip.Text);
    }

    [Fact]
    public void A_mod_still_on_after_the_turn_off_stores_a_key()
    {
        var skip = RestorePointEngine.StillOnAfterTurnOff("bravo");
        Assert.Equal("it was still on after the turn-off", skip.Reason);
        Assert.Equal("Engine_StillOnAfterTurnOff", skip.Text!.Key);
        Assert.Equal(skip.Reason, skip.Text.English());
    }

    // ---------- the table, pinned to what the manifests carry ----------

    [Fact]
    public void The_frozen_constants_equal_their_keys_English()
    {
        Assert.Equal(RestorePointEngine.ReplacedGameFileNote, CoreText.FormatInvariant("Remainder_ReplacedGameFile"));
        Assert.Equal(RestorePointEngine.BasePakRowNote, CoreText.FormatInvariant("Remainder_BasePakRow"));
        Assert.Equal(RestorePointEngine.BaseFileRowNote, CoreText.FormatInvariant("Remainder_BaseFileRow"));
        Assert.EndsWith(RestorePointEngine.UnprovenGameFileSuffix, CoreText.FormatInvariant("Remainder_UnprovenGameFile", "regulation.bin"));
        Assert.Equal("626 can't tell the game's regulation.bin" + RestorePointEngine.UnprovenGameFileSuffix,
            CoreText.FormatInvariant("Remainder_UnprovenGameFile", "regulation.bin"));
        Assert.StartsWith(RestorePointEngine.CantTellRowPrefix, CoreText.FormatInvariant("Remainder_CantTellRow", "Data"));
        Assert.StartsWith(RestorePointEngine.CantTellRowPrefix, CoreText.FormatInvariant("Remainder_CantTellRowLink", "C:\\x"));
        Assert.Equal(string.Format(RestorePointEngine.CantTellNote, "Data", 191), CoreText.PluralInvariant("Remainder_CantTellFolder", 191, "Data"));
        Assert.Equal("626 can't tell the game's own files from mods in Data; 1 file no mod claims is still in place", CoreText.PluralInvariant("Remainder_CantTellFolder", 1, "Data"));
        Assert.Equal(string.Format(RestorePointEngine.CantTellNote, "Data", "any"), CoreText.FormatInvariant("Remainder_CantTellFolderAny", "Data"));
    }

    [Theory]
    [InlineData("Remainder_CantTellRow", "Data", "still active: it sits in Data, where 626 can't tell the game's own files from mods")]
    [InlineData("Remainder_CantTellRowLink", "C:\\x", "still active: it sits in C:\\x, a link to somewhere else")]
    [InlineData("Remainder_ExactNameOnly", null, "its name can only be reached exactly, so 626 can't move it safely")]
    [InlineData("Remainder_CouldntBeRead", "boom", "couldn't be read (boom)")]
    [InlineData("Remainder_LooksLikeBasePak", null, "looks like the base game's own pak — 626 doesn't move it")]
    [InlineData("Remainder_ManagedBy", "vortex", "managed by vortex — clean it up there")]
    [InlineData("Remainder_LinkNotSwept", null, "it is a link to somewhere else, so 626 doesn't sweep it")]
    [InlineData("Remainder_DriveNoFolder", null, "this location names a drive but no folder (it would mean whatever folder is current), so 626 ignored it")]
    [InlineData("Remainder_LinkNotFollowed", null, "it is a link to somewhere else, so 626 doesn't follow or move it")]
    [InlineData("Remainder_GoneBeforeMove", null, "it was gone before 626 could move it")]
    [InlineData("Remainder_ChangedWhileMoving", null, "it changed while 626 was moving it, so it was left in place")]
    [InlineData("Remainder_CouldntBeMoved", "boom", "couldn't be moved (boom)")]
    [InlineData("Remainder_PlayFolderLeft", null, "626 moved the mods it recognises there; it can't tell any other file there from the game's own, so it left them")]
    [InlineData("Remainder_LeftAlone_DriveNoFolder", null, "its location names a drive but no folder, so 626 didn't touch it")]
    [InlineData("Remainder_LeftAlone_ManagedBy", "vortex", "managed by vortex — 626 didn't touch it")]
    [InlineData("Engine_StillOnAfterTurnOff", null, "it was still on after the turn-off")]
    public void Each_key_reads_as_the_sentence_the_manifests_always_carried(string key, string? arg, string expected)
        => Assert.Equal(expected, arg is null ? CoreText.FormatInvariant(key) : CoreText.FormatInvariant(key, arg));

    [Theory]
    [InlineData("ContainsGame", "it contains the game folder itself")]
    [InlineData("WholeDrive", "it is a whole drive")]
    [InlineData("UserProfile", "it is your user profile folder")]
    [InlineData("AppData", "it is your AppData folder")]
    [InlineData("Documents", "it is your Documents folder")]
    [InlineData("Desktop", "it is your Desktop folder")]
    [InlineData("Windows", "it is the Windows folder")]
    [InlineData("WindowsSystem", "it is the Windows system folder")]
    [InlineData("ProgramFiles", "it is the Program Files folder")]
    [InlineData("ProgramData", "it is the ProgramData folder")]
    public void Each_system_folder_has_a_sentence_for_the_note_and_one_for_the_row(string id, string why)
    {
        Assert.Equal($"not a mod folder: {why}, so 626 left it alone", CoreText.FormatInvariant("Remainder_SystemFolder_" + id));
        Assert.Equal($"it sits in D:\\x, which is not a mod folder ({why}), so 626 didn't touch it",
            CoreText.FormatInvariant("Remainder_LeftAlone_SystemFolder_" + id, "D:\\x"));
    }

    [Fact]
    public void The_singular_and_plural_of_the_folder_note_read_alike_in_English()
    {
        Assert.Equal("626 can't tell the game's own files from mods in Data; 1 file no mod claims is still in place",
            CoreText.PluralInvariant("Remainder_CantTellFolder", 1, "Data"));
        Assert.Equal("626 can't tell the game's own files from mods in Data; 2 files no mod claims are still in place",
            CoreText.PluralInvariant("Remainder_CantTellFolder", 2, "Data"));
    }
}
