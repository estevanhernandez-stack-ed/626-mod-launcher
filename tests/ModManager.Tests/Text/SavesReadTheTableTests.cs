using System.IO.Compression;
using System.Text;
using ModManager.Core;
using ModManager.Core.Characters;
using ModManager.Core.SaveEditor.FromSoft;
using ModManager.Core.Text;
using ModManager.Tests.SaveEditor.FromSoft;

namespace ModManager.Tests.Text;

/// <summary>Every converted sentence of the save manager and the EA write policy comes back wrapped under the pseudo
/// table: proof each reads CoreStrings and not a literal. The English of each is pinned in SavesEnglishPinsTests.</summary>
public class SavesReadTheTableTests
{
    private static IDisposable Pseudo() => new Both(CoreText.UseTable(new PseudoTable()), new UiCultureScope("de-DE"));

    private sealed class Both(IDisposable a, IDisposable b) : IDisposable
    {
        public void Dispose() { b.Dispose(); a.Dispose(); }
    }

    private static SaveManager.SaveWorld World(SaveManager.WorldRole role, int players)
        => new("w", DateTime.UtcNow, 0, 1, role, players);

    private static GameEntry EaGame()
        => new() { Id = "college-football-27", GameName = "college-football-27", Engine = "frostbite", EaContentId = "16425899" };

    [Fact]
    public void The_ea_notice_and_refusal_read_the_table()
    {
        using var _ = Pseudo();
        const string notice = "[Backups only. This game's saves sync to EA's cloud, so the launcher doesn't write into them yet.]";
        Assert.Equal(notice, SaveWritePolicy.EaNotice);
        Assert.Equal("[" + notice + " [Nothing was changed.]]", SaveWritePolicy.EaRefusal);
        Assert.Equal(notice, SaveWritePolicy.Notice(EaGame()));
        Assert.Equal("[" + notice + " [Nothing was changed.]]", SaveWritePolicy.Refusal(EaGame()));
    }

    [Fact]
    public void The_role_label_and_caveat_read_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[Someone else's world - your character only]", World(SaveManager.WorldRole.Joined, 3).RoleLabel);
        Assert.Equal("[You started this - 1 character has played here]", World(SaveManager.WorldRole.Hosted, 1).RoleLabel);
        Assert.Equal("[You started this - 1 character has played here]", World(SaveManager.WorldRole.Hosted, 0).RoleLabel);
        Assert.Equal("[You started this - 3 characters have played here]", World(SaveManager.WorldRole.Hosted, 3).RoleLabel);
        Assert.Equal("[Palworld does not list this one - you reach it by joining the host.]", World(SaveManager.WorldRole.Joined, 0).RoleCaveat);
    }

    [Fact]
    public void A_snapshot_of_another_world_reads_the_table()
    {
        using var _ = Pseudo();
        var save = TestSupport.TempDir("rt-world-");
        foreach (var w in new[] { "w1", "w2" })
        {
            Directory.CreateDirectory(Path.Combine(save, w));
            File.WriteAllText(Path.Combine(save, w, "Level.sav"), "level-of-" + w);
        }
        var snaps = TestSupport.TempDir("rt-world-snaps-");
        var fromW2 = SaveManager.BackupWorld(save, "w2", snaps, "w2s");

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveManager.RestoreWorld(fromW2.Path, save, "w1", snaps));

        Assert.Equal("[That snapshot belongs to a different world (w2). Restoring it here would replace w1 with somebody else's world.]", ex.Message);
    }

    [Fact]
    public void Cloning_onto_an_existing_save_reads_the_table()
    {
        using var _ = Pseudo();
        var dir = TestSupport.TempDir("rt-clone-");
        File.WriteAllText(Path.Combine(dir, "ER0000.sl2"), "VANILLA");
        File.WriteAllText(Path.Combine(dir, "ER0000.co2"), "COOP");

        var ex = Assert.ThrowsAny<IOException>(() => SaveManager.CloneToType(dir, "ER0000.sl2", ".co2"));

        Assert.Equal("[A .co2 save already exists (ER0000.co2). Snapshot it first if you want to replace it.]", ex.Message);
    }

    [Fact]
    public void A_snapshot_of_another_folder_reads_the_table()
    {
        using var _ = Pseudo();
        var root = TestSupport.TempDir("rt-source-");
        var saveDir = Path.GetFullPath(Path.Combine(root, "Save"));
        var snaps = Path.Combine(root, "snapshots");
        var profiles = Path.GetFullPath(Path.Combine(root, "SaveProfiles"));
        Directory.CreateDirectory(saveDir);
        Directory.CreateDirectory(Path.Combine(profiles, "123", "RocksDB"));
        var ofProfiles = SaveManager.Backup(profiles, snaps, "old folder");

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveManager.Restore(ofProfiles.Path, saveDir, snaps));

        Assert.Equal($"[That snapshot was taken from {profiles}, not {saveDir}. Restoring it here would empty this folder and "
            + "fill it with another folder's contents. Nothing was changed.]", ex.Message);
    }

    [Fact]
    public void A_snapshot_of_a_folder_above_reads_the_table()
    {
        using var _ = Pseudo();
        var root = TestSupport.TempDir("rt-ancestor-");
        var saveDir = Path.Combine(root, "SaveProfiles", "123", "RocksDB_v2");
        Directory.CreateDirectory(saveDir);
        var snaps = Path.Combine(root, "snapshots");
        Directory.CreateDirectory(snaps);
        var legacy = Path.Combine(snaps, "20260101-000000__old.zip");
        using (var zip = ZipFile.Open(legacy, ZipArchiveMode.Create))
            zip.CreateEntry("123/RocksDB_v2/0.10.0/a.db");

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveManager.Restore(legacy, saveDir, snaps));

        Assert.Equal($"[That snapshot looks like it was taken from a folder above {saveDir}: it holds 123/RocksDB_v2 inside it. "
            + "Restoring it here would empty this folder and unpack it one level too deep. Nothing was changed.]", ex.Message);
    }

    [Fact]
    public void The_world_folder_collision_reads_the_table()
    {
        // Unreachable through DuplicateWorld (the id is a fresh GUID), so pinned at table level.
        using var _ = Pseudo();
        Assert.Equal("[A world folder called ABC123 already exists.]", CoreText.Format("Saves_WorldFolderExists", "ABC123"));
    }

    private const string Dash = "\u2014";

    [Fact]
    public void Palworld_refusals_read_the_table()
    {
        using var _ = Pseudo();
        var joined = TestSupport.TempDir("rt-pal-joined-");
        var ex1 = Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(joined, "Nope"));
        Assert.Equal("[This world has no LevelMeta.sav, so Palworld has no name to show for it. That is normal for a world somebody else hosts.]", ex1.Message);

        var noName = TestSupport.TempDir("rt-pal-noname-");
        File.WriteAllBytes(Path.Combine(noName, PalworldWorldName.MetaFileName), new byte[] { 1, 2, 3, 4, 5 });
        var ex2 = Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(noName, "Anything"));
        Assert.Equal("[Could not find the world name in this save. Palworld may have changed its format " + Dash + " nothing was written.]", ex2.Message);

        var named = PalworldMetaFixture.World("rt-pal-named-", "Named", 5);
        Assert.Equal("[A world name cannot be blank.]",
            Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(named, "   ")).Message);
        Assert.Equal("[A world name cannot contain control characters.]",
            Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(named, "a\tb")).Message);
    }

    [Fact]
    public void Palworld_the_byte_budget_reads_the_table_in_both_forms()
    {
        using var _ = Pseudo();
        const string tail = " Palworld stores the name in a fixed space inside the save, so a new one has to fit it.]";
        var two = PalworldMetaFixture.World("rt-pal-over-", "Short", 5);
        Assert.Equal("[That name is 13 bytes and this world has room for 5." + tail,
            Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(two, "Much too long")).Message);
        var one = PalworldMetaFixture.World("rt-pal-one-", "", 0);
        Assert.Equal("[That name is 1 byte and this world has room for 0." + tail,
            Assert.ThrowsAny<InvalidOperationException>(() => PalworldWorldName.Write(one, "A")).Message);
    }

    [Fact]
    public void The_save_folder_summary_reads_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[1 world, [1 KB]]", SaveFolderSummary.Describe(1, 0, 1024));
        Assert.Equal("[2 worlds, [1 KB]]", SaveFolderSummary.Describe(2, 0, 1024));
        Assert.Equal("[1 save file, [1 KB]]", SaveFolderSummary.Describe(0, 1, 1024));
        Assert.Equal("[2 save files, [1 KB]]", SaveFolderSummary.Describe(0, 2, 1024));
        Assert.Equal("[an empty save folder]", SaveFolderSummary.Describe(0, 0, 0));
    }

    [Fact]
    public void The_save_listing_empty_states_read_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[No save folder set for this game yet. Set one above and snapshots can start covering it.]",
            SaveListingEmptyState.MessageFor(folderSet: false, declaresTypes: true));
        Assert.Equal("[This game's save format isn't itemized yet, so there's nothing to list here. Snapshots still back up the whole folder, subfolders and all.]",
            SaveListingEmptyState.MessageFor(folderSet: true, declaresTypes: false));
        Assert.Equal("[No save files of this game's known types in this folder. Check the folder above " + Dash + " snapshots still cover everything in it.]",
            SaveListingEmptyState.MessageFor(folderSet: true, declaresTypes: true));
    }

    private static byte[] Bnd4(int length, int fileCount = 0, long headerOffset = 0x40, string magic = "BND4")
    {
        var b = new byte[length];
        Encoding.ASCII.GetBytes(magic).CopyTo(b, 0);
        BitConverter.TryWriteBytes(b.AsSpan(0x0C, 4), fileCount);
        BitConverter.TryWriteBytes(b.AsSpan(0x10, 8), headerOffset);
        return b;
    }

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
    public void The_bnd4_diagnostics_read_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[BND4 buffer is too small to contain a header (got 8 bytes, need at least 24).]", Bnd4Message(new byte[8]));
        Assert.Equal("[Not a BND4 container " + Dash + " expected magic 'BND4', got 'XXXX'.]", Bnd4Message(Bnd4(0x40, magic: "XXXX")));
        Assert.Equal("[BND4 file_count is negative: -5.]", Bnd4Message(Bnd4(0x40, fileCount: -5)));
        Assert.Equal("[BND4 file_header_offset 0x1000 is outside the buffer (length 64).]", Bnd4Message(Bnd4(0x40, headerOffset: 0x1000)));
        Assert.Equal("[BND4 file_count 10 at stride 0x28 requires entry table through 0x1D0, but buffer is only 64 bytes.]",
            Bnd4Message(Bnd4(0x40, fileCount: 10)));
        Assert.Equal("[BND4 entry 0 data range (offset 0x1000, size 0x10) is outside the buffer (length 256, stride 0x28).]",
            Bnd4Message(Bnd4OneEntry(0x1000, 0x10, 0)));
        Assert.Equal("[BND4 entry 0 name_offset 0x7FFFFFFF is outside the buffer (length 256).]",
            Bnd4Message(Bnd4OneEntry(0, 0, int.MaxValue)));
        Assert.Equal("[BND4 entry 0 name at 0xFF is not null-terminated within the buffer (length 256).]",
            Bnd4Message(Bnd4OneEntry(0, 0, 255)));
        var entries = new List<Bnd4Entry> { new("A", 0x100, 0x10), new("BB", 0x200, 0x10) };
        Assert.Equal("[BND4 entry 'USER_DATA011' not found. Found entries: " + PseudoText.Plain("A", "BB") + ".]",
            Assert.ThrowsAny<CoreInvalidDataException>(() => Bnd4Reader.GetByName(entries, "USER_DATA011")).Message);
    }

    private static string ErFile(string prefix, byte[] bytes)
    {
        var path = Path.Combine(TestSupport.TempDir(prefix), "ER0000.sl2");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static CharacterEdit AnEdit(byte stat = 10) => new("X", 1u, stat, stat, stat, stat, stat, stat, stat, stat);

    [Fact]
    public void The_elden_ring_refusals_read_the_table()
    {
        using var _ = Pseudo();
        var small = ErFile("rt-er-small-", new byte[100]);
        const string tooSmall = "[Save file is too small (100 bytes) to be a valid Elden Ring .sl2 " + Dash + " expected at least 26608560.]";
        Assert.Equal(tooSmall, Assert.ThrowsAny<CoreInvalidDataException>(() => EldenRingSave.ReadCharacters(small)).Message);
        Assert.Equal(tooSmall, Assert.ThrowsAny<CoreInvalidDataException>(() => EldenRingSave.WriteEdit(small, 0, AnEdit())).Message);

        var noHeader = new List<Bnd4Entry> { new("USER_DATA000", 0x100, 0x10), new("OTHER", 0x200, 0x10) };
        Assert.Equal("[BND4 entry for the save-header section not found. Tried 'USER_DATA010' (current ER) and 'USER_DATA011' (pre-DLC / fixture). "
            + "Found entries: " + PseudoText.Plain("USER_DATA000", "OTHER") + ".]",
            Assert.ThrowsAny<CoreInvalidDataException>(() => EldenRingSave.ResolveSaveHeaderStart(noHeader)).Message);

        var inactive = ErFile("rt-er-inactive-", EldenRingFixture.BuildEmptySave());
        Assert.Equal("[Slot 0 is inactive " + Dash + " cannot edit an empty slot. Create a character in-game first.]",
            Assert.ThrowsAny<InvalidOperationException>(() => EldenRingSave.WriteEdit(inactive, 0, AnEdit())).Message);

        Assert.Equal("[Discovered magic offset 0xA1CF is outside the slot body (slot size 0xA020). "
            + "The GA-items walk likely hit an unknown handle type. Bisect against a real save.]",
            Assert.ThrowsAny<CoreInvalidDataException>(() => EldenRingSave.DiscoverMagicOffset(new byte[0xA020])).Message);

        var zero = ErFile("rt-er-zero-", EldenRingFixture.BuildSaveWithOneCharacter(1000u, 10, 10, 10, 10, 10, 10, 10, 10));
        Assert.Equal("[Post-write verify: slot 0 failed to re-read (MD5 mismatch or all-zero stats). The edit did not land cleanly.]",
            Assert.ThrowsAny<CoreInvalidDataException>(() => EldenRingSave.WriteEdit(zero, 0, AnEdit(stat: 0))).Message);
    }

    // The post-write verify lines can't be reached from a public entry point, so the table is read directly.
    [Fact]
    public void The_elden_ring_post_write_verify_sentences_read_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[Post-write verify: file is too small (100 bytes) " + Dash + " expected at least 26608560.]",
            CoreText.Plural("EldenRing_VerifyFileTooSmall", 100, 26608560));
        foreach (var field in new[] { "Runes", "Vig", "Mnd", "End", "Str", "Dex", "Int", "Fai", "Arc" })
            Assert.Equal($"[Post-write verify: {field} mismatch " + Dash + " wrote 5, read back 6.]",
                CoreText.Format("EldenRing_VerifyMismatch", field, 5, 6));
        Assert.Equal("[Post-write verify: unexpected byte drift in slot 2 body at offset 0x1F (pre=0x0A, post=0xFF). "
            + "The write touched bytes outside the edit's mask " + Dash + " the file may be corrupt.]",
            CoreText.Format("EldenRing_VerifyByteDrift", 2, 31, (byte)10, (byte)255));
    }

    private static string CpSave(string root, string folder, string stamp, int? level, int? cred, bool payload)
    {
        var dir = Path.Combine(root, folder);
        Directory.CreateDirectory(dir);
        var fields = new List<string> { $"\"name\": \"{folder}\"", "\"lifePath\": \"Nomad\"", $"\"timestampString\": \"{stamp}\"", "\"playthroughID\": \"p1\"" };
        if (level is not null) fields.Add($"\"level\": {level}.0");
        if (cred is not null) fields.Add($"\"streetCred\": {cred}.0");
        File.WriteAllText(Path.Combine(dir, "metadata.9.json"), "{ \"Data\": { \"metadata\": { " + string.Join(", ", fields) + " } } }");
        if (payload) File.WriteAllText(Path.Combine(dir, "sav.dat"), "x");
        return dir;
    }

    [Fact]
    public void Cyberpunk_one_save_reads_the_table()
    {
        using var _ = Pseudo();
        var root = TestSupport.TempDir("rt-cp-");
        CpSave(root, "A", "10:00:00, 1.01.2025", 47, 39, payload: true);
        CpSave(root, "B", "10:00:00, 1.01.2024", 12, null, payload: true);

        Assert.Equal("[Level 47  \u00b7  Street Cred 39]", CyberpunkCharacters.ReadOne(Path.Combine(root, "A"))!.Progress);
        Assert.Equal("[Level 12]", CyberpunkCharacters.ReadOne(Path.Combine(root, "B"))!.Progress);
    }

    [Fact]
    public void Cyberpunk_an_incomplete_save_reads_the_table()
    {
        using var _ = Pseudo();
        var root = TestSupport.TempDir("rt-cp-inc-");
        CpSave(root, "A", "10:00:00, 1.01.2025", 47, 39, payload: false);
        CpSave(root, "B", "10:00:00, 1.01.2024", null, null, payload: false);

        Assert.Equal("[[Level 47  \u00b7  Street Cred 39]  \u00b7  incomplete]", CyberpunkCharacters.ReadOne(Path.Combine(root, "A"))!.Progress);
        Assert.Equal("[Incomplete save]", CyberpunkCharacters.ReadOne(Path.Combine(root, "B"))!.Progress);
    }

    [Fact]
    public void Cyberpunk_the_group_line_reads_the_table()
    {
        using var _ = Pseudo();
        var one = TestSupport.TempDir("rt-cp-g1-");
        CpSave(one, "A", "10:00:00, 1.01.2025", 47, 39, payload: true);
        Assert.Equal("[Level 47  \u00b7  Street Cred 39]  \u00b7  [1 save]", Assert.Single(CyberpunkCharacters.ReadCharacters(one)).Progress);

        var two = TestSupport.TempDir("rt-cp-g2-");
        CpSave(two, "A", "10:00:00, 1.01.2025", 47, 39, payload: true);
        CpSave(two, "B", "10:05:00, 1.01.2025", 48, 40, payload: true);
        Assert.Equal("[Level 48  \u00b7  Street Cred 40]  \u00b7  [2 saves]", Assert.Single(CyberpunkCharacters.ReadCharacters(two)).Progress);

        var broken = TestSupport.TempDir("rt-cp-g3-");
        CpSave(broken, "A", "10:00:00, 1.01.2025", 47, 39, payload: true);
        CpSave(broken, "B", "10:05:00, 1.01.2025", 99, 50, payload: false);
        Assert.Equal("[Level 47  \u00b7  Street Cred 39]  \u00b7  [2 saves (1 incomplete)]", Assert.Single(CyberpunkCharacters.ReadCharacters(broken)).Progress);

        var lone = TestSupport.TempDir("rt-cp-g4-");
        CpSave(lone, "A", "10:00:00, 1.01.2025", null, null, payload: false);
        Assert.Equal("[1 save (1 incomplete)]", Assert.Single(CyberpunkCharacters.ReadCharacters(lone)).Progress);
    }
}
