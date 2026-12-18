using System.Diagnostics;

namespace ModManager.Tests;

public class TestTempRootTests
{
    [Fact]
    public void The_temp_path_is_this_runs_own_folder()
    {
        var temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);

        Assert.Equal(Path.GetFullPath(TestTempRoot.Dir), temp);
        Assert.Equal(TestTempRoot.ParentName, Path.GetFileName(Path.GetDirectoryName(temp)));
    }

    [Fact]
    public void The_shared_helper_makes_its_folders_inside_this_runs_folder()
    {
        var made = TestSupport.TempDir("temp-root-");

        Assert.True(Directory.Exists(made));
        Assert.Equal(Path.GetFullPath(TestTempRoot.Dir), Path.GetDirectoryName(Path.GetFullPath(made)));
    }

    [Fact]
    public void This_runs_folder_counts_as_live_while_the_run_lasts()
        => Assert.True(TestTempRoot.IsLive(TestTempRoot.Dir));

    [Fact]
    public void A_sweep_removes_a_dead_runs_folder_and_keeps_a_live_one()
    {
        var parent = TestSupport.TempDir("sweep-");
        var dead = Path.Combine(parent, "dead");
        var live = Path.Combine(parent, "live");
        TestSupport.Write(Path.Combine(dead, "sub", "a.txt"), "left by a run that is gone");
        TestSupport.Write(Path.Combine(live, "b.txt"), "a run that is still going");

        using (TestTempRoot.Claim(live))
        {
            TestTempRoot.Sweep(parent);

            Assert.False(Directory.Exists(dead));
            Assert.True(File.Exists(Path.Combine(live, "b.txt")));
        }

        // The claim is gone with the run, so the next sweep takes the folder too.
        TestTempRoot.Sweep(parent);
        Assert.False(Directory.Exists(live));
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent));
    }

    [Fact]
    public void A_sweep_removes_a_folder_whose_run_was_stopped_before_it_could_let_go()
    {
        var parent = TestSupport.TempDir("sweep-");
        var killed = Path.Combine(parent, "killed");
        TestSupport.Write(Path.Combine(killed, "a.txt"), "x");
        File.WriteAllText(TestTempRoot.LockPathFor(killed), "");   // a lock file nobody holds

        TestTempRoot.Sweep(parent);

        Assert.Empty(Directory.EnumerateFileSystemEntries(parent));
    }

    [Fact]
    public void A_sweep_of_a_folder_that_is_not_there_does_nothing()
        => TestTempRoot.Sweep(Path.Combine(TestSupport.TempDir("sweep-"), "never-made"));

    [Fact]
    public void A_read_only_file_does_not_stop_the_delete()
    {
        var dir = TestSupport.TempDir("delete-");
        var file = Path.Combine(dir, "sub", "locked.txt");
        TestSupport.Write(file, "x");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        new DirectoryInfo(Path.Combine(dir, "sub")).Attributes |= FileAttributes.ReadOnly;

        TestTempRoot.DeleteTree(dir);

        Assert.False(Directory.Exists(dir));
    }

    // Tests here make real junctions that point at other folders. The delete has to take the link and leave
    // whatever it points at alone, or cleaning up temp files could reach out of the temp folder.
    [WindowsFact]
    public void The_delete_removes_a_junction_and_leaves_what_it_points_at()
    {
        var outside = TestSupport.TempDir("delete-outside-");
        var kept = Path.Combine(outside, "keep.txt");
        TestSupport.Write(kept, "not this run's to delete");
        var dir = TestSupport.TempDir("delete-");
        var link = Path.Combine(dir, "nested", "link");
        MakeJunction(link, outside);

        TestTempRoot.DeleteTree(dir);

        Assert.False(Directory.Exists(dir));
        Assert.True(File.Exists(kept));
    }

    [WindowsFact]
    public void The_delete_of_a_junction_itself_leaves_what_it_points_at()
    {
        var outside = TestSupport.TempDir("delete-outside-");
        var kept = Path.Combine(outside, "keep.txt");
        TestSupport.Write(kept, "not this run's to delete");
        var link = Path.Combine(TestSupport.TempDir("delete-"), "link");
        MakeJunction(link, outside);

        TestTempRoot.DeleteTree(link);

        Assert.False(Directory.Exists(link));
        Assert.True(File.Exists(kept));
    }

    // The same idiom as SafeMoveFallbackTests: a real junction, made by mklink.
    private static void MakeJunction(string link, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        var psi = new ProcessStartInfo("cmd", $"/c mklink /J \"{link}\" \"{target}\"")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        using var p = Process.Start(psi)!;
        var err = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0 && Directory.Exists(link),
            $"Could not create a junction for this test (mklink exit {p.ExitCode}): {err}");
    }
}
