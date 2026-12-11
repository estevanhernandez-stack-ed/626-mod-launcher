using ModManager.Core;
using ModManager.Core.Manifest;
using ModManager.Core.Stores;
using Xunit;

namespace ModManager.Tests.Stores;

// An EA app game's cover is the same game's Steam poster: the manifest entry that names its EA content id also
// names its Steam app id, and Steam's library capsule is the real 2:3 box art. Nothing is cropped.
public class EaCoverTests
{
    private static GameManifestEntry Entry(string id, string? steam, string? ea)
        => new() { Id = id, Stores = new StoreIds { SteamAppId = steam, EaContentId = ea } };

    private static readonly IReadOnlyList<GameManifestEntry> Manifest = new[]
    {
        Entry("madden-nfl-27", "3940610", "16425895"),
        Entry("ea-sports-college-football-27", "4032350", "16425899"),
        Entry("ea-only", null, "11111111"),
        Entry("bad-steam-id", "../../x", "22222222"),
    };

    [Theory]
    [InlineData("16425895", "3940610")]
    [InlineData("16425899", "4032350")]
    public void An_EA_content_id_maps_to_its_Steam_app_id_through_the_manifest(string contentId, string steam)
        => Assert.Equal(steam, EaCover.SteamAppIdFor(contentId, Manifest));

    [Theory]
    [InlineData("11111111")]  // the entry has no Steam id: no cover rather than a crop
    [InlineData("99999999")]  // no entry at all
    [InlineData("22222222")]  // a Steam id that isn't digits never becomes a cover key
    [InlineData(null)]
    [InlineData("")]
    public void No_clean_Steam_id_means_no_cover(string? contentId)
        => Assert.Null(EaCover.SteamAppIdFor(contentId, Manifest));

    [Fact]
    public void A_registered_EA_game_takes_the_Steam_poster_as_its_cover_key()
    {
        var game = new GameEntry { Id = "madden-nfl-27", EaContentId = "16425895" };
        Assert.Equal("3940610", MicrosoftStoreArt.CoverKeyFor(game, Manifest));
    }

    [Fact]
    public void A_game_with_its_own_Steam_id_keeps_it()
    {
        var game = new GameEntry { Id = "x", SteamAppId = "123", EaContentId = "16425895" };
        Assert.Equal("123", MicrosoftStoreArt.CoverKeyFor(game, Manifest));
    }

    [Fact]
    public void An_EA_game_the_manifest_has_no_Steam_id_for_keeps_its_placeholder()
    {
        var game = new GameEntry { Id = "ea-only", EaContentId = "11111111" };
        Assert.Null(MicrosoftStoreArt.CoverKeyFor(game, Manifest));
    }
}
