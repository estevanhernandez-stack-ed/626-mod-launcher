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
}
