using ModManager.Mcp;
using Xunit;

namespace ModManager.Tests.Mcp;

[Collection("McpDataRoot")]
public class McpArgsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mcpargs-" + Guid.NewGuid().ToString("N"));
    private readonly string _data, _local;

    public McpArgsTests()
    {
        _data = Directory.CreateDirectory(Path.Combine(_root, "Roaming")).FullName;
        _local = Directory.CreateDirectory(Path.Combine(_root, "Local")).FullName;
    }

    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    [Fact]
    public void No_arguments_keeps_the_defaults()
    {
        var r = McpArgs.Parse([], "D", "L");
        Assert.Equal(("D", "L"), (r.DataRoot, r.LocalRoot));
        Assert.Empty(r.Notes);
    }

    [Fact]
    public void Both_flags_set_both_roots()
    {
        var r = McpArgs.Parse(["--data-root", _data, "--local-root", _local], "D", "L");
        Assert.Equal((_data, _local), (r.DataRoot, r.LocalRoot));
        Assert.Empty(r.Notes);
    }

    [Fact]
    public void Either_flag_alone_sets_only_its_root()
    {
        Assert.Equal((_data, "L"), Pair(McpArgs.Parse(["--data-root", _data], "D", "L")));
        Assert.Equal(("D", _local), Pair(McpArgs.Parse(["--local-root", _local], "D", "L")));
    }

    [Fact]
    public void A_folder_that_does_not_exist_falls_back_and_says_so()
    {
        var r = McpArgs.Parse(["--data-root", Path.Combine(_root, "nope")], "D", "L");
        Assert.Equal("D", r.DataRoot);
        Assert.Contains(r.Notes, n => n.Contains("--data-root") && n.Contains("does not exist"));
    }

    [Fact]
    public void A_flag_with_no_value_falls_back_and_does_not_eat_the_next_flag()
    {
        var last = McpArgs.Parse(["--data-root"], "D", "L");
        Assert.Equal("D", last.DataRoot);
        Assert.Contains(last.Notes, n => n.Contains("no folder"));

        var squeezed = McpArgs.Parse(["--data-root", "--local-root", _local], "D", "L");
        Assert.Equal(("D", _local), Pair(squeezed));
    }

    [Fact]
    public void Unknown_arguments_are_ignored()
    {
        var r = McpArgs.Parse(["--verbose", "x", "--data-root", _data], "D", "L");
        Assert.Equal((_data, "L"), Pair(r));
        Assert.Empty(r.Notes);
    }

    [Fact]
    public void The_feed_cache_follows_the_local_root_unless_overridden()
    {
        var (local, cache) = (McpConfig.LocalRoot, McpManifest.CacheDir);
        try
        {
            McpManifest.CacheDir = null!; // clear any override another test left
            McpConfig.LocalRoot = _local;
            Assert.Equal(_local, McpManifest.CacheDir);
        }
        finally { McpConfig.LocalRoot = local; McpManifest.CacheDir = cache; }
    }

    private static (string, string) Pair(McpArgs.Result r) => (r.DataRoot, r.LocalRoot);
}
