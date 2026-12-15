using ModManager.Core;
using ModManager.Core.LooseMods;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every sentence a mod row says comes back wrapped: proof it reads CoreStrings, not a
/// literal. Data the caller passes in (a folder, a mod name, a path) is never wrapped on its own, only the sentence
/// around it. Organised by surface: the "also in" line and its tooltip first.</summary>
public class ModRowsReadTheTableTests : IDisposable
{
    private static readonly string[] None = [];
    private static readonly HeldTree[] NoHeld = [];

    private static HeldTree[] Held(HeldReason reason, params string[] trees)
        => trees.Select(t => new HeldTree(t, reason)).ToArray();

    private static T Pseudo<T>(Func<T> build)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        return build();
    }

    // ---- ModTreesText: the "also in" line, its tooltip and the leftover status ----

    [Fact]
    public void Also_has_and_the_moving_tooltip_read_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(["r6/scripts", "r6/tweaks"], NoHeld, None));
        Assert.Equal("[Also has files in " + PseudoText.Plain("r6/scripts", "r6/tweaks") + "]", t.Line);
        Assert.Equal("[626 turns these on and off with the mod.]", t.Tooltip);
    }

    [Fact]
    public void Also_off_and_its_tooltip_read_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(None, NoHeld, ["r6/scripts"]));
        Assert.Equal("[Also turned off in r6/scripts]", t.Line);
        Assert.Equal("[626 turned these off with the mod. Turning it on puts them back.]", t.Tooltip);
    }

    [Fact]
    public void The_row_not_moved_tooltip_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(None, Held(HeldReason.RowNotMoved, "r6/scripts"), None));
        Assert.Equal("[Also has files in r6/scripts]", t.Line);
        Assert.Equal("[626 doesn't move this mod's files in these folders. They stay where they are, on or off.]",
            t.Tooltip);
    }

    [Fact]
    public void Held_in_an_unknown_folder_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(None, NoHeld, None, null, new TreeLeftover("disabled-trees/Mod", true)));
        Assert.Equal("[Some files are held in disabled-trees/Mod.]", t.Line);
        Assert.Equal("[626 can't tell which folders these came from.]", t.Tooltip);
    }

    [Fact]
    public void A_folder_626_couldnt_read_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(None, NoHeld, None, null, new TreeLeftover("disabled-trees/Mod", false)));
        Assert.Equal("[626 couldn't read disabled-trees/Mod.]", t.Line);
        Assert.Equal("[626 couldn't check whether this mod's other files are held here.]", t.Tooltip);
    }

    [Fact]
    public void Still_on_alone_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(None, NoHeld, None, ["r6/scripts", "r6/tweaks"]));
        Assert.Equal("[Files in " + PseudoText.Plain("r6/scripts", "r6/tweaks") + " are still on.]", t.Line);
        Assert.Equal("[These files didn't move when the mod was turned off. Turn it on and off again to move them.]",
            t.Tooltip);
    }

    [Fact]
    public void Held_plus_still_on_joins_two_bracketed_sentences_with_a_full_stop_between()
    {
        var t = Pseudo(() => ModTreesText.For(None, NoHeld, ["r6/scripts"], ["r6/tweaks"]));
        Assert.Equal("[[Also turned off in r6/scripts]. [Files in r6/tweaks are still on.]]", t.Line);
        Assert.Equal(PseudoText.Sentences("[626 turned these off with the mod. Turning it on puts them back.]",
            "[Files in r6/tweaks didn't move when the mod was turned off. Turn it on and off again to move them.]"),
            t.Tooltip);
    }

    [Fact]
    public void Cant_tell_all_and_some_read_the_table()
    {
        var all = Pseudo(() => ModTreesText.For(None, Held(HeldReason.Contested, "a", "b"), None));
        Assert.Equal("[Files in " + PseudoText.Plain("a", "b") + " stay where they are: 626 can't tell they belong only to this mod.]", all.Tooltip);

        var some = Pseudo(() => ModTreesText.For(["a"], Held(HeldReason.Protected, "a"), None));
        Assert.Equal(PseudoText.Sentences("[626 turns these on and off with the mod.]",
            "[Some files in a stay where they are: 626 can't tell they belong only to this mod.]"), some.Tooltip);
    }

    [Fact]
    public void Owned_all_and_some_read_the_table_at_one_and_two_folders()
    {
        var all1 = Pseudo(() => ModTreesText.For(None, Held(HeldReason.OwnedTree, "a"), None));
        Assert.Equal("[Files in a stay where they are: another tool manages that folder.]", all1.Tooltip);

        var all2 = Pseudo(() => ModTreesText.For(None, Held(HeldReason.OwnedTree, "a", "b"), None));
        Assert.Equal("[Files in " + PseudoText.Plain("a", "b") + " stay where they are: another tool manages those folders.]", all2.Tooltip);

        var some1 = Pseudo(() => ModTreesText.For(["a"], Held(HeldReason.OwnedTree, "a"), None));
        Assert.Equal(PseudoText.Sentences("[626 turns these on and off with the mod.]",
            "[Some files in a stay where they are: another tool manages that folder.]"), some1.Tooltip);

        var some2 = Pseudo(() => ModTreesText.For(["a", "b"], Held(HeldReason.OwnedTree, "a", "b"), None));
        Assert.Equal(PseudoText.Sentences("[626 turns these on and off with the mod.]",
            "[Some files in " + PseudoText.Plain("a", "b") + " stay where they are: another tool manages those folders.]"), some2.Tooltip);
    }

    [Fact]
    public void Both_reasons_each_get_their_own_bracketed_sentence()
    {
        var held = Held(HeldReason.Contested, "x").Concat(Held(HeldReason.OwnedTree, "y")).ToArray();
        var t = Pseudo(() => ModTreesText.For(None, held, None));
        Assert.Equal(PseudoText.Sentences("[Files in x stay where they are: 626 can't tell they belong only to this mod.]",
            "[Files in y stay where they are: another tool manages that folder.]"), t.Tooltip);
    }

    [Fact]
    public void The_held_leftover_on_an_empty_line_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.None.WithHeldLeftover("disabled-trees/Mod"));
        Assert.Equal("[Some files are held in disabled-trees/Mod.]", t.Line);
        Assert.Equal("[626 can't tell which folders these came from.]", t.Tooltip);
    }

    [Fact]
    public void The_held_leftover_after_a_line_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(["r6/scripts"], NoHeld, None).WithHeldLeftover("disabled-trees/Mod"));
        Assert.Equal("[[Also has files in r6/scripts]. [Some files are held in disabled-trees/Mod.]]", t.Line);
        Assert.Equal(PseudoText.Sentences("[626 turns these on and off with the mod.]", "[626 can't tell which folders these came from.]"),
            t.Tooltip);
    }

    [Fact]
    public void The_leftover_status_reads_the_table_with_the_name_and_path_unbracketed()
    {
        var held = Pseudo(() => ModTreesText.LeftoverStatus("Cool Mod", new TreeLeftover("disabled-trees/Cool", true)));
        Assert.Equal("[Cool Mod is on, but some of its files are still held in disabled-trees/Cool. "
            + "626 couldn't tell where they go.]", held);

        var unreadable = Pseudo(() => ModTreesText.LeftoverStatus("Cool Mod", new TreeLeftover("disabled-trees/Cool", false)));
        Assert.Equal("[Cool Mod is on, but 626 couldn't read disabled-trees/Cool to check for leftover files.]",
            unreadable);
    }

    // ---- library rows, loose rows and "Detected:" (fixtures follow ModRowsEnglishPinsTests) ----

    private const string Dash = "—";   // em-dash

    private readonly string _sandbox = Path.Combine(Path.GetTempPath(), "mmb-rowtable-" + Guid.NewGuid().ToString("N"));
    private string GameRootDir => Path.Combine(_sandbox, "game");
    private string DataDirPath => Path.Combine(_sandbox, "data");
    private string ModsDir => Path.Combine(GameRootDir, "scripts");

    public ModRowsReadTheTableTests()
    {
        Directory.CreateDirectory(Path.Combine(_sandbox, "game", "scripts"));
        Directory.CreateDirectory(Path.Combine(_sandbox, "data", "disabled"));
    }

    public void Dispose() { try { Directory.Delete(_sandbox, true); } catch { } }

    private GameEntry LibGame() => new()
    {
        Id = "rowtable",
        Engine = "custom",
        GameRoot = GameRootDir,
        DataDir = DataDirPath,
        FileExtensions = new[] { "lua" },
        ModLocations = new[] { new ModLocation("mods", "Mods", "scripts") },
    };

    private void Library(string name)
    {
        Directory.CreateDirectory(Path.Combine(ModsDir, name));
        File.WriteAllText(Path.Combine(ModsDir, name, "init.lua"), "-- library");
    }

    private void EnabledDependent(string name, string library)
        => File.WriteAllText(Path.Combine(ModsDir, name + ".lua"), $@"local c = require(""{library}"")");

    private void DisabledDependent(string name, string library)
    {
        var dir = Path.Combine(DataDirPath, "disabled", name);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, name + ".lua"), $@"local c = require(""{library}"")");
    }

    private string LibraryDescription(string name)
        => Pseudo(() => Assert.Single(ModListing.Resolve(LibGame()), m => m.Name == name && m.Class == "library").Description!);

    private const string HeadP = "[A shared library other mods load. 626 did not install this.]";
    private const string PlayVanilla = "To play without mods for a session, use Play vanilla";

    [Fact]
    public void A_library_in_use_by_one_mod_reads_the_table_with_the_name_unbracketed()
    {
        Library("_CatLib");
        EnabledDependent("overlay", "_CatLib");

        Assert.Equal(
            "[" + HeadP + " [1 mod that is on needs it (overlay) " + Dash + " turning it off would stop it loading. "
            + PlayVanilla + ", which steps everything aside together and puts it back afterwards.]]",
            LibraryDescription("_CatLib"));
    }

    [Fact]
    public void A_library_in_use_by_three_mods_reads_the_table_with_the_list_unbracketed()
    {
        Library("_CatLib");
        EnabledDependent("alpha", "_CatLib");
        EnabledDependent("bravo", "_CatLib");
        EnabledDependent("charlie", "_CatLib");

        Assert.Equal(
            "[" + HeadP + " [3 mods that are on need it (" + PseudoText.Plain("alpha", "bravo", "charlie") + ") " + Dash + " turning it off would stop all of them loading. "
            + PlayVanilla + ", which steps everything aside together and puts it back afterwards.]]",
            LibraryDescription("_CatLib"));
    }

    [Fact]
    public void A_library_idle_reads_the_table_at_one_and_two_dependents()
    {
        Library("_CatLib");
        DisabledDependent("overlay", "_CatLib");
        Assert.Equal(
            "[" + HeadP + " [Nothing that needs it is on right now " + Dash + " overlay would need it again when turned back on. Safe to switch off until then.]]",
            LibraryDescription("_CatLib"));

        DisabledDependent("bravo", "_CatLib");
        Assert.Equal(
            "[" + HeadP + " [Nothing that needs it is on right now " + Dash + " " + PseudoText.Plain("bravo", "overlay") + " would need it again when turned back on. Safe to switch off until then.]]",
            LibraryDescription("_CatLib"));
    }

    [Fact]
    public void A_library_nothing_declares_reads_the_table()
    {
        Library("mystery");

        Assert.Equal(
            "[" + HeadP + " [Nothing readable declares that it needs it, which is not the same as nothing needing it " + Dash
            + " a mod may load it in a way we can't see from its files. Left switched on for that reason. "
            + PlayVanilla + ".]]",
            LibraryDescription("mystery"));
    }

    [Fact]
    public void Loose_row_evidence_reads_the_table()
    {
        var asi = Pseudo(() => Assert.Single(LooseModScan.Detect(new[] { "Zipliner.asi" }, Array.Empty<string>())));
        Assert.Equal("[loose .asi in game root]", asi.Evidence);

        var anon = Pseudo(() => Assert.Single(LooseModScan.Detect(new[] { "version.dll" }, Array.Empty<string>())));
        Assert.Equal("[proxy loader DLL in game root]", anon.Evidence);
        Assert.Equal("version (ASI loader)", anon.Name);
    }

    [Fact]
    public void An_identified_loader_evidence_reads_the_table_around_its_own_bracketed_label()
    {
        var (label, evidence) = Pseudo(() => (
            LoaderIdentity.Label("dxgi.dll", "ReShade", "6.7.3.2148"),
            Assert.Single(LooseModScan.Detect(
                new[] { "dxgi.dll" }, Array.Empty<string>(), null, _ => ("ReShade", "6.7.3.2148"))).Evidence));

        Assert.Equal("[" + label + " " + Dash + " a loader in the game root]", evidence);
    }

    private GameEntry LooseGame(string id) => new()
    {
        Id = id, GameName = "Loose", Engine = "decima", GameRoot = GameRootDir,
        ModLocations = new[] { new ModLocation("mods", "mods", ".") },
        DataDir = DataDirPath,
    };

    [Fact]
    public void Detected_reads_the_table_on_a_loose_root_row_around_each_evidence_phrase()
    {
        File.WriteAllText(Path.Combine(GameRootDir, "Zipliner.asi"), "ZIP");
        File.WriteAllText(Path.Combine(GameRootDir, "version.dll"), "PROXY");

        var rows = Pseudo(() => LooseRootListing.List(LooseGame("rowtable-loose")));

        Assert.Equal("[Detected: [loose .asi in game root]]", Assert.Single(rows, r => r.Name == "Zipliner").Description);
        Assert.Equal("[Detected: [proxy loader DLL in game root]]",
            Assert.Single(rows, r => r.Name == "version (ASI loader)").Description);
    }

    [Fact]
    public void Detected_reads_the_table_on_a_direct_inject_row_with_the_data_unbracketed()
    {
        var rows = Pseudo(() => DirectInjectListing.List(FromSoftFixture.Build()));

        Assert.Equal("[Detected: dinput8.dll]", Assert.Single(rows, r => r.Name == DirectInject.LoaderName).Description);
        Assert.Equal("[Detected: " + Path.Combine("mods", "AdjustTheFov.dll") + "]",
            Assert.Single(rows, r => r.Name == "Adjust The Fov").Description);
    }

    [Fact]
    public void The_unrestorable_row_reads_the_table_with_the_holding_folder_unbracketed()
    {
        var game = LooseGame("rowtable-unrest");
        var corruptDir = Path.Combine(LooseRootListing.Holding(game), "brokenmod");
        Directory.CreateDirectory(corruptDir);
        File.WriteAllText(Path.Combine(corruptDir, "brokenmod.asi"), "held");
        File.WriteAllText(Path.Combine(corruptDir, "__626mod.json"), "{ this is not valid json");

        var broken = Pseudo(() => Assert.Single(LooseRootListing.List(game), r => LooseRootListing.IsUnrestorable(r)));

        Assert.Equal(
            "[Disabled, but its manifest (__626mod.json) is missing or unreadable " + Dash
            + " the launcher won't guess which files to restore. Move them back by hand from "
            + corruptDir + ", or re-disable a fresh copy.]",
            broken.Description);
    }

    // ---- BaseGameFiles: the game-file refusal ----

    [Fact]
    public void The_game_file_refusals_read_the_table()
    {
        Assert.Equal("[Skyrim.esm is part of the game, so 626 won't turn it off.]", Pseudo(() => BaseGameFiles.TurnOffRefusal("Skyrim.esm")));
        Assert.Equal("[Skyrim.esm is part of the game, so 626 won't remove it.]", Pseudo(() => BaseGameFiles.RemoveRefusal("Skyrim.esm")));
    }

    [Theory]
    [InlineData(false, "BaseGameFiles_TurnOffRefused", "Skyrim.esm is part of the game, so 626 won't turn it off.")]
    [InlineData(true, "BaseGameFiles_RemoveRefused", "Skyrim.esm is part of the game, so 626 won't remove it.")]
    public void The_game_file_exception_is_keyed_and_reads_the_table(bool remove, string key, string english)
    {
        var e = Pseudo(() => new BaseGameFileException("Skyrim.esm", remove));

        Assert.Equal("[" + english + "]", e.Message);
        Assert.Equal(key, e.TextKey);
        Assert.Equal(["Skyrim.esm"], e.TextArgs);
        Assert.Equal(english, e.EnglishMessage);
        Assert.Equal("Skyrim.esm", e.File);
        Assert.Equal("[" + english + "]", Pseudo(() => ErrorRemedy.Describe(e)));
        Assert.Equal(english, Pseudo(() => ErrorRemedy.DescribeEnglish(e)));
    }

    [Fact]
    public void The_uninstall_refusal_on_a_game_file_row_reads_the_table_and_keeps_its_english()
    {
        var mod = new Mod { Name = "Skyrim", IsBase = true, Files = new List<string> { "Data/Skyrim.esm" } };

        var refusal = Assert.IsType<UninstallRefusal>(Pseudo(() => ModUninstall.Refusal(ModListingMechanism(), mod)));

        Assert.Equal("[Skyrim.esm is part of the game, so 626 won't remove it.]", refusal.Message);
        Assert.Equal("BaseGameFiles_RemoveRefused", refusal.TextKey);
        Assert.Equal("Skyrim.esm is part of the game, so 626 won't remove it.", Pseudo(() => refusal.EnglishMessage));
    }

    private static ListingMechanism ModListingMechanism() => ListingMechanism.Scanner;
}
