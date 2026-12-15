using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Text;

/// <summary>
/// Every sentence the state strip surface can say, captured from the code as it was before L2 moved its English into
/// CoreStrings.resx. The conversion is behavior-preserving, so this file must stay green and unedited through it: a
/// difference is a conversion bug. Regenerate only on a deliberate copy change, with MMB_UPDATE_GOLDEN=1.
/// Stamps are 12:00 UTC so ToLocalTime() lands on the same day in any zone from UTC-11 to UTC+11. A machine set to
/// UTC+12 to +14 (New Zealand in summer) prints the next day and fails here with no bug behind it.
/// </summary>
public class StateStripEnglishSnapshotTests
{
    private static readonly DateTime Noon = new(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ExeNoon = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);

    private static string GoldenPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "tests", "ModManager.Tests", "Text", "state-strip-english.golden.txt");
    }

    private static Mod M(string name, bool on, string location = "mods")
        => new() { Name = name, Enabled = on, Location = location };

    private static IEnumerable<(string Case, string Value)> Chips(string name, GameStateConditions c)
    {
        foreach (var chip in GameStateStrip.For(c))
        {
            yield return ($"{name}/{chip.Id}/label", chip.Label);
            yield return ($"{name}/{chip.Id}/detail", chip.Detail);
            yield return ($"{name}/{chip.Id}/action", chip.ActionLabel ?? "<null>");
            yield return ($"{name}/{chip.Id}/secondary", chip.SecondaryActionLabel ?? "<null>");
            yield return ($"{name}/{chip.Id}/tertiary", chip.TertiaryActionLabel ?? "<null>");
        }
    }

    private static PatchDayVerdict Verdict(PatchDayState state, PatchDayChoice choice = PatchDayChoice.None,
        StaleLoader? loader = null, DateTime? exe = null, string? restoreError = null, bool record = true)
        => new(state, false,
            record ? new PatchDayRecord { BuildId = "2", DetectedUtc = Noon, Choice = choice, RestorePointError = restoreError } : null,
            loader, null, exe, false);

    private static IEnumerable<(string Case, string Value)> All()
    {
        var everything = new GameStateConditions
        {
            BanRisk = true, LaunchOptionsNeeded = true, MissingFrameworks = "UE4SS — loader present, runtime missing",
            SetupDrift = true, SteamUpdated = true, StaleLoader = "ModEngine2 is older than the game.",
            BrokenOnUpdate = "1 mod failed.", CoopLauncherMissing = true, MpWarning = "Mods may desync co-op.",
            LoadOrderPrefixed = "3 plugins carry a load-order prefix from 626.", LoadOrderPrefixBreaks = true,
            HeldBackup = "12 mods and 79 save files from an earlier backup are waiting for this game \u2014 nothing is put back until you say so.", VortexReDeployed = true,
        };
        foreach (var x in Chips("everything", everything)) yield return x;
        foreach (var x in Chips("steam-message", new GameStateConditions { SteamUpdated = true, SteamMessage = "  Custom.  " })) yield return x;
        foreach (var x in Chips("vortex-managed", new GameStateConditions { VortexManaged = true })) yield return x;
        foreach (var x in Chips("prefix-info", new GameStateConditions { LoadOrderPrefixed = "2 paks renamed.", LoadOrderPrefixBreaks = false })) yield return x;

        var masters = new (string Name, MissingMaster[] List)[]
        {
            ("master-on-0", [new("A.esp", "B.esm", "B.esm")]),
            ("master-will-1", [new("A.esp", "B.esm", null), new("C.esp", "B.esm", null)]),
            ("master-off-3", [new("A.esp", "B.esm", "B.esm", TurnedOffByGame: true), new("C.esp", "D.esm", null), new("E.esp", "D.esm", null), new("F.esp", "D.esm", null)]),
        };
        foreach (var (name, list) in masters)
            foreach (var x in Chips(name, new GameStateConditions { MissingMasters = list })) yield return x;

        var loader = new StaleLoader("ModEngine2", "C:/g/modengine2.dll", ExeNoon, null);
        var verdicts = new (string Name, PatchDayVerdict V, string? Game)[]
        {
            ("pd-vanilla", Verdict(PatchDayState.PlayingVanilla), "Elden Ring"),
            ("pd-update-named", Verdict(PatchDayState.UpdateAvailable, loader: loader), "Elden Ring"),
            ("pd-update-unnamed", Verdict(PatchDayState.UpdateAvailable), "Elden Ring"),
            ("pd-loader-updated", Verdict(PatchDayState.LoaderUpdated), "Elden Ring"),
            ("pd-modded", Verdict(PatchDayState.Patched, PatchDayChoice.Modded), "Elden Ring"),
            ("pd-modded-nogame", Verdict(PatchDayState.Patched, PatchDayChoice.Modded), null),
            ("pd-patched-dated", Verdict(PatchDayState.Patched, exe: ExeNoon), "Elden Ring"),
            ("pd-patched-record-date", Verdict(PatchDayState.Patched), "Elden Ring"),
            ("pd-patched-undated", Verdict(PatchDayState.Patched, record: false), "  "),
            ("pd-patched-vanilla-choice", Verdict(PatchDayState.Patched, PatchDayChoice.Vanilla, exe: ExeNoon), "Elden Ring"),
            ("pd-restore-error", Verdict(PatchDayState.Patched, exe: ExeNoon, restoreError: " Disk full. "), "Elden Ring"),
        };
        foreach (var (name, v, game) in verdicts)
        {
            var chip = GameStateStrip.PatchDayChip(v, game, TimeZoneInfo.Utc);
            yield return ($"{name}/label", chip.Label);
            yield return ($"{name}/detail", chip.Detail);
            yield return ($"{name}/action", chip.ActionLabel ?? "<null>");
            yield return ($"{name}/secondary", chip.SecondaryActionLabel ?? "<null>");
            yield return ($"{name}/tertiary", chip.TertiaryActionLabel ?? "<null>");
        }

        var rec = new PatchDayRecord { BuildId = "2", DetectedUtc = Noon };
        yield return ("library/null", PatchDay.LibraryLine(null, LaunchMode.Modded) ?? "<null>");
        yield return ("library/vanilla-vanilla", PatchDay.LibraryLine(rec with { Choice = PatchDayChoice.Vanilla }, LaunchMode.Vanilla) ?? "<null>");
        yield return ("library/vanilla-modded", PatchDay.LibraryLine(rec with { Choice = PatchDayChoice.Vanilla }, LaunchMode.Modded) ?? "<null>");
        yield return ("library/none", PatchDay.LibraryLine(rec, LaunchMode.Modded) ?? "<null>");

        var diffs = new (string Name, KnownGoodDiff D)[]
        {
            ("kg-nothing", new(Noon, false, [], [], [])),
            ("kg-updated", new(Noon, true, [], [], [])),
            ("kg-on-1", new(Noon, false, ["A"], [], [])),
            ("kg-on-2-off-3", new(Noon, false, ["A", "B"], ["C", "D", "E"], [])),
            ("kg-all-5", new(Noon, true, ["A", "B", "C", "D", "E"], ["F"], ["G", "H"])),
        };
        foreach (var (name, d) in diffs) yield return ($"{name}/describe", d.Describe() ?? "<null>");

        var then = KnownGood.Snapshot([M("Keep", true), M("Gone", true), M("Gone Too", true), M("Was Off", false)], ExeNoon, Noon);
        var nowOneRemoved = new[] { M("Keep", true), M("Gone Too", true), M("Was Off", true) };
        var nowTwoRemoved = new[] { M("Keep", true), M("Was Off", true) };
        yield return ("kg-offer-1/detail", KnownGood.Offer(then, nowOneRemoved, ExeNoon)?.Detail ?? "<null>");
        yield return ("kg-offer-1/action", KnownGood.Offer(then, nowOneRemoved, ExeNoon)?.ActionLabel ?? "<null>");
        yield return ("kg-offer-2-updated/detail", KnownGood.Offer(then, nowTwoRemoved, ExeNoon.AddDays(2))?.Detail ?? "<null>");
        yield return ("kg-explain", KnownGood.Explain("Launched.", [new LoaderOutcome("ModEngine2", LoadVerdict.DidNotRun, "no log")], then, nowOneRemoved, ExeNoon));

        yield return ("broken/1-dated", BrokenModLogs.Summary([new BrokenMod("Alpha", "a.log", Noon, "x")], ExeNoon) ?? "<null>");
        yield return ("broken/3-undated", BrokenModLogs.Summary(
            [new BrokenMod("charlie", "c.log", Noon, "x"), new BrokenMod("Alpha", "a.log", Noon, "x"), new BrokenMod("bravo", "b.log", Noon, "x")], null) ?? "<null>");
    }

    [Fact]
    public void The_state_strip_says_exactly_what_it_said_before_L2()
    {
        var actual = string.Join("\n", All().Select(x => $"{x.Case}\t{x.Value}")) + "\n";
        var path = GoldenPath();
        if (Environment.GetEnvironmentVariable("MMB_UPDATE_GOLDEN") == "1")
        {
            File.WriteAllText(path, actual);
            return;
        }
        Assert.True(File.Exists(path), $"Golden file missing: {path}. Generate it with MMB_UPDATE_GOLDEN=1.");
        Assert.Equal(File.ReadAllText(path).Replace("\r\n", "\n"), actual);
    }
}
