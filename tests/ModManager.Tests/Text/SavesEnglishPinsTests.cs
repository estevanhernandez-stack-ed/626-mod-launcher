using System.IO.Compression;
using System.Text;
using ModManager.Core;
using ModManager.Core.Text;
using ModManager.Core.Characters;
using ModManager.Core.SaveEditor.FromSoft;
using ModManager.Tests.SaveEditor.FromSoft;

namespace ModManager.Tests.Text;

/// <summary>
/// Every sentence the saves surface shows a person, pinned in today's English before L2 PR 5 moves them into
/// CoreStrings.resx. Whole-string Equal on each; none may change to pass. A pin that goes red after a conversion is a
/// conversion bug, never a reason to edit it.
///
/// <para>Groups, by method-name prefix: WritePolicy_, Role_, EmptyState_, SaveManager_, Palworld_, Summary_,
/// Cyberpunk_, Bnd4_, EldenRing_. Where a sentence carries a path, the path is built from the fixture; every word
/// around it is a literal. Em dashes and middle dots are written as escapes so no editor can fold them.</para>
///
/// <para>Not reachable from a public entry point without a src change, and so not pinned here (the conversion task
/// pins each at table level): SaveManager.DuplicateWorld's "A world folder called {id} already exists." (the id is a
/// fresh GUID); EldenRingSave.VerifyPostWrite's "file is too small", the nine "{stat} mismatch" lines and the
/// "unexpected byte drift" line (the file it re-reads is the one it just wrote whole, with its checksums recomputed);
/// the three "Restore verify failed copying" IOExceptions in RestorePointEngine (a copy whose size differs from its
/// source); "1 bytes" in the Palworld budget sentence (a one-byte name never meets a world with room for fewer).</para>
/// </summary>
public class SavesEnglishPinsTests
{
    private const string Dash = "—";
    private const string Dot = "  ·  ";

    // ---------------------------------------------------------------------------------------------
    // SaveWritePolicy
    // ---------------------------------------------------------------------------------------------

    private static GameEntry EaGame()
        => new() { Id = "college-football-27", GameName = "college-football-27", Engine = "frostbite", EaContentId = "16425899" };

    [Fact]
    public void WritePolicy_the_ea_notice_is_this_sentence()
        => Assert.Equal("Backups only. This game's saves sync to EA's cloud, so the launcher doesn't write into them yet.",
            SaveWritePolicy.EaNotice);

    [Fact]
    public void WritePolicy_the_ea_refusal_is_the_notice_and_nothing_was_changed()
        => Assert.Equal("Backups only. This game's saves sync to EA's cloud, so the launcher doesn't write into them yet. Nothing was changed.",
            SaveWritePolicy.EaRefusal);

    [Fact]
    public void WritePolicy_an_ea_game_is_told_the_notice_up_front_and_the_refusal_on_a_write()
    {
        Assert.Equal("Backups only. This game's saves sync to EA's cloud, so the launcher doesn't write into them yet.",
            SaveWritePolicy.Notice(EaGame()));
        Assert.Equal("Backups only. This game's saves sync to EA's cloud, so the launcher doesn't write into them yet. Nothing was changed.",
            SaveWritePolicy.Refusal(EaGame()));
    }

    // ---------------------------------------------------------------------------------------------
    // SaveWorld.RoleLabel / RoleCaveat
    // ---------------------------------------------------------------------------------------------

    private static SaveManager.SaveWorld World(SaveManager.WorldRole role, int players)
        => new("w", DateTime.UtcNow, 0, 1, role, players);

    [Fact]
    public void Role_a_joined_world_is_someone_elses()
        => Assert.Equal("Someone else's world - your character only", World(SaveManager.WorldRole.Joined, 0).RoleLabel);

    [Fact]
    public void Role_a_joined_world_reads_the_same_whatever_the_player_count()
        => Assert.Equal("Someone else's world - your character only", World(SaveManager.WorldRole.Joined, 3).RoleLabel);

    [Fact]
    public void Role_a_hosted_world_with_one_player_says_one_character_has_played()
        => Assert.Equal("You started this - 1 character has played here", World(SaveManager.WorldRole.Hosted, 1).RoleLabel);

    [Fact]
    public void Role_a_hosted_world_nobody_has_played_in_reads_as_one_character_too()
        => Assert.Equal("You started this - 1 character has played here", World(SaveManager.WorldRole.Hosted, 0).RoleLabel);

    [Fact]
    public void Role_a_hosted_world_with_two_players_says_characters_have_played()
        => Assert.Equal("You started this - 2 characters have played here", World(SaveManager.WorldRole.Hosted, 2).RoleLabel);

    [Fact]
    public void Role_a_hosted_world_with_three_players_carries_the_count()
        => Assert.Equal("You started this - 3 characters have played here", World(SaveManager.WorldRole.Hosted, 3).RoleLabel);

    [Fact]
    public void Role_a_joined_world_carries_the_caveat()
        => Assert.Equal("Palworld does not list this one - you reach it by joining the host.", World(SaveManager.WorldRole.Joined, 0).RoleCaveat);

    [Fact]
    public void Role_a_hosted_world_has_no_caveat()
        => Assert.Equal("", World(SaveManager.WorldRole.Hosted, 1).RoleCaveat);

    // ---------------------------------------------------------------------------------------------
    // SaveListingEmptyState
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void EmptyState_no_folder_set()
        => Assert.Equal("No save folder set for this game yet. Set one above and snapshots can start covering it.",
            SaveListingEmptyState.MessageFor(folderSet: false, declaresTypes: true));

    [Fact]
    public void EmptyState_no_folder_set_reads_the_same_when_no_types_are_declared()
        => Assert.Equal("No save folder set for this game yet. Set one above and snapshots can start covering it.",
            SaveListingEmptyState.MessageFor(folderSet: false, declaresTypes: false));

    [Fact]
    public void EmptyState_format_not_itemized()
        => Assert.Equal("This game's save format isn't itemized yet, so there's nothing to list here. Snapshots still back up the whole folder, subfolders and all.",
            SaveListingEmptyState.MessageFor(folderSet: true, declaresTypes: false));

    [Fact]
    public void EmptyState_types_declared_and_none_found()
        => Assert.Equal("No save files of this game's known types in this folder. Check the folder above " + Dash + " snapshots still cover everything in it.",
            SaveListingEmptyState.MessageFor(folderSet: true, declaresTypes: true));

    // ---------------------------------------------------------------------------------------------
    // SaveManager refusals (107 is unreachable: see the class summary)
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void SaveManager_a_snapshot_of_another_world_is_refused()
    {
        var save = TestSupport.TempDir("pin-world-");
        foreach (var w in new[] { "w1", "w2" })
        {
            Directory.CreateDirectory(Path.Combine(save, w));
            File.WriteAllText(Path.Combine(save, w, "Level.sav"), "level-of-" + w);
        }
        var snaps = TestSupport.TempDir("pin-world-snaps-");
        var fromW2 = SaveManager.BackupWorld(save, "w2", snaps, "w2s");

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveManager.RestoreWorld(fromW2.Path, save, "w1", snaps));

        Assert.Equal("That snapshot belongs to a different world (w2). Restoring it here would replace w1 with somebody else's world.", ex.Message);
    }

    [Fact]
    public void SaveManager_cloning_onto_an_existing_save_is_refused()
    {
        var dir = TestSupport.TempDir("pin-clone-");
        File.WriteAllText(Path.Combine(dir, "ER0000.sl2"), "VANILLA");
        File.WriteAllText(Path.Combine(dir, "ER0000.co2"), "COOP");

        var ex = Assert.ThrowsAny<IOException>(() => SaveManager.CloneToType(dir, "ER0000.sl2", ".co2"));

        Assert.Equal("A .co2 save already exists (ER0000.co2). Snapshot it first if you want to replace it.", ex.Message);
    }

    [Fact]
    public void SaveManager_a_snapshot_of_another_folder_is_refused()
    {
        var root = TestSupport.TempDir("pin-source-");
        var saveDir = Path.GetFullPath(Path.Combine(root, "Save"));
        var snaps = Path.Combine(root, "snapshots");
        var profiles = Path.GetFullPath(Path.Combine(root, "SaveProfiles"));
        Directory.CreateDirectory(saveDir);
        Directory.CreateDirectory(Path.Combine(profiles, "123", "RocksDB"));
        var ofProfiles = SaveManager.Backup(profiles, snaps, "old folder");

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveManager.Restore(ofProfiles.Path, saveDir, snaps));

        Assert.Equal($"That snapshot was taken from {profiles}, not {saveDir}. Restoring it here would empty this folder and "
            + "fill it with another folder's contents. Nothing was changed.", ex.Message);
    }

    [Theory]
    [InlineData("123/RocksDB_v2/0.10.0/a.db", "123/RocksDB_v2")]
    [InlineData("RocksDB_v2/0.10.0/a.db", "RocksDB_v2")]
    public void SaveManager_a_snapshot_of_a_folder_above_is_refused(string entry, string held)
    {
        var root = TestSupport.TempDir("pin-ancestor-");
        var saveDir = Path.Combine(root, "SaveProfiles", "123", "RocksDB_v2");
        Directory.CreateDirectory(saveDir);
        var snaps = Path.Combine(root, "snapshots");
        Directory.CreateDirectory(snaps);
        var legacy = Path.Combine(snaps, "20260101-000000__old.zip");
        using (var zip = ZipFile.Open(legacy, ZipArchiveMode.Create))
            zip.CreateEntry(entry);

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveManager.Restore(legacy, saveDir, snaps));

        Assert.Equal($"That snapshot looks like it was taken from a folder above {saveDir}: it holds {held} inside it. "
            + "Restoring it here would empty this folder and unpack it one level too deep. Nothing was changed.", ex.Message);
    }

    // ---------------------------------------------------------------------------------------------
    // PalworldWorldName.Write
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void Palworld_a_world_with_no_meta_file()
    {
        var dir = TestSupport.TempDir("pin-pal-nometa-");
        File.WriteAllText(Path.Combine(dir, "LocalData.sav"), "local");

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(dir, "Nope"));

        Assert.Equal("This world has no LevelMeta.sav, so Palworld has no name to show for it. That is normal for a world somebody else hosts.", ex.Message);
    }

    [Fact]
    public void Palworld_a_meta_file_with_no_name_in_it()
    {
        var dir = TestSupport.TempDir("pin-pal-noname-");
        File.WriteAllBytes(Path.Combine(dir, PalworldWorldName.MetaFileName), new byte[] { 1, 2, 3, 4, 5 });

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(dir, "Anything"));

        Assert.Equal("Could not find the world name in this save. Palworld may have changed its format " + Dash + " nothing was written.", ex.Message);
    }

    [Fact]
    public void Palworld_a_blank_name()
    {
        var dir = PalworldMetaFixture.World("pin-pal-blank-", "Named", 5);

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(dir, "   "));

        Assert.Equal("A world name cannot be blank.", ex.Message);
    }

    [Fact]
    public void Palworld_a_name_with_control_characters()
    {
        var dir = PalworldMetaFixture.World("pin-pal-control-", "Named", 5);

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(dir, "a\tb"));

        Assert.Equal("A world name cannot contain control characters.", ex.Message);
    }

    [Fact]
    public void Palworld_a_name_over_the_byte_budget()
    {
        var dir = PalworldMetaFixture.World("pin-pal-over-", "Short", 5);

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(dir, "Much too long"));

        Assert.Equal("That name is 13 bytes and this world has room for 5. Palworld stores the name in a fixed space inside the save, so a new one has to fit it.", ex.Message);
    }

    [Fact]
    public void Palworld_a_one_byte_name_over_a_zero_byte_budget_reads_1_bytes()
    {
        var dir = PalworldMetaFixture.World("pin-pal-one-", "", 0);

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(dir, "A"));

        Assert.Equal("That name is 1 bytes and this world has room for 0. Palworld stores the name in a fixed space inside the save, so a new one has to fit it.", ex.Message);
    }

    // ---------------------------------------------------------------------------------------------
    // SaveFolderSummary
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void Summary_one_world() => Assert.Equal("1 world, 1 KB", SaveFolderSummary.Describe(1, 0, 1024));

    [Fact]
    public void Summary_two_worlds() => Assert.Equal("2 worlds, 1 KB", SaveFolderSummary.Describe(2, 0, 1024));

    [Fact]
    public void Summary_one_save_file() => Assert.Equal("1 save file, 1 KB", SaveFolderSummary.Describe(0, 1, 1024));

    [Fact]
    public void Summary_two_save_files() => Assert.Equal("2 save files, 1 KB", SaveFolderSummary.Describe(0, 2, 1024));

    [Fact]
    public void Summary_an_empty_folder() => Assert.Equal("an empty save folder", SaveFolderSummary.Describe(0, 0, 0));

    // ---------------------------------------------------------------------------------------------
    // CyberpunkCharacters
    // ---------------------------------------------------------------------------------------------

    private static string CpSave(string root, string folder, string stamp, int? level, int? cred, bool payload, string playthrough = "p1")
    {
        var dir = Path.Combine(root, folder);
        Directory.CreateDirectory(dir);
        var fields = new List<string> { $"\"name\": \"{folder}\"", "\"lifePath\": \"Nomad\"", $"\"timestampString\": \"{stamp}\"", $"\"playthroughID\": \"{playthrough}\"" };
        if (level is not null) fields.Add($"\"level\": {level}.0");
        if (cred is not null) fields.Add($"\"streetCred\": {cred}.0");
        File.WriteAllText(Path.Combine(dir, "metadata.9.json"), "{ \"Data\": { \"metadata\": { " + string.Join(", ", fields) + " } } }");
        if (payload) File.WriteAllText(Path.Combine(dir, "sav.dat"), "x");
        return dir;
    }

    [Fact]
    public void Cyberpunk_level_and_street_cred()
    {
        var root = TestSupport.TempDir("pin-cp-both-");
        CpSave(root, "ManualSave-1", "10:00:00, 1.01.2025", 47, 39, payload: true);

        Assert.Equal("Level 47" + Dot + "Street Cred 39", Assert.Single(CyberpunkCharacters.Read(root)).Progress);
    }

    [Fact]
    public void Cyberpunk_level_without_street_cred()
    {
        var root = TestSupport.TempDir("pin-cp-level-");
        CpSave(root, "ManualSave-1", "10:00:00, 1.01.2025", 47, null, payload: true);

        Assert.Equal("Level 47", Assert.Single(CyberpunkCharacters.Read(root)).Progress);
    }

    [Fact]
    public void Cyberpunk_a_save_with_no_payload_is_marked_incomplete()
    {
        var root = TestSupport.TempDir("pin-cp-incomplete-");
        CpSave(root, "ManualSave-1", "10:00:00, 1.01.2025", 47, 39, payload: false);

        Assert.Equal("Level 47" + Dot + "Street Cred 39" + Dot + "incomplete", Assert.Single(CyberpunkCharacters.Read(root)).Progress);
    }

    [Fact]
    public void Cyberpunk_a_save_with_no_payload_and_no_level_says_so_plainly()
    {
        var root = TestSupport.TempDir("pin-cp-levelless-");
        CpSave(root, "ManualSave-1", "10:00:00, 1.01.2025", null, null, payload: false);

        Assert.Equal("Incomplete save", Assert.Single(CyberpunkCharacters.Read(root)).Progress);
    }

    [Fact]
    public void Cyberpunk_the_group_line_for_one_save()
    {
        var root = TestSupport.TempDir("pin-cp-one-");
        CpSave(root, "A", "10:00:00, 1.01.2025", 47, 39, payload: true);

        Assert.Equal("Level 47" + Dot + "Street Cred 39" + Dot + "1 save", Assert.Single(CyberpunkCharacters.ReadCharacters(root)).Progress);
    }

    [Fact]
    public void Cyberpunk_the_group_line_for_two_saves()
    {
        var root = TestSupport.TempDir("pin-cp-two-");
        CpSave(root, "A", "10:00:00, 1.01.2025", 47, 39, payload: true);
        CpSave(root, "B", "10:05:00, 1.01.2025", 48, 40, payload: true);

        Assert.Equal("Level 48" + Dot + "Street Cred 40" + Dot + "2 saves", Assert.Single(CyberpunkCharacters.ReadCharacters(root)).Progress);
    }

    [Fact]
    public void Cyberpunk_the_group_line_counts_a_broken_save_beside_a_loadable_one()
    {
        var root = TestSupport.TempDir("pin-cp-broken-");
        CpSave(root, "Working", "10:00:00, 1.01.2022", 39, 50, payload: true);
        CpSave(root, "Orphan", "22:54:00, 27.10.2022", 99, 50, payload: false);

        Assert.Equal("Level 39" + Dot + "Street Cred 50" + Dot + "2 saves (1 incomplete)", Assert.Single(CyberpunkCharacters.ReadCharacters(root)).Progress);
    }

    [Fact]
    public void Cyberpunk_the_group_line_when_the_only_save_is_broken()
    {
        var root = TestSupport.TempDir("pin-cp-allbad-");
        CpSave(root, "A", "10:00:00, 1.01.2022", 12, 50, payload: false);

        Assert.Equal("Level 12" + Dot + "Street Cred 50" + Dot + "1 save (1 incomplete)", Assert.Single(CyberpunkCharacters.ReadCharacters(root)).Progress);
    }

    [Fact]
    public void Cyberpunk_the_group_line_counts_a_level_less_orphan_as_incomplete()
    {
        var root = TestSupport.TempDir("pin-cp-levelless-group-");
        CpSave(root, "A", "10:00:00, 1.01.2022", null, null, payload: false);

        Assert.Equal("1 save (1 incomplete)", Assert.Single(CyberpunkCharacters.ReadCharacters(root)).Progress);
    }

    // ---------------------------------------------------------------------------------------------
    // Bnd4Reader
    // ---------------------------------------------------------------------------------------------

    private static byte[] Bnd4(int length, int fileCount = 0, long headerOffset = 0x40, string magic = "BND4")
    {
        var b = new byte[length];
        Encoding.ASCII.GetBytes(magic).CopyTo(b, 0);
        BitConverter.TryWriteBytes(b.AsSpan(0x0C, 4), fileCount);
        BitConverter.TryWriteBytes(b.AsSpan(0x10, 8), headerOffset);
        return b;
    }

    // One 40-byte entry at 0x40 in a 256-byte buffer: size at +0x10, data offset at +0x18, name offset at +0x24.
    private static byte[] Bnd4OneEntry(long dataOffset, long dataSize, int nameOffset)
    {
        var b = Bnd4(256, fileCount: 1);
        BitConverter.TryWriteBytes(b.AsSpan(0x40 + 0x10, 8), dataSize);
        BitConverter.TryWriteBytes(b.AsSpan(0x40 + 0x18, 8), dataOffset);
        BitConverter.TryWriteBytes(b.AsSpan(0x40 + 0x24, 4), nameOffset);
        return b;
    }

    private static string Bnd4Message(byte[] bytes) => Assert.ThrowsAny<CoreInvalidDataException>(() => Bnd4Reader.Parse(bytes)).Message;

    [Fact]
    public void Bnd4_buffer_too_small_for_a_header()
        => Assert.Equal("BND4 buffer is too small to contain a header (got 8 bytes, need at least 24).", Bnd4Message(new byte[8]));

    [Fact]
    public void Bnd4_wrong_magic()
        => Assert.Equal("Not a BND4 container " + Dash + " expected magic 'BND4', got 'XXXX'.", Bnd4Message(Bnd4(0x40, magic: "XXXX")));

    [Fact]
    public void Bnd4_negative_file_count()
        => Assert.Equal("BND4 file_count is negative: -5.", Bnd4Message(Bnd4(0x40, fileCount: -5)));

    [Fact]
    public void Bnd4_file_header_offset_outside_the_buffer()
        => Assert.Equal("BND4 file_header_offset 0x1000 is outside the buffer (length 64).", Bnd4Message(Bnd4(0x40, headerOffset: 0x1000)));

    [Fact]
    public void Bnd4_entry_table_does_not_fit()
        => Assert.Equal("BND4 file_count 10 at stride 0x28 requires entry table through 0x1D0, but buffer is only 64 bytes.",
            Bnd4Message(Bnd4(0x40, fileCount: 10)));

    [Fact]
    public void Bnd4_entry_data_range_outside_the_buffer()
        => Assert.Equal("BND4 entry 0 data range (offset 0x1000, size 0x10) is outside the buffer (length 256, stride 0x28).",
            Bnd4Message(Bnd4OneEntry(dataOffset: 0x1000, dataSize: 0x10, nameOffset: 0)));

    [Fact]
    public void Bnd4_entry_name_offset_outside_the_buffer()
        => Assert.Equal("BND4 entry 0 name_offset 0x7FFFFFFF is outside the buffer (length 256).",
            Bnd4Message(Bnd4OneEntry(dataOffset: 0, dataSize: 0, nameOffset: int.MaxValue)));

    [Fact]
    public void Bnd4_entry_name_not_terminated()
        => Assert.Equal("BND4 entry 0 name at 0xFF is not null-terminated within the buffer (length 256).",
            Bnd4Message(Bnd4OneEntry(dataOffset: 0, dataSize: 0, nameOffset: 255)));

    [Fact]
    public void Bnd4_entry_not_found_lists_what_was_found()
    {
        var entries = new List<Bnd4Entry> { new("A", 0x100, 0x10), new("BB", 0x200, 0x10) };

        var ex = Assert.ThrowsAny<CoreInvalidDataException>(() => Bnd4Reader.GetByName(entries, "USER_DATA011"));

        Assert.Equal("BND4 entry 'USER_DATA011' not found. Found entries: A, BB", ex.Message);
    }

    // ---------------------------------------------------------------------------------------------
    // EldenRingSave (the post-write verify lines are unreachable: see the class summary)
    // ---------------------------------------------------------------------------------------------

    private static string ErFile(string prefix, byte[] bytes)
    {
        var path = Path.Combine(TestSupport.TempDir(prefix), "ER0000.sl2");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static CharacterEdit AnEdit(byte stat = 10) => new("X", 1u, stat, stat, stat, stat, stat, stat, stat, stat);

    [Fact]
    public void EldenRing_no_save_header_entry()
    {
        var entries = new List<Bnd4Entry> { new("USER_DATA000", 0x100, 0x10), new("OTHER", 0x200, 0x10) };

        var ex = Assert.ThrowsAny<CoreInvalidDataException>(() => EldenRingSave.ResolveSaveHeaderStart(entries));

        Assert.Equal("BND4 entry for the save-header section not found. Tried 'USER_DATA010' (current ER) and 'USER_DATA011' (pre-DLC / fixture). "
            + "Found entries: USER_DATA000, OTHER", ex.Message);
    }

    [Fact]
    public void EldenRing_reading_a_file_too_small()
    {
        var path = ErFile("pin-er-small-read-", new byte[100]);

        var ex = Assert.ThrowsAny<CoreInvalidDataException>(() => EldenRingSave.ReadCharacters(path));

        Assert.Equal("Save file is too small (100 bytes) to be a valid Elden Ring .sl2 " + Dash + " expected at least 26608560.", ex.Message);
    }

    [Fact]
    public void EldenRing_writing_to_a_file_too_small()
    {
        var path = ErFile("pin-er-small-write-", new byte[100]);

        var ex = Assert.ThrowsAny<CoreInvalidDataException>(() => EldenRingSave.WriteEdit(path, 0, AnEdit()));

        Assert.Equal("Save file is too small (100 bytes) to be a valid Elden Ring .sl2 " + Dash + " expected at least 26608560.", ex.Message);
    }

    [Fact]
    public void EldenRing_reading_a_file_that_is_gone()
    {
        var path = Path.Combine(TestSupport.TempDir("pin-er-gone-read-"), "ER0000.sl2");

        var ex = Assert.Throws<FileNotFoundException>(() => EldenRingSave.ReadCharacters(path));

        Assert.Equal("Save file not found.", ex.Message);
    }

    [Fact]
    public void EldenRing_writing_to_a_file_that_is_gone()
    {
        var path = Path.Combine(TestSupport.TempDir("pin-er-gone-write-"), "ER0000.sl2");

        var ex = Assert.Throws<FileNotFoundException>(() => EldenRingSave.WriteEdit(path, 0, AnEdit()));

        Assert.Equal("Save file not found.", ex.Message);
    }

    [Fact]
    public void EldenRing_editing_an_inactive_slot()
    {
        var path = ErFile("pin-er-inactive-", EldenRingFixture.BuildEmptySave());

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => EldenRingSave.WriteEdit(path, 0, AnEdit()));

        Assert.Equal("Slot 0 is inactive " + Dash + " cannot edit an empty slot. Create a character in-game first.", ex.Message);
    }

    [Fact]
    public void EldenRing_the_ga_items_walk_leaves_the_slot_body()
    {
        // 5120 empty 8-byte entries from 0x20 end at 0xA020; the anchor lands 0x1AF past that, beyond a body that short.
        var ex = Assert.ThrowsAny<CoreInvalidDataException>(() => EldenRingSave.DiscoverMagicOffset(new byte[0xA020]));

        Assert.Equal("Discovered magic offset 0xA1CF is outside the slot body (slot size 0xA020). "
            + "The GA-items walk likely hit an unknown handle type. Bisect against a real save.", ex.Message);
    }

    [Fact]
    public void EldenRing_an_edit_that_leaves_every_stat_at_zero_does_not_re_read()
    {
        var path = ErFile("pin-er-zero-", EldenRingFixture.BuildSaveWithOneCharacter(1000u, 10, 10, 10, 10, 10, 10, 10, 10));

        var ex = Assert.ThrowsAny<CoreInvalidDataException>(() => EldenRingSave.WriteEdit(path, 0, AnEdit(stat: 0)));

        Assert.Equal("Post-write verify: slot 0 failed to re-read (MD5 mismatch or all-zero stats). The edit did not land cleanly.", ex.Message);
    }

    // The nine verify-mismatch sentences differ only in the stat abbreviation, which the table takes as a hole, so the
    // ledger cannot reproduce them from source; each is pinned here in today's English instead.
    [Theory]
    [InlineData("Runes")]
    [InlineData("Vig")]
    [InlineData("Mnd")]
    [InlineData("End")]
    [InlineData("Str")]
    [InlineData("Dex")]
    [InlineData("Int")]
    [InlineData("Fai")]
    [InlineData("Arc")]
    public void EldenRing_post_write_verify_names_the_stat_that_did_not_land(string field)
        => Assert.Equal($"Post-write verify: {field} mismatch " + Dash + " wrote 5, read back 6.",
            CoreText.FormatInvariant("EldenRing_VerifyMismatch", field, 5, 6));
}
