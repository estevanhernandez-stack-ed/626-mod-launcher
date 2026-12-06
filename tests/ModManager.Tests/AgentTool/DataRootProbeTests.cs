using ModManager.Core.AgentTool;
using Xunit;

namespace ModManager.Tests.AgentTool;

public class DataRootProbeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rootprobe-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    [Fact]
    public void The_counterpart_is_the_package_LocalCache_path()
        => Assert.Equal(
            @"C:\Users\u\AppData\Local\Packages\Fam_x\LocalCache\Roaming\ModManagerBuilder",
            DataRootProbe.CacheCounterpart(@"C:\Users\u\AppData\Local", "Fam_x", "Roaming"));

    [Fact]
    public void Unpackaged_the_view_is_the_real_folder()
    {
        var view = Path.Combine(_root, "view");
        var r = DataRootProbe.Resolve(view, cacheCounterpart: null);
        Assert.Equal((view, false), (r.Root, r.Redirected));
    }

    [Fact]
    public void A_probe_that_lands_in_the_counterpart_means_redirected()
    {
        // Redirection can't be produced in a test; simulate where the write "landed" by placing the
        // probe in the counterpart, which is what the OS does for a packaged app.
        var view = Path.Combine(_root, "view");
        var cache = Directory.CreateDirectory(Path.Combine(_root, "cache")).FullName;
        File.WriteAllText(Path.Combine(cache, "p"), "");
        var r = DataRootProbe.Resolve(view, cache, probeName: "p");
        Assert.Equal((cache, true), (r.Root, r.Redirected));
        Assert.False(File.Exists(Path.Combine(view, "p")), "the probe must not be left behind");
    }

    [Fact]
    public void A_probe_that_stays_in_the_view_means_the_real_folder()
    {
        var view = Path.Combine(_root, "view");
        var cache = Directory.CreateDirectory(Path.Combine(_root, "cache")).FullName;
        var r = DataRootProbe.Resolve(view, cache, probeName: "p");
        Assert.Equal((view, false), (r.Root, r.Redirected));
        Assert.Null(r.Note);
    }

    [Fact]
    public void An_unwritable_view_falls_back_to_it_and_says_why()
    {
        var file = Path.Combine(Directory.CreateDirectory(_root).FullName, "a-file");
        File.WriteAllText(file, "");
        var view = Path.Combine(file, "under-a-file"); // can't create a directory under a file
        var r = DataRootProbe.Resolve(view, Path.Combine(_root, "cache"), probeName: "p");
        Assert.Equal((view, false), (r.Root, r.Redirected));
        Assert.NotNull(r.Note);
    }
}
