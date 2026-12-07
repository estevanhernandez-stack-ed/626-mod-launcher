using ModManager.Core.AgentTool;
using Xunit;

namespace ModManager.Tests.AgentTool;

/// <summary>Which launcher paths an MCP client can start through <c>cmd /d /c</c>. Measured 2026-12-06 through
/// Node's own spawn (what Claude Code and Claude Desktop use): with no space in the path cmd strips the quotes,
/// so <c>&amp;</c>, <c>^</c> and brackets are parsed; with a space, only <c>&amp;</c> and <c>^</c> still break it.
/// No quoting form survives the client's argument escaping, so Set up must say so instead of handing out a
/// command that fails silently.</summary>
public class AgentToolLauncherPathTests
{
    [Theory]
    [InlineData(@"C:\Users\Sam\.626modlauncher\bin\626-mcp.cmd")]
    [InlineData(@"C:\Users\Sam (Work)\.626modlauncher\bin\626-mcp.cmd")]
    [InlineData(@"C:\Users\José\.626modlauncher\bin\626-mcp.cmd")]
    [InlineData(@"C:\Users\Sam's!@#$%~{}\.626modlauncher\bin\626-mcp.cmd")]
    public void A_launcher_cmd_can_start_is_accepted(string launcher)
        => Assert.True(AgentToolInstall.CmdCanStart(launcher));

    [Theory]
    [InlineData(@"C:\Users\Sam&Co\.626modlauncher\bin\626-mcp.cmd")]
    [InlineData(@"C:\Users\Sam & Co\.626modlauncher\bin\626-mcp.cmd")]
    [InlineData(@"C:\Users\Sam^Co\.626modlauncher\bin\626-mcp.cmd")]
    [InlineData(@"C:\Users\Sam(Co)\.626modlauncher\bin\626-mcp.cmd")]
    public void A_launcher_cmd_would_misparse_is_refused(string launcher)
        => Assert.False(AgentToolInstall.CmdCanStart(launcher));
}
