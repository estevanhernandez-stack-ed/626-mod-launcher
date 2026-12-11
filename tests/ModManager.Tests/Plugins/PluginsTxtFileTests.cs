using System.Text;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginsTxtFileTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-ptf-");
    private string FilePath => Path.Combine(_root, "Skyrim Special Edition MS", "Plugins.txt");
    private string Snaps => Path.Combine(_root, "data", "plugins-txt");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private void Seed(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllBytes(FilePath, Encoding.Latin1.GetBytes(text));
    }

    [Fact]
    public void A_missing_file_is_refused_with_the_launch_first_sentence()
    {
        var e = Assert.Throws<PluginsTxtException>(() => PluginsTxtFile.Read(FilePath));
        Assert.Equal("Launch the game once first, so it creates its plugin list.", e.Message);
        Assert.Throws<PluginsTxtException>(() => PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("A.esp", null)));
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Edit_writes_the_change_and_snapshots_the_previous_bytes()
    {
        Seed(PluginsTxtTests.RealHeader);
        PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("A.esp", null));
        Assert.Equal(PluginsTxtTests.RealHeader + "*A.esp\n", File.ReadAllText(FilePath, Encoding.Latin1));
        var snap = Assert.Single(Directory.GetFiles(Snaps, "*.txt"));
        Assert.Equal(PluginsTxtTests.RealHeader, File.ReadAllText(snap, Encoding.Latin1));
    }

    [Fact]
    public void Edit_rereads_so_an_outside_change_since_the_last_read_survives()
    {
        Seed("# h\n*A.esp\n");
        var stale = PluginsTxtFile.Read(FilePath);
        Seed("# h\n*A.esp\n*FromTheGame.esp\n");   // the game rewrote it
        PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("B.esp", "A.esp"));
        Assert.Equal("# h\n*A.esp\n*B.esp\n*FromTheGame.esp\n", File.ReadAllText(FilePath, Encoding.Latin1));
        Assert.Single(stale.ActiveInOrder);
    }

    [Fact]
    public void An_edit_that_changes_nothing_writes_nothing_and_snapshots_nothing()
    {
        Seed("# h\n*A.esp\n");
        var before = File.GetLastWriteTimeUtc(FilePath);
        PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("A.esp", null));
        Assert.Equal(before, File.GetLastWriteTimeUtc(FilePath));
        Assert.False(Directory.Exists(Snaps) && Directory.GetFiles(Snaps).Length > 0);
    }

    [Fact]
    public void A_batch_of_writes_keeps_fifty_snapshots()
        => Assert.Equal(50, PluginsTxtFile.KeepSnapshots);

    [Fact]
    public void Only_the_newest_snapshots_are_kept_and_the_live_file_is_never_touched_by_pruning()
    {
        Seed("# h\n");
        var writes = PluginsTxtFile.KeepSnapshots + 2;
        for (var i = 0; i < writes; i++)
            PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate($"P{i}.esp", null));
        Assert.Equal(PluginsTxtFile.KeepSnapshots, Directory.GetFiles(Snaps, "*.txt").Length);
        Assert.Contains($"*P{writes - 1}.esp", File.ReadAllText(FilePath, Encoding.Latin1));
    }

    [Fact]
    public void A_same_millisecond_collision_keeps_the_newer_snapshot_and_prunes_the_older()
    {
        Seed("# h\n");
        Directory.CreateDirectory(Snaps);
        // Future stamps, so the snapshot this edit takes ranks below all of them.
        for (var i = 1; i < PluginsTxtFile.KeepSnapshots; i++) File.WriteAllText(Path.Combine(Snaps, $"99991231T2359{i:D2}000Z.txt"), "x");
        File.WriteAllText(Path.Combine(Snaps, "99991231T120000000Z.txt"), "older");
        File.WriteAllText(Path.Combine(Snaps, "99991231T120000000Z-001.txt"), "newer");
        PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("A.esp", null));
        Assert.False(File.Exists(Path.Combine(Snaps, "99991231T120000000Z.txt")));
        Assert.True(File.Exists(Path.Combine(Snaps, "99991231T120000000Z-001.txt")));
    }

    [Fact]
    public void A_failed_write_leaves_the_file_byte_identical()
    {
        Seed("# h\n*A.esp\n");
        var before = File.ReadAllBytes(FilePath);
        PluginsTxtFile.BeforeWriteForTests = _ => throw new IOException("disk full");
        try
        {
            Assert.Throws<IOException>(() => PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("B.esp", null)));
        }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
        Assert.Equal(before, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void WriteBytes_restores_exact_bytes_with_a_snapshot_first()
    {
        Seed("# h\n*Changed.esp\n");
        var original = Encoding.Latin1.GetBytes("# h\r\n*A.esp\r\n");
        PluginsTxtFile.WriteBytes(FilePath, Snaps, original);
        Assert.Equal(original, File.ReadAllBytes(FilePath));
        Assert.Single(Directory.GetFiles(Snaps, "*.txt"));
    }
}

public class PluginsTxtErrorRemedyTests
{
    [Fact]
    public void A_Plugins_txt_refusal_shows_its_own_sentence_with_no_try_again_tail()
    {
        var e = new PluginsTxtException(PluginsTxtSync.RunningMessage("Skyrim Test"));
        Assert.Equal(PluginsTxtSync.RunningMessage("Skyrim Test"), ModManager.Core.ErrorRemedy.Describe(e));
    }
}
