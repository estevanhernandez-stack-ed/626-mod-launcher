using System.Text.Json;
using ModManager.Core;
using ModManager.Core.Manifest;
using ModManager.Core.Persistence;
using ModManager.Mcp;
using ModManager.Mcp.Tools;

namespace ModManager.Tests.Mcp;

/// <summary>
/// Found in the case 1 smoke (2026-12-06): a second copy of a High-risk game, added by an agent with no store id (a GOG
/// copy, registered as "-2"), read as ban risk None, so set_mod_enabled was never gated. Naming the entry it is keeps the
/// entry's facts and its risk, as the app's game picker does.
///
/// <para>In ManifestState, not McpDataRoot: the risk comes from the feed (the embedded snapshot rates nothing), so this sets
/// the process-global remote manifest as well as McpConfig.DataRoot, and ManifestState runs with nothing alongside.</para>
/// </summary>
[Collection("ManifestState")]
public class RegisterGameManifestIdTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-mcp-manifestid-");
    private readonly string _savedDataRoot = McpConfig.DataRoot;

    public RegisterGameManifestIdTests()
    {
        McpConfig.DataRoot = Path.Combine(_root, "appdata");
        EffectiveManifest.SetRemote(new GameManifest
        {
            Games = new[]
            {
                new GameManifestEntry
                {
                    Id = "elden-ring", Name = "ELDEN RING", Engine = "fromsoft", BanRisk = "high",
                    Stores = new StoreIds { SteamAppId = "1245620" },
                },
            },
        });
    }

    public void Dispose()
    {
        EffectiveManifest.SetRemote(null);
        McpConfig.DataRoot = _savedDataRoot;
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private static JsonElement Json(object result) => JsonSerializer.SerializeToElement(result);
    private static IReadOnlyList<GameEntry> Games() => RegistryStore.Load(McpConfig.DataRoot).Games;

    private (string Steam, string Gog) TwoCopies()
    {
        var steam = Path.Combine(_root, "steam", "ELDEN RING");
        var gog = Path.Combine(_root, "gog", "ELDEN RING");
        Directory.CreateDirectory(steam);
        Directory.CreateDirectory(gog);
        Assert.True(Json(GameWriteTools.RegisterGame("ELDEN RING", steam, steamAppId: "1245620")).GetProperty("ok").GetBoolean());
        return (steam, gog);
    }

    [Fact]
    public void A_second_copy_named_by_its_manifest_entry_keeps_the_entrys_engine_and_ban_risk()
    {
        var (steam, gogRoot) = TwoCopies();

        var r = Json(GameWriteTools.RegisterGame("ELDEN RING (GOG)", gogRoot, manifestId: "elden-ring"));

        Assert.True(r.GetProperty("ok").GetBoolean(), r.GetRawText());
        Assert.Equal("curated", r.GetProperty("engineSource").GetString());
        var gog = Games().Single(g => g.GameRoot == gogRoot);
        Assert.Equal("elden-ring", gog.ManifestId);
        Assert.Equal("fromsoft", gog.Engine);
        Assert.NotEqual("elden-ring", gog.Id);                                     // a second copy, kept apart
        Assert.Equal(GameBanRisk.High, BanRiskCatalog.Effective(gog));
        Assert.Equal(GameBanRisk.High, BanRiskCatalog.Effective(Games().Single(g => g.GameRoot == steam)));
    }

    // The gap itself, so the test above can't pass on a fixture that rates every copy.
    [Fact]
    public void Without_it_the_same_copy_reads_as_no_risk()
    {
        var (_, gogRoot) = TwoCopies();

        Json(GameWriteTools.RegisterGame("ELDEN RING (GOG)", gogRoot, engine: "fromsoft"));

        Assert.Equal(GameBanRisk.None, BanRiskCatalog.Effective(Games().Single(g => g.GameRoot == gogRoot)));
    }
}
