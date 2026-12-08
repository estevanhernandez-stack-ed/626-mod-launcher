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

    // Installed copies link to blob/master, so a page renamed or deleted later turns every shipped "Learn more"
    // into a 404 while GuideLinks.Pages (the current build's list) stays green. Append-only: a page that ever
    // shipped stays, and a rename leaves a short stub at the old name pointing at the new one.
    private static readonly string[] EverPublished =
    {
        "adding-a-game.md", "your-first-mod.md", "turning-mods-off.md",
        "getting-your-files-back.md", "ban-risk.md", "loaders.md",
    };

    [Fact]
    public void Every_guide_page_that_ever_shipped_still_exists()
    {
        var missing = EverPublished.Where(p => !File.Exists(Path.Combine(RepoRoot(), "docs", "guide", p))).ToList();
        Assert.Empty(missing);
        Assert.Empty(GuideLinks.Pages.Except(EverPublished)); // a new page joins EverPublished in the same PR
    }

    [Fact]
    public void The_index_links_every_guide_page()
    {
        var index = File.ReadAllText(Path.Combine(RepoRoot(), "GETTING-STARTED.md"));
        foreach (var p in GuideLinks.Pages) Assert.Contains($"docs/guide/{p}", index);
    }
}
