using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;

namespace ModManager.Tests.LibraryCheck;

public class LibraryCopyTests
{
    [Theory]
    [InlineData("ELDEN RING", false)]
    [InlineData("Monster Hunter Wilds", true)]
    [InlineData("Hades II", false)]
    public void EndsInS_is_true_only_for_a_name_ending_in_s(string name, bool expected)
        => Assert.Equal(expected, LibraryCopy.EndsInS(name));

    [Fact]
    public void A_missing_finding_for_a_name_ending_in_s_has_no_double_s()
    {
        var root = Path.Combine(Path.GetTempPath(), "mmb-copy-" + Guid.NewGuid().ToString("N"), "gone");
        var reg = new GameRegistry
        {
            Games = new List<GameEntry> { new() { Id = "mhw", GameName = "Monster Hunter Wilds", Engine = "custom", GameRoot = root } },
        };
        var f = Assert.Single(LibraryChecker.Find(reg, Array.Empty<GameManifestEntry>(), Array.Empty<InstalledGame>()));
        Assert.Equal($"626 can't find Monster Hunter Wilds' folder at {root}.", f.Problem);
    }
}
