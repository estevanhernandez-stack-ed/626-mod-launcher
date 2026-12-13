using ModManager.Core;
using ModManager.Core.Plugins;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every sentence on the strip comes back wrapped: proof it reads CoreStrings, not a
/// literal. Data the caller passes in (a game name, a plugin) is not wrapped on its own, only the sentence around it.</summary>
public class StateStripReadsTheTableTests
{
    [Fact]
    public void Every_fixed_chip_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var chips = GameStateStrip.For(new GameStateConditions
        {
            BanRisk = true, LaunchOptionsNeeded = true, MissingFrameworks = "UE4SS", SetupDrift = true,
            SteamUpdated = true, CoopLauncherMissing = true, HeldBackup = "12 mods", VortexReDeployed = true,
        });

        foreach (var chip in chips)
        {
            Assert.StartsWith("[", chip.Label);
            Assert.StartsWith("[", chip.Detail);
            if (chip.ActionLabel is not null) Assert.StartsWith("[", chip.ActionLabel);
        }
    }

    [Fact]
    public void The_missing_master_sentence_and_its_count_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var chip = GameStateStrip.For(new GameStateConditions
        {
            MissingMasters = [new MissingMaster("A.esp", "B.esm", "B.esm"), new MissingMaster("C.esp", "B.esm", null)],
        }).Single();

        Assert.Equal("[A.esp needs B.esm, which isn't turned on. The game will switch A.esp off when it starts.] "
            + "[1 more plugin has the same problem.]", chip.Detail);
        Assert.Equal("[Turn on B.esm]", chip.ActionLabel);
    }

    [Fact]
    public void Patch_Day_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var v = new PatchDayVerdict(PatchDayState.Patched, false, null, null, null, null, false);
        var chip = GameStateStrip.PatchDayChip(v, "Elden Ring", TimeZoneInfo.Utc);

        Assert.Equal("[PATCH DAY]", chip.Label);
        Assert.Equal("[Elden Ring updated.] [Your mod loader is from before that update and probably won't load yet.] "
            + "[If you launch from Steam, your mods load as they are.]", chip.Detail);
        Assert.Equal("[Play vanilla for now]", chip.ActionLabel);
        Assert.Equal("[Play modded anyway]", chip.SecondaryActionLabel);
        Assert.Equal("[Tell me when it's fixed]", chip.TertiaryActionLabel);
        Assert.Equal("[Updated since your last modded launch]",
            PatchDay.LibraryLine(new PatchDayRecord { BuildId = "2" }, LaunchMode.Modded));
    }
}
