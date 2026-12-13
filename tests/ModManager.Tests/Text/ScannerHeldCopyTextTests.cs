using System.Text.Json;
using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English a person reads from Scanner's four held-copy collisions, pinned in full before the sentences moved
/// into the table (L2 PR 2b, Task 6), then proved to read it. Each pin passed against the literals; none may change to
/// pass. The two "already held" sentences differ on purpose ("turned-off" in one, "turned off" in the other).</summary>
public class ScannerHeldCopyTextTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-scan-heldtext-");
    private string GameRoot => Path.Combine(_root, "game");
    private string DataDir => Path.Combine(_root, "data");
    private string Disabled => Path.Combine(DataDir, "disabled");
    private string Mods => Path.Combine(GameRoot, "Content", "Paks", "~mods");

    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    // ---------- the ue-pak lane (shadowed holding folder, legacy hold) ----------

    private GameContext UePakCtx()
    {
        Directory.CreateDirectory(Mods);
        var g = EnginePresets.BuildGameEntry(
            new GameInput { Name = "Alias", Engine = "ue-pak", GameRoot = GameRoot, ModPath = "Content/Paks/~mods" },
            Array.Empty<string>());
        g.DataDir = DataDir;
        return Scanner.GameContext(g);
    }

    private string? LegacyHold(string modName, string file, string content)
    {
        var dir = Path.Combine(Disabled, modName);
        try { Directory.CreateDirectory(dir); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        if (!FolderNames.HasEntryNamed(Disabled, modName)) return null;
        File.WriteAllText(Path.Combine(dir, file), content);
        File.WriteAllText(Path.Combine(dir, "meta.json"), JsonSerializer.Serialize(new
        {
            location = "mods", hadOnServer = new Dictionary<string, bool> { [file] = false },
            disabledAt = "2026-09-01T00:00:00.0000000Z", isFolder = false,
        }));
        return dir;
    }

    private const string Upper = "~626~466F6F2E";

    private async Task<HeldCopyCollisionException> Shadowed()
    {
        var ctx = UePakCtx();
        LegacyHold(Upper, "Upper_P.pak", "LEGACY UPPER");
        File.WriteAllText(Path.Combine(Mods, "Foo._P.pak"), "FOO DOT");
        return await Assert.ThrowsAsync<HeldCopyCollisionException>(() => Scanner.DisableModAsync("Foo.", ctx));
    }

    private string ShadowedEnglish() =>
        $"Couldn't turn \"Foo.\" off: its holding folder would be {Path.Combine(Disabled, Upper)}, which "
        + $"626 holds for \"{Upper}\". Nothing was moved. Turn that mod on first.";

    [Fact]
    public async Task A_shadowed_holding_folder_says_whose_it_is()
    {
        var e = await Shadowed();
        Assert.Equal(ShadowedEnglish(), e.Message);
        Assert.Equal(ShadowedEnglish(), CoreTextLog.English(e));
    }

    [Fact]
    public async Task A_legacy_hold_names_the_legacy_folder()
    {
        var ctx = UePakCtx();
        var dir = LegacyHold("Aux", "Aux_P.pak", "OLD AUX");
        if (dir is null) return;   // passing vacuously: this Windows refuses the name
        File.Move(Path.Combine(dir, "Aux_P.pak"), Path.Combine(dir, "Aux_old_P.pak"));
        File.WriteAllText(Path.Combine(Mods, "Aux_P.pak"), "NEW AUX");

        var e = await Assert.ThrowsAsync<HeldCopyCollisionException>(() => Scanner.DisableModAsync("Aux", ctx));

        var expected = $"Couldn't turn \"Aux\" off: an earlier turned-off copy of it is already held in {dir}, "
            + "and the mod list only shows the copy that is live. Nothing was moved. Move or remove one of "
            + "the two copies first.";
        Assert.Equal(expected, e.Message);
        Assert.Equal(expected, CoreTextLog.English(e));
    }

    // ---------- the custom lane (encoded folder holds an earlier copy) ----------

    private GameEntry ScriptsGame() => new()
    {
        Id = "scan-heldtext", Engine = "custom", GameRoot = GameRoot, DataDir = DataDir,
        FileExtensions = new[] { "lua" },
        ModLocations = new[] { new ModLocation("mods", "Mods", "scripts") },
    };

    private async Task<(HeldCopyCollisionException e, string name)> EarlierCopy()
    {
        var scripts = Path.Combine(GameRoot, "scripts");
        Directory.CreateDirectory(scripts);
        File.WriteAllText(Path.Combine(scripts, "fastcraft.lua"), "OLD");
        var game = ScriptsGame();
        var name = Assert.Single(ModListing.Resolve(game)).Name;
        await ModToggle.SetEnabledAsync(Scanner.GameContext(game), Assert.Single(ModListing.Resolve(game), m => m.Name == name), false);
        File.WriteAllText(Path.Combine(scripts, "fastcraft.lua"), "NEW");
        var e = await Assert.ThrowsAsync<HeldCopyCollisionException>(() => Scanner.DisableModAsync(name, Scanner.GameContext(game)));
        return (e, name);
    }

    [Fact]
    public async Task An_earlier_copy_in_the_holding_folder_names_the_folder()
    {
        var (e, name) = await EarlierCopy();
        var expected = $"Couldn't turn \"{name}\" off: an earlier turned-off copy of it is already held in "
            + $"{Path.Combine(Disabled, name)}, and the mod list only shows the copy that is live. Nothing was moved. "
            + "Move or remove one of the two copies first.";
        Assert.Equal(expected, e.Message);
        Assert.Equal(expected, CoreTextLog.English(e));
    }

    // ---------- the extra-trees lane ----------

    private async Task<HeldCopyCollisionException> TreeCollision()
    {
        void Put(string rel, string c)
        {
            var p = Path.Combine(GameRoot, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            File.WriteAllText(p, c);
        }
        Put("archive/pc/mod/CoolMod.archive", "MAIN");
        Put("r6/tweaks/CoolMod.yaml", "TWEAK");
        var held = Path.Combine(DataDir, "disabled-trees", "CoolMod", "r6", "tweaks", "CoolMod.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(held)!);
        File.WriteAllText(held, "OLD-TWEAK");
        var game = new GameEntry
        {
            Id = "multi-tree-text", Engine = "custom", GameRoot = GameRoot, DataDir = DataDir,
            FileExtensions = new[] { "archive" },
            ModLocations = new[] { new ModLocation("mods", "Mods", "archive/pc/mod") },
        };
        var ctx = Scanner.GameContext(game, extraModTrees: new[] { "r6/tweaks" });
        return await Assert.ThrowsAsync<HeldCopyCollisionException>(() => Scanner.DisableModAsync("CoolMod", ctx));
    }

    private string TreeEnglish() =>
        "Couldn't turn \"CoolMod\" off: an earlier turned-off copy of its files in other folders is "
        + $"already held in {Path.Combine(DataDir, "disabled-trees", "CoolMod")}, or that folder could not be read. Nothing was moved. "
        + "Move or remove the held copy first.";

    [Fact]
    public async Task A_held_copy_in_other_folders_names_the_tree_holding()
    {
        var e = await TreeCollision();
        Assert.Equal(TreeEnglish(), e.Message);
        Assert.Equal(TreeEnglish(), CoreTextLog.English(e));
    }

    // ---------- they read the table, and log in English with their real key ----------

    [Fact]
    public async Task The_shadowed_collision_reads_the_table_and_logs_its_key()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var shadowed = await Shadowed();
        Assert.StartsWith("[", shadowed.Message);
        Assert.Equal("Scanner_HoldingFolderShadowed", shadowed.TextKey);
        Assert.Equal(ShadowedEnglish(), shadowed.EnglishMessage);
        Assert.Contains("[Scanner_HoldingFolderShadowed]", CoreTextLog.Describe(shadowed));
        Assert.DoesNotContain("[]", CoreTextLog.Describe(shadowed));

    }

    [Fact]
    public async Task The_encoded_folder_collision_reads_the_table_and_logs_its_key()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var (earlier, _) = await EarlierCopy();
        Assert.StartsWith("[", earlier.Message);
        Assert.Equal("Scanner_EarlierCopyHeld", earlier.TextKey);
        Assert.Contains("[Scanner_EarlierCopyHeld]", CoreTextLog.Describe(earlier));
    }

    [Fact]
    public async Task The_legacy_and_tree_collisions_read_the_table_and_log_their_keys()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var tree = await TreeCollision();
        Assert.StartsWith("[", tree.Message);
        Assert.Equal("Scanner_EarlierTreeCopyHeld", tree.TextKey);
        Assert.Contains("[Scanner_EarlierTreeCopyHeld]", CoreTextLog.Describe(tree));
        Assert.DoesNotContain("[]", CoreTextLog.Describe(tree));
    }

    [Fact]
    public async Task The_legacy_collision_reads_the_table_and_logs_its_key()
    {
        var ctx = UePakCtx();
        var dir = LegacyHold("Aux", "Aux_P.pak", "OLD AUX");
        if (dir is null) return;   // passing vacuously: this Windows refuses the name
        File.Move(Path.Combine(dir, "Aux_P.pak"), Path.Combine(dir, "Aux_old_P.pak"));
        File.WriteAllText(Path.Combine(Mods, "Aux_P.pak"), "NEW AUX");
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var e = await Assert.ThrowsAsync<HeldCopyCollisionException>(() => Scanner.DisableModAsync("Aux", ctx));

        Assert.StartsWith("[", e.Message);
        Assert.Equal("Scanner_LegacyCopyHeld", e.TextKey);
        Assert.Contains("[Scanner_LegacyCopyHeld]", CoreTextLog.Describe(e));
    }
}
