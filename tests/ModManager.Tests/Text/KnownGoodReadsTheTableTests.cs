using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Every converted branch of KnownGood and BrokenModLogs comes back wrapped under the pseudo table: proof each
/// sentence, separator and list shape reads CoreStrings and not a literal.</summary>
public class KnownGoodReadsTheTableTests
{
    private static readonly DateTime Noon = new(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Every_Describe_part_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var s = new KnownGoodDiff(Noon, true, ["A"], ["B"], ["C"]).Describe()!;
        Assert.StartsWith("[Since mods last loaded cleanly on Nov 8: ", s);
        foreach (var part in new[] { "[the game updated]", "[you turned on A]", "[turned off B]", "[removed C]", "[;] " })
            Assert.Contains(part, s);
    }

    [Fact]
    public void The_list_shapes_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("A", KnownGood.List(["A"]));
        Assert.Equal("[A and B]", KnownGood.List(["A", "B"]));
        Assert.Contains("[,] ", KnownGood.List(["A", "B", "C"]));
        Assert.StartsWith("[", KnownGood.List(["A", "B", "C"]));
        Assert.Equal("[A[,] B[,] C and 2 more]", KnownGood.List(["A", "B", "C", "D", "E"]));
    }

    [Fact]
    public void The_offer_reads_the_table_in_every_branch()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var one = KnownGood.Offer(
            new KnownGoodSetup(Noon, Noon, [new KnownGoodMod("mods", "A"), new KnownGoodMod("mods", "Gone")]),
            [new Mod { Name = "A", Enabled = false, Location = "mods" }], Noon.AddDays(1))!;
        Assert.Contains("[A mod loader didn't run on your last launch.]", one.Detail);
        Assert.Contains("[Gone was removed, so going back can't bring it back.]", one.Detail);
        Assert.Contains("[The game updated since, so going back may not be enough on its own.]", one.Detail);
        Assert.StartsWith("[", one.ActionLabel);

        var many = KnownGood.Offer(
            new KnownGoodSetup(Noon, Noon, [new KnownGoodMod("mods", "A"), new KnownGoodMod("mods", "G1"), new KnownGoodMod("mods", "G2")]),
            [new Mod { Name = "A", Enabled = false, Location = "mods" }], null)!;
        Assert.Contains("[", many.Detail);
        Assert.Contains("were removed, so going back can't bring them back.]", many.Detail);
    }

    [Fact]
    public void Broken_mods_read_the_table_in_every_shape()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        BrokenMod[] one = [new("Alpha", "a", Noon, "x")];
        BrokenMod[] two = [new("Alpha", "a", Noon, "x"), new("Beta", "b", Noon, "x")];
        Assert.StartsWith("[1 mod failed", BrokenModLogs.Summary(one, null));
        Assert.StartsWith("[2 mods failed", BrokenModLogs.Summary(two, null));
        Assert.Contains("Nov 8 update", BrokenModLogs.Summary(one, Noon));
        Assert.StartsWith("[2 mods failed", BrokenModLogs.Summary(two, Noon));
        Assert.Contains("Nov 8 update", BrokenModLogs.Summary(two, Noon));
    }
}
