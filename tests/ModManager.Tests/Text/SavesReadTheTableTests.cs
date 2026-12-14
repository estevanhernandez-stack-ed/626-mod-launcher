using System.IO.Compression;
using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Every converted sentence of the save manager and the EA write policy comes back wrapped under the pseudo
/// table: proof each reads CoreStrings and not a literal. The English of each is pinned in SavesEnglishPinsTests.</summary>
public class SavesReadTheTableTests
{
    private static IDisposable Pseudo() => new Both(CoreText.UseTable(new PseudoTable()), new UiCultureScope("de-DE"));

    private sealed class Both(IDisposable a, IDisposable b) : IDisposable
    {
        public void Dispose() { b.Dispose(); a.Dispose(); }
    }

    private static SaveManager.SaveWorld World(SaveManager.WorldRole role, int players)
        => new("w", DateTime.UtcNow, 0, 1, role, players);

    private static GameEntry EaGame()
        => new() { Id = "college-football-27", GameName = "college-football-27", Engine = "frostbite", EaContentId = "16425899" };

    [Fact]
    public void The_ea_notice_and_refusal_read_the_table()
    {
        using var _ = Pseudo();
        const string notice = "[Backups only. This game's saves sync to EA's cloud, so the launcher doesn't write into them yet.]";
        Assert.Equal(notice, SaveWritePolicy.EaNotice);
        Assert.Equal(notice + " [Nothing was changed.]", SaveWritePolicy.EaRefusal);
        Assert.Equal(notice, SaveWritePolicy.Notice(EaGame()));
        Assert.Equal(notice + " [Nothing was changed.]", SaveWritePolicy.Refusal(EaGame()));
    }

    [Fact]
    public void The_role_label_and_caveat_read_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[Someone else's world - your character only]", World(SaveManager.WorldRole.Joined, 3).RoleLabel);
        Assert.Equal("[You started this - 1 character has played here]", World(SaveManager.WorldRole.Hosted, 1).RoleLabel);
        Assert.Equal("[You started this - 1 character has played here]", World(SaveManager.WorldRole.Hosted, 0).RoleLabel);
        Assert.Equal("[You started this - 3 characters have played here]", World(SaveManager.WorldRole.Hosted, 3).RoleLabel);
        Assert.Equal("[Palworld does not list this one - you reach it by joining the host.]", World(SaveManager.WorldRole.Joined, 0).RoleCaveat);
    }

    [Fact]
    public void A_snapshot_of_another_world_reads_the_table()
    {
        using var _ = Pseudo();
        var save = TestSupport.TempDir("rt-world-");
        foreach (var w in new[] { "w1", "w2" })
        {
            Directory.CreateDirectory(Path.Combine(save, w));
            File.WriteAllText(Path.Combine(save, w, "Level.sav"), "level-of-" + w);
        }
        var snaps = TestSupport.TempDir("rt-world-snaps-");
        var fromW2 = SaveManager.BackupWorld(save, "w2", snaps, "w2s");

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveManager.RestoreWorld(fromW2.Path, save, "w1", snaps));

        Assert.Equal("[That snapshot belongs to a different world (w2). Restoring it here would replace w1 with somebody else's world.]", ex.Message);
    }

    [Fact]
    public void Cloning_onto_an_existing_save_reads_the_table()
    {
        using var _ = Pseudo();
        var dir = TestSupport.TempDir("rt-clone-");
        File.WriteAllText(Path.Combine(dir, "ER0000.sl2"), "VANILLA");
        File.WriteAllText(Path.Combine(dir, "ER0000.co2"), "COOP");

        var ex = Assert.ThrowsAny<IOException>(() => SaveManager.CloneToType(dir, "ER0000.sl2", ".co2"));

        Assert.Equal("[A .co2 save already exists (ER0000.co2). Snapshot it first if you want to replace it.]", ex.Message);
    }

    [Fact]
    public void A_snapshot_of_another_folder_reads_the_table()
    {
        using var _ = Pseudo();
        var root = TestSupport.TempDir("rt-source-");
        var saveDir = Path.GetFullPath(Path.Combine(root, "Save"));
        var snaps = Path.Combine(root, "snapshots");
        var profiles = Path.GetFullPath(Path.Combine(root, "SaveProfiles"));
        Directory.CreateDirectory(saveDir);
        Directory.CreateDirectory(Path.Combine(profiles, "123", "RocksDB"));
        var ofProfiles = SaveManager.Backup(profiles, snaps, "old folder");

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveManager.Restore(ofProfiles.Path, saveDir, snaps));

        Assert.Equal($"[That snapshot was taken from {profiles}, not {saveDir}. Restoring it here would empty this folder and "
            + "fill it with another folder's contents. Nothing was changed.]", ex.Message);
    }

    [Fact]
    public void A_snapshot_of_a_folder_above_reads_the_table()
    {
        using var _ = Pseudo();
        var root = TestSupport.TempDir("rt-ancestor-");
        var saveDir = Path.Combine(root, "SaveProfiles", "123", "RocksDB_v2");
        Directory.CreateDirectory(saveDir);
        var snaps = Path.Combine(root, "snapshots");
        Directory.CreateDirectory(snaps);
        var legacy = Path.Combine(snaps, "20260101-000000__old.zip");
        using (var zip = ZipFile.Open(legacy, ZipArchiveMode.Create))
            zip.CreateEntry("123/RocksDB_v2/0.10.0/a.db");

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveManager.Restore(legacy, saveDir, snaps));

        Assert.Equal($"[That snapshot looks like it was taken from a folder above {saveDir}: it holds 123/RocksDB_v2 inside it. "
            + "Restoring it here would empty this folder and unpack it one level too deep. Nothing was changed.]", ex.Message);
    }

    [Fact]
    public void The_world_folder_collision_reads_the_table()
    {
        // Unreachable through DuplicateWorld (the id is a fresh GUID), so pinned at table level.
        using var _ = Pseudo();
        Assert.Equal("[A world folder called ABC123 already exists.]", CoreText.Format("Saves_WorldFolderExists", "ABC123"));
    }
}
