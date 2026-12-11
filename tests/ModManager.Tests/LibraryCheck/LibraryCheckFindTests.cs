using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;

namespace ModManager.Tests.LibraryCheck;

public class LibraryCheckFindTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-libcheck-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private const string Config =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Game configVersion=\"1\">\n"
        + "  <Identity Name=\"BethesdaSoftworks.SkyrimSE-PC\" Publisher=\"CN=21E520D9-F467-4438-A16E-79ADDBE4ECB1\" Version=\"1.7.104.0\" />\n"
        + "  <StoreId>9P03JGQ4S1GC</StoreId>\n"
        + "  <ExecutableList>\n    <Executable Name=\"SkyrimSELauncher.exe\" Id=\"Game\" />\n  </ExecutableList>\n</Game>\n";
    private const string XboxLaunch = @"shell:AppsFolder\BethesdaSoftworks.SkyrimSE-PC_3275kfvn8vcwc!Game";

    private string Folder(string name, string? config)
    {
        var dir = Path.Combine(_root, name);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "SkyrimSE.exe"), "exe");
        if (config is not null) File.WriteAllText(Path.Combine(dir, "MicrosoftGame.config"), config);
        return dir;
    }

    private static GameEntry Entry(string root, string? steamId, string? url, string? store = null) => new()
    {
        Id = "skyrim-se", GameName = "Skyrim Special Edition", Engine = "bethesda", GameRoot = root,
        SteamAppId = steamId, LaunchUrl = url, StoreSource = store,
        LaunchTargets = url is null ? Array.Empty<LaunchTarget>()
            : new[] { new LaunchTarget("Play", url.StartsWith("steam://") ? "steam" : "url", url) { IsDefault = true } },
    };

    private static GameRegistry Reg(params GameEntry[] games) => new() { Games = games.ToList() };

    private static IReadOnlyList<LibraryFinding> Find(GameRegistry r, params GameManifestEntry[] m)
        // These fixtures hand-build entries with no saved launch targets, so launch-stale would fire on them;
        // that kind has its own tests (LibraryCheckDiskKindsTests). This file is about the store and manifest kinds.
        => LibraryChecker.Find(r, m, Array.Empty<InstalledGame>())
            .Where(f => f.Kind is LibraryFindingKinds.StoreMismatch or LibraryFindingKinds.ManifestRelink).ToList();

    // --- store-mismatch -------------------------------------------------------------------------------

    [Fact]
    public void Game_Pass_folder_with_a_Steam_id_is_a_store_mismatch()
    {
        var root = Folder("gp", Config);
        var f = Assert.Single(Find(Reg(Entry(root, "489830", "steam://rungameid/489830"))));
        Assert.Equal(LibraryFindingKinds.StoreMismatch, f.Kind);
        Assert.Equal(LibraryFindingTier.Quiet, f.Tier);
        Assert.Equal("skyrim-se", f.GameId);
        Assert.Equal("Skyrim Special Edition is a Game Pass copy, but 626 has it down as a Steam game.", f.Problem);
    }

    [Fact]
    public void Game_Pass_folder_with_a_steam_launch_url_and_no_id_is_a_store_mismatch()
    {
        var root = Folder("gp2", Config);
        var f = Assert.Single(Find(Reg(Entry(root, null, "steam://rungameid/489830"))));
        Assert.Equal(LibraryFindingKinds.StoreMismatch, f.Kind);
    }

    [Fact]
    public void A_correct_xbox_entry_is_left_alone()
    {
        var root = Folder("gp3", Config);
        Assert.Empty(Find(Reg(Entry(root, null, XboxLaunch, "xbox"))));
    }

    [Fact]
    public void A_stray_config_with_no_identity_is_not_a_Game_Pass_copy()
    {
        var root = Folder("stray", "<Game><StoreId>9P03JGQ4S1GC</StoreId></Game>");
        Assert.Empty(Find(Reg(Entry(root, "489830", "steam://rungameid/489830"))));
    }

    [Fact]
    public void A_plain_Steam_folder_is_left_alone()
    {
        var root = Folder("steam", null);
        Assert.Empty(Find(Reg(Entry(root, "489830", "steam://rungameid/489830"))));
    }

    [Fact]
    public void The_proposed_entry_drops_Steam_for_Xbox_and_the_original_is_unchanged()
    {
        var root = Folder("gp4", Config);
        var original = Entry(root, "489830", "steam://rungameid/489830", "steam");
        var f = Assert.Single(Find(Reg(original)));
        var p = f.Proposed!;
        Assert.Null(p.SteamAppId);
        Assert.Equal("xbox", p.StoreSource);
        Assert.Equal(XboxLaunch, p.LaunchUrl);
        Assert.DoesNotContain(p.LaunchTargets, t => t.Kind == "steam" || t.Target.StartsWith("steam://"));
        var t0 = Assert.Single(p.LaunchTargets);
        Assert.Equal(XboxLaunch, t0.Target);
        Assert.Equal("Play (Xbox app)", t0.Label);

        Assert.Equal("489830", original.SteamAppId);
        Assert.Equal("steam", original.StoreSource);
        Assert.Equal("steam://rungameid/489830", original.LaunchUrl);
        Assert.Equal("steam", Assert.Single(original.LaunchTargets).Kind);
    }

    // --- manifest-relink ------------------------------------------------------------------------------

    private static GameManifestEntry M(string id, string? steam) => new()
    {
        Id = id, Name = id.ToUpperInvariant(), Stores = new StoreIds { SteamAppId = steam },
    };

    private GameEntry Linked(string? manifestId, string? steam = "489830")
    {
        var e = Entry(Folder("plain-" + Guid.NewGuid().ToString("N"), null), steam, null);
        e.ManifestId = manifestId;
        return e;
    }

    [Fact]
    public void A_dead_manifest_id_with_one_claimant_is_relinked()
    {
        var game = Linked("old-skyrim");
        var f = Assert.Single(Find(Reg(game), M("skyrim-se", "489830"), M("other", "1")));
        Assert.Equal(LibraryFindingKinds.ManifestRelink, f.Kind);
        Assert.Equal(LibraryFindingTier.Quiet, f.Tier);
        Assert.Equal("skyrim-se", f.Proposed!.ManifestId);
        Assert.Equal("old-skyrim", game.ManifestId);
    }

    [Fact]
    public void Two_claimants_means_no_finding()
        => Assert.Empty(Find(Reg(Linked("old-skyrim")), M("a", "489830"), M("b", "489830")));

    [Fact]
    public void A_valid_manifest_id_means_no_finding()
        => Assert.Empty(Find(Reg(Linked("skyrim-se")), M("skyrim-se", "489830"), M("b", "489830")));

    [Fact]
    public void A_null_manifest_id_means_no_finding()
        => Assert.Empty(Find(Reg(Linked(null)), M("skyrim-se", "489830")));

    // --- fingerprint and order --------------------------------------------------------------------------

    [Fact]
    public void Fingerprint_is_stable_for_the_same_facts_and_differs_when_they_change()
    {
        var root = Folder("fp", Config);
        var a = Assert.Single(Find(Reg(Entry(root, "489830", "steam://rungameid/489830")))).Fingerprint;
        var b = Assert.Single(Find(Reg(Entry(root, "489830", "steam://rungameid/489830")))).Fingerprint;
        var c = Assert.Single(Find(Reg(Entry(root, "111", "steam://rungameid/111")))).Fingerprint;
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);

        var r1 = Assert.Single(Find(Reg(Linked("old")), M("x", "489830"))).Fingerprint;
        var r2 = Assert.Single(Find(Reg(Linked("old")), M("x", "489830"))).Fingerprint;
        var r3 = Assert.Single(Find(Reg(Linked("old")), M("y", "489830"))).Fingerprint;
        Assert.Equal(r1, r2);
        Assert.NotEqual(r1, r3);
    }

    [Fact]
    public void Findings_follow_registry_order()
    {
        var a = Entry(Folder("o1", Config), "1", null); a.Id = "a";
        var b = Entry(Folder("o2", Config), "2", null); b.Id = "b";
        Assert.Equal(new[] { "a", "b" }, Find(Reg(a, b)).Select(f => f.GameId));
    }
}
