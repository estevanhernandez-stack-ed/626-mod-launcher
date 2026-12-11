using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginOrderRulesTests
{
    private static PluginHeader H(bool master = false, bool light = false, params string[] masters) => new(master, light, masters);
    private static PluginFacts F(string name, PluginHeader? h = null) => new(name, h);

    [Theory]
    [InlineData("A.esm", false, false, PluginGroup.Masters)]
    [InlineData("A.esl", false, false, PluginGroup.Masters)]
    [InlineData("A.esp", true, false, PluginGroup.Masters)]
    [InlineData("A.esp", false, true, PluginGroup.Plugins)]   // a light .esp is not hoisted (Task 0)
    [InlineData("A.esp", false, false, PluginGroup.Plugins)]
    public void Group_follows_the_engine_rule(string name, bool master, bool light, PluginGroup g)
        => Assert.Equal(g, PluginOrderRules.GroupOf(name, H(master, light)));

    [Fact]
    public void An_unreadable_header_groups_by_extension_alone()
    {
        Assert.Equal(PluginGroup.Plugins, PluginOrderRules.GroupOf("A.esp", null));
        Assert.Equal(PluginGroup.Masters, PluginOrderRules.GroupOf("A.esm", null));
    }

    [Fact]
    public void Masters_first_then_plugins_is_valid()
        => Assert.Null(PluginOrderRules.Validate(new[] { F("M.esm"), F("A.esp"), F("B.esp") }));

    [Fact]
    public void A_plugin_above_a_master_is_refused_with_its_sentence()
    {
        var why = PluginOrderRules.Validate(new[] { F("A.esp"), F("M.esm") });
        Assert.Equal("A.esp is a regular plugin, so it loads after every master. 626 won't place it above M.esm.", why);
    }

    [Fact]
    public void A_plugin_above_its_own_master_is_refused_with_its_sentence()
    {
        var why = PluginOrderRules.Validate(new[] { F("Patch.esp", H(masters: "Base.esp")), F("Base.esp") });
        Assert.Equal("Patch.esp needs Base.esp, so it has to load after it. 626 won't move it above Base.esp.", why);
    }

    [Fact]
    public void A_master_named_but_not_in_the_list_is_not_an_order_problem()
        => Assert.Null(PluginOrderRules.Validate(new[] { F("Patch.esp", H(masters: "Skyrim.esm")) }));

    [Fact]
    public void Missing_masters_are_found_and_implicit_ones_are_not()
    {
        var active = new[] { F("A.esp", H(masters: new[] { "Skyrim.esm", "SkyUI_SE.esp", "Lib.esm" })), F("Lib.esm") };
        var missing = PluginOrderRules.FindMissing(active, m => m == "Skyrim.esm", _ => null);
        Assert.Equal(new[] { new MissingMaster("A.esp", "SkyUI_SE.esp", null) }, missing);
    }

    [Fact]
    public void A_master_that_is_installed_but_off_names_its_row()
    {
        var active = new[] { F("A.esp", H(masters: "SkyUI_SE.esp")) };
        var missing = PluginOrderRules.FindMissing(active, _ => false, m => m == "SkyUI_SE.esp" ? "SkyUI_SE" : null);
        Assert.Equal("SkyUI_SE", Assert.Single(missing).OffRow);
    }

    [Fact]
    public void Master_matching_ignores_case()
        => Assert.Empty(PluginOrderRules.FindMissing(new[] { F("A.esp", H(masters: "lib.ESM")), F("Lib.esm") }, _ => false, _ => null));

    [Fact]
    public void An_unreadable_header_is_never_reported_missing_anything()
        => Assert.Empty(PluginOrderRules.FindMissing(new[] { F("A.esp", null) }, _ => false, _ => null));
}
