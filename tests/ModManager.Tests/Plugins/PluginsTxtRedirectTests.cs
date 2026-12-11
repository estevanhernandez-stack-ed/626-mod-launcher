using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginsTxtRedirectTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-redir-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    [Fact]
    public void A_copy_in_the_package_cache_means_the_write_was_redirected()
    {
        var la = Path.Combine(_root, "Local");
        var cache = Path.Combine(_root, "Packages", "Fam", "LocalCache", "Local");
        var real = Path.Combine(la, "Skyrim Special Edition MS", "Plugins.txt");
        Assert.False(PluginsTxtRedirect.IsRedirected(la, cache, real));
        TestSupport.Write(Path.Combine(cache, "Skyrim Special Edition MS", "Plugins.txt"), "# h\n");
        Assert.True(PluginsTxtRedirect.IsRedirected(la, cache, real));
    }
}
