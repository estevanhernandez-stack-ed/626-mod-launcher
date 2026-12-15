using ModManager.Tests.Text;
using ModManager.Core.Text;
using System.Text.Json.Nodes;
using ModManager.Core;

namespace ModManager.Tests;

/// <summary>
/// A game file left missing by a turn-off from before #418. Builds before 2026-11-18 turned a regulation.bin mod off by
/// moving it to holding and leaving the slot empty: the game's original stayed in <c>_626\replaced\</c>, the holding record
/// has no <c>restored</c> list, and the game can't start. The MISSING chip offers to put the original back. The record is
/// written first, so turning the mod on later files the original back into its batch, exactly as a current turn-off would.
/// </summary>
public class MissingGameFileTests : IDisposable
{
    private const string Reg = "regulation.bin";
    private const string RowName = "Modded regulation.bin";
    private const string AppId = "1245620";
    private static readonly byte[] Vanilla = { 1, 1, 2, 3, 5, 8 };
    private static readonly byte[] Modded = { 9, 9, 9, 9 };

    private readonly string _root = TestSupport.TempDir("mmb-missing-");
    private string SteamApps => Path.Combine(_root, "lib", "steamapps");
    private string GameRoot => Path.Combine(SteamApps, "common", "ELDEN RING");
    private string Play => Path.Combine(GameRoot, "Game");
    private string DataDir => Path.Combine(_root, "data");
    private string RegPath => Path.Combine(Play, Reg);

    public MissingGameFileTests()
    {
        Directory.CreateDirectory(Play);
        File.WriteAllBytes(RegPath, Vanilla);
        File.WriteAllText(Path.Combine(Play, "eldenring.exe"), "game");
        SetBuild("100");
    }

    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    private void SetBuild(string build) => File.WriteAllText(Path.Combine(SteamApps, $"appmanifest_{AppId}.acf"),
        $"\"AppState\"\n{{\n\t\"appid\"\t\t\"{AppId}\"\n\t\"installdir\"\t\t\"ELDEN RING\"\n\t\"buildid\"\t\t\"{build}\"\n}}\n");

    private GameEntry Game() => new() { Id = "er-missing", GameName = "ER", Engine = "fromsoft", GameRoot = GameRoot, DataDir = DataDir, SteamAppId = AppId };
    private string HeldDir => Path.Combine(DirectInjectListing.Holding(Game()), EnginePresets.Slugify(RowName));
    private string Batch() => Directory.GetDirectories(DirectInject.ReplacedRoot(Play)).Single();

    private void Install()
    {
        var staging = Path.Combine(_root, "drop");
        Directory.CreateDirectory(staging);
        File.WriteAllBytes(Path.Combine(staging, Reg), Modded);
        var plan = DirectInject.Plan(Play, new[] { Path.Combine(staging, Reg) });
        DirectInject.Execute(Play, DirectInject.ReplacedRoot(Play), plan, new HashSet<string>(new[] { Reg }));
    }

    /// <summary>What a pre-#418 turn-off left: the mod held, its record without <c>restored</c>, the original still in
    /// its batch, and nothing in the slot.</summary>
    private void OldTurnOff()
    {
        Install();
        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false);           // today's turn-off swaps it in...
        File.Move(RegPath, Path.Combine(Batch(), Reg));                              // ...an old one never did
        var meta = Path.Combine(HeldDir, "__626mod.json");
        var node = JsonNode.Parse(File.ReadAllText(meta))!.AsObject();
        node.Remove("restored");
        File.WriteAllText(meta, node.ToJsonString());
        Assert.False(File.Exists(RegPath));
    }

    [Fact]
    public void An_old_turn_off_that_left_the_slot_empty_is_offered_the_original_back()
    {
        OldTurnOff();
        var offer = MissingGameFile.Offer(Game());

        Assert.NotNull(offer);
        Assert.Equal(Reg, offer!.Entry);
        Assert.Equal(RowName, offer.ModName);
        Assert.Equal("Put the game's original back", offer.ActionLabel);
        Assert.Contains("missing", offer.Detail);
    }

    [Fact]
    public void Putting_it_back_restores_the_original_and_turning_the_mod_on_later_files_it_back_into_its_batch()
    {
        OldTurnOff();
        MissingGameFile.PutOriginalBack(Game());

        Assert.Equal(Vanilla, File.ReadAllBytes(RegPath));
        Assert.False(File.Exists(Path.Combine(Batch(), Reg)));
        Assert.Equal(Modded, File.ReadAllBytes(Path.Combine(HeldDir, Reg)));         // the mod stays off, untouched
        Assert.Null(MissingGameFile.Offer(Game()));

        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: true);            // no refusal over the original

        Assert.Equal(Modded, File.ReadAllBytes(RegPath));
        Assert.Equal(Vanilla, File.ReadAllBytes(Path.Combine(Batch(), Reg)));

        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false);           // and round again, the current way
        Assert.Equal(Vanilla, File.ReadAllBytes(RegPath));
    }

    [Fact]
    public void A_current_turn_off_leaves_nothing_missing()
    {
        Install();
        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false);
        Assert.Null(MissingGameFile.Offer(Game()));
    }

    [Fact]
    public void With_the_file_in_place_there_is_nothing_to_offer()
    {
        OldTurnOff();
        File.WriteAllBytes(RegPath, Vanilla);                                        // Steam's verify put one back
        Assert.Null(MissingGameFile.Offer(Game()));
    }

    [Fact]
    public void When_the_only_original_is_from_an_older_build_it_says_so_and_offers_steam_not_a_swap()
    {
        OldTurnOff();
        SetBuild("101");                                                             // patched since

        var offer = MissingGameFile.Offer(Game());

        Assert.NotNull(offer);
        Assert.Null(offer!.ActionLabel);
        Assert.Contains("Verify the game's files in Steam", offer.Detail);
        Assert.ThrowsAny<InvalidOperationException>(() => MissingGameFile.PutOriginalBack(Game()));
        Assert.False(File.Exists(RegPath));
        Assert.Equal(Vanilla, File.ReadAllBytes(Path.Combine(Batch(), Reg)));
    }

    [Fact]
    public void With_no_original_kept_at_all_it_points_at_steam()
    {
        OldTurnOff();
        File.Delete(Path.Combine(Batch(), Reg));
        var offer = MissingGameFile.Offer(Game());
        Assert.NotNull(offer);
        Assert.Null(offer!.ActionLabel);
        Assert.Contains("Verify the game's files in Steam", offer.Detail);
    }

    // ---------- the English a person reads, pinned in full (L2 PR 2a, Task 4) ----------

    private const string MissingLead = "regulation.bin is missing from the game folder, so the game can't start.";
    private const string AlreadyBack = "The game's file is back already, so 626 left it as it is. Nothing was moved.";
    private const string NoneToPutBack = "626 doesn't have an original it can put back for the game version installed now. Nothing was moved. Verify the game's files in Steam to get it back.";

    [Fact]
    public void The_detail_for_a_usable_original_reads_in_full()
    {
        OldTurnOff();
        var offer = MissingGameFile.Offer(Game())!;
        Assert.Equal(MissingLead + " An earlier version of 626 turned \"Modded regulation.bin\" off without putting the game's own copy back. "
            + "626 still has it. Putting it back leaves \"Modded regulation.bin\" off; turning it on later works as usual.", offer.Detail);
        Assert.Equal("Put the game's original back", offer.ActionLabel);
        Assert.Equal("Put the game's original back", MissingGameFile.ActionText);
    }

    [Fact]
    public void The_detail_for_an_older_build_copy_reads_in_full()
    {
        OldTurnOff();
        SetBuild("101");
        Assert.Equal(MissingLead + " \"Modded regulation.bin\" is turned off, and the copy 626 kept is from an older version of the game, which "
            + "won't start with this one. Verify the game's files in Steam to get the current one.", MissingGameFile.Offer(Game())!.Detail);
    }

    [Fact]
    public void The_detail_for_no_kept_copy_reads_in_full()
    {
        OldTurnOff();
        File.Delete(Path.Combine(Batch(), Reg));
        Assert.Equal(MissingLead + " \"Modded regulation.bin\" is turned off, and 626 didn't keep a copy of the game's own. Verify the game's "
            + "files in Steam to get it back.", MissingGameFile.Offer(Game())!.Detail);
    }

    [Fact]
    public void The_two_refusals_to_put_it_back_read_in_full()
    {
        OldTurnOff();
        SetBuild("101");
        Assert.Equal(NoneToPutBack, Assert.ThrowsAny<InvalidOperationException>(() => MissingGameFile.PutOriginalBack(Game())).Message);

        SetBuild("100");
        File.WriteAllBytes(RegPath, Vanilla);                                        // Steam's verify put one back
        Assert.Equal(AlreadyBack, Assert.ThrowsAny<InvalidOperationException>(() => MissingGameFile.PutOriginalBack(Game())).Message);
    }

    [Fact]
    public void Every_sentence_reads_the_table()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        OldTurnOff();
        var usable = MissingGameFile.Offer(Game())!;
        Assert.StartsWith("[[regulation.bin is missing from the game folder, so the game can't start.] [An earlier version of 626", usable.Detail);
        Assert.EndsWith("turning it on later works as usual.]]", usable.Detail);
        Assert.Equal("[Put the game's original back]", usable.ActionLabel);
        Assert.Equal("[Put the game's original back]", MissingGameFile.ActionText);

        File.Delete(Path.Combine(Batch(), Reg));
        Assert.Contains("] [\"Modded regulation.bin\" is turned off, and 626 didn't keep", MissingGameFile.Offer(Game())!.Detail);
        Assert.Equal("[626 doesn't have an original it can put back for the game version installed now. Nothing was moved. Verify the game's files in Steam to get it back.]",
            Assert.ThrowsAny<InvalidOperationException>(() => MissingGameFile.PutOriginalBack(Game())).Message);
    }

    [Fact]
    public void The_older_copy_sentence_and_the_already_back_refusal_read_the_table()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        OldTurnOff();
        SetBuild("101");
        Assert.Contains("] [\"Modded regulation.bin\" is turned off, and the copy 626 kept is from an older version", MissingGameFile.Offer(Game())!.Detail);

        SetBuild("100");
        File.WriteAllBytes(RegPath, Vanilla);
        Assert.Equal("[The game's file is back already, so 626 left it as it is. Nothing was moved.]",
            Assert.ThrowsAny<InvalidOperationException>(() => MissingGameFile.PutOriginalBack(Game())).Message);
    }

    private string MetaPath => Path.Combine(HeldDir, "__626mod.json");
    private JsonNode? RestoredNode() => JsonNode.Parse(File.ReadAllText(MetaPath))!["restored"];

    [Fact]
    public void A_crash_after_the_record_but_before_the_move_leaves_a_line_every_reader_skips()
    {
        OldTurnOff();
        var node = JsonNode.Parse(File.ReadAllText(MetaPath))!.AsObject();       // the line written, the move never made
        node["restored"] = new JsonArray(new JsonObject
        {
            ["entry"] = Reg, ["batch"] = Path.GetFileName(Batch()), ["bytes"] = Vanilla.Length, ["sha256"] = "00",
        });
        File.WriteAllText(MetaPath, node.ToJsonString());

        Assert.NotNull(MissingGameFile.Offer(Game())?.ActionLabel);                // offered again on the next reload
        MissingGameFile.PutOriginalBack(Game());                                   // and the retry replaces the line
        Assert.Equal(Vanilla, File.ReadAllBytes(RegPath));
        Assert.Single(RestoredNode()!.AsArray());

        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: true);
        Assert.Equal(Modded, File.ReadAllBytes(RegPath));
    }

    [Fact]
    public void A_move_that_fails_rolls_the_record_back_and_leaves_the_slot_empty()
    {
        OldTurnOff();
        var original = Path.Combine(Batch(), Reg);
        using (new FileStream(original, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<IOException>(() => MissingGameFile.PutOriginalBack(Game()));

        Assert.Null(RestoredNode());
        Assert.False(File.Exists(RegPath));
        Assert.Equal(Vanilla, File.ReadAllBytes(original));
    }

    [Fact]
    public void A_slot_filled_between_the_offer_and_the_click_is_left_alone()
    {
        OldTurnOff();
        var offer = MissingGameFile.Offer(Game())!;
        File.WriteAllBytes(RegPath, new byte[] { 7 });                              // Steam's verify, mid-click

        Assert.ThrowsAny<InvalidOperationException>(() => DirectInject.PutBackMissingOriginal(
            Play, DirectInjectListing.Holding(Game()), offer.ModName, offer.Entry));
        Assert.Equal(new byte[] { 7 }, File.ReadAllBytes(RegPath));
        Assert.Equal(Vanilla, File.ReadAllBytes(Path.Combine(Batch(), Reg)));
        Assert.Null(RestoredNode());
    }

    [Fact]
    public void A_record_that_names_another_mod_is_refused_and_nothing_is_written()
    {
        OldTurnOff();
        var node = JsonNode.Parse(File.ReadAllText(MetaPath))!.AsObject();
        node["name"] = "Some other mod";
        File.WriteAllText(MetaPath, node.ToJsonString());

        Assert.ThrowsAny<InvalidOperationException>(() => DirectInject.PutBackMissingOriginal(
            Play, DirectInjectListing.Holding(Game()), RowName, Reg));
        Assert.False(File.Exists(RegPath));
        Assert.Null(RestoredNode());
    }

    [Fact]
    public void A_stale_record_gets_the_file_back_but_no_line()
    {
        OldTurnOff();
        File.Move(Path.Combine(HeldDir, Reg), Path.Combine(_root, "held-copy-gone"));   // the held copy removed by hand

        DirectInject.PutBackMissingOriginal(Play, DirectInjectListing.Holding(Game()), RowName, Reg);

        Assert.Equal(Vanilla, File.ReadAllBytes(RegPath));
        Assert.Null(RestoredNode());
    }

    [Fact]
    public void The_strip_shows_it_as_a_missing_chip_that_cannot_be_put_away()
    {
        var offer = new MissingGameFileOffer(Reg, RowName, "Detail sentence.", "Put the game's original back");
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions { MissingGameFile = offer }));

        Assert.Equal("missing-game-file", chip.Id);
        Assert.Equal("MISSING", chip.Label);
        Assert.Equal(GameStateSeverity.Danger, chip.Severity);
        Assert.Equal(GameStateTone.Caution, chip.Tone);
        Assert.False(chip.Dismissible);
        Assert.Equal("Put the game's original back", chip.ActionLabel);
        // Vanilla mode needs the file too.
        Assert.Single(GameStateStrip.For(new GameStateConditions { MissingGameFile = offer, SteppedAside = true }));
    }

    // ---------- the old turn-off, then Steam's verify put the original back ----------

    private string[] Batches() => Directory.GetDirectories(DirectInject.ReplacedRoot(Play)).OrderBy(d => d, StringComparer.Ordinal).ToArray();

    [Fact]
    public void A_verified_original_identical_to_a_kept_one_is_filed_away_and_the_mod_comes_back()
    {
        OldTurnOff();
        File.WriteAllBytes(RegPath, Vanilla);                                        // Steam's verify put one back

        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: true);

        Assert.Equal(Modded, File.ReadAllBytes(RegPath));                            // the mod is back
        Assert.False(File.Exists(Path.Combine(HeldDir, Reg)));
        // Nothing deleted: the verified copy sits in a batch of its own, beside the original 626 already kept.
        var batches = Batches();
        Assert.Equal(2, batches.Length);
        Assert.All(batches, b => Assert.Equal(Vanilla, File.ReadAllBytes(Path.Combine(b, Reg))));
        Assert.True(ModToggle.IsApplied(Game(), RowName, enabled: true));

        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false);           // and round again, the current way
        Assert.Equal(Vanilla, File.ReadAllBytes(RegPath));
        Assert.Equal(Modded, File.ReadAllBytes(Path.Combine(HeldDir, Reg)));
        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: true);
        Assert.Equal(Modded, File.ReadAllBytes(RegPath));
    }

    [Fact]
    public void A_live_game_file_that_matches_no_kept_original_still_refuses_and_moves_nothing()
    {
        OldTurnOff();
        byte[] patched = { 4, 4, 4 };
        File.WriteAllBytes(RegPath, patched);                                        // the game's file, but not one 626 kept

        Assert.Throws<HeldCopyCollisionException>(() => ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: true));

        Assert.Equal(patched, File.ReadAllBytes(RegPath));
        Assert.Equal(Modded, File.ReadAllBytes(Path.Combine(HeldDir, Reg)));
        Assert.Equal(Vanilla, File.ReadAllBytes(Path.Combine(Assert.Single(Batches()), Reg)));
    }

    [WindowsFact]
    public void A_turn_on_that_fails_after_the_verified_copy_was_filed_puts_it_back()
    {
        OldTurnOff();
        File.WriteAllBytes(RegPath, Vanilla);

        using (new FileStream(Path.Combine(HeldDir, Reg), FileMode.Open, FileAccess.Read, FileShare.None))   // the held copy can't move
            Assert.ThrowsAny<Exception>(() => ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: true));

        Assert.Equal(Vanilla, File.ReadAllBytes(RegPath));                           // the game can still start
        Assert.Equal(Modded, File.ReadAllBytes(Path.Combine(HeldDir, Reg)));
        Assert.Equal(Vanilla, File.ReadAllBytes(Path.Combine(Assert.Single(Batches()), Reg)));   // the batch it made is gone
    }
}
