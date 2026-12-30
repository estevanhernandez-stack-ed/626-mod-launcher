using System.Xml.Linq;

namespace ModManager.Tests.Activation;

/// <summary>Outside activation: the Store build declares the mod626: scheme in its package manifest, so Windows
/// routes a mod626: link to the installed packaged app. The scheme name is mod626, not 626mod: a URI scheme must
/// start with a letter.</summary>
public class StoreManifestProtocolTests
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
    public void The_Store_build_declares_mod626_and_passes_the_url_as_the_argument()
    {
        var doc = XDocument.Load(Path.Combine(RepoRoot(), "src", "ModManager.App", "Package.appxmanifest"));
        var protocols = doc.Descendants().Where(e => e.Name.LocalName == "Protocol").ToList();
        var ours = Assert.Single(protocols, p => (string?)p.Attribute("Name") == "mod626");
        Assert.Equal("%1", (string?)ours.Attribute("Parameters"));
        Assert.Equal("http://schemas.microsoft.com/appx/manifest/uap/windows10/10", ours.Name.NamespaceName);
    }
}
