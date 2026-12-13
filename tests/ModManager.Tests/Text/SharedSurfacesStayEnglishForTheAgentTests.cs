using System.Globalization;
using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>KnownGood and BrokenModLogs feed both the App's strip and the agent tool's get_what_changed. In the App's
/// process they follow the UI language; once the agent tool pins its culture they are plain English, from the same
/// table, even with the pseudo table in place.</summary>
public class SharedSurfacesStayEnglishForTheAgentTests
{
    private static readonly DateTime Noon = new(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc);

    private static string Broken() => BrokenModLogs.Summary([new BrokenMod("Alpha", "a.log", Noon, "x")], Noon)!;
    private static string Changed() => new KnownGoodDiff(Noon, true, ["A"], [], []).Describe()!;

    [Fact]
    public void In_the_App_they_follow_the_UI_language()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.StartsWith("[", Broken());
        Assert.StartsWith("[", Changed());
    }

    [Fact]
    // Proves Pin plus Core only. The other links are McpCultureTests.The_agent_tool_pins_English_before_anything_else_runs
    // (Program calls Pin first) and McpCultureTests.Pin_sets_the_invariant_UI_culture.
    public void In_the_agent_tool_they_are_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        var was = CultureInfo.CurrentUICulture;
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            Assert.Equal("1 mod failed to start after the game's Nov 8 update: Alpha. They usually need a new release from their authors.", Broken());
            Assert.Equal("Since mods last loaded cleanly on Nov 8: the game updated; you turned on A.", Changed());
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
        }
    }
}
