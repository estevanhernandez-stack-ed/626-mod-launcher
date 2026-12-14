using ModManager.Core;
using ModManager.Core.Frameworks;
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
        Assert.Equal("UE4SS " + Dash + " [runtime present], [loader missing]",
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
}
