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
            SteamUpdated = true, CoopLauncherMissing = true, HeldBackup = ModManager.Core.Transport.PendingRestore.StripDetail(new ModManager.Core.Transport.HeldGame("g", "G", "p", 1, true, 12, 79, null)), VortexReDeployed = true,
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

        Assert.Equal("[[A.esp needs B.esm, which isn't turned on. The game will switch A.esp off when it starts.] "
            + "[1 more plugin has the same problem.]]", chip.Detail);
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
        Assert.Equal("[[[Elden Ring updated.] [Your mod loader is from before that update and probably won't load yet.]] "
            + "[If you launch from Steam, your mods load as they are.]]", chip.Detail);
        Assert.Equal("[Play vanilla for now]", chip.ActionLabel);
        Assert.Equal("[Play modded anyway]", chip.SecondaryActionLabel);
        Assert.Equal("[Tell me when it's fixed]", chip.TertiaryActionLabel);
        Assert.Equal("[Updated since your last modded launch]",
            PatchDay.LibraryLine(new PatchDayRecord { BuildId = "2" }, LaunchMode.Modded));
    }

    private static GameStateChip OnlyChip(GameStateConditions c)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        return GameStateStrip.For(c).Single();
    }

    // Detail and action text that come from a caller (a log summary, an offer) are data, not the table's: only the label is.
    [Fact]
    public void Chips_whose_detail_is_caller_data_still_wrap_their_label_and_fixed_action()
    {
        var oldLoader = OnlyChip(new GameStateConditions { StaleLoader = "Loader X is old" });
        Assert.Equal("[OLD LOADER]", oldLoader.Label);
        Assert.Equal("Loader X is old", oldLoader.Detail);
        Assert.Equal("[Mark as checked]", oldLoader.ActionLabel);

        var broke = OnlyChip(new GameStateConditions { BrokenOnUpdate = "Mod Y failed" });
        Assert.Equal("[BROKE ON UPDATE]", broke.Label);
        Assert.Equal("[Set these aside]", broke.ActionLabel);

        foreach (var breaks in new[] { true, false })
        {
            var prefix = OnlyChip(new GameStateConditions { LoadOrderPrefixed = "3 renamed", LoadOrderPrefixBreaks = breaks });
            Assert.Equal("[LOAD ORDER]", prefix.Label);
            Assert.Equal("[Undo]", prefix.ActionLabel);
        }

        var mp = OnlyChip(new GameStateConditions { MpWarning = "Desync risk" });
        Assert.Equal("[MP RISK]", mp.Label);

        var vortex = OnlyChip(new GameStateConditions { VortexManaged = true });
        Assert.Equal("[VORTEX]", vortex.Label);
        Assert.Equal("[Some folders here are managed by Vortex, so 626 leaves them alone.]", vortex.Detail);
        Assert.Equal("[Take them over]", vortex.ActionLabel);

        Assert.Equal("[MISSING]", OnlyChip(new GameStateConditions
            { MissingGameFile = new MissingGameFileOffer("e", "m", "d", "a") }).Label);
        Assert.Equal("[LAST GOOD]", OnlyChip(new GameStateConditions { LastGood = new KnownGoodOffer("d", "a") }).Label);
        Assert.Equal("[EDITED]", OnlyChip(new GameStateConditions
            { EditedGameFile = new EditedGameFileOffer("e", "m", "d", "a") }).Label);
    }

    [Fact]
    public void Missing_master_turned_off_and_plural_more_read_the_table()
    {
        var chip = OnlyChip(new GameStateConditions
        {
            MissingMasters = [new MissingMaster("A.esp", "B.esm", null, true), new MissingMaster("C.esp", "B.esm", null),
                new MissingMaster("D.esp", "B.esm", null)],
        });
        Assert.Equal("[MISSING MASTER]", chip.Label);
        Assert.Equal("[[A.esp needs B.esm, which isn't turned on, so the game switched A.esp off.] "
            + "[2 more plugins have the same problem.]]", chip.Detail);
        Assert.Null(chip.ActionLabel);
    }

    [Fact]
    public void Patch_Day_states_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var stale = new StaleLoader("Loader X", "p", new DateTime(2026, 1, 1), null);
        var record = new PatchDayRecord { BuildId = "2" };

        var vanilla = GameStateStrip.PatchDayChip(
            new PatchDayVerdict(PatchDayState.PlayingVanilla, false, record, null, null, null, false), "G", TimeZoneInfo.Utc);
        Assert.Equal("[Your mods are set aside since the patch. Bring them back any time.]", vanilla.Detail);
        Assert.Equal("[Bring my mods back]", vanilla.ActionLabel);

        var update = GameStateStrip.PatchDayChip(
            new PatchDayVerdict(PatchDayState.UpdateAvailable, false, record, stale, null, null, false), "G", TimeZoneInfo.Utc);
        Assert.Equal("[Loader X has an update since the patch.]", update.Detail);
        Assert.Equal("[Get the update]", update.ActionLabel);
        Assert.Equal("[Bring my mods back]", update.SecondaryActionLabel);

        var noLoader = GameStateStrip.PatchDayChip(
            new PatchDayVerdict(PatchDayState.UpdateAvailable, false, record, null, null, null, false), "G", TimeZoneInfo.Utc);
        Assert.Equal("[[Your loader] has an update since the patch.]", noLoader.Detail);

        var loaderUpdated = GameStateStrip.PatchDayChip(
            new PatchDayVerdict(PatchDayState.LoaderUpdated, false, record, null, null, null, false), "G", TimeZoneInfo.Utc);
        Assert.Equal("[Your loader is newer than the game now. Bring your mods back?]", loaderUpdated.Detail);

        var modded = GameStateStrip.PatchDayChip(new PatchDayVerdict(PatchDayState.Patched, false,
            new PatchDayRecord { BuildId = "2", Choice = PatchDayChoice.Modded }, null, null, null, false), "G", TimeZoneInfo.Utc);
        Assert.Equal("[You chose to play modded after the G update. Your loader may not load.]", modded.Detail);

        var unnamed = GameStateStrip.PatchDayChip(new PatchDayVerdict(PatchDayState.Patched, false,
            new PatchDayRecord { BuildId = "2", Choice = PatchDayChoice.Modded }, null, null, null, false), null, TimeZoneInfo.Utc);
        Assert.Equal("[You chose to play modded after the [This game] update. Your loader may not load.]", unnamed.Detail);

        var dated = GameStateStrip.PatchDayChip(new PatchDayVerdict(PatchDayState.Patched, false,
            new PatchDayRecord { BuildId = "2", Choice = PatchDayChoice.Vanilla, RestorePointError = "disk full." }, null, null,
            new DateTime(2026, 3, 5, 12, 0, 0, DateTimeKind.Utc), false), "G", TimeZoneInfo.Utc);
        Assert.Equal("[[[G updated on Mar 5.] [Your mod loader is from before that update and probably won't load yet.]] "
            + "[Couldn't save a restore point: disk full.]]", dated.Detail);

        Assert.Equal("[Playing vanilla since the patch]", PatchDay.LibraryLine(
            new PatchDayRecord { BuildId = "2", Choice = PatchDayChoice.Vanilla }, LaunchMode.Vanilla));
    }

    /// <summary>The golden file has no case for these three labels; pin them to what the pre-L2 code (75bd5466) wrote.</summary>
    [Fact]
    public void Missing_last_good_and_edited_labels_keep_their_English()
    {
        Assert.Equal("MISSING", GameStateStrip.For(new GameStateConditions
            { MissingGameFile = new MissingGameFileOffer("e", "m", "d", "a") }).Single().Label);
        Assert.Equal("LAST GOOD", GameStateStrip.For(new GameStateConditions
            { LastGood = new KnownGoodOffer("d", "a") }).Single().Label);
        Assert.Equal("EDITED", GameStateStrip.For(new GameStateConditions
            { EditedGameFile = new EditedGameFileOffer("e", "m", "d", "a") }).Single().Label);
    }
}
