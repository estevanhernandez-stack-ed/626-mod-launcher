using System.Text.Json;
using ModManager.Core;
using ModManager.Core.RestorePoints;

namespace ModManager.Tests.RestorePoints;

public class RestorePointManifestTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "rp-man-" + Guid.NewGuid().ToString("n"));
    public void Dispose() { try { Directory.Delete(_tmp, recursive: true); } catch { } }

    private static RestorePointManifest Sample(bool complete) => new(
        SchemaVersion: RestorePoint.SchemaVersion,
        LauncherVersion: "0.4.0",
        CreatedUtc: "2026-05-28T14:12:33Z",
        Complete: complete,
        KeepNexus: true,
        TotalBytes: 123,
        FileCount: 4,
        Games: new[]
        {
            new GameArchive("elden-ring", "ELDEN RING", @"D:\ELDEN RING\Game", "vanilla",
                LaunchTargets: new[] { new LaunchTarget("Play (Seamless Co-op)", "exe", @"Game\sc\launch.exe") { IsDefault = true } },
                RequiredLauncher: null,
                Frameworks: Array.Empty<FrameworkArchive>(),
                LoaderMods: Array.Empty<LoaderModState>(),
                OwnedMods: Array.Empty<OwnedModNote>(),
                MovedFiles: new[] { new MovedFile(@"Game\dinput8.dll", 1234, "abc123") },
                Mods: new[] { new ArchivedMod("CoolMod", false, "https://nexusmods.com/x", "fingerprint", "2026-04-02T00:00:00Z") },
                OffboardingSheetGameFolderPath: @"D:\ELDEN RING\626-launcher-how-to-launch.txt"),
        });

    [Fact]
    public void PluginsTxt_key_is_omitted_when_null_and_written_when_set()
    {
        Directory.CreateDirectory(_tmp);
        var without = Sample(complete: true);
        RestorePointManifestStore.WriteSealed(_tmp, without);
        var path = Path.Combine(_tmp, RestorePointManifestStore.FileName);
        Assert.DoesNotContain("\"pluginsTxt\"", File.ReadAllText(path));

        var with = without with { Games = new[] { without.Games[0] with { PluginsTxt = new PluginsTxtRecord(@"C:\LA\Plugins.txt", "ABC") } } };
        RestorePointManifestStore.WriteSealed(_tmp, with);
        Assert.Contains("\"pluginsTxt\"", File.ReadAllText(path));
    }

    [Fact]
    public void Manifest_round_trips_as_camelCase()
    {
        Directory.CreateDirectory(_tmp);
        RestorePointManifestStore.WriteSealed(_tmp, Sample(complete: true));
        var json = File.ReadAllText(Path.Combine(_tmp, RestorePointManifestStore.FileName));

        Assert.Contains("\"schemaVersion\"", json);
        Assert.Contains("\"gameName\"", json);
        Assert.Contains("\"movedFiles\"", json);
        Assert.Contains("\"sourceConfidence\"", json);
        Assert.DoesNotContain("\"SchemaVersion\"", json);
        Assert.DoesNotContain("\"GameName\"", json);

        var rt = RestorePointManifestStore.Read(_tmp)!;
        Assert.Equal("elden-ring", rt.Games[0].Id);
        Assert.Equal("vanilla", rt.Games[0].EndState);
        Assert.Equal(1234, rt.Games[0].MovedFiles[0].Bytes);
        Assert.Equal("fingerprint", rt.Games[0].Mods[0].SourceConfidence);
        Assert.True(rt.Complete);
    }

    [Fact]
    public void Read_returns_null_when_no_manifest()
    {
        Directory.CreateDirectory(_tmp);
        Assert.Null(RestorePointManifestStore.Read(_tmp));
    }

    [Fact]
    public void Validate_refuses_a_null_manifest()
    {
        // Restore calls Validate(Read(dir), ...) and Read returns null for a missing/partial point.
        var v = RestorePointManifestStore.Validate(null, RestorePoint.SchemaVersion);
        Assert.False(v.Ok);
        Assert.NotNull(v.Reason);
    }

    [Fact]
    public void Validate_refuses_unsealed_manifest()
    {
        var v = RestorePointManifestStore.Validate(Sample(complete: false), RestorePoint.SchemaVersion);
        Assert.False(v.Ok);
        Assert.Contains("incomplete", v.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_refuses_newer_schema()
    {
        var newer = Sample(complete: true) with { SchemaVersion = RestorePoint.SchemaVersion + 1 };
        var v = RestorePointManifestStore.Validate(newer, RestorePoint.SchemaVersion);
        Assert.False(v.Ok);
        Assert.Contains("newer", v.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_accepts_a_sealed_current_manifest()
        => Assert.True(RestorePointManifestStore.Validate(Sample(complete: true), RestorePoint.SchemaVersion).Ok);

    [Fact]
    public void LoaderModState_round_trips_location_as_camelCase()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(
            new LoaderModState("Conductor", "ue4ss", true, "mods"),
            new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase });
        Assert.Contains("\"location\"", json);
        Assert.DoesNotContain("\"Location\"", json);
    }

    [Fact]
    public void Turn_off_record_round_trips_as_camelCase()
    {
        Directory.CreateDirectory(_tmp);
        var m = Sample(complete: true);
        m = m with
        {
            Games = new[]
            {
                m.Games[0] with
                {
                    TurnedOffByClear = new[] { new ClearedMod("CoolMod", "mods"), new ClearedMod("Alpha", "mods") },
                    TurnOffSkipped = new[] { new ClearSkip("Alpha", "an earlier turned-off copy is held") },
                    DataDir = "D:/SteamLibrary/_626mods/elden-ring",
                },
            },
        };
        RestorePointManifestStore.WriteSealed(_tmp, m);
        var json = File.ReadAllText(Path.Combine(_tmp, RestorePointManifestStore.FileName));

        Assert.Contains("\"turnedOffByClear\"", json);
        Assert.Contains("\"turnOffSkipped\"", json);
        Assert.Contains("\"dataDir\"", json);
        Assert.Contains("\"reason\"", json);
        Assert.DoesNotContain("\"TurnedOffByClear\"", json);
        Assert.DoesNotContain("\"TurnOffSkipped\"", json);
        Assert.DoesNotContain("\"DataDir\"", json);
        Assert.DoesNotContain("\"Reason\"", json);
        Assert.DoesNotContain("\"Location\"", json);

        var g = RestorePointManifestStore.Read(_tmp)!.Games[0];
        Assert.Equal(new[] { "CoolMod", "Alpha" }, g.TurnedOffByClear!.Select(x => x.Name));
        Assert.Equal("mods", g.TurnedOffByClear![0].Location);
        Assert.Equal("Alpha", Assert.Single(g.TurnOffSkipped!).Name);
        Assert.Equal("D:/SteamLibrary/_626mods/elden-ring", g.DataDir);
    }

    [Fact]
    public void Held_copy_record_round_trips_as_camelCase()
    {
        Directory.CreateDirectory(_tmp);
        var m = Sample(complete: true);
        m = m with
        {
            Games = new[]
            {
                m.Games[0] with
                {
                    HeldCopies = new[] { new HeldCopy("CoolMod", new[] { new MovedFile("disabled/CoolMod/CoolMod.pak", 4, "ABCD") }) },
                },
            },
        };
        RestorePointManifestStore.WriteSealed(_tmp, m);
        var json = File.ReadAllText(Path.Combine(_tmp, RestorePointManifestStore.FileName));

        Assert.Contains("\"heldCopies\"", json);
        Assert.Contains("\"files\"", json);
        Assert.Contains("\"sha256\"", json);
        Assert.DoesNotContain("\"HeldCopies\"", json);
        Assert.DoesNotContain("\"Files\"", json);
        Assert.DoesNotContain("\"Sha256\"", json);

        var h = Assert.Single(RestorePointManifestStore.Read(_tmp)!.Games[0].HeldCopies!);
        Assert.Equal("CoolMod", h.Name);
        var f = Assert.Single(h.Files);
        Assert.Equal("disabled/CoolMod/CoolMod.pak", f.Rel);
        Assert.Equal(4, f.Bytes);
        Assert.Equal("ABCD", f.Sha256);
    }

    [Fact]
    public void A_manifest_written_before_the_turn_off_record_reads_it_as_null()
    {
        Directory.CreateDirectory(_tmp);
        RestorePointManifestStore.WriteSealed(_tmp, Sample(complete: true));
        var path = Path.Combine(_tmp, RestorePointManifestStore.FileName);
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
        var game = node["games"]![0]!.AsObject();
        game.Remove("turnedOffByClear");
        game.Remove("turnOffSkipped");
        game.Remove("dataDir");
        File.WriteAllText(path, node.ToJsonString());

        var g = RestorePointManifestStore.Read(_tmp)!.Games[0];
        Assert.Null(g.TurnedOffByClear);
        Assert.Null(g.TurnOffSkipped);
        Assert.Null(g.DataDir);
    }

    [Fact]
    public void Schema_is_2_once_the_manifest_carries_the_turn_off_record()
        => Assert.Equal(2, RestorePoint.SchemaVersion);
}
