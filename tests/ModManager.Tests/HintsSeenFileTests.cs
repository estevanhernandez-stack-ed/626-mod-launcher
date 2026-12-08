using System.Text.Json.Nodes;
using ModManager.Core;

namespace ModManager.Tests;

public class HintsSeenFileTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-hints-");
    private string SettingsPath => AppSettingsFile.PathIn(_root);
    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    [Fact]
    public void A_missing_file_reads_as_nothing_seen()
        => Assert.Empty(HintsSeenFile.Read(SettingsPath));

    [Fact]
    public void A_malformed_value_reads_as_nothing_seen()
    {
        File.WriteAllText(SettingsPath, "{\"hintsSeen\": \"not-a-list\"}");
        Assert.Empty(HintsSeenFile.Read(SettingsPath));
        File.WriteAllText(SettingsPath, "{ torn");
        Assert.Empty(HintsSeenFile.Read(SettingsPath));
    }

    [Fact]
    public void Dismiss_round_trips_as_camelCase()
    {
        HintsSeenFile.Dismiss(SettingsPath, HintIds.FirstEnable);
        var json = File.ReadAllText(SettingsPath);
        Assert.Contains("\"hintsSeen\"", json);
        Assert.DoesNotContain("\"HintsSeen\"", json);
        Assert.Contains(HintIds.FirstEnable, HintsSeenFile.Read(SettingsPath));
    }

    [Fact]
    public void Dismissing_twice_records_the_id_once()
    {
        HintsSeenFile.Dismiss(SettingsPath, HintIds.Loader);
        HintsSeenFile.Dismiss(SettingsPath, HintIds.Loader);
        var arr = JsonNode.Parse(File.ReadAllText(SettingsPath))!["hintsSeen"]!.AsArray();
        Assert.Single(arr);
    }

    [Fact]
    public void Dismiss_keeps_ids_this_build_does_not_know()
    {
        File.WriteAllText(SettingsPath, "{\"hintsSeen\": [\"from-a-newer-build\"]}");
        HintsSeenFile.Dismiss(SettingsPath, HintIds.BanRisk);
        var seen = HintsSeenFile.Read(SettingsPath);
        Assert.Contains("from-a-newer-build", seen);
        Assert.Contains(HintIds.BanRisk, seen);
    }

    [Fact]
    public void Dismiss_keeps_every_other_setting()
    {
        AppSettingsFile.WriteKey(SettingsPath, "themeId", "neon");
        HintsSeenFile.Dismiss(SettingsPath, HintIds.BanRisk);
        Assert.Equal("neon", AppSettingsFile.Read(SettingsPath).ThemeId);
    }

    [Fact]
    public void Reset_brings_every_hint_back()
    {
        HintsSeenFile.Dismiss(SettingsPath, HintIds.BanRisk);
        HintsSeenFile.Reset(SettingsPath);
        Assert.Empty(HintsSeenFile.Read(SettingsPath));
    }
}
