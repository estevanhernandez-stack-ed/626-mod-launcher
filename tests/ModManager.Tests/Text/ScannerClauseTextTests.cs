using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The clauses Scanner returns for the App and LoadOrderSupport to splice into sentences of their own
/// (<c>EnableOutcome.Reason</c>, the load-order clauses), pinned in English before they moved into the table
/// (L2 PR 2b, Task 8), then proved to read it. The pins passed against the literals; none may change to pass.
///
/// <para>The App reads <c>Reason</c> as a flag (null means nothing to say), so every outcome pins its null-ness
/// beside its text: a key must never turn a null into a string or a string into a null.</para></summary>
public class ScannerClauseTextTests : IDisposable
{
    private static readonly string[] Trees = { "r6/scripts", "r6/tweaks" };

    private readonly string _root = TestSupport.TempDir("mmb-scanner-clause-");
    private string GameRoot => Path.Combine(_root, "game");
    private string DataDir => Path.Combine(_root, "data");
    private string HeldTrees => Path.Combine(DataDir, "disabled-trees", "CoolMod");

    public ScannerClauseTextTests()
    {
        Put("archive/pc/mod/CoolMod.archive", "MAIN");
        Put("r6/scripts/CoolMod/main.reds", "SCRIPTS");
        Put("r6/tweaks/CoolMod.yaml", "TWEAK");
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private void Put(string rel, string content)
    {
        var p = Path.Combine(GameRoot, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, content);
    }

    private GameContext Ctx() => Scanner.GameContext(new GameEntry
    {
        Id = "clause", Engine = "custom", GameRoot = GameRoot, DataDir = DataDir,
        FileExtensions = new[] { "archive" },
        ModLocations = new[] { new ModLocation("mods", "Mods", "archive/pc/mod") },
    }, extraModTrees: Trees);

    private string MetaPath(GameContext c) => Path.Combine(c.DisabledRoot, HoldingName.Folder("CoolMod") ?? "CoolMod", "meta.json");

    // ---------- EnableOutcome.Reason ----------

    [Fact]
    public async Task A_normal_turn_on_has_no_reason()
    {
        var c = Ctx();
        await Scanner.DisableModAsync("CoolMod", c);

        var outcome = await Scanner.EnableModWithOutcomeAsync("CoolMod", c);

        Assert.True(outcome.Enabled);
        Assert.False(outcome.Skipped);
        Assert.Null(outcome.Reason);
    }

    [Fact]
    public async Task A_mod_another_tool_manages_is_skipped_with_its_clause()
    {
        Put("archive/pc/mod/__folder_managed_by_vortex", "");
        var c = Ctx();

        var outcome = await Scanner.EnableModWithOutcomeAsync("CoolMod", c);

        Assert.False(outcome.Enabled);
        Assert.True(outcome.Skipped);
        Assert.Equal("managed by another tool.", outcome.Reason);
    }

    [Fact]
    public async Task A_mod_that_was_never_turned_off_has_no_readable_metadata()
    {
        var outcome = await Scanner.EnableModWithOutcomeAsync("NeverHeld", Ctx());

        Assert.False(outcome.Enabled);
        Assert.True(outcome.Skipped);
        Assert.Equal("no readable disabled metadata.", outcome.Reason);
    }

    [Fact]
    public async Task Metadata_that_cannot_be_parsed_is_not_readable()
    {
        var c = Ctx();
        await Scanner.DisableModAsync("CoolMod", c);
        File.WriteAllText(MetaPath(c), "{ this is not json");

        var outcome = await Scanner.EnableModWithOutcomeAsync("CoolMod", c);

        Assert.False(outcome.Enabled);
        Assert.True(outcome.Skipped);
        Assert.Equal("no readable disabled metadata.", outcome.Reason);
    }

    [Fact]
    public async Task Metadata_that_holds_nothing_is_empty()
    {
        var c = Ctx();
        await Scanner.DisableModAsync("CoolMod", c);
        File.WriteAllText(MetaPath(c), "null");

        var outcome = await Scanner.EnableModWithOutcomeAsync("CoolMod", c);

        Assert.False(outcome.Enabled);
        Assert.True(outcome.Skipped);
        Assert.Equal("empty disabled metadata.", outcome.Reason);
    }

    [Fact]
    public async Task A_main_folder_another_tool_took_while_the_mod_was_off_skips_the_turn_on()
    {
        var c = Ctx();
        await Scanner.DisableModAsync("CoolMod", c);
        Put("archive/pc/mod/__folder_managed_by_vortex", "");

        var outcome = await Scanner.EnableModWithOutcomeAsync("CoolMod", c);

        Assert.False(outcome.Enabled);
        Assert.True(outcome.Skipped);
        Assert.Equal("target folder now owned by another tool.", outcome.Reason);
    }

    [Fact]
    public async Task An_extra_tree_another_tool_took_while_the_mod_was_off_skips_the_turn_on()
    {
        var c = Ctx();
        await Scanner.DisableModAsync("CoolMod", c);
        Put("r6/tweaks/__folder_managed_by_vortex", "");

        var outcome = await Scanner.EnableModWithOutcomeAsync("CoolMod", c);

        Assert.False(outcome.Enabled);
        Assert.True(outcome.Skipped);
        Assert.Equal("target folder now owned by another tool.", outcome.Reason);
    }

    [Fact]
    public async Task Files_left_under_a_dropped_tree_turn_on_with_the_whole_sentence_as_a_warning()
    {
        var c = Ctx();
        await Scanner.DisableModAsync("CoolMod", c);
        var stray = Path.Combine(HeldTrees, "r6", "old", "CoolMod.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(stray)!);
        File.WriteAllText(stray, "STRAY");

        var outcome = await Scanner.EnableModWithOutcomeAsync("CoolMod", c);

        Assert.True(outcome.Enabled);
        Assert.False(outcome.Skipped);
        Assert.Equal($"turned on, but files remain in {HeldTrees}: they sit under folders this game no longer lists, "
            + "so 626 left them there. Move them back or remove them by hand.", outcome.Reason);
    }

    // ---------- the load-order clauses ----------

    [Fact]
    public void A_failed_rename_names_the_file_and_drops_one_trailing_period()
    {
        Assert.Equal("couldn't rename A.pak: The file is in use",
            Scanner.RenameFailedClause("A.pak", new IOException("The file is in use."), []));
        Assert.Equal("couldn't rename A.pak: no period here",
            Scanner.RenameFailedClause("A.pak", new IOException("no period here"), []));
    }

    [Fact]
    public void A_failed_rename_names_what_could_not_be_put_back()
    {
        var e = new IOException("The file is in use.");
        Assert.Equal("couldn't rename A.pak: The file is in use; and couldn't put back D:\\m\\one.pak",
            Scanner.RenameFailedClause("A.pak", e, ["D:\\m\\one.pak"]));
        Assert.Equal("couldn't rename A.pak: The file is in use; and couldn't put back D:\\m\\one.pak, D:\\m\\two.pak",
            Scanner.RenameFailedClause("A.pak", e, ["D:\\m\\one.pak", "D:\\m\\two.pak"]));
    }

    private (string mods, string mirror, GameContext c) OwnedMirror()
    {
        var root = Path.Combine(_root, "mirrored");
        var mods = Path.Combine(root, "mods");
        var mirror = Path.Combine(root, "server");
        Directory.CreateDirectory(mods);
        Directory.CreateDirectory(mirror);
        File.WriteAllText(Path.Combine(mirror, "vortex.deployment.x.json"), "{}");
        var c = Scanner.GameContext(new GameEntry
        {
            Id = "mirrored", GameName = "mirrored", Engine = "ue-pak", GameRoot = root,
            DataDir = Path.Combine(_root, "data-mirrored"),
            FileExtensions = new[] { "pak" }, GroupingRule = "filename_no_ext",
            ModLocations = new[] { new ModLocation("mods", "mods", "mods") { Mirrors = new[] { "server" } } },
        });
        return (mods, mirror, c);
    }

    private async Task<string> MirrorClause()
    {
        var (mods, mirror, c) = OwnedMirror();
        File.WriteAllText(Path.Combine(mods, "A.pak"), "A");
        File.WriteAllText(Path.Combine(mirror, "A.pak"), "A");
        return (await Scanner.ApplyLoadOrderAsync(c, new[] { "A" })).Describe();
    }

    private async Task<string> ExistsClause()
    {
        var root = Path.Combine(_root, "plain");
        var mods = Path.Combine(root, "mods");
        Directory.CreateDirectory(mods);
        File.WriteAllText(Path.Combine(mods, "A.pak"), "A");
        File.WriteAllText(Path.Combine(mods, "0010__A.pak"), "taken");
        var c = Scanner.GameContext(new GameEntry
        {
            Id = "plain", GameName = "plain", Engine = "ue-pak", GameRoot = root,
            DataDir = Path.Combine(_root, "data-plain"),
            FileExtensions = new[] { "pak" }, GroupingRule = "filename_no_ext",
            ModLocations = new[] { new ModLocation("mods", "mods", "mods") },
        });
        return (await Scanner.ApplyLoadOrderAsync(c, new[] { "A" })).Describe();
    }

    [Fact]
    public async Task A_mirror_another_tool_manages_reads_as_a_clause_naming_the_tool()
        => Assert.Equal("626 didn't apply the load order: A (a mirror folder is managed by Vortex).", await MirrorClause());

    [Fact]
    public async Task A_destination_that_exists_reads_as_a_clause()
        => Assert.Equal("626 didn't apply the load order: A (0010__A.pak already exists).", await ExistsClause());

    [Fact]
    public async Task The_mirror_and_exists_clauses_read_the_table()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        Assert.Contains("[a mirror folder is managed by Vortex]", await MirrorClause());
        Assert.Contains("[0010__A.pak already exists]", await ExistsClause());
    }

    // ---------- the clauses read the table ----------

    [Fact]
    public async Task Every_outcome_clause_reads_the_table_and_keeps_its_nullness()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        Put("archive/pc/mod/__folder_managed_by_vortex", "");
        var managed = await Scanner.EnableModWithOutcomeAsync("CoolMod", Ctx());
        Assert.Equal("[managed by another tool.]", managed.Reason);
        File.Delete(Path.Combine(GameRoot, "archive/pc/mod/__folder_managed_by_vortex"));

        var c = Ctx();
        Assert.Equal("[no readable disabled metadata.]", (await Scanner.EnableModWithOutcomeAsync("NeverHeld", c)).Reason);

        await Scanner.DisableModAsync("CoolMod", c);
        File.WriteAllText(MetaPath(c), "{ nope");
        Assert.Equal("[no readable disabled metadata.]", (await Scanner.EnableModWithOutcomeAsync("CoolMod", c)).Reason);
        File.WriteAllText(MetaPath(c), "null");
        Assert.Equal("[empty disabled metadata.]", (await Scanner.EnableModWithOutcomeAsync("CoolMod", c)).Reason);
    }

    [Fact]
    public async Task The_owned_target_and_leftover_clauses_read_the_table()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var c = Ctx();
        await Scanner.DisableModAsync("CoolMod", c);
        Put("r6/tweaks/__folder_managed_by_vortex", "");
        var owned = await Scanner.EnableModWithOutcomeAsync("CoolMod", c);
        Assert.True(owned.Skipped);
        Assert.Equal("[target folder now owned by another tool.]", owned.Reason);
        File.Delete(Path.Combine(GameRoot, "r6/tweaks/__folder_managed_by_vortex"));

        var stray = Path.Combine(HeldTrees, "r6", "old", "CoolMod.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(stray)!);
        File.WriteAllText(stray, "STRAY");
        var left = await Scanner.EnableModWithOutcomeAsync("CoolMod", c);
        Assert.True(left.Enabled);
        Assert.Equal($"[turned on, but files remain in {HeldTrees}: they sit under folders this game no longer lists, "
            + "so 626 left them there. Move them back or remove them by hand.]", left.Reason);
    }

    [Fact]
    public void The_rename_clauses_read_the_table()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());
        var e = new IOException("The file is in use.");

        Assert.Equal("[couldn't rename A.pak: The file is in use]", Scanner.RenameFailedClause("A.pak", e, []));
        Assert.Equal("[couldn't rename A.pak: The file is in use; and couldn't put back " + PseudoText.Plain("x", "y") + "]",
            Scanner.RenameFailedClause("A.pak", e, ["x", "y"]));
    }
}
