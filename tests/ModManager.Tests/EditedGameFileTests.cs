using ModManager.Tests.Text;
using ModManager.Core.Text;
using ModManager.Core;
using ModManager.Core.RestorePoints;

namespace ModManager.Tests;

/// <summary>
/// regulation.bin edited in place after 626 replaced it (Smithbox, DSMapStudio). The live file matches neither copy 626
/// knows, so it reads as the game's and the row refuses to turn off. The way back to the game's original is offered only
/// while the Steam build is the one 626 placed the file under: a patch that ships only a new regulation.bin looks the same
/// on disk, and swapping the old original over it is the #418 broken-game bug. Every case that expects the game's file to
/// stay asserts its bytes.
/// </summary>
public class EditedGameFileTests : IDisposable
{
    private const string Reg = "regulation.bin";
    private const string RowName = "Modded regulation.bin";
    private const string AppId = "1245620";
    private static readonly byte[] Vanilla = { 1, 1, 2, 3, 5, 8 };
    private static readonly byte[] Modded = { 9, 9, 9, 9 };
    private static readonly byte[] Edited = { 9, 9, 4, 2, 9 };

    private readonly string _root = TestSupport.TempDir("mmb-edited-");
    private string SteamApps => Path.Combine(_root, "lib", "steamapps");
    private string GameRoot => Path.Combine(SteamApps, "common", "ELDEN RING");
    private string Play => Path.Combine(GameRoot, "Game");
    private string DataDir => Path.Combine(_root, "data");
    private string RegPath => Path.Combine(Play, Reg);

    public EditedGameFileTests()
    {
        Directory.CreateDirectory(Play);
        File.WriteAllBytes(RegPath, Vanilla);
        File.WriteAllText(Path.Combine(Play, "eldenring.exe"), "game");
        SetBuild("100");
    }

    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    private void SetBuild(string build) => File.WriteAllText(Path.Combine(SteamApps, $"appmanifest_{AppId}.acf"),
        $"\"AppState\"\n{{\n\t\"appid\"\t\t\"{AppId}\"\n\t\"name\"\t\t\"ELDEN RING\"\n\t\"installdir\"\t\t\"ELDEN RING\"\n\t\"buildid\"\t\t\"{build}\"\n}}\n");

    private GameEntry Game() => new() { Id = "er-edit", GameName = "ER", Engine = "fromsoft", GameRoot = GameRoot, DataDir = DataDir, SteamAppId = AppId };

    private void InstallModded() => Install(Modded);

    private void Install(byte[] bytes)
    {
        var staging = Path.Combine(_root, "drop");
        Directory.CreateDirectory(staging);
        File.WriteAllBytes(Path.Combine(staging, Reg), bytes);
        var plan = DirectInject.Plan(Play, new[] { Path.Combine(staging, Reg) });
        DirectInject.Execute(Play, DirectInject.ReplacedRoot(Play), plan, new HashSet<string>(new[] { Reg }));
        Assert.Equal(bytes, File.ReadAllBytes(RegPath));
    }

    private string Batch() => Directory.GetDirectories(DirectInject.ReplacedRoot(Play)).Single();
    private Mod Row() => ModListing.Resolve(Game()).Single(m => m.Name == RowName && m.Enabled);

    // ---------- the build stamp ----------

    [Fact]
    public void The_build_is_read_from_the_games_own_appmanifest_from_any_folder_inside_it()
    {
        Assert.Equal("100", SteamInstall.BuildIdFor(GameRoot));
        Assert.Equal("100", SteamInstall.BuildIdFor(Play));
        Assert.Equal("100", SteamInstall.BuildIdFor(Play, AppId));
        Assert.Null(SteamInstall.BuildIdFor(Path.Combine(_root, "elsewhere")));
        Assert.Null(SteamInstall.BuildIdFor(null));
    }

    [Fact]
    public void The_install_records_the_build_it_placed_the_file_under_in_camelCase()
    {
        InstallModded();
        var json = File.ReadAllText(Path.Combine(Batch(), "__626replaced.json"));
        Assert.Contains("\"placedBuildId\"", json);
        Assert.DoesNotContain("\"PlacedBuildId\"", json);
        Assert.Equal("100", Assert.Single(ReplacedStore.ReadBatch(Batch())).PlacedBuildId);
    }

    [Fact]
    public void Off_Steam_the_record_carries_no_build()
    {
        File.Delete(Path.Combine(SteamApps, $"appmanifest_{AppId}.acf"));
        InstallModded();
        Assert.Null(Assert.Single(ReplacedStore.ReadBatch(Batch())).PlacedBuildId);
    }

    // ---------- when the offer shows ----------

    [Fact]
    public void An_edit_under_the_same_build_is_offered_the_way_back()
    {
        InstallModded();
        File.WriteAllBytes(RegPath, Edited);
        Assert.True(Row().IsBase);                       // still the game's to every guard

        var offer = EditedGameFile.Offer(Game());

        Assert.NotNull(offer);
        Assert.Equal(Reg, offer!.Entry);
        Assert.Equal(RowName, offer.ModName);
        Assert.Contains("may be an edited copy", offer.Detail);
        Assert.Equal("Put the game's original back", offer.ActionLabel);
    }

    [Fact]
    public void After_the_build_changes_it_could_be_a_patchs_file_so_there_is_no_offer()
    {
        InstallModded();
        File.WriteAllBytes(RegPath, Edited);             // a patch that ships only regulation.bin looks exactly like this
        SetBuild("101");
        Assert.Null(EditedGameFile.Offer(Game()));
    }

    [Fact]
    public void A_record_from_before_builds_were_recorded_stays_locked()
    {
        InstallModded();
        var entry = Assert.Single(ReplacedStore.ReadBatch(Batch()));
        ReplacedStore.WriteManifest(Batch(), new[] { entry with { PlacedBuildId = null } });
        File.WriteAllBytes(RegPath, Edited);
        Assert.Null(EditedGameFile.Offer(Game()));
    }

    [Fact]
    public void The_file_626_placed_or_the_original_itself_is_not_an_edit()
    {
        InstallModded();
        Assert.Null(EditedGameFile.Offer(Game()));       // 626's own file: the ordinary toggle turns it off
        File.WriteAllBytes(RegPath, Vanilla);            // Steam's verify put the original back
        Assert.Null(EditedGameFile.Offer(Game()));
    }

    [Fact]
    public void Without_a_Steam_manifest_there_is_no_offer()
    {
        InstallModded();
        File.WriteAllBytes(RegPath, Edited);
        File.Delete(Path.Combine(SteamApps, $"appmanifest_{AppId}.acf"));
        Assert.Null(EditedGameFile.Offer(Game()));
    }

    [Fact]
    public void A_file_626_never_replaced_has_nothing_to_put_back()
    {
        File.WriteAllBytes(RegPath, Edited);             // edited by hand, 626 never touched it: no stash, no record
        Assert.Null(EditedGameFile.Offer(Game()));
    }

    // ---------- two builds, two batches (reversibility audit) ----------
    // A patch that ships only regulation.bin leaves the executable's date alone, so the date rule that picks the original
    // can't see it. The build recorded on each stash is what picks the original for the build installed now.

    private static readonly byte[] VanillaB = { 7, 7, 7, 1 };
    private static readonly byte[] ModdedB = { 9, 9, 9, 8 };

    /// <summary>Mod under build 100, a regulation-only patch to 101 (Steam overwrites the live file, the exe is untouched),
    /// then the mod's update installed under 101: batch 1 holds vanilla 100, batch 2 vanilla 101.</summary>
    private void ModThenRegulationOnlyPatchThenUpdate()
    {
        InstallModded();
        SetBuild("101");
        File.WriteAllBytes(RegPath, VanillaB);
        Install(ModdedB);
        Assert.Equal(2, Directory.GetDirectories(DirectInject.ReplacedRoot(Play)).Length);
    }

    [Fact]
    public void After_a_regulation_only_patch_the_patched_original_is_not_an_edit()
    {
        ModThenRegulationOnlyPatchThenUpdate();
        File.WriteAllBytes(RegPath, VanillaB);           // Steam's verify puts 101's file back
        Assert.Null(EditedGameFile.Offer(Game()));
    }

    [Fact]
    public void After_a_regulation_only_patch_putting_an_edit_back_restores_the_current_builds_original()
    {
        ModThenRegulationOnlyPatchThenUpdate();
        File.WriteAllBytes(RegPath, Edited);

        Assert.NotNull(EditedGameFile.Offer(Game()));
        EditedGameFile.PutOriginalBack(Game());

        Assert.Equal(VanillaB, File.ReadAllBytes(RegPath));   // 101's file, never 100's
    }

    [Fact]
    public void After_a_regulation_only_patch_turning_the_mod_off_restores_the_current_builds_original()
    {
        ModThenRegulationOnlyPatchThenUpdate();
        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false);
        Assert.Equal(VanillaB, File.ReadAllBytes(RegPath));
    }

    [Fact]
    public void After_a_patch_that_left_regulation_alone_the_original_is_still_the_first_one_not_the_mods_old_copy()
    {
        InstallModded();
        SetBuild("101");                                 // the patch did not touch regulation.bin: the mod stays live
        Install(ModdedB);                                // batch 2 stashes the OLD MOD copy, under build 101

        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false);

        Assert.Equal(Vanilla, File.ReadAllBytes(RegPath));
    }

    [Fact]
    public void After_a_regulation_only_patch_a_mod_file_copied_back_by_hand_refuses_to_turn_off_rather_than_swap_in_the_old_original()
    {
        // The only original 626 kept is build 100's. The patch overwrote the mod's file; the user copied it back by hand,
        // so it hashes as 626's own and the row turns off. Swapping 100's original over a 101 game won't start (#418), and
        // moving the mod aside with nothing in its place leaves no file at all: refuse, and move nothing.
        InstallModded();
        SetBuild("101");
        File.WriteAllBytes(RegPath, VanillaB);           // the regulation-only patch
        File.WriteAllBytes(RegPath, Modded);             // the mod's file, put back by hand

        var ex = Assert.Throws<OlderBuildOriginalException>(() => ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false));

        Assert.Contains("Nothing was moved", ex.Message);
        Assert.Equal(ex.Message, ErrorRemedy.Describe(ex));   // shown as written, no "try again after a Refresh"
        Assert.Equal(Modded, File.ReadAllBytes(RegPath));
        Assert.Equal(Vanilla, File.ReadAllBytes(Path.Combine(Batch(), Reg)));
        Assert.False(Directory.Exists(Path.Combine(DirectInjectListing.Holding(Game()), EnginePresets.Slugify(RowName))));
    }

    [Fact]
    public void Back_on_the_build_626_placed_it_under_the_same_turn_off_goes_through()
    {
        InstallModded();
        SetBuild("101");
        SetBuild("100");                                 // a rollback, or the manifest read back as before
        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false);
        Assert.Equal(Vanilla, File.ReadAllBytes(RegPath));
    }

    // ---------- the action ----------

    [Fact]
    public void Putting_the_original_back_keeps_the_edited_copy_and_turning_it_on_brings_it_back()
    {
        InstallModded();
        File.WriteAllBytes(RegPath, Edited);

        EditedGameFile.PutOriginalBack(Game());

        Assert.Equal(Vanilla, File.ReadAllBytes(RegPath));
        var held = ModListing.Resolve(Game()).Single(m => m.Name == RowName);
        Assert.False(held.Enabled);
        Assert.True(held.HeldOverOriginal);              // says "your copy", not "the game's file moved aside"
        var heldCopy = Path.Combine(DirectInjectListing.Holding(Game()), EnginePresets.Slugify(RowName), Reg);
        Assert.Equal(Edited, File.ReadAllBytes(heldCopy));
        Assert.Null(EditedGameFile.Offer(Game()));       // the original is live now

        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: true);

        Assert.Equal(Edited, File.ReadAllBytes(RegPath));
        Assert.Equal(Vanilla, File.ReadAllBytes(DirectInject.StashedOriginal(Play, Reg)!));
        Assert.NotNull(EditedGameFile.Offer(Game()));    // and the way back is there again
    }

    [Fact]
    public void The_detail_and_the_refusal_read_in_full()
    {
        InstallModded();
        File.WriteAllBytes(RegPath, Edited);
        Assert.Equal("regulation.bin isn't the game's original or the copy 626 put there, so it may be an edited copy (a param "
            + "editor such as Smithbox changes it in place). 626 still has the game's original. Putting it back "
            + "keeps your copy: turn regulation.bin on again to bring it back.", EditedGameFile.Offer(Game())!.Detail);

        SetBuild("101");
        Assert.Equal("The file changed since 626 offered to put the original back, so 626 left it where it is. Nothing was moved.",
            Assert.ThrowsAny<InvalidOperationException>(() => EditedGameFile.PutOriginalBack(Game())).Message);
    }

    [Fact]
    public void The_detail_the_action_and_the_refusal_read_the_table()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        InstallModded();
        File.WriteAllBytes(RegPath, Edited);
        var offer = EditedGameFile.Offer(Game())!;
        Assert.StartsWith("[regulation.bin isn't the game's original", offer.Detail);
        Assert.EndsWith("turn regulation.bin on again to bring it back.]", offer.Detail);
        Assert.Equal("[Put the game's original back]", offer.ActionLabel);

        SetBuild("101");
        Assert.Equal("[The file changed since 626 offered to put the original back, so 626 left it where it is. Nothing was moved.]",
            Assert.ThrowsAny<InvalidOperationException>(() => EditedGameFile.PutOriginalBack(Game())).Message);
    }

    [Fact]
    public void When_the_offer_no_longer_holds_nothing_moves()
    {
        InstallModded();
        File.WriteAllBytes(RegPath, Edited);
        SetBuild("101");

        Assert.ThrowsAny<InvalidOperationException>(() => EditedGameFile.PutOriginalBack(Game()));

        Assert.Equal(Edited, File.ReadAllBytes(RegPath));
        Assert.Equal(Vanilla, File.ReadAllBytes(Path.Combine(Batch(), Reg)));
    }

    // ---------- the strip ----------

    [Fact]
    public void The_strip_shows_the_offer_as_an_edited_chip_with_its_action()
    {
        var offer = new EditedGameFileOffer(Reg, RowName, "Detail sentence.", "Put the game's original back");
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions { EditedGameFile = offer }));

        Assert.Equal("edited-game-file", chip.Id);
        Assert.Equal("EDITED", chip.Label);
        Assert.Equal("Detail sentence.", chip.Detail);
        Assert.Equal("Put the game's original back", chip.ActionLabel);
        Assert.True(chip.Dismissible);
        Assert.Equal(GameStateTone.Notice, chip.Tone);
        Assert.Empty(GameStateStrip.For(new GameStateConditions { EditedGameFile = offer, SteppedAside = true }));
    }
}
