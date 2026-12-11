using ModManager.Core;
using ModManager.Core.Persistence;
using ModManager.Core.Stores;

namespace ModManager.Tests.Stores;

/// <summary>A game added from a Game Pass / Microsoft Store folder launches through the Xbox app, never through a Steam
/// id the curated picker carried in. Found on Neb 2026-12-10: Game Pass Skyrim SE was added from the curated list and
/// got <c>steam://rungameid/489830</c> as its only way to play. The config fixture is Neb's real one.</summary>
public class GamePassAddTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-gpadd-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private const string SkyrimConfig =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Game configVersion=\"1\">\n"
        + "  <Identity Name=\"BethesdaSoftworks.SkyrimSE-PC\" Publisher=\"CN=21E520D9-F467-4438-A16E-79ADDBE4ECB1\" Version=\"1.7.104.0\" />\n"
        + "  <StoreId>9P03JGQ4S1GC</StoreId>\n"
        + "  <ExecutableList>\n"
        + "    <Executable Name=\"SkyrimSELauncher.exe\" Id=\"Game\" IsDevOnly=\"false\" TargetDeviceFamily=\"PC\" />\n"
        + "  </ExecutableList>\n</Game>\n";

    private const string SkyrimLaunch = @"shell:AppsFolder\BethesdaSoftworks.SkyrimSE-PC_3275kfvn8vcwc!Game";

    private string Folder(string name, string? config)
    {
        var dir = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.Combine(dir, "Data"));
        File.WriteAllText(Path.Combine(dir, "SkyrimSE.exe"), "exe");
        if (config is not null) File.WriteAllText(Path.Combine(dir, "MicrosoftGame.config"), config);
        return dir;
    }

    private static GameInput CuratedSkyrim(string root) => new()
    {
        Id = "skyrim-se", Name = "The Elder Scrolls V: Skyrim Special Edition",
        Engine = "bethesda", GameRoot = root, SteamAppId = "489830", ModPath = "Data",
    };

    // --- the config reader ---------------------------------------------------------------------------

    [Fact]
    public void The_install_reads_its_Store_id_package_family_and_app_id_from_the_config()
    {
        var ms = MicrosoftStoreInstall.Read(Folder("gp", SkyrimConfig))!;
        Assert.Equal("9P03JGQ4S1GC", ms.StoreId);
        Assert.Equal("BethesdaSoftworks.SkyrimSE-PC_3275kfvn8vcwc", ms.PackageFamilyName);
        Assert.Equal("Game", ms.AppId);
        Assert.Equal(SkyrimLaunch, ms.LaunchUri);
    }

    [Theory]   // the publisher hash Windows puts after the underscore, pinned against installed packages on Neb
    [InlineData("CN=21E520D9-F467-4438-A16E-79ADDBE4ECB1", "3275kfvn8vcwc")]
    [InlineData("CN=177BCE59-0966-4975-9962-10E36652141F", "wz1chhb2h2v4a")]
    public void The_publisher_id_matches_the_one_Windows_derives(string publisher, string expected)
        => Assert.Equal(expected, MicrosoftStoreInstall.PublisherId(publisher));

    [Fact]
    public void A_root_one_level_above_Content_still_reads_the_install()
    {
        var root = Path.Combine(_root, "gp-outer");
        Folder(Path.Combine("gp-outer", "Content"), SkyrimConfig);
        Assert.Equal(SkyrimLaunch, MicrosoftStoreInstall.Read(root)?.LaunchUri);
    }

    [Fact]
    public void No_config_or_no_identity_is_not_a_Store_install()
    {
        Assert.Null(MicrosoftStoreInstall.Read(Folder("steam", null)));
        Assert.Null(MicrosoftStoreInstall.Read(Folder("bare", "<Game><StoreId>9P03JGQ4S1GC</StoreId></Game>")));
        Assert.Null(MicrosoftStoreInstall.Read(Folder("torn", "<Game><Identity Name=")));
        Assert.Null(MicrosoftStoreInstall.Read(null));
    }

    [Fact]
    public void An_install_without_an_executable_id_has_no_launch_link()
    {
        var ms = MicrosoftStoreInstall.Read(Folder("noexe", SkyrimConfig.Replace(" Id=\"Game\"", "")))!;
        Assert.Equal("BethesdaSoftworks.SkyrimSE-PC_3275kfvn8vcwc", ms.PackageFamilyName);
        Assert.Null(ms.LaunchUri);
    }

    [Theory]   // identity values become part of a shell: link, so anything outside the package-name alphabet refuses
    [InlineData("Name=\"Bethesda Softworks\"")]
    [InlineData("Name=\"x&amp;calc\"")]
    public void An_identity_name_outside_the_package_alphabet_is_not_trusted(string badName)
        => Assert.Null(MicrosoftStoreInstall.Read(Folder("bad", SkyrimConfig.Replace("Name=\"BethesdaSoftworks.SkyrimSE-PC\"", badName))));

    // --- the add ------------------------------------------------------------------------------------

    [Fact]
    public void A_curated_pick_on_a_Game_Pass_folder_keeps_no_Steam_id_and_launches_through_the_Xbox_app()
    {
        var e = EnginePresets.BuildGameEntry(CuratedSkyrim(Folder("gp", SkyrimConfig)), Array.Empty<string>());
        Assert.Null(e.SteamAppId);
        Assert.Equal(SkyrimLaunch, e.LaunchUrl);
        Assert.Equal("xbox", e.StoreSource);
        Assert.Equal("skyrim-se", e.ManifestId);   // still the game it was added as
        Assert.False(string.IsNullOrEmpty(e.NexusGameDomain));                      // Nexus is per game, not per store
    }

    [Fact]
    public void A_curated_pick_on_a_Steam_folder_is_unchanged()
    {
        var e = EnginePresets.BuildGameEntry(CuratedSkyrim(Folder("steam", null)), Array.Empty<string>());
        Assert.Equal("489830", e.SteamAppId);
        Assert.Equal("steam://rungameid/489830", e.LaunchUrl);
        Assert.Null(e.StoreSource);
    }

    [Fact]
    public void The_launch_scan_offers_the_Xbox_app_and_not_Steam_for_a_Game_Pass_folder()
    {
        var d = LaunchScan.Detect(Folder("gp", SkyrimConfig), "bethesda", "489830");
        var t = Assert.Single(d.Targets);
        Assert.Equal("Play (Xbox app)", t.Label);
        Assert.Equal("url", t.Kind);
        Assert.Equal(SkyrimLaunch, t.Target);
        Assert.True(t.IsDefault);
    }

    [Fact]
    public void Play_vanilla_on_a_Game_Pass_add_picks_the_Xbox_app()
    {
        var root = Folder("gp", SkyrimConfig);
        var e = EnginePresets.BuildGameEntry(CuratedSkyrim(root), Array.Empty<string>());
        e.LaunchTargets = LaunchScan.Detect(root, e.Engine, e.SteamAppId).Targets;
        Assert.Equal(SkyrimLaunch, LaunchTargetPicker.Pick(e, LaunchMode.Vanilla, false)?.Target);
    }

    [Fact]
    public void Adding_Game_Pass_Skyrim_beside_a_Steam_Skyrim_adds_it_instead_of_switching_to_the_Steam_copy()
    {
        var data = Path.Combine(_root, "data");
        Directory.CreateDirectory(data);
        var steam = GameRegistration.Add(data, CuratedSkyrim(Folder("steam", null)), out var first);
        Assert.False(first);

        var gp = GameRegistration.Add(data, CuratedSkyrim(Folder("gp", SkyrimConfig)), out var already);
        Assert.False(already);
        Assert.NotEqual(steam.Id, gp.Id);
        Assert.Equal(2, RegistryStore.Load(data).Games.Count);
    }
}
