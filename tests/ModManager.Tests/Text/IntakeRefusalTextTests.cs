using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English a person reads from the drop router, the tree-holding refusals and Scanner's plain refusals,
/// pinned in full before those sentences moved into the table (L2 PR 2b, Task 3), then proved to read it. Each
/// pin passed against the literals; none may change to pass.</summary>
public class IntakeRefusalTextTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-intake-text-");
    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    // ---------- fixtures ----------

    private GameEntry DropGame(string engine = "ue-pak", string? me2Config = null, string modPath = "Mods")
    {
        var gameRoot = Path.Combine(_root, "game");
        Directory.CreateDirectory(Path.Combine(gameRoot, modPath));
        return new GameEntry
        {
            Id = "g", GameName = "G", Engine = engine, GameRoot = gameRoot, DataDir = Path.Combine(_root, "data"),
            ModLocations = new List<ModLocation> { new("mods", "Mods", modPath) },
            FileExtensions = new List<string> { "pak" },
            ModEngineConfig = me2Config,
        };
    }

    private string Zip(string name, params (string, string)[] entries)
    {
        var p = Path.Combine(_root, name);
        TestSupport.WriteZip(p, entries);
        return p;
    }

    private GameContext HoldCtx() => new()
    {
        Game = new GameEntry { Id = "test", GameName = "Test Game", GameRoot = _root },
        GameRoot = _root,
        DataDir = Path.Combine(_root, "_data"),
        DisabledRoot = Path.Combine(_root, "_data", "disabled"),
        ProfilesDir = Path.Combine(_root, "_data", "profiles"),
        SavesDir = Path.Combine(_root, "_data", "saves"),
        ClassificationPath = Path.Combine(_root, "_data", "classification.json"),
        MetadataPath = Path.Combine(_root, "_data", "metadata.json"),
        LoadOrderPath = Path.Combine(_root, "_data", "loadorder.json"),
        DeclaredExts = new[] { "pak" },
        Exts = new[] { "pak" },
        FileRe = new System.Text.RegularExpressions.Regex(".*"),
        Locations = Array.Empty<ModLocationCtx>(),
        GroupingRule = "",
        ScanSubfolders = "",
    };

    private GameContext PakGame(string name, ModLocation loc)
        => Scanner.GameContext(new GameEntry
        {
            Id = name, GameName = name, Engine = "ue-pak", GameRoot = Path.Combine(_root, name),
            DataDir = Path.Combine(_root, "data-" + name),
            FileExtensions = new[] { "pak" }, GroupingRule = "filename_no_ext",
            ModLocations = new[] { loc },
        });

    private (string mods, string mirror, GameContext c) Mirrored(string name, string markerFile)
    {
        var root = Path.Combine(_root, name);
        var mods = Path.Combine(root, "mods");
        var mirror = Path.Combine(root, "server");
        Directory.CreateDirectory(mods);
        Directory.CreateDirectory(mirror);
        File.WriteAllText(Path.Combine(mirror, markerFile), "{}");
        File.WriteAllText(Path.Combine(mods, "A.pak"), "A");
        File.WriteAllText(Path.Combine(mirror, "A.pak"), "A");
        return (mods, mirror, PakGame(name, new ModLocation("mods", "mods", "mods") { Mirrors = new[] { "server" } }));
    }

    private static string LongRisky() => new string('a', 300) + ".";

    private const string NoLocation = "No mod location configured for this game.";

    // ---------- the drop router ----------

    [Fact]
    public void A_framework_with_no_project_subfolder_reads_in_full()
    {
        var drop = Zip("UE4SS.zip", ("dwmapi.dll", "x"), ("ue4ss/UE4SS.dll", "x"), ("ue4ss/UE4SS-settings.ini", "x"));
        var item = Assert.Single(DropRouter.Plan(Scanner.GameContext(DropGame(modPath: "Content/Paks/~mods")), new[] { drop }).Items);
        Assert.Equal(DropRoute.Framework, item.Route);
        Assert.Equal("Couldn't install UE4SS: no project subfolder found in the game's mod locations. "
                     + "Re-scan the game's mod folders and try again.", item.Problem);
    }

    [Fact]
    public void A_lua_mod_with_no_owned_ue4ss_reads_in_full()
    {
        var drop = Zip("Lua.zip", ("R5ModSettings/Scripts/main.lua", "x"));
        var item = Assert.Single(DropRouter.Plan(Scanner.GameContext(DropGame()), new[] { drop }).Items);
        Assert.Equal(DropRoute.Ue4ssLua, item.Route);
        Assert.Equal("A UE4SS Lua mod, but 626 doesn't manage this game's UE4SS, so it can't be installed here. "
                     + "Install it into UE4SS's Mods folder by hand.", item.Problem);
    }

    private const string Me2English =
        "For Mod Engine 2 games, place the mod's folder under the ME2 'mod' folder, then add it in the config. Auto-install is coming.";

    private const string LuaNotInstalled =
        "A UE4SS Lua mod, but 626 doesn't manage this game's UE4SS (the UE4SS in this drop was not installed).";

    [Fact]
    public void The_agents_lua_not_installed_reason_reads_in_full()
        => Assert.Equal(LuaNotInstalled, DropRouter.Ue4ssLuaNotInstalledReason);

    [Fact]
    public void The_mod_engine_2_notice_reads_in_full()
    {
        Assert.Equal(Me2English, DropRouter.ModEngine2DropNotice);
        var cfg = Path.Combine(_root, "config_eldenring.toml");
        File.WriteAllText(cfg, "[modengine]");
        var plan = DropRouter.Plan(Scanner.GameContext(DropGame("fromsoft", cfg)), new[] { Path.Combine(_root, "a.dll") });
        Assert.Equal(Me2English, Assert.Single(plan.Items).Problem);
    }

    // ---------- tree holding ----------

    [Fact]
    public void A_name_too_long_to_hold_refuses_a_holding_folder_in_full()
    {
        var name = LongRisky();
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => TreeHolding.ModDir(HoldCtx(), name));
        Assert.Equal($"626 can't turn \"{name}\" off: its name is too long to hold safely. Rename the file and try again. Nothing was moved.", ex.Message);
    }

    [WindowsFact]
    public void A_holding_folder_shadowed_by_another_mods_folder_refuses_in_full()
    {
        var ctx = HoldCtx();
        Directory.CreateDirectory(Path.Combine(TreeHolding.Root(ctx), "~626~466F6F2E"));
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => TreeHolding.ModDir(ctx, "Foo."));
        Assert.Equal("626 has no holding folder for \"Foo.\": the one it would use belongs to another mod. Nothing was moved.", ex.Message);
    }

    // ---------- Scanner's plain refusals ----------

    [Fact]
    public void Uninstalling_a_mod_another_tool_manages_reads_in_full()
    {
        var mods = Path.Combine(_root, "managed", "mods");
        Directory.CreateDirectory(mods);
        File.WriteAllText(Path.Combine(mods, "__folder_managed_by_vortex"), "");
        File.WriteAllText(Path.Combine(mods, "A.pak"), "A");
        var c = PakGame("managed", new ModLocation("mods", "mods", "mods"));

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => Scanner.UninstallMod("A", c));
        Assert.Equal("\"A\" is managed by another tool — uninstall it there.", ex.Message);
    }

    [Fact]
    public async Task A_load_order_left_alone_for_a_vortex_mirror_reads_in_full()
    {
        var (_, _, c) = Mirrored("mir-vortex", "vortex.deployment.x.json");
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "A" });
        Assert.Equal("626 didn't apply the load order: A (a mirror folder is managed by Vortex).", result.Describe());
    }

    [Fact]
    public async Task A_load_order_left_alone_for_an_mo2_mirror_reads_in_full()
    {
        var (_, _, c) = Mirrored("mir-mo2", "meta.ini");
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "A" });
        Assert.Equal("626 didn't apply the load order: A (a mirror folder is managed by MO2).", result.Describe());
    }

    [Fact]
    public async Task Adding_a_mod_to_a_game_with_no_location_says_so_in_full()
    {
        var drop = Path.Combine(_root, "x.pak");
        File.WriteAllText(drop, "X");
        var result = await Scanner.AddModsAsync(new[] { drop }, HoldCtx());
        Assert.Equal(NoLocation, Assert.Single(result.Skipped).Reason);
    }

    [Fact]
    public void Planning_a_drop_for_a_game_with_no_location_says_so_in_full()
    {
        var drop = Path.Combine(_root, "x.pak");
        File.WriteAllText(drop, "X");
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => Scanner.PlanIntake(new[] { drop }, HoldCtx()));
        Assert.Equal(NoLocation, ex.Message);
    }

    [Fact]
    public void Executing_an_intake_for_a_game_with_no_location_says_so_in_full()
    {
        var plan = new IntakePlan(Array.Empty<IntakeItem>(), Array.Empty<IntakeCollision>(), Array.Empty<SkippedItem>());
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => Scanner.ExecuteIntake(plan, new HashSet<string>(), HoldCtx()));
        Assert.Equal(NoLocation, ex.Message);
    }

    // ---------- the fallback no walk reaches, and the sentences read the table ----------

    [Fact]
    public void The_tool_name_a_status_line_gives_reads_in_full()
    {
        Assert.Equal("Vortex", Scanner.OwnerLabel(OwnerTool.Vortex, null));
        Assert.Equal("MO2", Scanner.OwnerLabel(OwnerTool.Mo2, "vortex"));
        Assert.Equal("mo-thing", Scanner.OwnerLabel(null, "mo-thing"));
        Assert.Equal("a mirror folder is managed by another tool", LoadOrderUndoItem.MirrorManagedClause(Scanner.OwnerLabel(null, null)));
        Assert.Equal("a mirror folder is managed by another tool", LoadOrderUndoItem.MirrorManagedClause(Scanner.OwnerLabel(null, "")));
    }

    [Fact]
    public void The_drop_router_sentences_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var fw = Zip("UE4SS.zip", ("dwmapi.dll", "x"), ("ue4ss/UE4SS.dll", "x"), ("ue4ss/UE4SS-settings.ini", "x"));
        Assert.Equal("[Couldn't install UE4SS: no project subfolder found in the game's mod locations. "
                     + "Re-scan the game's mod folders and try again.]",
            Assert.Single(DropRouter.Plan(Scanner.GameContext(DropGame(modPath: "Content/Paks/~mods")), new[] { fw }).Items).Problem);

        var lua = Zip("Lua.zip", ("R5ModSettings/Scripts/main.lua", "x"));
        Assert.Equal("[A UE4SS Lua mod, but 626 doesn't manage this game's UE4SS, so it can't be installed here. "
                     + "Install it into UE4SS's Mods folder by hand.]",
            Assert.Single(DropRouter.Plan(Scanner.GameContext(DropGame()), new[] { lua }).Items).Problem);

        Assert.Equal("[" + Me2English + "]", DropRouter.ModEngine2DropNotice);
        Assert.Equal("[" + LuaNotInstalled + "]", DropRouter.Ue4ssLuaNotInstalledReason);
    }

    [Fact]
    public void The_tree_holding_refusals_read_the_table_and_keep_their_type()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var name = LongRisky();
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => TreeHolding.ModDir(HoldCtx(), name));
        Assert.Equal($"[626 can't turn \"{name}\" off: its name is too long to hold safely. Rename the file and try again. Nothing was moved.]", ex.Message);
    }

    [WindowsFact]
    public void The_shadowed_holding_folder_refusal_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var ctx = HoldCtx();
        Directory.CreateDirectory(Path.Combine(TreeHolding.Root(ctx), "~626~466F6F2E"));
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => TreeHolding.ModDir(ctx, "Foo."));
        Assert.Equal("[626 has no holding folder for \"Foo.\": the one it would use belongs to another mod. Nothing was moved.]", ex.Message);
    }

    [Fact]
    public async Task The_scanners_plain_refusals_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var mods = Path.Combine(_root, "managed", "mods");
        Directory.CreateDirectory(mods);
        File.WriteAllText(Path.Combine(mods, "__folder_managed_by_vortex"), "");
        File.WriteAllText(Path.Combine(mods, "A.pak"), "A");
        var managed = PakGame("managed", new ModLocation("mods", "mods", "mods"));
        var uninstall = Assert.ThrowsAny<InvalidOperationException>(() => Scanner.UninstallMod("A", managed));
        Assert.Equal("[\"A\" is managed by another tool — uninstall it there.]", uninstall.Message);

        var drop = Path.Combine(_root, "x.pak");
        File.WriteAllText(drop, "X");
        var none = "[" + NoLocation + "]";
        Assert.Equal(none, Assert.Single((await Scanner.AddModsAsync(new[] { drop }, HoldCtx())).Skipped).Reason);
        Assert.Equal(none, Assert.ThrowsAny<InvalidOperationException>(() => Scanner.PlanIntake(new[] { drop }, HoldCtx())).Message);
        var plan = new IntakePlan(Array.Empty<IntakeItem>(), Array.Empty<IntakeCollision>(), Array.Empty<SkippedItem>());
        Assert.Equal(none, Assert.ThrowsAny<InvalidOperationException>(() => Scanner.ExecuteIntake(plan, new HashSet<string>(), HoldCtx())).Message);

        Assert.Equal("[a mirror folder is managed by another tool]", LoadOrderUndoItem.MirrorManagedClause(Scanner.OwnerLabel(null, null)));
    }

    [Fact]
    public async Task The_scanners_too_long_to_turn_off_refusal_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var name = new string('D', 129) + ".";
        var mods = Path.Combine(_root, "long", "mods");
        Directory.CreateDirectory(mods);
        File.WriteAllText(Path.Combine(mods, name + ".pak"), "LONG");
        var c = PakGame("long", new ModLocation("mods", "mods", "mods"));
        var ex = await Assert.ThrowsAnyAsync<InvalidOperationException>(() => Scanner.DisableModAsync(name, c));
        Assert.Equal($"[626 can't turn \"{name}\" off: its name is too long to hold safely. Rename the file and try again. Nothing was moved.]", ex.Message);
    }

    [Fact]
    public void The_profile_failure_reads_the_table_and_stays_an_io_exception()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var ex = CoreIOException.Plural("Scanner_ProfileApplyFailed", 2, ["A: x; B: y"]);
        Assert.Equal("[Couldn't apply 2 changes: A: x; B: y]", ex.Message);
        Assert.Equal("Couldn't apply 2 changes: A: x; B: y", CoreTextLog.English(ex));
    }
}
