using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;

namespace ModManager.Tests.LibraryCheck;

public class LibraryCopyTests
{
    [Theory]
    [InlineData("ELDEN RING", "ELDEN RING's")]
    [InlineData("Monster Hunter Wilds", "Monster Hunter Wilds'")]
    [InlineData("Hades II", "Hades II's")]
    public void Possessive_takes_a_bare_apostrophe_after_an_s(string name, string expected)
        => Assert.Equal(expected, LibraryCopy.Possessive(name));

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
