using System.Xml.Linq;
using ModManager.Core.Text;

namespace ModManager.Tests.Globalization;

/// <summary>L3b: three lists name the UI languages 626 ships, and they must be one list. The manifest declares them to the
/// Store, the csproj keeps their .mui folders, and Core resolves against them. L1 trap 1: x-generate declared German the
/// moment one German key existed.</summary>
public class ShippedLanguagesAgreeTests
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
    public void The_shipped_list_the_manifest_and_the_trim_agree()
    {
        var app = Path.Combine(RepoRoot(), "src", "ModManager.App");

        var manifest = XDocument.Load(Path.Combine(app, "Package.appxmanifest"))
            .Descendants().Where(e => e.Name.LocalName == "Resource")
            .Select(e => (string?)e.Attribute("Language") ?? "").ToList();
        var trim = XDocument.Load(Path.Combine(app, "ModManager.App.csproj"))
            .Descendants().Where(e => e.Name.LocalName == "ShippedUiLanguage")
            .Select(e => (string?)e.Attribute("Include") ?? "").ToList();

        Assert.NotEmpty(manifest);
        Assert.NotEmpty(trim);
        Assert.DoesNotContain(manifest, l => l.Equals("x-generate", StringComparison.OrdinalIgnoreCase));

        var shipped = UiLanguage.Shipped.ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.True(shipped.SetEquals(manifest), "Package.appxmanifest Resource list differs from UiLanguage.Shipped: " + string.Join(",", manifest));
        Assert.True(shipped.SetEquals(trim), "csproj ShippedUiLanguage items differ from UiLanguage.Shipped: " + string.Join(",", trim));
    }

    // L8: WinUI names its Simplified Chinese folder zh-CN. A trim that kept folders by the shipped tag dropped it, and
    // WinUI's own control text (a text box's context menu, the date picker) fell back to English under Chinese. The
    // trim and the App's MUI preference both read the same name.
    [Fact]
    public void Each_shipped_language_keeps_the_WinUI_folder_it_reads()
    {
        var items = XDocument.Load(Path.Combine(RepoRoot(), "src", "ModManager.App", "ModManager.App.csproj"))
            .Descendants().Where(e => e.Name.LocalName == "ShippedUiLanguage")
            .ToDictionary(e => (string?)e.Attribute("Include") ?? "", e => (string?)e.Attribute("Mui") ?? "");

        foreach (var tag in UiLanguage.Shipped)
        {
            Assert.True(items.TryGetValue(tag, out var mui), tag + " has no ShippedUiLanguage item");
            Assert.Equal(UiLanguage.WinUiFolder(tag), mui);
        }
    }

    [Fact]
    public void A_language_ships_exactly_when_the_App_has_its_table()
    {
        var tables = Directory.GetDirectories(Path.Combine(RepoRoot(), "src", "ModManager.App", "Strings"))
            .Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.True(tables.SetEquals(UiLanguage.Shipped), "App tables: " + string.Join(",", tables));
    }
}
