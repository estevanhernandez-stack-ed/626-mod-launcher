using ModManager.Core;
using ModManager.Core.Stores;

namespace ModManager.Tests.Stores;

/// <summary>Game Pass covers: the Store id comes from the install's MicrosoftGame.config, the portrait from
/// Microsoft's public product catalog. Fixture JSON is the real catalog shape for Skyrim SE (9P03JGQ4S1GC),
/// trimmed.</summary>
public class MicrosoftStoreArtTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-msart-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private const string RealConfig =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Game configVersion=\"1\">\n"
        + "  <Identity Name=\"BethesdaSoftworks.SkyrimSE-PC\" Publisher=\"CN=21E520D9-F467-4438-A16E-79ADDBE4ECB1\" Version=\"1.7.104.0\" />\n"
        + "  <StoreId>9P03JGQ4S1GC</StoreId>\n</Game>\n";

    private const string CatalogJson = """
        {"Product":{"LocalizedProperties":[{"ProductTitle":"The Elder Scrolls V: Skyrim Special Edition (PC)","Images":[
          {"ImagePurpose":"Screenshot","Width":1920,"Height":1080,"Uri":"//store-images.s-microsoft.com/image/apps.4677.shot"},
          {"ImagePurpose":"BoxArt","Width":1080,"Height":1080,"Uri":"//store-images.s-microsoft.com/image/apps.4794.box"},
          {"ImagePurpose":"Poster","Width":720,"Height":1080,"Uri":"//store-images.s-microsoft.com/image/apps.64810.poster"}
        ]}]}}
        """;

    private string Game(string? config, bool underContent = false)
    {
        var root = Path.Combine(_root, "game");
        var dir = underContent ? Path.Combine(root, "Content") : root;
        Directory.CreateDirectory(dir);
        if (config is not null) File.WriteAllText(Path.Combine(dir, "MicrosoftGame.config"), config);
        return root;
    }

    [Fact]
    public void The_Store_id_is_read_from_the_installs_MicrosoftGame_config()
        => Assert.Equal("9P03JGQ4S1GC", MicrosoftStoreArt.StoreIdFor(Game(RealConfig)));

    [Fact]
    public void A_game_root_one_level_above_Content_still_finds_the_config()
        => Assert.Equal("9P03JGQ4S1GC", MicrosoftStoreArt.StoreIdFor(Game(RealConfig, underContent: true)));

    [Theory]
    [InlineData(null)]                                                          // no config: not a Game Pass install
    [InlineData("<Game><Identity Name=\"x\" /></Game>")]                        // no StoreId element
    [InlineData("<Game><StoreId>../../evil</StoreId></Game>")]                  // not a Store id: never reaches a file name or URL
    [InlineData("<Game><StoreId>9P03</StoreId></Game>")]                        // wrong length
    [InlineData("not xml at all <")]                                            // torn file
    public void Anything_but_a_clean_Store_id_reads_as_none(string? config)
        => Assert.Null(MicrosoftStoreArt.StoreIdFor(Game(config)));

    [Fact]
    public void A_missing_or_empty_game_root_reads_as_none()
    {
        Assert.Null(MicrosoftStoreArt.StoreIdFor(null));
        Assert.Null(MicrosoftStoreArt.StoreIdFor(Path.Combine(_root, "nowhere")));
    }

    [Fact]
    public void The_catalog_url_asks_for_the_product_by_id()
        => Assert.Equal("https://displaycatalog.mp.microsoft.com/v7.0/products/9P03JGQ4S1GC?market=US&languages=en-US",
            MicrosoftStoreArt.CatalogUrl("9P03JGQ4S1GC"));

    [Fact]
    public void The_poster_is_the_portrait_picked_from_the_catalog_answer()
        => Assert.Equal("https://store-images.s-microsoft.com/image/apps.64810.poster",
            MicrosoftStoreArt.PosterUrlFrom(CatalogJson));

    [Fact]
    public void No_poster_means_no_cover_rather_than_a_square_box_or_a_screenshot()
        => Assert.Null(MicrosoftStoreArt.PosterUrlFrom(CatalogJson.Replace("\"Poster\"", "\"Logo\"")));

    [Theory]
    [InlineData("//evil.example.com/image/x")]                  // only Microsoft's image host is fetched
    [InlineData("http://store-images.s-microsoft.com/image/x")] // never plain http
    [InlineData("file:///C:/Windows/win.ini")]
    public void A_poster_uri_off_Microsofts_image_host_is_refused(string uri)
        => Assert.Null(MicrosoftStoreArt.PosterUrlFrom(CatalogJson.Replace("//store-images.s-microsoft.com/image/apps.64810.poster", uri)));

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("{\"Product\":null}")]
    [InlineData("{\"Product\":{\"LocalizedProperties\":[]}}")]
    [InlineData("<html>Service Unavailable</html>")]
    public void A_catalog_answer_without_images_reads_as_none(string json)
        => Assert.Null(MicrosoftStoreArt.PosterUrlFrom(json));

    [Fact]
    public void A_Steam_game_keys_its_cover_by_its_app_id()
        => Assert.Equal("489830", MicrosoftStoreArt.CoverKeyFor(new GameEntry { SteamAppId = "489830", GameRoot = Game(RealConfig) }));

    [Fact]
    public void A_Game_Pass_game_with_no_Steam_id_keys_its_cover_by_its_Store_id()
        => Assert.Equal("ms-9P03JGQ4S1GC", MicrosoftStoreArt.CoverKeyFor(new GameEntry { GameRoot = Game(RealConfig) }));

    [Fact]
    public void A_game_with_neither_has_no_cover_key()
        => Assert.Null(MicrosoftStoreArt.CoverKeyFor(new GameEntry { GameRoot = Game(null) }));

    [Theory]
    [InlineData("ms-9P03JGQ4S1GC", "9P03JGQ4S1GC")]
    [InlineData("489830", null)]
    [InlineData("ms-../x", null)]
    [InlineData(null, null)]
    public void A_cover_key_names_its_Store_id_only_when_it_is_a_clean_one(string? key, string? storeId)
        => Assert.Equal(storeId, MicrosoftStoreArt.StoreIdOfKey(key));
}
