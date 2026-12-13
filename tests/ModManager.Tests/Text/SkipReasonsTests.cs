using ModManager.Core;
using ModManager.Core.LooseMods;
using Xunit;

namespace ModManager.Tests.Text;

/// <summary>The skip reasons are agent-facing codes compared by value. These pin the exact tokens the agent
/// reads. The behavior pin (a kept collision is dropped from the agent's refused list) is
/// <c>IntakeToolsTests.A_collision_is_skipped_unless_named_in_replace</c>.</summary>
public class SkipReasonsTests
{
    [Fact]
    public void Every_code_is_the_token_written_before_they_were_named()
    {
        Assert.Equal("unsafe path", SkipReasons.UnsafePath);
        Assert.Equal("kept existing", SkipReasons.KeptExisting);
        Assert.Equal("already present", SkipReasons.AlreadyPresent);
        Assert.Equal("already installed", SkipReasons.AlreadyInstalled);
        Assert.Equal("location is managed by another tool", SkipReasons.ManagedByAnotherTool);
        Assert.Equal("not a mod file", SkipReasons.NotAModFile);
        Assert.Equal("not a recognized loose mod", SkipReasons.NotARecognizedLooseMod);
        Assert.Equal(SkipReasons.NotARecognizedLooseMod, LooseRootIntake.RefusalReason);
    }
}
