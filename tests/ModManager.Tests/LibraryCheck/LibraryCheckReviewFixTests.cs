using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;
using ModManager.Core.Persistence;

namespace ModManager.Tests.LibraryCheck;

/// <summary>The final review's findings on the library check, each pinned by the case that exposed it.</summary>
public class LibraryCheckReviewFixTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-libfix-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private static readonly DateTime T0 = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    private const string Config =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Game configVersion=\"1\">\n"
        + "  <Identity Name=\"BethesdaSoftworks.SkyrimSE-PC\" Publisher=\"CN=21E520D9-F467-4438-A16E-79ADDBE4ECB1\" Version=\"1.7.104.0\" />\n"
        + "  <StoreId>9P03JGQ4S1GC</StoreId>\n"
        + "  <ExecutableList>\n    <Executable Name=\"SkyrimSELauncher.exe\" Id=\"Game\" />\n  </ExecutableList>\n</Game>\n";

    private string Dir(params string[] parts)
    {
        var p = Path.Combine(new[] { _root }.Concat(parts).ToArray());
        Directory.CreateDirectory(p);
        return p;
    }

    private string GdkFolder()
    {
        var dir = Dir("steamapps", "common", "Skyrim");
        File.WriteAllText(Path.Combine(dir, "SkyrimSE.exe"), "exe");
        File.WriteAllText(Path.Combine(dir, "MicrosoftGame.config"), Config);
        return dir;
    }

    private static GameRegistry Reg(params GameEntry[] games) => new() { Games = games.ToList() };

    // --- C1: an undone quiet fix stays undone -------------------------------------------------------------

    [Fact]
    public void Undoing_a_quiet_fix_records_a_skip_so_the_next_pass_leaves_it_alone()
    {
        var data = Dir("data");
        var e = new GameEntry { Id = "skyrim-se", GameName = "Skyrim Special Edition", Engine = "bethesda", GameRoot = @"C:\G", SteamAppId = "489830" };
        RegistryStore.Save(data, new GameRegistry { Games = new() { e } });
        var p = e.CloneShallow(); p.SteamAppId = null; p.StoreSource = "xbox";
        var finding = new LibraryFinding(e.Id, LibraryFindingKinds.StoreMismatch, FindingText.Of("LibraryCheck_StoreMismatch", "G"), FindingText.Of("LibraryCheck_StoreMismatchFix"), LibraryFindingTier.Quiet, p, "fp-gdk");

        var rec = LibraryCheckApply.Apply(data, finding, T0)!;
        Assert.Equal("fp-gdk", rec.Fingerprint);
        Assert.Equal(LibraryCheckUndoStatus.Ok, LibraryCheckApply.Undo(data, rec.Id).Status);

        Assert.True(LibraryCheckApply.IsSkipped(LibraryCheckLog.Read(data), finding));
    }

    // --- I1: a Steam install that ships MicrosoftGame.config is not a Game Pass copy ------------------------

    [Fact]
    public void A_folder_Steam_lists_as_this_app_is_not_a_store_mismatch_even_with_a_MicrosoftGame_config()
    {
        var root = GdkFolder();
        var e = new GameEntry { Id = "skyrim-se", GameName = "Skyrim Special Edition", Engine = "bethesda", GameRoot = root, SteamAppId = "489830" };
        var steam = new InstalledGame("steam", "489830", "Skyrim Special Edition", root + Path.DirectorySeparatorChar);

        var found = LibraryChecker.Find(Reg(e), Array.Empty<GameManifestEntry>(), new[] { steam });

        Assert.DoesNotContain(found, f => f.Kind == LibraryFindingKinds.StoreMismatch);
    }

    [Fact]
    public void Without_Steam_listing_that_folder_the_same_entry_is_still_a_store_mismatch()
    {
        var root = GdkFolder();
        var e = new GameEntry { Id = "skyrim-se", GameName = "Skyrim Special Edition", Engine = "bethesda", GameRoot = root, SteamAppId = "489830" };
        var elsewhere = new InstalledGame("steam", "489830", "Skyrim Special Edition", Dir("other"));

        var found = LibraryChecker.Find(Reg(e), Array.Empty<GameManifestEntry>(), new[] { elsewhere });

        Assert.Contains(found, f => f.Kind == LibraryFindingKinds.StoreMismatch);
    }

    // --- I2: no relink against a manifest that may be missing the remote feed -------------------------------

    [Fact]
    public void Manifest_relink_waits_when_the_manifest_is_not_complete()
    {
        var e = new GameEntry { Id = "x", GameName = "X", Engine = "custom", GameRoot = Dir("x"), SteamAppId = "1", ManifestId = "renamed-away" };
        var claimant = new GameManifestEntry { Id = "x-new", Name = "X", Stores = new StoreIds { SteamAppId = "1" } };

        Assert.Contains(LibraryChecker.Find(Reg(e), new[] { claimant }, Array.Empty<InstalledGame>(), manifestComplete: true),
            f => f.Kind == LibraryFindingKinds.ManifestRelink);
        Assert.DoesNotContain(LibraryChecker.Find(Reg(e), new[] { claimant }, Array.Empty<InstalledGame>(), manifestComplete: false),
            f => f.Kind == LibraryFindingKinds.ManifestRelink);
    }

    // --- I5: a mod folder the person pinned in Game setup is theirs -----------------------------------------

    [Fact]
    public void Launch_stale_never_proposes_replacing_pinned_mod_locations()
    {
        var root = Dir("sk");
        Dir("sk", "Data");   // a folder ModLocator detects for the engine
        var stored = GameRegistration.Redetected(new GameEntry { Id = "skyrim-se", GameName = "Skyrim Special Edition", Engine = "bethesda", GameRoot = root });
        stored.ModLocations = new[] { new ModLocation("mods", "My mods", @"D:\MyMods") };
        stored.UserSet = new[] { GameEntry.UserSetModLocations };

        // Precondition: detection really does disagree with the pin, so only the pin can keep this quiet.
        Assert.Contains(GameRegistration.Redetected(stored).ModLocations, l => l.Path != @"D:\MyMods");

        var found = LibraryChecker.Find(Reg(stored), Array.Empty<GameManifestEntry>(), Array.Empty<InstalledGame>());

        Assert.DoesNotContain(found, f => f.Kind == LibraryFindingKinds.LaunchStale);
    }

    // --- I6: the quiet-fix line survives a restart ----------------------------------------------------------

    [Fact]
    public void Recent_quiet_fixes_are_read_back_from_the_log_newest_first_within_a_week()
    {
        var log = new LibraryCheckLog();
        log.Applied.Add(new AppliedFix("old", "a", LibraryFindingKinds.StoreMismatch, T0.AddDays(-8), Array.Empty<FieldChange>()));
        log.Applied.Add(new AppliedFix("q1", "b", LibraryFindingKinds.ManifestRelink, T0.AddDays(-1), Array.Empty<FieldChange>()));
        log.Applied.Add(new AppliedFix("q2", "c", LibraryFindingKinds.StoreMismatch, T0.AddHours(-1), Array.Empty<FieldChange>()));
        log.Applied.Add(new AppliedFix("off", "d", LibraryFindingKinds.LaunchStale, T0.AddHours(-1), Array.Empty<FieldChange>()));

        Assert.Equal(new[] { "q2", "q1" }, LibraryCheckLog.RecentQuiet(log, T0).Select(a => a.Id).ToArray());
    }
    // --- An unplugged drive is not a deleted game ------------------------------------------------------------

    private static string AbsentDriveRoot()
    {
        for (var c = 'Z'; c >= 'H'; c--)
        {
            var root = $"{c}:\\";
            if (!Directory.Exists(root)) return root;
        }
        throw new InvalidOperationException("no free drive letter to stand in for an unplugged drive");
    }

    [Fact]
    public void A_game_on_a_drive_that_is_not_connected_is_not_reported_missing()
    {
        var e = new GameEntry { Id = "mh", GameName = "Monster Hunter Wilds", Engine = "custom",
            GameRoot = Path.Combine(AbsentDriveRoot(), "SteamLibrary", "steamapps", "common", "MonsterHunterWilds") };

        Assert.Empty(LibraryChecker.Find(Reg(e), Array.Empty<GameManifestEntry>(), Array.Empty<InstalledGame>()));
    }

    [Fact]
    public void A_game_on_an_offline_drive_that_a_store_lists_elsewhere_is_still_moved()
    {
        var newDir = Dir("lib", "MonsterHunterWilds");
        var e = new GameEntry { Id = "mh", GameName = "Monster Hunter Wilds", Engine = "custom", SteamAppId = "2246340",
            GameRoot = Path.Combine(AbsentDriveRoot(), "SteamLibrary", "steamapps", "common", "MonsterHunterWilds") };

        var f = Assert.Single(LibraryChecker.Find(Reg(e), Array.Empty<GameManifestEntry>(),
            new[] { new InstalledGame("steam", "2246340", "Monster Hunter Wilds", newDir) }));
        Assert.Equal(LibraryFindingKinds.Moved, f.Kind);
    }
}
