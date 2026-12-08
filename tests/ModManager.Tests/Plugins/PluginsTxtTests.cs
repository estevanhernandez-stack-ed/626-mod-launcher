using System.Text;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginsTxtTests
{
    // The exact bytes Game Pass Skyrim SE 1.7.104 wrote on Neb, 2026-12-08: header only, LF, no BOM.
    internal const string RealHeader =
        "# This file is used by Skyrim to keep track of your downloaded content.\n# Please do not modify this file.\n";

    private static byte[] B(string s) => Encoding.Latin1.GetBytes(s);
    private static string S(byte[] b) => Encoding.Latin1.GetString(b);

    [Theory]
    [InlineData(RealHeader)]
    [InlineData("# header\r\n*A.esp\r\nB.esp\r\n")]
    [InlineData("# x\n*A.esp\n# another tool's note\nB.esp")]  // no trailing newline
    [InlineData("# x\n*A.esp\r\nB.esp\n")]  // mixed endings
    public void Round_trip_without_edits_is_byte_identical(string text)
        => Assert.Equal(B(text), PluginsTxt.Parse(B(text)).Serialize());

    [Fact]
    public void Round_trip_keeps_a_bom_and_an_edit_keeps_it_too()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(B("# x\r\n*A.esp\r\n")).ToArray();
        Assert.Equal(bytes, PluginsTxt.Parse(bytes).Serialize());
        var t = PluginsTxt.Parse(bytes);
        t.Activate("B.esp", below: "A.esp");
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(B("# x\r\n*A.esp\r\n*B.esp\r\n")).ToArray(), t.Serialize());
    }

    [Fact]
    public void A_cp1252_byte_in_another_tools_line_survives_a_round_trip()
    {
        var bytes = B("# café notes\n*A.esp\n");
        var t = PluginsTxt.Parse(bytes);
        t.Activate("B.esp", below: "A.esp");
        Assert.Equal(B("# café notes\n*A.esp\n*B.esp\n"), t.Serialize());
    }

    [Fact]
    public void ActiveInOrder_lists_only_starred_lines_in_file_order()
    {
        var t = PluginsTxt.Parse(B("# h\n*B.esp\nC.esp\n*A.esm\n"));
        Assert.Equal(new[] { "B.esp", "A.esm" }, t.ActiveInOrder);
        Assert.True(t.IsListed("C.esp"));
        Assert.False(t.IsActive("C.esp"));
    }

    [Fact]
    public void Activate_below_an_anchor_inserts_directly_under_it()
    {
        var t = PluginsTxt.Parse(B(RealHeader + "*A.esp\n*C.esp\n"));
        t.Activate("B.esp", below: "A.esp");
        Assert.Equal(RealHeader + "*A.esp\n*B.esp\n*C.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_below_an_anchor_whose_line_is_gone_goes_to_the_end()
    {
        var t = PluginsTxt.Parse(B(RealHeader + "*A.esp\n"));
        t.Activate("B.esp", below: "Gone.esp");
        Assert.Equal(RealHeader + "*A.esp\n*B.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_into_a_header_only_file_with_no_trailing_newline_adds_one_first()
    {
        var t = PluginsTxt.Parse(B("# h"));
        t.Activate("A.esp", below: null);
        Assert.Equal("# h\n*A.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_flips_an_existing_inactive_line_in_place_when_there_is_no_anchor()
    {
        var t = PluginsTxt.Parse(B("# h\n*A.esp\nB.esp\n*C.esp\n"));
        t.Activate("B.esp", below: null);
        Assert.Equal("# h\n*A.esp\n*B.esp\n*C.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_moves_an_existing_line_below_its_anchor_with_no_duplicate()
    {
        // The probe's trap: the game had already appended an inactive line.
        var t = PluginsTxt.Parse(B("# h\n*A.esp\n*C.esp\nB.esp\n"));
        t.Activate("B.esp", below: "A.esp");
        Assert.Equal("# h\n*A.esp\n*B.esp\n*C.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_below_an_unterminated_last_line_terminates_it_first()
    {
        var t = PluginsTxt.Parse(B("# x\n*A.esp"));
        t.Activate("B.esp", below: "A.esp");
        Assert.Equal("# x\n*A.esp\n*B.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_matches_an_existing_line_regardless_of_case()
    {
        var t = PluginsTxt.Parse(B("# h\nmymod.esp\n"));
        t.Activate("MyMod.esp", below: null);
        Assert.Equal("# h\n*mymod.esp\n", S(t.Serialize()));
        Assert.True(t.IsActive("MYMOD.ESP"));
    }

    [Fact]
    public void Deactivate_removes_the_line_and_leaves_other_tools_lines_in_place()
    {
        var t = PluginsTxt.Parse(B("# h\n*A.esp\n# kept by another tool\n*B.esp\n"));
        t.Deactivate("A.esp");
        Assert.Equal("# h\n# kept by another tool\n*B.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void AnchorFor_is_the_nearest_plugin_line_above_active_or_not()
    {
        var t = PluginsTxt.Parse(B("# h\n*A.esp\nB.esp\n# note\n*C.esp\n"));
        Assert.Equal("B.esp", t.AnchorFor("C.esp"));
        Assert.Null(t.AnchorFor("A.esp"));
        Assert.Null(t.AnchorFor("Missing.esp"));
    }

    [Fact]
    public void Reorder_refills_the_active_slots_and_leaves_inactive_and_comment_lines_put()
    {
        var t = PluginsTxt.Parse(B("# h\n*A.esp\nX.esp\n*B.esp\n# note\n*C.esp\n"));
        t.Reorder(new[] { "C.esp", "A.esp", "B.esp" });
        Assert.Equal("# h\n*C.esp\nX.esp\n*A.esp\n# note\n*B.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Reorder_does_not_throw_when_two_active_lines_differ_only_in_case()
    {
        var t = PluginsTxt.Parse(B("*A.esp\n*a.esp\n*B.esp\n"));
        t.Reorder(new[] { "B.esp", "A.esp" });
        var active = t.ActiveInOrder;
        Assert.True(active.ToList().FindIndex(n => n == "B.esp") < active.ToList().FindIndex(n => n == "A.esp"));
        Assert.Contains("a.esp", active);
    }

    [Fact]
    public void Reorder_activates_a_listed_plugin_that_was_inactive_or_absent()
    {
        var t = PluginsTxt.Parse(B("# h\n*A.esp\nB.esp\n"));
        t.Reorder(new[] { "B.esp", "A.esp", "N.esp" });
        Assert.Equal(new[] { "B.esp", "A.esp", "N.esp" }, t.ActiveInOrder);
        Assert.Equal(3, S(t.Serialize()).Split('\n').Count(l => l.StartsWith('*')));
    }

    [Theory]
    [InlineData("MyMod.esp", true)]
    [InlineData("Unofficial Skyrim Special Edition Patch.esp", true)]
    [InlineData("Café.esp", false)]
    [InlineData("*Star.esp", false)]
    [InlineData("#Hash.esp", false)]
    [InlineData("NotAPlugin.bsa", false)]
    public void IsSafeName_accepts_only_printable_ascii_plugin_names(string name, bool safe)
        => Assert.Equal(safe, PluginsTxt.IsSafeName(name));
}
