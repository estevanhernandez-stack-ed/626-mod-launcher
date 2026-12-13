using System.Globalization;

namespace ModManager.Tests.Mcp;

public class McpCultureTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Mcp")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void Pin_sets_the_invariant_UI_culture()
    {
        var was = CultureInfo.CurrentUICulture;
        var wasDefault = CultureInfo.DefaultThreadCurrentUICulture;
        try
        {
            CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("de-DE");
            CultureInfo.CurrentUICulture = new CultureInfo("de-DE");
            ModManager.Mcp.McpCulture.Pin();
            Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentUICulture);
            Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.DefaultThreadCurrentUICulture);
        }
        finally
        {
            // DefaultThreadCurrentUICulture is process-wide: put it back so parallel tests never see the pin.
            CultureInfo.DefaultThreadCurrentUICulture = wasDefault;
            CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    public void The_agent_tool_pins_English_before_anything_else_runs()
    {
        var program = File.ReadAllLines(Path.Combine(RepoRoot(), "src", "ModManager.Mcp", "Program.cs"));
        var firstCode = program.Select(l => l.Trim())
            .First(l => l.Length > 0 && !l.StartsWith("//") && !l.StartsWith("using "));
        Assert.Equal("ModManager.Mcp.McpCulture.Pin();", firstCode);
    }
}
