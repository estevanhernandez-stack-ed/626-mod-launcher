using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;

namespace ModManager.Tests.LibraryCheck;

public class LibraryCheckDiskKindsTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-libdisk-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private const string Elden = "1245620";

    private string Dir(params string[] parts)
    {
        var p = Path.Combine(new[] { _root }.Concat(parts).ToArray());
        Directory.CreateDirectory(p);
        return p;
    }

    private static GameEntry Entry(string root, string? steam = Elden, string? ea = null) => new()
    {
        Id = "elden-ring", GameName = "ELDEN RING", Engine = "custom", GameRoot = root,
        SteamAppId = steam, EaContentId = ea,
    };

    private static GameRegistry Reg(params GameEntry[] games) => new() { Games = games.ToList() };

    private static IReadOnlyList<LibraryFinding> Find(GameRegistry r, params InstalledGame[] installed)
        => LibraryChecker.Find(r, Array.Empty<GameManifestEntry>(), installed);

    private static InstalledGame Steam(string dir) => new("steam", Elden, "ELDEN RING", dir);

    // --- launch-stale ---------------------------------------------------------------------------------

    [Fact]
    public void A_loader_that_appeared_after_the_add_is_launch_stale()
    {
        var root = Dir("game");
        var stored = GameRegistration.Redetected(Entry(root, steam: null)); // what the add saved: nothing to launch with
        File.WriteAllText(Path.Combine(Dir("game", "ModEngine"), ModEngine2.LauncherExe), "exe");

        var f = Assert.Single(Find(Reg(stored)));
        Assert.Equal(LibraryFindingKinds.LaunchStale, f.Kind);
        Assert.Equal(LibraryFindingTier.Offered, f.Tier);
        Assert.Equal("elden-ring", f.GameId);
        Assert.Equal("626 found a different way to launch ELDEN RING than the one it has saved.", f.Problem);
        Assert.Equal("Use what's on disk now, the same as Re-scan.", f.Fix);
        Assert.NotNull(f.Proposed);
        Assert.Contains(f.Proposed!.LaunchTargets, t => t.Target.EndsWith(ModEngine2.LauncherExe, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(stored.LaunchTargets); // the stored entry is never touched
    }

    [Fact]
    public void Nothing_changed_since_the_add_is_not_launch_stale()
    {
        var root = Dir("game");
        File.WriteAllText(Path.Combine(Dir("game", "ModEngine"), ModEngine2.LauncherExe), "exe");
        var stored = GameRegistration.Redetected(Entry(root, steam: null));
        Assert.NotEmpty(stored.LaunchTargets);
        Assert.Empty(Find(Reg(stored)));
    }

    [Fact]
    public void Launch_stale_is_not_reported_alongside_a_store_mismatch()
    {
        var root = Dir("gp");
        File.WriteAllText(Path.Combine(root, "MicrosoftGame.config"),
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Game configVersion=\"1\">\n"
            + "  <Identity Name=\"BethesdaSoftworks.SkyrimSE-PC\" Publisher=\"CN=21E520D9\" Version=\"1.7.104.0\" />\n"
            + "  <StoreId>9P03JGQ4S1GC</StoreId>\n</Game>\n");
        File.WriteAllText(Path.Combine(Dir("gp", "ModEngine"), ModEngine2.LauncherExe), "exe");

        var f = Assert.Single(Find(Reg(Entry(root))));
        Assert.Equal(LibraryFindingKinds.StoreMismatch, f.Kind);
    }

    // --- moved ----------------------------------------------------------------------------------------

    [Fact]
    public void A_game_the_store_lists_elsewhere_is_moved_and_only_the_root_changes()
    {
        var oldRoot = Path.Combine(_root, "old", "ELDEN RING");
        var newRoot = Dir("lib", "ELDEN RING");
        var stored = Entry(oldRoot);

        var f = Assert.Single(Find(Reg(stored), Steam(newRoot)));

        Assert.Equal(LibraryFindingKinds.Moved, f.Kind);
        Assert.Equal(LibraryFindingTier.Offered, f.Tier);
        Assert.NotNull(f.Fix);
        Assert.Contains(newRoot, f.Fix!);
        Assert.Contains(oldRoot, f.Fingerprint);
        Assert.Contains(newRoot, f.Fingerprint);

        var proposed = f.Proposed!;
        Assert.Equal(newRoot, proposed.GameRoot);
        Assert.Equal(oldRoot, stored.GameRoot);
        foreach (var p in typeof(GameEntry).GetProperties().Where(p => p.Name != nameof(GameEntry.GameRoot) && p.GetIndexParameters().Length == 0))
            Assert.Equal(p.GetValue(stored), p.GetValue(proposed));
    }

    [Fact]
    public void An_EA_game_is_matched_by_content_id()
    {
        var newRoot = Dir("ea", "Game");
        var stored = Entry(Path.Combine(_root, "gone"), steam: null, ea: "1234");
        var f = Assert.Single(Find(Reg(stored), new InstalledGame("ea", "1234", "Game", newRoot)));
        Assert.Equal(LibraryFindingKinds.Moved, f.Kind);
        Assert.Equal(newRoot, f.Proposed!.GameRoot);
    }

    [Fact]
    public void A_move_names_the_data_folder_that_goes_with_it()
    {
        var oldRoot = Path.Combine(Dir("old"), "ELDEN RING");
        var newRoot = Dir("lib", "ELDEN RING");
        var stored = Entry(oldRoot);
        TestSupport.Write(Path.Combine(Scanner.DataDirForGame(stored), "disabled", "Held.dll"), "held");

        var f = Assert.Single(Find(Reg(stored), Steam(newRoot)));
        Assert.NotNull(f.Fix);
        Assert.Contains("1 file", f.Fix!);
        Assert.Contains("moves with it", f.Fix!);
    }

    [Fact]
    public void A_move_the_plan_blocks_has_no_fix_and_says_why()
    {
        var oldRoot = Path.Combine(Dir("old"), "ELDEN RING");
        var newRoot = Dir("lib", "ELDEN RING");
        var stored = Entry(oldRoot);
        TestSupport.Write(Path.Combine(Scanner.DataDirForGame(stored), "disabled", "Held.dll"), "held");
        var proposed = stored.CloneShallow();
        proposed.GameRoot = newRoot;
        TestSupport.Write(Path.Combine(Scanner.DataDirForGame(proposed), "occupied.txt"), "x");

        var f = Assert.Single(Find(Reg(stored), Steam(newRoot)));

        Assert.Equal(LibraryFindingKinds.Moved, f.Kind);
        Assert.Null(f.Fix);
        Assert.Null(f.Proposed);
        Assert.Contains("There is already launcher data in that location", f.Problem);
    }

    [Fact]
    public void A_store_entry_whose_folder_is_gone_too_is_not_a_move()
    {
        var f = Assert.Single(Find(Reg(Entry(Path.Combine(_root, "old"))), Steam(Path.Combine(_root, "also-gone"))));
        Assert.Equal(LibraryFindingKinds.Missing, f.Kind);
    }

    [Fact]
    public void A_store_entry_at_the_same_folder_is_not_a_move()
    {
        var root = Dir("game");
        Assert.Empty(Find(Reg(GameRegistration.Redetected(Entry(root))), Steam(root)));
    }

    // --- missing --------------------------------------------------------------------------------------

    [Fact]
    public void A_folder_that_is_gone_and_unlisted_is_missing()
    {
        var root = Path.Combine(_root, "D", "Hades II");
        var e = Entry(root, steam: "1145350");
        e.GameName = "Hades II";
        var f = Assert.Single(Find(Reg(e), Steam(Dir("other"))));
        Assert.Equal(LibraryFindingKinds.Missing, f.Kind);
        Assert.Equal(LibraryFindingTier.Offered, f.Tier);
        Assert.Equal($"626 can't find Hades II's folder at {root}.", f.Problem);
        Assert.Null(f.Fix);
        Assert.Null(f.Proposed);
        Assert.Contains(root, f.Fingerprint);
    }

    [Fact]
    public void A_blank_game_root_yields_nothing()
    {
        Assert.Empty(Find(Reg(Entry(""), Entry("   "))));
    }

    [Fact]
    public void An_existing_folder_with_matching_detection_yields_nothing()
    {
        var root = Dir("game");
        Assert.Empty(Find(Reg(GameRegistration.Redetected(Entry(root)))));
    }
}
