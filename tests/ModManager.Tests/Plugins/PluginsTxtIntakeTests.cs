using System.Text;
using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

/// <summary>Installing a plugin on Skyrim SE / Fallout 4 / Starfield must give it a <c>*</c> line, or the game never
/// loads it (live smoke step 1, Game Pass Skyrim, 2026-12-08). Real files, the real intake path both the app and the
/// agent tool go through.</summary>
public class PluginsTxtIntakeTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-pti-");
    private string GameRoot => Path.Combine(_root, "game");
    private string Data => Path.Combine(GameRoot, "Data");
    private string Downloads => Path.Combine(_root, "downloads");
    private string LocalAppData => Path.Combine(_root, "localappdata");
    private string PluginsPath => Path.Combine(LocalAppData, "Skyrim Special Edition MS", "Plugins.txt");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private GameContext Skyrim(string? pluginsTxt = PluginsTxtTests.RealHeader, params string[] installed)
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(Path.Combine(GameRoot, "SkyrimSE.exe"), "exe");
        File.WriteAllText(Path.Combine(GameRoot, "MicrosoftGame.config"), "<Game/>");
        File.WriteAllText(Path.Combine(Data, "Skyrim.esm"), "base");
        foreach (var m in installed) PluginFixture.Write(Path.Combine(Data, m));
        if (pluginsTxt is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PluginsPath)!);
            File.WriteAllBytes(PluginsPath, Encoding.Latin1.GetBytes(pluginsTxt));
        }
        var game = new GameEntry
        {
            Id = "sse-test", GameName = "Skyrim Test", Engine = "bethesda", GameRoot = GameRoot,
            FileExtensions = new[] { "esp", "esl", "esm", "bsa" }, GroupingRule = "filename_no_ext",
            DataDir = Path.Combine(_root, "data"),
            ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
        };
        Directory.CreateDirectory(game.DataDir!);
        return Scanner.GameContext(game);
    }

    private string Download(string name, byte[]? bytes = null)
    {
        Directory.CreateDirectory(Downloads);
        var p = Path.Combine(Downloads, name);
        if (bytes is null) PluginFixture.Write(p); else File.WriteAllBytes(p, bytes);
        return p;
    }

    private static IntakeResult Install(GameContext c, params string[] paths)
    {
        var plan = Scanner.PlanIntake(paths, c);
        var replace = plan.Collisions.Select(x => x.RelPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Scanner.ExecuteIntake(plan, replace, c);
    }

    private string Txt() => File.ReadAllText(PluginsPath, Encoding.Latin1);

    [Fact]
    public void Installing_a_plugin_turns_it_on_at_the_end_of_Plugins_txt()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n", "A.esp");
        var r = Install(c, Download("New.esp"));
        Assert.Contains("New.esp", r.Added);
        Assert.Equal(PluginsTxtTests.RealHeader + "*A.esp\n*New.esp\n", Txt());
    }

    [Fact]
    public void Updating_a_listed_plugin_keeps_its_line_as_it_was()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        // The game switched Patch off (missing master). An update must not switch it back on or move it.
        var c = Skyrim(PluginsTxtTests.RealHeader + "Patch.esp\n*A.esp\n", "Patch.esp", "A.esp");
        var r = Install(c, Download("Patch.esp", PluginFixture.Build(0, "Gone.esm")));
        Assert.Contains("Patch.esp", r.Updated);
        Assert.Equal(PluginsTxtTests.RealHeader + "Patch.esp\n*A.esp\n", Txt());
    }

    [Fact]
    public void Updating_a_plugin_Plugins_txt_never_listed_turns_it_on()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        // Installed by an older build, which wrote no line, so it has never loaded.
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n", "A.esp", "Old.esp");
        var r = Install(c, Download("Old.esp", PluginFixture.Build(0x1)));
        Assert.Contains("Old.esp", r.Updated);
        Assert.Equal(PluginsTxtTests.RealHeader + "*A.esp\n*Old.esp\n", Txt());
    }

    [Fact]
    public void A_running_game_refuses_the_whole_install_and_places_nothing()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData, new PluginsTxtTestEnvironment.FixedProbe(true));
        var c = Skyrim(PluginsTxtTests.RealHeader);
        var before = File.ReadAllBytes(PluginsPath);
        var r = Install(c, Download("New.esp"), Download("New.bsa", new byte[] { 1, 2, 3 }));
        Assert.Empty(r.Added);
        Assert.Equal(2, r.Skipped.Count);
        Assert.All(r.Skipped, s => Assert.Equal(PluginsTxtSync.RunningMessage("Skyrim Test"), s.Reason));
        Assert.False(File.Exists(Path.Combine(Data, "New.esp")));
        Assert.False(File.Exists(Path.Combine(Data, "New.bsa")));
        Assert.Equal(before, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public void A_running_game_refusal_reaches_the_app_in_its_language_and_the_agent_in_English()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData, new PluginsTxtTestEnvironment.FixedProbe(true));
        var c = Skyrim(PluginsTxtTests.RealHeader);
        const string english = "Close Skyrim Test first. It rewrites its plugin list when it exits, and that would undo this change.";
        using var table = ModManager.Core.Text.CoreText.UseTable(new ModManager.Tests.Text.PseudoTable());
        using var _ = new ModManager.Tests.Text.UiCultureScope("de-DE");

        var app = Install(c, Download("New.esp"));
        Assert.Equal("[" + english + "]", Assert.Single(app.Skipped).Reason);

        var wasDefault = System.Globalization.CultureInfo.DefaultThreadCurrentUICulture;
        var was = System.Globalization.CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            var agent = Install(c, Download("Other.esp"));
            Assert.Equal(english, Assert.Single(agent.Skipped).Reason);
        }
        finally
        {
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            System.Globalization.CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    public void A_missing_Plugins_txt_refuses_the_install_with_its_sentence_and_creates_nothing()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(pluginsTxt: null);
        var r = Install(c, Download("New.esp"));
        Assert.Empty(r.Added);
        Assert.Equal(PluginsTxtFile.NoFileMessage, Assert.Single(r.Skipped).Reason);
        Assert.False(File.Exists(Path.Combine(Data, "New.esp")));
        Assert.False(File.Exists(PluginsPath));
    }

    [Fact]
    public void An_install_without_a_plugin_never_asks_about_Plugins_txt()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData, new PluginsTxtTestEnvironment.FixedProbe(true));
        var c = Skyrim(PluginsTxtTests.RealHeader);
        var before = File.ReadAllBytes(PluginsPath);
        var r = Install(c, Download("Textures.bsa", new byte[] { 1, 2, 3 }));
        Assert.Contains("Textures.bsa", r.Added);
        Assert.Equal(before, File.ReadAllBytes(PluginsPath));
    }
}
