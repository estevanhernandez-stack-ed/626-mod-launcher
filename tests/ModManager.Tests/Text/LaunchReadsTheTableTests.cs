using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The Launch options dialog's four texts come from the table, and the persisted launch-target label of AC8's
/// option does not: it is data (games.json, compared by value) and must never follow the language.</summary>
public class LaunchReadsTheTableTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-launchtable-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private const string Elden = "1245620";
    private const string Ac8 = "2288340";

    [Fact]
    public void Elden_Ring_title_and_detail_read_the_table_whole()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var o = Assert.Single(LaunchOptions.For(Elden));

        Assert.StartsWith("[", o.Title);
        Assert.EndsWith("]", o.Title);
        Assert.StartsWith("[EasyAntiCheat blocks file-based Elden Ring mods.", o.Detail);
        Assert.EndsWith("Fully reversible.]", o.Detail);
    }

    [Fact]
    public void Ac8_title_and_detail_read_the_table_whole()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var o = Assert.Single(LaunchOptions.For(Ac8));

        Assert.StartsWith("[", o.Title);
        Assert.EndsWith("]", o.Title);
        Assert.StartsWith("[Starts ACE COMBAT 8 directly", o.Detail);
        Assert.EndsWith("for online play.]", o.Detail);
    }

    [Fact]
    public void Ac8_detected_under_a_pseudo_table_persists_the_English_label_while_its_title_reads_bracketed()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var root = Path.Combine(_root, "ac8");
        Directory.CreateDirectory(Path.Combine(root, "Game", "Binaries", "Win64"));
        File.WriteAllText(Path.Combine(root, "Game", "Binaries", "Win64", "AceCombat8.exe"), "exe");

        var targets = LaunchScan.Detect(root, "ue-pak", Ac8).Targets;

        Assert.Contains(targets, t => t.Label == "Play modded (offline, no anti-cheat)");
        Assert.StartsWith("[", Assert.Single(LaunchOptions.For(Ac8)).Title);
    }

    [Theory]
    [InlineData(Elden)]
    [InlineData(Ac8)]
    public void Every_internal_option_with_an_exe_has_a_target_label(string appId)
    {
        foreach (var o in LaunchOptions.For(appId).Where(o => o.Kind == LaunchOptionKind.Internal && o.Exe is not null))
            Assert.False(string.IsNullOrEmpty(o.TargetLabel), $"{appId}: '{o.Title}' has no TargetLabel");
    }
}
