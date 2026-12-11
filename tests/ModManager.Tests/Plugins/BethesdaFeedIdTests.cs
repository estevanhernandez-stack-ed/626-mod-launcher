using ModManager.Core;
using ModManager.Core.Manifest;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

// Drives GameOf through the real lookup against a merged remote feed, where Skyrim SE's id is the feed's
// long one, not the snapshot's skyrim-se. In the ManifestState collection: SetRemote is process-global.
[Collection("ManifestState")]
public class BethesdaFeedIdTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-bfi-");
    public void Dispose() { EffectiveManifest.SetRemote(null); try { Directory.Delete(_root, true); } catch { } }

    private static void Feed(string id, string steamAppId)
        => EffectiveManifest.SetRemote(new GameManifest
        {
            Games = new[] { new GameManifestEntry { Id = id, Name = id, Stores = new StoreIds { SteamAppId = steamAppId } } },
        });

    [Fact]
    public void Skyrim_SE_under_the_feeds_id_is_still_Skyrim_SE()
    {
        Feed("the-elder-scrolls-v-skyrim-special-edition", "489830");
        Assert.Equal(BethesdaGame.SkyrimSE, BethesdaPluginsPath.GameOf(new GameEntry { Engine = "bethesda", SteamAppId = "489830" }, _root));
        // A registration still carrying the snapshot's old id reaches the same entry through the alias.
        Assert.Equal(BethesdaGame.SkyrimSE, BethesdaPluginsPath.GameOf(new GameEntry { Engine = "bethesda", ManifestId = "skyrim-se" }, _root));
    }

    [Fact]
    public void Enderal_under_the_feeds_id_stays_out_even_with_a_Skyrim_executable()
    {
        Feed("enderal-forgotten-stories-special-edition", "933480");
        File.WriteAllText(Path.Combine(_root, "SkyrimSE.exe"), "x");
        Assert.Null(BethesdaPluginsPath.GameOf(new GameEntry { Engine = "bethesda", SteamAppId = "933480" }, _root));
    }
}
