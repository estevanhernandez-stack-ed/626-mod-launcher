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

    // --- The status line: LaunchStatus, LaunchVerification, LongOperationSlot --------------------------

    private static readonly DateTime LaunchAt = new(2026, 8, 18, 15, 29, 0, DateTimeKind.Utc);
    private static readonly DateTime StaleAt = new(2026, 8, 14, 12, 0, 0, DateTimeKind.Utc);

    private static LoaderEvidence Ev(string name, string[]? loaded = null, DateTime? log = null)
        => new(name, new[] { "UE4SS.dll" }, loaded ?? Array.Empty<string>(), log);

    [Theory]
    [InlineData(LaunchMode.Modded, null, "[Launched ELDEN RING with mods.]")]
    [InlineData(LaunchMode.Vanilla, "  ", "[Launched ELDEN RING without mods.]")]
    [InlineData(LaunchMode.Modded, " Steam ", "[Launched ELDEN RING with mods, through Steam.]")]
    [InlineData(LaunchMode.Vanilla, "Steam", "[Launched ELDEN RING without mods, through Steam.]")]
    public void Launch_status_reads_the_table_whole_in_each_branch(LaunchMode mode, string? label, string expected)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(expected, LaunchStatus.Launched("ELDEN RING", label, mode));
    }

    [Fact]
    public void Every_verification_detail_reads_the_table_whole()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var date = DisplayDates.MonthDay(StaleAt.ToLocalTime(), System.Globalization.CultureInfo.CurrentCulture);

        Assert.Equal("[UE4SS is loaded in the game (UE4SS.dll).]",
            LaunchVerification.For(LaunchAt, Ev("UE4SS", loaded: new[] { @"C:\game\UE4SS.dll" })).Detail);
        Assert.Equal("[UE4SS wrote its log during this launch.]", LaunchVerification.For(LaunchAt, Ev("UE4SS", log: LaunchAt)).Detail);
        Assert.Equal($"[UE4SS did not load \u2014 the last time it ran was {date}.]",
            LaunchVerification.For(LaunchAt, Ev("UE4SS", log: StaleAt)).Detail);
        Assert.Equal("[UE4SS did not load \u2014 it is not among the files the game has open.]",
            LaunchVerification.For(LaunchAt, Ev("UE4SS", loaded: new[] { @"C:\game\other.dll" })).Detail);
        Assert.Equal("[Whether UE4SS loaded could not be determined.]", LaunchVerification.For(LaunchAt, Ev("UE4SS")).Detail);
    }

    [Fact]
    public void A_blank_loader_name_reads_the_table_and_sits_inside_the_bracketed_sentence()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var o = LaunchVerification.For(LaunchAt, Ev(" ", log: LaunchAt));

        Assert.Equal("[This loader wrote its log during this launch.]", o.Detail);
        Assert.Equal("[This loader]", o.Name);
    }

    [Theory]
    [InlineData(1, "[ELDEN RING started, and its loader loaded.]")]
    [InlineData(2, "[ELDEN RING started, and all 2 loaders loaded.]")]
    [InlineData(21, "[ELDEN RING started, and all 21 loaders loaded.]")]
    public void Summarize_when_every_loader_ran_reads_the_table_whole(int count, string expected)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var all = Enumerable.Range(0, count).Select(i => new LoaderOutcome($"L{i}", LoadVerdict.Ran, "x")).ToList();

        Assert.Equal(expected, LaunchVerification.Summarize("ELDEN RING", all));
    }

    [Fact]
    public void Summarize_with_a_failed_loader_joins_the_bracketed_head_to_the_bracketed_detail()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var failed = LaunchVerification.For(LaunchAt, Ev("UE4SS", loaded: new[] { @"C:\game\other.dll" }));

        Assert.Equal("[[ELDEN RING started.] [UE4SS did not load \u2014 it is not among the files the game has open.]]",
            LaunchVerification.Summarize("ELDEN RING", new[] { failed }));
    }

    [Fact]
    public void A_refusal_reads_the_table_with_the_holder_unbracketed_inside()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var slot = new LongOperationSlot();
        slot.TryClaim("Identify");

        Assert.Equal("[Identify is already running \u2014 let it finish, or press Stop.]", slot.RefusalMessage);
    }

    [Fact]
    public void An_unnamed_refusal_reads_the_whole_another_operation_sentence()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var slot = new LongOperationSlot();
        slot.TryClaim("");

        Assert.Equal("[Another operation is already running \u2014 let it finish, or press Stop.]", slot.RefusalMessage);
        Assert.Equal("", new LongOperationSlot().RefusalMessage);
    }
}
