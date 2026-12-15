using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;

namespace ModManager.Tests.LibraryCheck;

public class LibraryPossessiveTests
{
    [Fact]
    public void A_missing_finding_for_a_name_ending_in_s_takes_the_same_possessive_as_any_other()
    {
        var root = Path.Combine(Path.GetTempPath(), "mmb-copy-" + Guid.NewGuid().ToString("N"), "gone");
        var reg = new GameRegistry
        {
            Games = new List<GameEntry> { new() { Id = "mhw", GameName = "Monster Hunter Wilds", Engine = "custom", GameRoot = root } },
        };
        var f = Assert.Single(LibraryChecker.Find(reg, Array.Empty<GameManifestEntry>(), Array.Empty<InstalledGame>()));
        Assert.Equal($"626 can't find Monster Hunter Wilds's folder at {root}.", f.Problem);
    }
}
