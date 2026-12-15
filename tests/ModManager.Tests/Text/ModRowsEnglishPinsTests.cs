using ModManager.Core;
using ModManager.Core.LooseMods;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The mod row sentences, pinned whole in English before PR 8a moves any of them into the table. Tests run under
/// the invariant culture (CultureTestEnvironment), so the English table and these literals are the same. Every dash in
/// these sentences is an em-dash (U+2014), copied from the source. The second half pins what stays English under the pseudo
/// table with de-DE: the ASI loader row name, and the game-file refusal read through the English entry points.</summary>
public class ModRowsEnglishPinsTests : IDisposable
{
    private const string Dash = "—";   // em-dash

    private const string Head = "A shared library other mods load. 626 did not install this.";

    private readonly string _sandbox = Path.Combine(Path.GetTempPath(), "mmb-rowpins-" + Guid.NewGuid().ToString("N"));
    private readonly string _gameRoot;
    private readonly string _dataDir;
    private readonly string _mods;
    private readonly string _held;

    public ModRowsEnglishPinsTests()
    {
        _gameRoot = Path.Combine(_sandbox, "game");
        _dataDir = Path.Combine(_sandbox, "data");
        _mods = Path.Combine(_gameRoot, "scripts");
        _held = Path.Combine(_dataDir, "disabled");
        Directory.CreateDirectory(_mods);
        Directory.CreateDirectory(_held);
    }

    public void Dispose() { try { Directory.Delete(_sandbox, true); } catch { } }

    // ---------- library rows (fixtures copied from LibraryRowStateTests) ----------

    private GameEntry Game() => new()
    {
        Id = "rowpins",
        Engine = "custom",
        GameRoot = _gameRoot,
        DataDir = _dataDir,
        FileExtensions = new[] { "lua" },
        ModLocations = new[] { new ModLocation("mods", "Mods", "scripts") },
    };

    private void Library(string name)
    {
        Directory.CreateDirectory(Path.Combine(_mods, name));
        File.WriteAllText(Path.Combine(_mods, name, "init.lua"), "-- library");
    }

    private void EnabledDependent(string name, string library)
        => File.WriteAllText(Path.Combine(_mods, name + ".lua"), $@"local c = require(""{library}"")");

    private void DisabledDependent(string name, string library)
    {
        var dir = Path.Combine(_held, name);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, name + ".lua"), $@"local c = require(""{library}"")");
    }

    private string LibraryDescription(string name)
        => Assert.Single(ModListing.Resolve(Game()), m => m.Name == name && m.Class == "library").Description!;

    [Fact]
    public void A_library_in_use_by_one_mod_reads_whole()
    {
        Library("_CatLib");
        EnabledDependent("overlay", "_CatLib");

        Assert.Equal(
            Head + " 1 mod that is on needs it (overlay) " + Dash + " turning it off would stop it loading. "
            + "To play without mods for a session, use Play vanilla, which steps everything aside together and puts it back afterwards.",
            LibraryDescription("_CatLib"));
    }

    [Fact]
    public void A_library_in_use_by_three_mods_reads_whole_with_the_list_in_order()
    {
        Library("_CatLib");
        EnabledDependent("alpha", "_CatLib");
        EnabledDependent("bravo", "_CatLib");
        EnabledDependent("charlie", "_CatLib");

        Assert.Equal(
            Head + " 3 mods that are on need it (alpha, bravo, charlie) " + Dash + " turning it off would stop all of them loading. "
            + "To play without mods for a session, use Play vanilla, which steps everything aside together and puts it back afterwards.",
            LibraryDescription("_CatLib"));
    }

    [Fact]
    public void A_library_idle_with_one_dependent_reads_whole()
    {
        Library("_CatLib");
        DisabledDependent("overlay", "_CatLib");

        Assert.Equal(
            Head + " Nothing that needs it is on right now " + Dash + " overlay would need it again when turned back on. Safe to switch off until then.",
            LibraryDescription("_CatLib"));
    }

    [Fact]
    public void A_library_idle_with_two_dependents_reads_whole_with_the_list()
    {
        Library("_CatLib");
        DisabledDependent("alpha", "_CatLib");
        DisabledDependent("bravo", "_CatLib");

        Assert.Equal(
            Head + " Nothing that needs it is on right now " + Dash + " alpha, bravo would need it again when turned back on. Safe to switch off until then.",
            LibraryDescription("_CatLib"));
    }

    [Fact]
    public void A_library_nothing_declares_reads_whole()
    {
        Library("mystery");

        Assert.Equal(
            Head + " Nothing readable declares that it needs it, which is not the same as nothing needing it " + Dash
            + " a mod may load it in a way we can't see from its files. Left switched on for that reason. "
            + "To play without mods for a session, use Play vanilla.",
            LibraryDescription("mystery"));
    }

    // ---------- loose scan evidence ----------

    [Fact]
    public void A_loose_extension_row_states_its_evidence_whole()
    {
        var asi = Assert.Single(LooseModScan.Detect(new[] { "Zipliner.asi" }, Array.Empty<string>()));
        var addon = Assert.Single(LooseModScan.Detect(new[] { "Toggler.addon64" }, Array.Empty<string>()));

        Assert.Equal("loose .asi in game root", asi.Evidence);
        Assert.Equal("loose .addon64 in game root", addon.Evidence);
    }

    [Fact]
    public void An_identified_loader_states_its_evidence_whole()
    {
        var row = Assert.Single(LooseModScan.Detect(
            new[] { "dxgi.dll" }, Array.Empty<string>(), null, _ => ("ReShade", "6.7.3.2148")));

        Assert.Equal(LoaderIdentity.Label("dxgi.dll", "ReShade", "6.7.3.2148") + " " + Dash + " a loader in the game root", row.Evidence);
        Assert.Contains("ReShade", row.Evidence);
        Assert.EndsWith(" " + Dash + " a loader in the game root", row.Evidence);
    }

    // ---------- the whole description of a loose root row, and of a direct-inject row ----------

    [Fact]
    public void A_loose_root_row_reads_Detected_then_the_evidence_whole()
    {
        File.WriteAllText(Path.Combine(_gameRoot, "Zipliner.asi"), "ZIP");
        File.WriteAllText(Path.Combine(_gameRoot, "version.dll"), "PROXY");
        var game = new GameEntry
        {
            Id = "rowpins-loose", GameName = "Loose", Engine = "decima", GameRoot = _gameRoot,
            ModLocations = new[] { new ModLocation("mods", "mods", ".") },
            DataDir = _dataDir,
        };

        var rows = LooseRootListing.List(game);

        Assert.Equal("Detected: loose .asi in game root", Assert.Single(rows, r => r.Name == "Zipliner").Description);
        Assert.Equal("Detected: proxy loader DLL in game root", Assert.Single(rows, r => r.Name == "version (ASI loader)").Description);
    }

    [Fact]
    public void A_direct_inject_row_reads_Detected_then_the_evidence_whole()
    {
        var game = FromSoftFixture.Build();

        var rows = DirectInjectListing.List(game);

        var loader = Assert.Single(rows, r => r.Name == DirectInject.LoaderName);
        Assert.Equal("Detected: dinput8.dll", loader.Description);
        Assert.Equal("Detected: " + Path.Combine("mods", "AdjustTheFov.dll"),
            Assert.Single(rows, r => r.Name == "Adjust The Fov").Description);
    }

    [Fact]
    public void The_unrestorable_row_reads_whole_with_the_holding_folder()
    {
        var game = new GameEntry
        {
            Id = "rowpins-unrest", GameName = "Unrest", Engine = "decima", GameRoot = _gameRoot,
            ModLocations = new[] { new ModLocation("mods", "mods", ".") },
            DataDir = _dataDir,
        };
        var corruptDir = Path.Combine(LooseRootListing.Holding(game), "brokenmod");
        Directory.CreateDirectory(corruptDir);
        File.WriteAllText(Path.Combine(corruptDir, "brokenmod.asi"), "held");
        File.WriteAllText(Path.Combine(corruptDir, "__626mod.json"), "{ this is not valid json");

        var broken = Assert.Single(LooseRootListing.List(game), r => LooseRootListing.IsUnrestorable(r));

        Assert.Equal(
            "Disabled, but its manifest (__626mod.json) is missing or unreadable " + Dash
            + " the launcher won't guess which files to restore. Move them back by hand from "
            + corruptDir + ", or re-disable a fresh copy.",
            broken.Description);
    }

    // ---------- stays English under the pseudo table with de-DE ----------

    [Fact]
    public void The_ASI_loader_row_name_stays_English_under_the_pseudo_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var identified = LooseModScan.Detect(
            new[] { "version.dll" }, Array.Empty<string>(), null, _ => ("DLSS Enabler", "4.5.2.2"));
        var anonymous = LooseModScan.Detect(new[] { "version.dll" }, Array.Empty<string>());

        Assert.Equal("version (ASI loader)", Assert.Single(identified).Name);
        Assert.Equal("version (ASI loader)", Assert.Single(anonymous).Name);
    }

    [Theory]
    [InlineData(false, "Skyrim.esm is part of the game, so 626 won't turn it off.")]
    [InlineData(true, "Skyrim.esm is part of the game, so 626 won't remove it.")]
    public void A_game_file_refusal_reads_English_through_the_English_entry_points(bool remove, string english)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var ex = new BaseGameFileException("Skyrim.esm", remove);   // built INSIDE the scope

        Assert.Equal(english, CoreTextLog.English(ex));
        Assert.Equal(english, ErrorRemedy.DescribeEnglish(ex));
        Assert.Equal("Skyrim.esm", ex.File);
    }

    [Fact]
    public void The_uninstall_refusal_for_a_game_file_has_the_English_message()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var mod = new Mod { Name = "Skyrim", IsBase = true, Files = new List<string> { "Data/Skyrim.esm" } };

        var refusal = Assert.IsType<UninstallRefusal>(ModUninstall.Refusal(ListingMechanism.Scanner, mod));

        Assert.Equal(UninstallBlock.GameFile, refusal.Kind);
        Assert.Equal("Skyrim.esm is part of the game, so 626 won't remove it.", refusal.EnglishMessage);
    }
}
