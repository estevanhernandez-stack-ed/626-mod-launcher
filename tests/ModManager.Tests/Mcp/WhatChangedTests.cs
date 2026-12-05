using System.Text.Json;
using ModManager.Core;
using ModManager.Mcp.Tools;

namespace ModManager.Tests;

/// <summary>
/// What broke, third slice: the agent reads the same evidence the app does. <see cref="WhatChanged.Of"/> composes the
/// known-good diff, the go-back plan and the mods whose own logs say they broke on the update, from the Core calls the
/// app's reload makes; <c>get_what_changed</c> projects it. Read-only: nothing here moves a file.
/// </summary>
public class WhatChangedTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-whatchanged-");
    private string GameRoot => Path.Combine(_root, "ELDEN RING");
    private string Play => Path.Combine(GameRoot, "Game");
    private string DataDir => Path.Combine(_root, "data");
    private static readonly DateTime OldExe = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime NewExe = new(2026, 11, 4, 20, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Stamped = new(2026, 10, 20, 18, 0, 0, DateTimeKind.Utc);

    public WhatChangedTests()
    {
        Directory.CreateDirectory(Path.Combine(Play, "mods"));
        Directory.CreateDirectory(DataDir);
        var exe = Path.Combine(Play, "eldenring.exe");
        File.WriteAllText(exe, "game");
        File.SetLastWriteTimeUtc(exe, NewExe);
    }

    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    private GameEntry Game() => new() { Id = "er-wc", GameName = "ELDEN RING", Engine = "fromsoft", GameRoot = GameRoot, DataDir = DataDir };

    private void DllMod(string stem, string? log = null, DateTime? logUtc = null)
    {
        var dll = Path.Combine(Play, "mods", stem + ".dll");
        File.WriteAllText(dll, "dll");
        File.SetLastWriteTimeUtc(dll, OldExe.AddDays(-5));
        if (log is null) return;
        var dir = Path.Combine(Play, "mods", stem);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "log.txt");
        File.WriteAllText(path, log);
        File.SetLastWriteTimeUtc(path, logUtc ?? NewExe.AddDays(1));
    }

    private void StampKnownGood(params Mod[] mods) => KnownGood.Save(DataDir, KnownGood.Snapshot(mods, OldExe, Stamped));

    private static Mod On(string name) => new() { Name = name, Enabled = true, Location = "direct-inject" };

    [Fact]
    public void With_no_known_good_and_no_broken_logs_it_says_there_is_nothing_to_compare()
    {
        DllMod("SkipTheIntro");
        var r = WhatChanged.Of(Game());

        Assert.Null(r.KnownGoodStampedUtc);
        Assert.Null(r.Since);
        Assert.Empty(r.GoBack);
        Assert.Empty(r.BrokenOnUpdate);
        Assert.Equal(NewExe, r.GameExeUtc);
    }

    [Fact]
    public void It_reports_the_diff_since_mods_last_loaded_cleanly_and_the_go_back_plan()
    {
        DllMod("SkipTheIntro");
        DllMod("AdjustTheFov");
        StampKnownGood(On("Skip The Intro"));            // only Skip The Intro was on when it last worked

        var r = WhatChanged.Of(Game());

        Assert.Equal(Stamped, r.KnownGoodStampedUtc);
        Assert.NotNull(r.Since);
        Assert.True(r.Since!.GameUpdated);                // the exe is newer than the stamp's
        Assert.Equal(new[] { "Adjust The Fov" }, r.Since.TurnedOn);
        Assert.Empty(r.Since.TurnedOff);
        Assert.Contains("the game updated", r.Since.Describe());
        var step = Assert.Single(r.GoBack);
        Assert.Equal(("Adjust The Fov", false), (step.Name, step.Enable));
    }

    [Fact]
    public void It_names_the_mods_whose_logs_say_they_broke_on_the_update()
    {
        DllMod("AdjustTheFov", "AdjustTheFov > Activating AdjustTheFov...\nAdjustTheFov > Raised error: Could not find signature!\n");
        DllMod("SkipTheIntro");

        var r = WhatChanged.Of(Game());

        var broken = Assert.Single(r.BrokenOnUpdate);
        Assert.Equal("Adjust The Fov", broken.RowName);
        Assert.Contains("Could not find signature", broken.Line);
        Assert.Contains("Adjust The Fov", r.BrokenSummary);
    }

    [Fact]
    public void Off_the_direct_inject_lane_there_are_no_broken_logs_to_read()
    {
        DllMod("AdjustTheFov", "AdjustTheFov > Raised error: Could not find signature!\n");
        var game = Game();
        game.Engine = "ue-pak";
        Assert.Empty(WhatChanged.Of(game).BrokenOnUpdate);
    }

    [Fact]
    public void The_agent_tool_projects_the_same_report_in_camelCase()
    {
        DllMod("SkipTheIntro");
        DllMod("AdjustTheFov", "AdjustTheFov > Raised error: Could not find signature!\n");
        StampKnownGood(On("Skip The Intro"));

        var json = JsonSerializer.Serialize(WhatChangedTool.Project(Game()));

        Assert.Contains("\"knownGoodStampedUtc\"", json);
        Assert.Contains("\"gameUpdated\":true", json);
        Assert.Contains("\"turnedOn\":[\"Adjust The Fov\"]", json);
        Assert.Contains("\"goBack\":[{\"name\":\"Adjust The Fov\"", json);
        Assert.Contains("\"brokenOnUpdate\":[{\"rowName\":\"Adjust The Fov\"", json);
        Assert.Contains("\"sentence\":\"Since mods last loaded cleanly", json);
    }

    [Fact]
    public void An_unknown_game_is_said_so_rather_than_thrown()
    {
        var json = JsonSerializer.Serialize(WhatChangedTool.GetWhatChanged("no-such-game-" + Guid.NewGuid()));
        Assert.Contains("error", json, StringComparison.OrdinalIgnoreCase);
    }
}
