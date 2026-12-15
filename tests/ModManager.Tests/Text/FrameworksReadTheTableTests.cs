using ModManager.Core;
using ModManager.Core.Frameworks;
using ModManager.Core.LooseMods;
using ModManager.Core.Persistence;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every Frameworks sentence comes back wrapped: proof it reads CoreStrings, not a
/// literal. Names code matches (a catalog name, a component name) are data, never wrapped.</summary>
public class FrameworksReadTheTableTests
{
    private const string Dash = "—";

    // ---- FrameworkDeps -------------------------------------------------------------------------

    [Fact]
    public void Every_catalog_note_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var catalog = FrameworkDeps.Catalog;
        Assert.Equal(6, catalog.Count);
        foreach (var dep in catalog)
        {
            Assert.StartsWith("[", dep.Note);
            Assert.EndsWith("]", dep.Note);
        }
        Assert.Equal("[Stardew Valley mod loader. Required for any folder mod under Mods/ with a manifest.json.]",
            catalog.Single(d => d.Name == "SMAPI").Note);
    }

    [Fact]
    public void A_language_set_after_the_catalog_was_first_read_still_applies()
    {
        // Review Focus 1: read once under invariant, then under a translated table. Not frozen at first touch.
        var first = FrameworkDeps.Catalog.Single(d => d.Name == "SMAPI").Note;
        Assert.DoesNotContain("[", first);

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var second = FrameworkDeps.Catalog.Single(d => d.Name == "SMAPI").Note;
        Assert.Equal("[" + first + "]", second);
    }

    [Fact]
    public void Names_code_matches_survive_a_translated_table()
    {
        // Review Focus 2.
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var names = FrameworkDeps.Catalog.Select(d => d.Name).ToArray();
        Assert.Contains("Mod Engine 2", names);
        Assert.Contains("UE4SS", names);

        var missing = new[] { Pick("Mod Engine 2"), Pick("Elden Mod Loader") };
        var shown = FrameworkApplicability.ForStrip("fromsoft", missing, neededByRows: new[] { "Elden Mod Loader" });
        Assert.Equal(new[] { "Elden Mod Loader" }, shown.Select(d => d.Name));

        var root = TestSupport.TempDir("fw-pseudo-stale-");
        Put(root, "R5/Binaries/Win64/R5-Win64-Shipping.exe", new DateTime(2026, 8, 17, 12, 0, 0, DateTimeKind.Utc), 8192);
        Put(root, "R5/Binaries/Win64/ue4ss/UE4SS.dll", new DateTime(2025, 3, 10, 12, 0, 0, DateTimeKind.Utc));
        Put(root, "R5/Binaries/Win64/dwmapi.dll", new DateTime(2025, 3, 10, 12, 0, 0, DateTimeKind.Utc));
        var game = new GameEntry
        {
            Id = "g", GameName = "Test", Engine = "ue-pak", GameRoot = root,
            ModLocations = new[] { new ModLocation("mods", "mods", "R5/Content/Paks/~mods") },
            GroupingRule = "filename_no_ext", FileExtensions = new[] { "pak" },
            DataDir = Path.Combine(root, "_data"),
        };
        Assert.Equal("UE4SS", Assert.Single(StaleLoaders.Find(Scanner.GameContext(game)).Loaders).Name);
    }

    private static FrameworkDep Pick(string name) => FrameworkDeps.Catalog.Single(d => d.Name == name);

    private static void Put(string root, string rel, DateTime utc, int bytes = 1)
    {
        var p = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, new byte[bytes]);
        File.SetLastWriteTimeUtc(p, utc);
    }

    [Fact]
    public void Describe_reads_the_table_for_present_and_missing()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var dep = Pick("UE4SS");
        Assert.Equal("[UE4SS " + Dash + " " + PseudoText.Plain("[runtime present]", "[loader missing]") + "]",
            new FrameworkPresence(dep, new[] { dep.Components[0] }, new[] { dep.Components[1] }).Describe());
    }

    // ---- FrameworkUsage ------------------------------------------------------------------------

    private static string Install(string? ini)
    {
        var root = Path.Combine(TestSupport.TempDir("mmb-fw-usage-pseudo-"), "R5", "Binaries", "Win64");
        var ue = Path.Combine(root, "ue4ss");
        Directory.CreateDirectory(Path.Combine(ue, "Mods"));
        if (ini is not null) File.WriteAllText(Path.Combine(ue, "UE4SS-settings.ini"), ini);
        return root;
    }

    [Fact]
    public void Usage_with_the_console_off_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var root = Install("[General]\nHotReloadKey = F5\n[Debug]\nConsoleEnabled = 0\n");
        Assert.Equal(new[]
        {
            "[UE4SS loads with the game " + Dash + " just launch it normally. There's no separate .exe to run.]",
            "[Hot-reload Lua mods in-game: Ctrl + F5.]",
            "[Debug console: off " + Dash + " enable ConsoleEnabled in ue4ss/UE4SS-settings.ini to turn it on.]",
            "[Mods go in: " + Path.Combine(root, "ue4ss", "Mods") + "]",
        }, FrameworkUsage.Describe("ue4ss", root).Lines.ToArray());
    }

    [Fact]
    public void Usage_with_the_console_on_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var root = Install("[Debug]\nConsoleEnabled = 1\n");
        Assert.Equal("[Debug console: on " + Dash + " it opens with the game.]",
            FrameworkUsage.Describe("ue4ss", root).Lines[2]);
    }

    [Fact]
    public void Usage_for_an_unknown_framework_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(new[] { "[Installed at: X]" }, FrameworkUsage.Describe("smapi", "X").Lines.ToArray());
    }

    // ---- FrameworkRegistry ---------------------------------------------------------------------

    [Fact]
    public void The_registry_messages_read_the_table_and_the_log_stays_english()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var data = TestSupport.TempDir("mmb-fw-reg-pseudo-");

        var missing = Assert.ThrowsAny<FileNotFoundException>(() => FrameworkRegistry.Uninstall(data, "ghost", data));
        Assert.Equal("[No install manifest for framework 'ghost'.]", missing.Message);
        Assert.Equal("No install manifest for framework 'ghost'.", CoreTextLog.English(missing));
        Assert.Equal("[No install manifest for framework 'ghost'.]",
            Assert.ThrowsAny<FileNotFoundException>(() => FrameworkRegistry.Disable(data, "ghost")).Message);
        Assert.Equal("[No install manifest for framework 'ghost'.]",
            Assert.ThrowsAny<FileNotFoundException>(() => FrameworkRegistry.Enable(data, "ghost")).Message);

        var fwDir = Path.Combine(data, "frameworks", "ghost");
        Directory.CreateDirectory(fwDir);
        File.WriteAllText(Path.Combine(fwDir, "install.json"), "null");
        Assert.Equal("[Couldn't parse manifest for 'ghost'.]",
            Assert.ThrowsAny<CoreInvalidDataException>(() => FrameworkRegistry.Uninstall(data, "ghost", data)).Message);
        Assert.Equal("[Couldn't parse manifest for 'ghost'.]",
            Assert.ThrowsAny<CoreInvalidDataException>(() => FrameworkRegistry.Disable(data, "ghost")).Message);
        Assert.Equal("[Couldn't parse manifest for 'ghost'.]",
            Assert.ThrowsAny<CoreInvalidDataException>(() => FrameworkRegistry.Enable(data, "ghost")).Message);
    }

    // ---- LoaderIdentity, ProxyLoaderRows, Ue4ssBuiltins, BepInExPlugins -------------------------

    [Fact]
    public void LoaderIdentity_reads_the_table_on_every_branch()
    {
        // Review Focus 1: read once under invariant, then under a translated table. Not frozen at first touch.
        var first = LoaderIdentity.Consequence("dxgi.dll", "ReShade");
        Assert.DoesNotContain("[", first);

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(PseudoText.Sentences("[\"dxgi.dll\" is ReShade.]", "[ReShade and any addons that ride on it will not load.]"),
            LoaderIdentity.Consequence("dxgi.dll", "ReShade"));
        Assert.Equal(PseudoText.Sentences("[\"version.dll\" is DLSS Enabler.]", "[DLSS and frame generation will not be available.]"),
            LoaderIdentity.Consequence("version.dll", "DLSS Enabler"));
        Assert.Equal(PseudoText.Sentences("[\"a.dll\" is Ultimate ASI Loader.]", "[Every .asi plugin in the game folder will not load.]"),
            LoaderIdentity.Consequence("a.dll", "Ultimate ASI Loader"));
        Assert.Equal(PseudoText.Sentences("[\"b.dll\" is ASI Loader.]", "[Every .asi plugin in the game folder will not load.]"),
            LoaderIdentity.Consequence("b.dll", "ASI Loader"));
        Assert.Equal(PseudoText.Sentences("[\"c.dll\" is REFramework.]", "[Anything that rides on it will stop loading.]"),
            LoaderIdentity.Consequence("c.dll", "REFramework"));
        Assert.Equal("[\"version.dll\" is a loader other mods ride on. Several different loaders ship under this filename, so 626 can't tell which one this is from the file alone " + Dash + " anything depending on it will stop loading.]",
            LoaderIdentity.Consequence("version.dll", null));
        Assert.Equal("[version.dll (loader)]", LoaderIdentity.Label("version.dll", null, null));
        Assert.Equal("[dxgi.dll " + Dash + " ReShade]", LoaderIdentity.Label("dxgi.dll", "ReShade", null));
    }

    [Fact]
    public void Proxy_loader_rows_read_the_table_and_known_names_survive()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var unknown = Assert.Single(ProxyLoaderRows.Build(new[] { "dinput8.dll" }, null, null));
        Assert.Equal("[dinput8.dll " + Dash + " mod loader]", unknown.DisplayName);
        Assert.Equal("[Loaded into the game by Windows on every start. 626 did not install this " + Dash + " several different loaders ship under this filename, so it can't be named from the file alone. Turning it off steps the file aside; mods that ride on it will stop loading.]",
            unknown.Description);
        var eml = Assert.Single(ProxyLoaderRows.Build(new[] { "dinput8.dll" }, null, null, new[] { "mod_loader_config.ini" }));
        Assert.Equal("Elden Mod Loader (dinput8.dll)", eml.DisplayName);
        Assert.Equal("[Elden Mod Loader " + Dash + " loaded into the game by Windows on every start, and what the mods here ride on. 626 did not install this, so it isn't tracked for updates. Turning it off steps the file aside; every mod that needs it will stop loading.]",
            eml.Description);
    }

    [Fact]
    public void Ue4ss_builtin_descriptions_read_the_table_and_a_later_language_applies()
    {
        // Review Focus 1.
        var first = Ue4ssBuiltins.Lookup("ConsoleEnablerMod")!;
        Assert.Equal("Enables the in-game Unreal console. Ships with UE4SS.", first.Description);

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var second = Ue4ssBuiltins.Lookup("ConsoleEnablerMod")!;
        Assert.Equal("Console Enabler", second.Title);
        Assert.Equal("[Enables the in-game Unreal console. Ships with UE4SS.]", second.Description);
        foreach (var folder in new[] { "BPModLoaderMod", "BPML_GenericFunctions", "ConsoleCommandsMod", "CheatManagerEnablerMod",
                     "LineTraceMod", "SplitScreenMod", "Keybinds", "ActorDumperMod", "jsbLuaProfilerMod", "shared" })
        {
            var d = Ue4ssBuiltins.Lookup(folder)!.Description;
            Assert.StartsWith("[", d);
            Assert.EndsWith("]", d);
        }
    }

    [Fact]
    public void BepInEx_the_disabled_copy_refusal_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var d = TestSupport.TempDir("mmb-fw-bep-pseudo-");
        File.WriteAllText(Path.Combine(d, "A.dll"), "NEW");
        File.WriteAllText(Path.Combine(d, "A.dll.disabled"), "OLD");
        var e = Assert.ThrowsAny<IOException>(() => BepInExPlugins.SetEnabled(d, "A", false));
        Assert.Equal("[\"A\" already has a disabled copy " + Dash + " resolve it first.]", e.Message);
        Assert.Equal("\"A\" already has a disabled copy " + Dash + " resolve it first.", CoreTextLog.English(e));
    }

    // ---- LoadOrderSupport and PluginOrderRules ---------------------------------------------------

    private static LoadOrderUndoItem Free(string from, string to) => new("mods", from, to, new[] { "d" }, Collision: false);
    private static LoadOrderUndoItem Collides(string from, string to) => new("mods", from, to, new[] { "d" }, Collision: true, Taken: to);
    private static LoadOrderUndoItem Mirrored(string from, string to) => new("mods", from, to, new[] { "d" }, Collision: false, MirrorHeldBy: "Vortex");
    private static readonly LoadOrderSupport PrefixSupport = new(LoadOrderMechanism.PrefixRename, null);
    private static readonly (string, string)[] NoLeft = Array.Empty<(string, string)>();

    [Fact]
    public void LoadOrder_the_two_reasons_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.StartsWith("[626 arranges plugins through Plugins.txt", LoadOrderSupport.BethesdaReason);
        Assert.EndsWith("finding them.]", LoadOrderSupport.BethesdaReason);
        Assert.Equal("[Load order doesn't apply to these mods " + Dash + " they load independently.]", LoadOrderSupport.IndependentReason);
        Assert.Equal(LoadOrderSupport.IndependentReason,
            new LoadOrderApplyResult(new LoadOrderSupport(LoadOrderMechanism.NotSupported, null), 0, NoLeft, false).Describe());
    }

    [Fact]
    public void LoadOrder_the_scanner_throw_is_keyed_and_reads_the_table()
    {
        var e = new CoreInvalidOperationException("LoadOrder_BethesdaReason", []);
        Assert.Equal(LoadOrderSupport.BethesdaReason, CoreTextLog.English(e));
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(LoadOrderSupport.BethesdaReason,
            new CoreInvalidOperationException("LoadOrder_BethesdaReason", []).Message);
    }

    [Fact]
    public void LoadOrder_the_stuck_sentence_reads_the_table_per_branch()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[1 file carries 626's load-order prefix, but its original name is taken; see the status for which.]",
            new LoadOrderUndoPlan(new[] { Collides("0010__A.esp", "A.esp") }).Describe(true));
        Assert.Equal("[2 files carry 626's load-order prefix, but their original names are taken; see the status for which.]",
            new LoadOrderUndoPlan(new[] { Collides("0010__A.esp", "A.esp"), Collides("0020__B.esp", "B.esp") }).Describe(true));
        Assert.Equal("[1 file carries 626's load-order prefix, but 626 can't safely put its original name back; see the status for which.]",
            new LoadOrderUndoPlan(new[] { Mirrored("0010__A.pak", "A.pak") }).Describe(false));
        Assert.Equal("[2 files carry 626's load-order prefix, but 626 can't safely put their original names back; see the status for which.]",
            new LoadOrderUndoPlan(new[] { Mirrored("0010__A.pak", "A.pak"), Mirrored("0020__B.pak", "B.pak") }).Describe(false));
    }

    [Fact]
    public void LoadOrder_the_prefix_and_applied_lines_read_the_table_per_branch()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[1 plugin carries a load-order prefix from 626.]", new LoadOrderUndoPlan(new[] { Free("0010__A.esp", "A.esp") }).Describe(true));
        Assert.Equal("[2 plugins carry a load-order prefix from 626.]",
            new LoadOrderUndoPlan(new[] { Free("0010__A.esp", "A.esp"), Free("0020__B.esm", "B.esm") }).Describe(true));
        Assert.Equal("[1 file carries a load-order prefix from 626.]", new LoadOrderUndoPlan(new[] { Free("0010__A.bsa", "A.bsa") }).Describe(true));
        Assert.Equal("[2 files carry a load-order prefix from 626.]",
            new LoadOrderUndoPlan(new[] { Free("0010__A.esp", "A.esp"), Free("0020__A.bsa", "A.bsa") }).Describe(true));
        Assert.Equal("[Load order applied by renaming 1 file. Undo puts the original name back.]",
            new LoadOrderUndoPlan(new[] { Free("0010__A.pak", "A.pak") }).Describe(false));
        Assert.Equal("[Load order applied by renaming 2 files. Undo puts the original names back.]",
            new LoadOrderUndoPlan(new[] { Free("0010__A.pak", "A.pak"), Free("0020__B.pak", "B.pak") }).Describe(false));
    }

    [Fact]
    public void LoadOrder_the_undo_result_reads_the_table_per_branch()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var none = Array.Empty<LoadOrderUndoItem>();
        var noFail = Array.Empty<(string File, string Error)>();
        Assert.Equal("[No files carry 626's load-order prefix.]", new LoadOrderUndoResult(0, none, noFail, false).Describe());
        Assert.Equal("[Removed 626's prefix from 1 file.]", new LoadOrderUndoResult(1, none, noFail, false).Describe());
        Assert.Equal("[Removed 626's prefix from 4 files.]", new LoadOrderUndoResult(4, none, noFail, false).Describe());
        Assert.Equal("[626 left this as it is: [0010__A.esp ([A.esp already exists])].]",
            new LoadOrderUndoResult(0, new[] { Collides("0010__A.esp", "A.esp") }, noFail, false).Describe());
        Assert.Equal("[626 left these as they are: " + PseudoText.Plain("[0010__A.esp ([A.esp already exists])]", "[0020__B.pak ([a mirror folder is managed by Vortex])]") + ".]",
            new LoadOrderUndoResult(0, new[] { Collides("0010__A.esp", "A.esp"), Mirrored("0020__B.pak", "B.pak") }, noFail, false).Describe());
    }

    [Fact]
    public void LoadOrder_the_apply_result_reads_the_table_per_branch()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[626 didn't apply the load order: " + PseudoText.Plain("[A (x.)]", "[B (y)]") + ".]",
            new LoadOrderApplyResult(PrefixSupport, 0, new[] { ("A", "x."), ("B", "y") }, false).Describe());
        Assert.Equal("[Load order applied.]", new LoadOrderApplyResult(PrefixSupport, 3, NoLeft, true).Describe());
        Assert.Equal("[Load order applied. 626 left this mod as it is: [A (x)].]",
            new LoadOrderApplyResult(PrefixSupport, 1, new[] { ("A", "x") }, true).Describe());
        Assert.Equal("[Load order applied. 626 left these mods as they are: " + PseudoText.Plain("[A (x)]", "[B (y)]") + ".]",
            new LoadOrderApplyResult(PrefixSupport, 1, new[] { ("A", "x"), ("B", "y") }, true).Describe());
    }

    [Fact]
    public void PluginOrder_the_two_refusals_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[Mod.esp is a regular plugin, so it loads after every master. 626 won't place it above Base.esm.]",
            ModManager.Core.Plugins.PluginOrderRules.GroupRefusal("Mod.esp", "Base.esm"));
        Assert.Equal("[Mod.esp needs Base.esm, so it has to load after it. 626 won't move it above Base.esm.]",
            ModManager.Core.Plugins.PluginOrderRules.MasterRefusal("Mod.esp", "Base.esm"));
    }

    [Fact]
    public void PluginsTxt_the_refusals_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[Launch the game once first, so it creates its plugin list.]", ModManager.Core.Plugins.PluginsTxtFile.NoFileMessage);
        Assert.Equal("[626 can't list \"Caf\u00e9.esp\" in Plugins.txt yet: its name has characters outside plain English letters and numbers.]",
            ModManager.Core.Plugins.PluginsTxt.UnsafeNameMessage("Caf\u00e9.esp"));
        Assert.Equal("[Close Skyrim Test first. It rewrites its plugin list when it exits, and that would undo this change.]",
            ModManager.Core.Plugins.PluginsTxtSync.RunningMessage("Skyrim Test"));
        Assert.Equal("[Close the game first. It rewrites its plugin list when it exits, and that would undo this change.]",
            ModManager.Core.Plugins.PluginsTxtSync.RunningMessage(null));
        Assert.Equal("[Close the game first. It rewrites its plugin list when it exits, and that would undo this change.]",
            ModManager.Core.Plugins.PluginsTxtSync.RunningMessage("  "));
    }
}
