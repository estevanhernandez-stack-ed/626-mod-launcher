using ModManager.Core.AgentTool;
using Xunit;

namespace ModManager.Tests.AgentTool;

/// <summary>Putting a server copy into its stamped folder: never a half-copied exe under the name the
/// launcher points at, no leftovers from a failed copy, and no jam when the folder is already there.</summary>
public class AgentToolPlaceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "agentplace-" + Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _versions;
    private const string Stamp = "v0.30.0.0-20261206173005";

    public AgentToolPlaceTests()
    {
        Directory.CreateDirectory(_root);
        _source = Path.Combine(_root, "src.exe");
        File.WriteAllText(_source, "server");
        _versions = Path.Combine(_root, "mcp");
    }

    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private string TargetExe => Path.Combine(_versions, Stamp, AgentToolInstall.ServerExe);

    [Fact]
    public void It_places_the_copy_under_the_stamp()
    {
        AgentToolInstall.PlaceVersion(_source, _versions, Stamp);

        Assert.Equal("server", File.ReadAllText(TargetExe));
        Assert.Single(Directory.GetDirectories(_versions));
    }

    [Fact]
    public void A_failed_copy_leaves_no_partial_folder_behind()
    {
        Assert.Throws<IOException>(() => AgentToolInstall.PlaceVersion(_source, _versions, Stamp,
            copy: (_, dest) => { File.WriteAllText(dest, "half"); throw new IOException("disk full"); }));

        Assert.Empty(Directory.GetDirectories(_versions));
    }

    [Fact]
    public void A_stamp_folder_left_without_its_exe_is_filled_not_a_jam()
    {
        var stuck = Path.Combine(_versions, Stamp);
        Directory.CreateDirectory(stuck);
        File.WriteAllText(Path.Combine(stuck, "leftover.txt"), "x");

        AgentToolInstall.PlaceVersion(_source, _versions, Stamp);

        Assert.Equal("server", File.ReadAllText(TargetExe));
        Assert.Single(Directory.GetDirectories(_versions));
    }

    [Fact]
    public void A_stamp_folder_held_open_without_its_exe_still_gets_the_exe()
    {
        // A terminal sitting in the folder, or a file held open in it: the folder can't be deleted or renamed.
        var stuck = Path.Combine(_versions, Stamp);
        Directory.CreateDirectory(stuck);
        using var held = File.Open(Path.Combine(stuck, "held.txt"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        AgentToolInstall.PlaceVersion(_source, _versions, Stamp);

        Assert.Equal("server", File.ReadAllText(TargetExe));
        Assert.DoesNotContain(Directory.GetDirectories(_versions), d => d.Contains(".partial-"));
    }

    [Fact]
    public void Losing_a_race_to_another_setup_is_success()
    {
        // The other setup lands the same stamp while this one is copying.
        AgentToolInstall.PlaceVersion(_source, _versions, Stamp,
            copy: (src, dest) =>
            {
                File.Copy(src, dest);
                var other = Path.Combine(_versions, Stamp);
                Directory.CreateDirectory(other);
                File.Copy(src, Path.Combine(other, AgentToolInstall.ServerExe));
            });

        Assert.Equal("server", File.ReadAllText(TargetExe));
        Assert.Single(Directory.GetDirectories(_versions));
    }

    [Fact]
    public void Old_partial_folders_are_swept_and_fresh_ones_are_not()
    {
        Directory.CreateDirectory(_versions);
        var old = Path.Combine(_versions, "v0.29.0.0-20261101000000.partial-aaaa");
        var fresh = Path.Combine(_versions, "v0.29.0.0-20261101000000.partial-bbbb");
        Directory.CreateDirectory(old);
        Directory.CreateDirectory(fresh);
        Directory.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-1));

        AgentToolInstall.PlaceVersion(_source, _versions, Stamp);

        Assert.False(Directory.Exists(old));
        Assert.True(Directory.Exists(fresh)); // another setup may be mid-copy into it
    }
}
