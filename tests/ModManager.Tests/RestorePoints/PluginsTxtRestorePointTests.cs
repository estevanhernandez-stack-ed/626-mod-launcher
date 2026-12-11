using System.Text;
using System.Text.Json;
using ModManager.Core;
using ModManager.Core.Plugins;
using ModManager.Core.RestorePoints;
using ModManager.Tests.Plugins;

namespace ModManager.Tests.RestorePoints;

public class PluginsTxtRestorePointTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-ptrp-");
    private string GameRoot => Path.Combine(_root, "game");
    private string LocalAppData => Path.Combine(_root, "localappdata");
    private string PluginsPath => Path.Combine(LocalAppData, "Skyrim Special Edition", "Plugins.txt");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private GameContext Skyrim(string pluginsTxt)
    {
        Directory.CreateDirectory(Path.Combine(GameRoot, "Data"));
        File.WriteAllText(Path.Combine(GameRoot, "SkyrimSE.exe"), "exe");
        Directory.CreateDirectory(Path.GetDirectoryName(PluginsPath)!);
        File.WriteAllBytes(PluginsPath, Encoding.Latin1.GetBytes(pluginsTxt));
        var game = new GameEntry
        {
            Id = "sse-rp", GameName = "Skyrim Test", Engine = "bethesda", GameRoot = GameRoot,
            FileExtensions = new[] { "esp", "esl", "esm", "bsa" }, GroupingRule = "filename_no_ext",
            DataDir = Path.Combine(_root, "data"),
            ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
        };
        Directory.CreateDirectory(game.DataDir!);
        return Scanner.GameContext(game);
    }

    [Fact]
    public void Capture_then_change_then_restore_puts_Plugins_txt_back_byte_for_byte()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\r\n*A.esp\r\n*B.esp\r\n");
        var original = File.ReadAllBytes(PluginsPath);
        var dir = Path.Combine(_root, "rp", "games", c.Game.Id!);
        var ga = RestorePointEngine.CaptureGame(new GameCaptureInput(c.Game, c, "modsActive"), dir);
        Assert.NotNull(ga.PluginsTxt);
        File.WriteAllText(PluginsPath, "# h\n*Changed.esp\n");
        Assert.Null(RestorePointEngine.RestorePluginsTxt(ga, dir, c));
        Assert.Equal(original, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public void A_plugin_turned_on_after_the_capture_stays_active_after_the_restore()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\n*B.esp\n");
        PluginFixture.Write(Path.Combine(GameRoot, "Data", "A.esp"));
        PluginFixture.Write(Path.Combine(GameRoot, "Data", "B.esp"));
        var dir = Path.Combine(_root, "rp-late", "games", c.Game.Id!);
        var ga = RestorePointEngine.CaptureGame(new GameCaptureInput(c.Game, c, "modsActive"), dir);
        Assert.NotNull(ga.PluginsTxt);
        // After the capture: C is installed and turned on, and the user moved A below B.
        PluginFixture.Write(Path.Combine(GameRoot, "Data", "C.esp"));
        File.WriteAllText(PluginsPath, "# h\n*B.esp\n*A.esp\n*C.esp\n");
        Assert.Null(RestorePointEngine.RestorePluginsTxt(ga, dir, c));
        Assert.Equal("# h\n*A.esp\n*B.esp\n*C.esp\n", File.ReadAllText(PluginsPath, Encoding.Latin1));
    }

    [Fact]
    public void A_failure_adding_the_late_plugins_is_a_note_not_a_throw_and_the_captured_list_stays()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\n");
        PluginFixture.Write(Path.Combine(GameRoot, "Data", "A.esp"));
        var dir = Path.Combine(_root, "rp-late2", "games", c.Game.Id!);
        var ga = RestorePointEngine.CaptureGame(new GameCaptureInput(c.Game, c, "modsActive"), dir);
        PluginFixture.Write(Path.Combine(GameRoot, "Data", "C.esp"));
        File.WriteAllText(PluginsPath, "# h\n*C.esp\n");
        var writes = 0;
        PluginsTxtFile.BeforeWriteForTests = _ => { if (++writes == 2) throw new IOException("disk full"); };
        string? note;
        try { note = RestorePointEngine.RestorePluginsTxt(ga, dir, c); }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
        Assert.StartsWith("Plugins.txt: ", note);
        Assert.Equal("# h\n*A.esp\n", File.ReadAllText(PluginsPath, Encoding.Latin1));
    }

    [Fact]
    public void An_out_of_scope_game_captures_no_Plugins_txt()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n");
        File.Delete(Path.Combine(GameRoot, "SkyrimSE.exe"));
        c = Scanner.GameContext(c.Game);
        var ga = RestorePointEngine.CaptureGame(new GameCaptureInput(c.Game, c, "modsActive"), Path.Combine(_root, "rp2"));
        Assert.Null(ga.PluginsTxt);
    }

    [Fact]
    public void The_record_round_trips_as_camelCase()
    {
        var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var with = new PluginsTxtRecord(@"C:\LA\Skyrim Special Edition\Plugins.txt", "ABC123");
        var json = JsonSerializer.Serialize(with, opts);
        Assert.Contains("\"path\"", json);
        Assert.Contains("\"sha256\"", json);
        Assert.DoesNotContain("\"Path\"", json);
        Assert.Equal(with, JsonSerializer.Deserialize<PluginsTxtRecord>(json, opts));
    }

    [Fact]
    public void A_tampered_copy_is_refused_and_the_live_file_is_left()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\n");
        var dir = Path.Combine(_root, "rp3", "games", c.Game.Id!);
        var ga = RestorePointEngine.CaptureGame(new GameCaptureInput(c.Game, c, "modsActive"), dir);
        File.WriteAllText(Path.Combine(dir, "plugins-txt", "Plugins.txt"), "tampered");
        var live = File.ReadAllBytes(PluginsPath);
        Assert.NotNull(RestorePointEngine.RestorePluginsTxt(ga, dir, c));
        Assert.Equal(live, File.ReadAllBytes(PluginsPath));
    }

    private (GameContext c, GameArchive ga, string dir, byte[] original) Captured(string name = "rp")
    {
        var c = Skyrim("# h\r\n*A.esp\r\n*B.esp\r\n");
        var original = File.ReadAllBytes(PluginsPath);
        var dir = Path.Combine(_root, name, "games", c.Game.Id!);
        var ga = RestorePointEngine.CaptureGame(new GameCaptureInput(c.Game, c, "modsActive"), dir);
        Assert.NotNull(ga.PluginsTxt);
        return (c, ga, dir, original);
    }

    [Fact]
    public void An_unreadable_captured_copy_is_a_note_not_a_throw_and_the_live_file_stays()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var (c, ga, dir, _) = Captured();
        File.WriteAllText(PluginsPath, "# live\n");
        var live = File.ReadAllBytes(PluginsPath);
        string? note;
        using (new FileStream(Path.Combine(dir, "plugins-txt", "Plugins.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            note = RestorePointEngine.RestorePluginsTxt(ga, dir, c);
        Assert.NotNull(note);
        Assert.StartsWith("Plugins.txt: ", note);
        Assert.Equal(live, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public void A_game_that_left_scope_is_not_written_to_the_captured_path()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var (c, ga, dir, _) = Captured();
        File.WriteAllText(PluginsPath, "# live\n");
        var live = File.ReadAllBytes(PluginsPath);
        File.Delete(Path.Combine(GameRoot, "SkyrimSE.exe"));
        c = Scanner.GameContext(c.Game);
        Assert.Equal("Plugins.txt: this game no longer looks like Skyrim Special Edition, Fallout 4 or Starfield, so 626 left Plugins.txt alone.",
            RestorePointEngine.RestorePluginsTxt(ga, dir, c));
        Assert.Equal(live, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public void A_missing_captured_copy_is_a_note_and_the_live_file_stays()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var (c, ga, dir, _) = Captured();
        File.WriteAllText(PluginsPath, "# live\n");
        var live = File.ReadAllBytes(PluginsPath);
        File.Delete(Path.Combine(dir, "plugins-txt", "Plugins.txt"));
        Assert.Equal("Plugins.txt: the restore point's copy is missing.", RestorePointEngine.RestorePluginsTxt(ga, dir, c));
        Assert.Equal(live, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public void Capture_survives_a_locked_Plugins_txt_with_no_record()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\n");
        var dir = Path.Combine(_root, "rp4", "games", c.Game.Id!);
        GameArchive ga;
        using (new FileStream(PluginsPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            ga = RestorePointEngine.CaptureGame(new GameCaptureInput(c.Game, c, "modsActive"), dir);
        Assert.Null(ga.PluginsTxt);
    }

    [Fact]
    public void ReplayGame_puts_Plugins_txt_back()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var (c, ga, dir, original) = Captured();
        File.WriteAllText(PluginsPath, "# changed\n");
        RestorePointEngine.ReplayGame(ga, dir, c);
        Assert.Equal(original, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public void ReplayGame_reports_a_Plugins_txt_failure_as_a_remainder_issue()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var (c, ga, dir, _) = Captured();
        File.Delete(Path.Combine(dir, "plugins-txt", "Plugins.txt"));
        var r = RestorePointEngine.ReplayGame(ga, dir, c);
        Assert.Contains(r.RemainderIssues, i => i.Name == "Plugins.txt");
    }

    [Fact]
    public void The_overlay_restore_puts_Plugins_txt_back()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var (c, ga, dir, original) = Captured();
        File.WriteAllText(PluginsPath, "# changed\n");
        var plan = RestorePointEngine.PlanOverlay(ga, dir, c);
        var notes = RestorePointEngine.ApplyOverlay(plan, dir, c, ga);
        Assert.Empty(notes);
        Assert.Equal(original, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public void The_overlay_restore_notes_a_Plugins_txt_failure()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var (c, ga, dir, _) = Captured();
        File.Delete(Path.Combine(dir, "plugins-txt", "Plugins.txt"));
        var notes = RestorePointEngine.ApplyOverlay(RestorePointEngine.PlanOverlay(ga, dir, c), dir, c, ga);
        Assert.Contains(notes, n => n.StartsWith("Plugins.txt: "));
    }
}
