using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;
using ModManager.Core.Text;
using ModManager.Tests.Text;

namespace ModManager.Tests.LibraryCheck;

/// <summary>A finding made in one language reads in the language it is shown in (L8a, core-text: store the kind and
/// data, compose when shown).</summary>
public class LibraryFindingRecomposesTests
{
    [Fact]
    public void A_missing_game_found_in_English_reads_in_German()
    {
        var root = Path.Combine(Path.GetTempPath(), "l8a-missing-" + Guid.NewGuid().ToString("N")); // never created
        var reg = new GameRegistry { Games = [new GameEntry { Id = "g", GameName = "ELDEN RING", Engine = "custom", GameRoot = root }] };
        var f = Assert.Single(LibraryChecker.Find(reg, Array.Empty<GameManifestEntry>(), Array.Empty<InstalledGame>()));
        var english = f.Problem;

        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(CoreText.Format("LibraryCheck_Missing", "ELDEN RING", root), f.Problem);
        Assert.NotEqual(english, f.Problem);
    }

    [Fact]
    public void A_two_part_fix_joins_its_parts_in_the_language_it_is_shown_in()
    {
        var fix = new FindingText([StoredText.Of("LibraryCheck_MovedFix", @"D:\Games\X"), StoredText.PluralOf("LibraryCheck_MovedData", 3)]);
        using var _ = new UiCultureScope("ru-RU");
        Assert.Equal(CoreText.Sentences(CoreText.Format("LibraryCheck_MovedFix", @"D:\Games\X"), CoreText.Plural("LibraryCheck_MovedData", 3)),
            fix.Show());
    }
}
