using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English a person reads when Scanner's turn-off or turn-on fails, pinned in full before those sentences
/// moved into the table (L2 PR 2b, Task 7), then proved to read it. Each pin passed against the literals; none may
/// change to pass.
///
/// <para>Real failures drive every branch: a plugin manifest held open, a rename that collides, a file held open
/// (FileShare.None) so a move or a move-back cannot happen. The rollback moves are failed by taking the lock inside
/// the existing test seams, so the failure is the operating system's, not an injected exception.</para></summary>
public class ScannerToggleFailureTextTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-scanner-fail-");
    private readonly List<IDisposable> _locks = [];

    public void Dispose()
    {
        Scanner.BeforeRollbackMoveForTests = null;
        Scanner.BeforeEnableRollbackMoveForTests = null;
        foreach (var l in _locks) l.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private FileStream Lock(string path, FileShare share = FileShare.None, FileAccess access = FileAccess.ReadWrite)
    {
        var f = new FileStream(path, FileMode.Open, access, share);
        _locks.Add(f);
        return f;
    }

    // ---------- loader-driven mods (UE4SS manifest, BepInEx rename) ----------

    private GameContext Ue4ss()
    {
        var mods = Path.Combine(_root, "ue4ss", "Mods");
        Directory.CreateDirectory(Path.Combine(mods, "On"));
        Directory.CreateDirectory(Path.Combine(mods, "Off"));
        File.WriteAllText(Path.Combine(mods, "mods.txt"), "On : 1\nOff : 0\n");
        return Scanner.GameContext(new GameEntry
        {
            Id = "t", GameName = "T", GameRoot = _root, DataDir = Path.Combine(_root, "_data"),
            FileExtensions = ["pak"], GroupingRule = "strip_underscore_p_suffix",
            ModLocations = [new ModLocation("ue4ss", "UE4SS", "ue4ss/Mods") { Form = "folders" }],
        });
    }

    /// <summary>Reading mods.txt still works while it is open for reading; replacing it does not.</summary>
    private void HoldManifest() => Lock(Path.Combine(_root, "ue4ss", "Mods", "mods.txt"), FileShare.Read, FileAccess.Read);

    private string Plugins => Path.Combine(_root, "BepInEx", "plugins");

    private GameContext BepInEx()
    {
        Directory.CreateDirectory(Plugins);
        File.WriteAllText(Path.Combine(Plugins, "On.dll"), "x");
        File.WriteAllText(Path.Combine(Plugins, "Off.dll.disabled"), "x");
        return Scanner.GameContext(new GameEntry
        {
            Id = "t", GameName = "T", GameRoot = _root, Engine = "bepinex", DataDir = Path.Combine(_root, "_data"),
            FileExtensions = ["dll"], GroupingRule = "filename_no_ext",
            ModLocations = [new ModLocation("mods", "plugins", "BepInEx/plugins")],
        });
    }

    /// <summary>"On" has a live copy and a disabled one: turning it off refuses.</summary>
    private void CollideOn() => File.WriteAllText(Path.Combine(Plugins, "On.dll.disabled"), "x");

    /// <summary>"Off" cannot be renamed back: its file is held open.</summary>
    private void HoldOff() => Lock(Path.Combine(Plugins, "Off.dll.disabled"));

    private static async Task<InvalidOperationException> Fails(Func<Task> act)
        => await Assert.ThrowsAnyAsync<InvalidOperationException>(act);

    private static void AssertCouldnt(string verb, string name, InvalidOperationException ex)
        => Assert.Equal($"Couldn't {verb} \"{name}\" ({ex.InnerException!.Message})", ex.Message);

    [Fact]
    public async Task A_loader_row_that_cannot_be_turned_off_names_the_verb_disable_ue4ss()
    {
        var c = Ue4ss();
        HoldManifest();
        var ex = await Fails(() => Scanner.SetLoaderModEnabledWithOutcomeAsync("On", false, c));
        AssertCouldnt("disable", "On", ex);
    }

    [Fact]
    public async Task A_loader_row_that_cannot_be_turned_on_names_the_verb_enable_ue4ss()
    {
        var c = Ue4ss();
        HoldManifest();
        var ex = await Fails(() => Scanner.SetLoaderModEnabledWithOutcomeAsync("Off", true, c));
        AssertCouldnt("enable", "Off", ex);
    }

    [Fact]
    public async Task A_loader_row_that_cannot_be_turned_off_names_the_verb_disable_bepinex()
    {
        var c = BepInEx();
        CollideOn();
        var ex = await Fails(() => Scanner.SetLoaderModEnabledWithOutcomeAsync("On", false, c));
        AssertCouldnt("disable", "On", ex);
        Assert.Equal("Couldn't disable \"On\" (\"On\" already has a disabled copy — resolve it first.)", ex.Message);
    }

    [Fact]
    public async Task A_loader_row_that_cannot_be_turned_on_names_the_verb_enable_bepinex()
    {
        var c = BepInEx();
        HoldOff();
        var ex = await Fails(() => Scanner.SetLoaderModEnabledWithOutcomeAsync("Off", true, c));
        AssertCouldnt("enable", "Off", ex);
    }

    [Fact]
    public async Task Disabling_a_ue4ss_mod_that_cannot_be_flipped_says_so()
    {
        var c = Ue4ss();
        HoldManifest();
        var ex = await Fails(() => Scanner.DisableModAsync("On", c));
        AssertCouldnt("disable", "On", ex);
    }

    [Fact]
    public async Task Disabling_a_bepinex_plugin_that_cannot_be_renamed_says_so()
    {
        var c = BepInEx();
        CollideOn();
        var ex = await Fails(() => Scanner.DisableModAsync("On", c));
        Assert.Equal("Couldn't disable \"On\" (\"On\" already has a disabled copy — resolve it first.)", ex.Message);
    }

    [Fact]
    public async Task Enabling_a_ue4ss_mod_that_cannot_be_flipped_says_so()
    {
        var c = Ue4ss();
        HoldManifest();
        var ex = await Fails(() => Scanner.EnableModAsync("Off", c));
        AssertCouldnt("enable", "Off", ex);
    }

    [Fact]
    public async Task Enabling_a_bepinex_plugin_that_cannot_be_renamed_says_so()
    {
        var c = BepInEx();
        HoldOff();
        var ex = await Fails(() => Scanner.EnableModAsync("Off", c));
        AssertCouldnt("enable", "Off", ex);
    }

    // ---------- a mod across several trees ----------

    private string GameRoot => Path.Combine(_root, "game");
    private string DataDir => Path.Combine(_root, "data");
    private string HeldMain => Path.Combine(DataDir, "disabled", "CoolMod");
    private string HeldTrees => Path.Combine(DataDir, "disabled-trees", "CoolMod");
    private string LiveCet => Path.Combine(GameRoot, "bin", "x64", "plugins", "cyber_engine_tweaks", "mods", "CoolMod");
    private string HeldScripts => Path.Combine(HeldTrees, "r6", "scripts", "CoolMod");
    private string HeldTweak => Path.Combine(HeldTrees, "r6", "tweaks", "CoolMod.yaml");

    private static readonly string[] Trees =
    [
        "r6/scripts", "r6/tweaks", "r6/input", "red4ext/plugins", "bin/x64/plugins/cyber_engine_tweaks/mods",
    ];

    private void Put(string rel, string content)
    {
        var p = Path.Combine(GameRoot, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, content);
    }

    private GameContext Multi(int mains, bool input = false)
    {
        Put("archive/pc/mod/CoolMod.archive", "MAIN");
        for (var i = 1; i < mains; i++) Put($"archive/pc/mod/CoolMod.archive.{(i == 1 ? "xl" : "s" + i)}", "SIDE");
        if (input) Put("r6/input/CoolMod.xml", "INPUT");
        Put("r6/scripts/CoolMod/main.reds", "SCRIPTS");
        Put("r6/tweaks/CoolMod.yaml", "TWEAK");
        Put("bin/x64/plugins/cyber_engine_tweaks/mods/CoolMod/init.lua", "CET");
        return Scanner.GameContext(new GameEntry
        {
            Id = "multi-tree", Engine = "custom", GameRoot = GameRoot, DataDir = DataDir,
            FileExtensions = ["archive"],
            ModLocations = [new ModLocation("mods", "Mods", "archive/pc/mod")],
        }, extraModTrees: Trees);
    }

    private static string Q(params string[] items) => string.Join(", ", items.Select(i => $"\"{i}\""));

    /// <summary>Turn CoolMod off with its CET entry held open, so the last move fails and everything rolls back. Then
    /// choose what cannot go back: <paramref name="extrasStuck"/> 0 = every extra goes back, 1 = r6/scripts does not,
    /// 2 = r6/tweaks does not (and r6/scripts is left behind it). With every extra back, <paramref name="mainStuck"/>
    /// makes the main files themselves refuse to go back.</summary>
    private async Task<InvalidOperationException> DisableFails(int mains, int extrasStuck, bool mainStuck)
    {
        var c = Multi(mains);
        Lock(Path.Combine(LiveCet, "init.lua"));
        Scanner.BeforeRollbackMoveForTests = to =>
        {
            if (extrasStuck == 1 && string.Equals(to, HeldScripts, StringComparison.OrdinalIgnoreCase))
                Lock(Path.Combine(HeldScripts, "main.reds"));
            if (extrasStuck == 2 && string.Equals(to, HeldTweak, StringComparison.OrdinalIgnoreCase))
                Lock(HeldTweak);
            if (mainStuck && to.StartsWith(HeldMain, StringComparison.OrdinalIgnoreCase))
                Lock(to);
        };
        return await Fails(() => Scanner.DisableModAsync("CoolMod", c));
    }

    private string DisableHead(InvalidOperationException ex) => $"Couldn't disable \"CoolMod\" ({ex.InnerException!.Message})";

    [Fact]
    public async Task Disable_with_everything_back_says_only_why()
    {
        var ex = await DisableFails(1, 0, false);
        Assert.Equal(DisableHead(ex), ex.Message);
    }

    [Fact]
    public async Task Disable_with_one_main_file_stranded_names_it_in_the_singular()
    {
        var ex = await DisableFails(1, 0, true);
        Assert.Equal(DisableHead(ex) + $" {Q("CoolMod.archive")} could not be moved back and is held in {HeldMain}.", ex.Message);
    }

    [Fact]
    public async Task Disable_with_two_main_files_stranded_names_them_in_the_plural()
    {
        var ex = await DisableFails(2, 0, true);
        Assert.Equal(DisableHead(ex) + $" {Q("CoolMod.archive", "CoolMod.archive.xl")} could not be moved back and are held in {HeldMain}.", ex.Message);
    }

    private string Stuck(string label, string stranded, bool strandedOne, string extras, bool extrasOne)
        => $" \"{label}\" could not be moved back, so \"CoolMod\" stays off and can be turned on from the app."
           + $" {stranded} {(strandedOne ? "is" : "are")} held in {HeldMain}."
           + $" {extras} {(extrasOne ? "is" : "are")} held in {HeldTrees}.";

    [Fact]
    public async Task Disable_with_a_stuck_extra_one_main_file_and_one_extra_held()
    {
        var ex = await DisableFails(1, 1, false);
        Assert.Equal(DisableHead(ex) + Stuck("r6/scripts/CoolMod", Q("CoolMod.archive"), true, Q("r6/scripts/CoolMod"), true), ex.Message);
    }

    [Fact]
    public async Task Disable_with_a_stuck_extra_two_main_files_and_one_extra_held()
    {
        var ex = await DisableFails(2, 1, false);
        Assert.Equal(DisableHead(ex) + Stuck("r6/scripts/CoolMod", Q("CoolMod.archive", "CoolMod.archive.xl"), false, Q("r6/scripts/CoolMod"), true), ex.Message);
    }

    [Fact]
    public async Task Disable_with_a_stuck_extra_one_main_file_and_two_extras_held()
    {
        var ex = await DisableFails(1, 2, false);
        Assert.Equal(DisableHead(ex) + Stuck("r6/tweaks/CoolMod.yaml", Q("CoolMod.archive"), true, Q("r6/scripts/CoolMod", "r6/tweaks/CoolMod.yaml"), false), ex.Message);
    }

    [Fact]
    public async Task Disable_with_a_stuck_extra_two_main_files_and_two_extras_held()
    {
        var ex = await DisableFails(2, 2, false);
        Assert.Equal(DisableHead(ex) + Stuck("r6/tweaks/CoolMod.yaml", Q("CoolMod.archive", "CoolMod.archive.xl"), false, Q("r6/scripts/CoolMod", "r6/tweaks/CoolMod.yaml"), false), ex.Message);
    }

    // ---------- turning a multi-tree mod back on ----------

    private async Task<(GameContext C, InvalidOperationException Ex)> EnableFails(int stuck)
    {
        var c = Multi(1, input: stuck >= 3);
        await Scanner.DisableModAsync("CoolMod", c);
        Lock(Path.Combine(HeldTrees, "bin", "x64", "plugins", "cyber_engine_tweaks", "mods", "CoolMod", "init.lua"));
        var liveScripts = Path.Combine(GameRoot, "r6", "scripts", "CoolMod");
        var liveTweak = Path.Combine(GameRoot, "r6", "tweaks", "CoolMod.yaml");
        var liveInput = Path.Combine(GameRoot, "r6", "input", "CoolMod.xml");
        Scanner.BeforeEnableRollbackMoveForTests = live =>
        {
            if (stuck >= 3 && string.Equals(live, liveInput, StringComparison.OrdinalIgnoreCase)) Lock(liveInput);
            if (stuck >= 1 && string.Equals(live, liveTweak, StringComparison.OrdinalIgnoreCase)) Lock(liveTweak);
            if (stuck >= 2 && string.Equals(live, liveScripts, StringComparison.OrdinalIgnoreCase))
                Lock(Path.Combine(liveScripts, "main.reds"));
        };
        return (c, await Fails(() => Scanner.EnableModAsync("CoolMod", c)));
    }

    private static string EnableHead(InvalidOperationException ex) => $"Couldn't enable \"CoolMod\" ({ex.InnerException!.Message})";

    [Fact]
    public async Task Enable_with_everything_back_says_only_why()
    {
        var (_, ex) = await EnableFails(0);
        Assert.Equal(EnableHead(ex), ex.Message);
    }

    [Fact]
    public async Task Enable_with_one_extra_stuck_names_it_in_the_singular()
    {
        var (_, ex) = await EnableFails(1);
        Assert.Equal(EnableHead(ex) + " \"r6/tweaks/CoolMod.yaml\" could not be moved back and is still in the game, so \"CoolMod\" stays off; turning it on again restores the rest.", ex.Message);
    }

    [Fact]
    public async Task Enable_with_two_extras_stuck_names_them_in_the_plural()
    {
        var (_, ex) = await EnableFails(2);
        Assert.Equal(EnableHead(ex) + " \"r6/scripts/CoolMod\", \"r6/tweaks/CoolMod.yaml\" could not be moved back and are still in the game, so \"CoolMod\" stays off; turning it on again restores the rest.", ex.Message);
    }

    [Fact]
    public async Task Enable_with_a_main_file_conflict_carries_the_conflict_inside_the_head()
    {
        var c = Multi(1);
        await Scanner.DisableModAsync("CoolMod", c);
        Put("archive/pc/mod/CoolMod.archive", "SOMEONE-ELSES");

        var ex = await Fails(() => Scanner.EnableModAsync("CoolMod", c));

        Assert.Equal($"Couldn't enable \"CoolMod\" (\"CoolMod.archive\" already exists at \"{Path.Combine(GameRoot, "archive/pc/mod", "CoolMod.archive")}\" — conflict.)", ex.Message);
    }

    // ---------- they read the table, and log English ----------

    public static TheoryData<string> LoaderCases => new()
    {
        "SetLoader_ue4ss_off", "SetLoader_ue4ss_on", "SetLoader_bepinex_off", "SetLoader_bepinex_on",
        "Disable_ue4ss", "Disable_bepinex", "Enable_ue4ss", "Enable_bepinex",
    };

    [Theory]
    [MemberData(nameof(LoaderCases))]
    public async Task Loader_toggle_failures_read_the_table_and_log_English(string which)
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var ue = which.Contains("ue4ss");
        var c = ue ? Ue4ss() : BepInEx();
        var off = which.EndsWith("_off") || which.StartsWith("Disable");
        var name = off ? "On" : "Off";
        if (ue) HoldManifest(); else if (off) CollideOn(); else HoldOff();
        var ex = await Fails(() => which.StartsWith("SetLoader")
            ? Scanner.SetLoaderModEnabledWithOutcomeAsync(name, !off, c)
            : off ? Scanner.DisableModAsync(name, c) : Scanner.EnableModAsync(name, c));

        var head = $"Couldn't {(off ? "disable" : "enable")} \"{name}\" (";
        Assert.StartsWith("[" + head, ex.Message);
        Assert.StartsWith(head, CoreTextLog.English(ex));
        Assert.DoesNotContain("[", CoreTextLog.English(ex));
        Assert.Equal(off ? "Scanner_DisableFailed" : "Scanner_EnableFailed", Assert.IsAssignableFrom<ICoreText>(ex).TextKey);
        Assert.NotNull(ex.InnerException);
    }

    [Theory]
    [InlineData(1, 0, false, "Scanner_DisableFailed")]
    [InlineData(1, 0, true, "Scanner_DisableFailedStranded_one")]
    [InlineData(2, 0, true, "Scanner_DisableFailedStranded_other")]
    [InlineData(1, 1, false, "Scanner_DisableFailedStuckBothOneExtra_one")]
    [InlineData(2, 1, false, "Scanner_DisableFailedStuckBothOneExtra_other")]
    [InlineData(1, 2, false, "Scanner_DisableFailedStuckBothManyExtras_one")]
    [InlineData(2, 2, false, "Scanner_DisableFailedStuckBothManyExtras_other")]
    public async Task Disable_failures_read_the_table_and_log_English(int mains, int extrasStuck, bool mainStuck, string key)
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var ex = await DisableFails(mains, extrasStuck, mainStuck);

        Assert.StartsWith("[Couldn't disable \"CoolMod\" (", ex.Message);
        Assert.StartsWith("Couldn't disable \"CoolMod\" (", CoreTextLog.English(ex));
        Assert.DoesNotContain("[", CoreTextLog.English(ex));
        Assert.Equal(key, Assert.IsAssignableFrom<ICoreText>(ex).TextKey);
    }

    [Theory]
    [InlineData(0, "Scanner_EnableFailed")]
    [InlineData(1, "Scanner_EnableFailedStuck_one")]
    [InlineData(2, "Scanner_EnableFailedStuck_other")]
    public async Task Enable_failures_read_the_table_and_log_English(int stuck, string key)
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var (_, ex) = await EnableFails(stuck);

        Assert.StartsWith("[Couldn't enable \"CoolMod\" (", ex.Message);
        Assert.StartsWith("Couldn't enable \"CoolMod\" (", CoreTextLog.English(ex));
        Assert.DoesNotContain("[", CoreTextLog.English(ex));
        Assert.Equal(key, Assert.IsAssignableFrom<ICoreText>(ex).TextKey);
    }

    [Fact]
    public async Task A_keyed_conflict_inside_the_enable_head_logs_English_all_the_way_in()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());
        var c = Multi(1);
        await Scanner.DisableModAsync("CoolMod", c);
        Put("archive/pc/mod/CoolMod.archive", "SOMEONE-ELSES");

        var ex = await Fails(() => Scanner.EnableModAsync("CoolMod", c));

        var inner = Assert.IsAssignableFrom<IOException>(ex.InnerException);
        Assert.Equal("Scanner_EnableEntryExists", Assert.IsAssignableFrom<ICoreText>(inner).TextKey);
        Assert.Contains("[\"CoolMod.archive\" already exists", ex.Message);   // shown, the inner sentence is the table's
        var english = CoreTextLog.English(ex);
        Assert.DoesNotContain("[", english);
        Assert.Equal($"Couldn't enable \"CoolMod\" (\"CoolMod.archive\" already exists at \"{Path.Combine(GameRoot, "archive/pc/mod", "CoolMod.archive")}\" — conflict.)", english);
    }

    // A table whose language has a distinct "few": proves the real count (not 1 or 2) reaches the plural rule.
    private sealed class FewTable : ITextTable
    {
        public bool HasCulture(System.Globalization.CultureInfo culture) => culture.TwoLetterISOLanguageName == "ru";
        public string? Get(string key, System.Globalization.CultureInfo culture)
            => key.StartsWith("Scanner_") && key.EndsWith("_few") ? "FEW {0}"
             : CoreText.DefaultTable.Get(key, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task The_stranded_sentence_passes_the_real_count_to_the_plural_rule()
    {
        using var _c = new UiCultureScope("ru-RU");
        using var _t = CoreText.UseTable(new FewTable());

        Assert.Equal("FEW 3", (await DisableFails(3, 0, true)).Message);
    }

    [Fact]
    public async Task The_stuck_extra_sentence_passes_the_real_count_to_the_plural_rule()
    {
        using var _c = new UiCultureScope("ru-RU");
        using var _t = CoreText.UseTable(new FewTable());

        Assert.Equal("FEW 3", (await DisableFails(3, 1, false)).Message);
    }

    [Fact]
    public async Task The_enable_sentence_passes_the_real_count_to_the_plural_rule()
    {
        using var _c = new UiCultureScope("ru-RU");
        using var _t = CoreText.UseTable(new FewTable());

        Assert.Equal("FEW 3", (await EnableFails(3)).Ex.Message);
    }
}
