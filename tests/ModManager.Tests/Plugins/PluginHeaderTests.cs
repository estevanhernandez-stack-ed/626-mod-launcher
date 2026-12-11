using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginHeaderTests
{
    private const uint SseLight = 0x200;

    [Fact]
    public void A_plain_plugin_has_no_flags_and_no_masters()
    {
        var h = PluginHeader.Parse(PluginFixture.Build(), SseLight)!;
        Assert.False(h.IsMaster);
        Assert.False(h.IsLight);
        Assert.Empty(h.Masters);
    }

    [Fact]
    public void The_master_flag_reads_as_master()
        => Assert.True(PluginHeader.Parse(PluginFixture.Build(PluginFixture.Master), SseLight)!.IsMaster);

    [Fact]
    public void The_light_flag_reads_as_light_and_not_as_master()
    {
        var h = PluginHeader.Parse(PluginFixture.Build(PluginFixture.Light), SseLight)!;
        Assert.True(h.IsLight);
        Assert.False(h.IsMaster);
    }

    [Fact]
    public void Two_masters_read_in_order()
        => Assert.Equal(new[] { "Skyrim.esm", "SkyUI_SE.esp" },
            PluginHeader.Parse(PluginFixture.Build(0, "Skyrim.esm", "SkyUI_SE.esp"), SseLight)!.Masters);

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(30)]
    public void A_truncated_file_reads_as_unknown(int keep)
        => Assert.Null(PluginHeader.Parse(PluginFixture.Build(0, "Skyrim.esm").AsSpan(0, keep), SseLight));

    [Fact]
    public void Garbage_reads_as_unknown()
        => Assert.Null(PluginHeader.Parse(Enumerable.Range(0, 200).Select(i => (byte)(i * 37)).ToArray(), SseLight));

    [Fact]
    public void A_missing_file_reads_as_unknown_without_throwing()
        => Assert.Null(PluginHeader.Read(Path.Combine(Path.GetTempPath(), "626-no-such-plugin.esp"), SseLight));
}
