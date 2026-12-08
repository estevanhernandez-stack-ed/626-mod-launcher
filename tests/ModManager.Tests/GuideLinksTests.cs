using ModManager.Core;

namespace ModManager.Tests;

/// <summary>The app links into <c>docs/guide/</c> on github.com. A page renamed or deleted in a later PR
/// would ship as a 404 from a hint's "Learn more", so every link the app can open is checked against
/// the repo here.</summary>
public class GuideLinksTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.App")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void Every_guide_link_resolves_to_a_file_in_the_repo()
    {
        var missing = GuideLinks.Pages.Where(p => !File.Exists(Path.Combine(RepoRoot(), "docs", "guide", p))).ToList();
        Assert.Empty(missing);
        Assert.EndsWith("/GETTING-STARTED.md", GuideLinks.Index);
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "GETTING-STARTED.md")));
    }

    [Fact]
    public void Every_hint_guide_page_is_a_listed_page()
    {
        var hints = new[]
        {
            HintPicker.ForLibrary(new HintContext { FoundGames = 1 }, new HashSet<string>()),
            HintPicker.ForMain(new HintContext { HasBanRiskChip = true }, new HashSet<string>()),
            HintPicker.ForMain(new HintContext { LoaderName = "x.dll" }, new HashSet<string>()),
            HintPicker.ForMain(new HintContext { JustEnabled = true }, new HashSet<string>()),
        };
        foreach (var h in hints) Assert.Contains(h!.GuidePage!, GuideLinks.Pages);
    }

    [Fact]
    public void The_index_links_every_guide_page()
    {
        var index = File.ReadAllText(Path.Combine(RepoRoot(), "GETTING-STARTED.md"));
        foreach (var p in GuideLinks.Pages) Assert.Contains($"docs/guide/{p}", index);
    }
}
