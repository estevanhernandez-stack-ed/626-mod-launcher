using System.IO.Compression;
using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English a person reads from the save-mod flow and installer, pinned in full (L2 PR 2a, Task 7), then
/// proved to read the table. Every refusal here fires before any save-tree write: the order of checks, the snapshots
/// and the writes are the installer's and are not touched.</summary>
public class SaveModTextTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mmb-savemod-text-" + Guid.NewGuid().ToString("N"));
    public SaveModTextTests() => Directory.CreateDirectory(_root);
    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    private string Profiles => Path.Combine(_root, "SaveGames");
    private string Dir(string name) { var d = Path.Combine(_root, name); Directory.CreateDirectory(d); return d; }

    private const string Guid32 = "5391A30D5D70487C9486B8E60428ED3B";

    private string MakeZip(string name, params (string entry, string content)[] entries)
    {
        var path = Path.Combine(_root, name);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entry, content) in entries)
            using (var w = new StreamWriter(zip.CreateEntry(entry).Open())) w.Write(content);
        return path;
    }

    // <profiles>\<profile>\RocksDB\0.10.0\Worlds, plus the game's own RocksDB_v2 beside it.
    private string SaveTree()
    {
        var prof = Path.Combine(Profiles, "76561198000000000");
        Directory.CreateDirectory(Path.Combine(prof, "RocksDB", "0.10.0", "Worlds"));
        Directory.CreateDirectory(Path.Combine(prof, "RocksDB_v2", "0.10.0", "Worlds"));
        return prof;
    }

    // ---------- SaveModFlow ----------

    [Fact]
    public void A_save_mod_with_no_world_guid_reads_in_full()
    {
        var zip = MakeZip("slot.zip", ("slot1.sav", "x"));

        var verdict = SaveModFlow.Classify(zip, [".sav"], writeRefusal: null);

        Assert.Equal(SaveModDropOutcome.Failed, verdict.Outcome);
        Assert.Equal("Save mod detected but no world GUID - only Worlds/<GUID> packages auto-install for now.", verdict.Reason);
    }

    [Fact]
    public void The_already_installed_reason_reads_in_full_for_a_world_626_installed()
    {
        var data = Dir("data");
        SaveModStore.Upsert(data, new SaveModEntry(Guid32, "world", Path.Combine(data, "w.zip"), DateTime.UtcNow));

        Assert.Equal($"World {Guid32} is already installed. Nothing was changed. Reset it to start it over from its kept zip, "
                     + "or remove it first to install this one.",
            SaveModFlow.AlreadyInstalledReason(data, Guid32, @"C:\saves\Worlds\x"));
    }

    [Fact]
    public void The_already_installed_reason_reads_in_full_for_a_world_626_did_not_install()
    {
        Assert.Equal($"A world with id {Guid32} is already in the save folder (C:\\saves\\Worlds\\x), and 626 didn't install "
                     + "it, so it won't write over it. Nothing was changed. Move that folder somewhere else first to install this one.",
            SaveModFlow.AlreadyInstalledReason(Dir("data2"), Guid32, @"C:\saves\Worlds\x"));
    }

    [Fact]
    public void A_world_already_in_the_save_folder_reaches_the_flow_as_its_reason()
    {
        var prof = SaveTree();
        var present = Path.Combine(prof, "RocksDB", "0.10.0", "Worlds", Guid32);
        Directory.CreateDirectory(present);
        File.WriteAllText(Path.Combine(present, "level.db"), "THERE");
        var zip = MakeZip("world.zip", ($"{Guid32}/level.db", "NEW"));

        var verdict = SaveModFlow.TryHandleDrops([zip], [], Profiles, Dir("snaps"), Dir("data3"), null, null, writeAllowed: true).Single();

        Assert.Equal(SaveModDropOutcome.WorldExists, verdict.Outcome);
        Assert.Equal($"A world with id {Guid32} is already in the save folder ({present}), and 626 didn't install it, so it "
                     + "won't write over it. Nothing was changed. Move that folder somewhere else first to install this one.",
            verdict.Reason);
    }

    [Fact]
    public void A_world_already_in_the_games_own_saves_reaches_the_flow_as_its_message()
    {
        var prof = SaveTree();
        var played = Path.Combine(prof, "RocksDB_v2", "0.10.0", "Worlds", Guid32);
        Directory.CreateDirectory(played);
        var zip = MakeZip("world.zip", ($"{Guid32}/level.db", "NEW"));

        var verdict = SaveModFlow.TryHandleDrops([zip], [], Path.Combine(prof, "RocksDB_v2"), Dir("snaps"), Dir("data4"),
            null, null, writeAllowed: true).Single();

        Assert.Equal(SaveModDropOutcome.WorldExists, verdict.Outcome);
        Assert.Equal(WorldInGameEnglish(played), verdict.Reason);
    }

    // ---------- the typed exceptions ----------

    private static string WorldInGameEnglish(string foundAt)
        => $"World {Guid32} is already in the game's own saves ({foundAt}), so it has been played. Installing it again could "
           + "replace that progress when the game next imports it, so 626 won't. Nothing was changed.";

    [Fact]
    public void The_world_in_the_games_own_saves_refusal_reads_in_full_and_keeps_its_properties()
    {
        var ex = new WorldInGameSaveException(Guid32, @"C:\saves\RocksDB_v2\Worlds\x");

        Assert.IsAssignableFrom<InvalidOperationException>(ex);
        Assert.Equal(WorldInGameEnglish(@"C:\saves\RocksDB_v2\Worlds\x"), ex.Message);
        Assert.Equal(Guid32, ex.WorldGuid);
        Assert.Equal(@"C:\saves\RocksDB_v2\Worlds\x", ex.FoundAt);
    }

    [Fact]
    public void The_world_already_present_refusal_reads_in_full_and_keeps_its_properties()
    {
        var prof = SaveTree();
        var present = Path.Combine(prof, "RocksDB", "0.10.0", "Worlds", Guid32);
        Directory.CreateDirectory(present);
        File.WriteAllText(Path.Combine(present, "level.db"), "THERE");

        var ex = Assert.Throws<WorldAlreadyPresentException>(() => SaveModInstaller.PreflightInstall(Profiles, null, null, Guid32));

        Assert.IsAssignableFrom<InvalidOperationException>(ex);
        Assert.Equal($"World {Guid32} is already in the save folder ({present}). Nothing was changed.", ex.Message);
        Assert.Equal(Guid32, ex.WorldGuid);
        Assert.Equal(present, ex.WorldDir);
    }

    // ---------- SaveModInstaller ----------

    [Fact]
    public void An_unsafe_world_id_refusal_reads_in_full()
    {
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.WorldDirFor(Profiles, null, null, "a/b"));
        Assert.Equal("Unsafe world id \"a/b\" — refusing to touch the save tree.", ex.Message);
    }

    [Fact]
    public void A_game_managed_folder_in_the_save_mod_path_refusal_reads_in_full()
    {
        SaveTree();
        var ex = Assert.ThrowsAny<InvalidOperationException>(
            () => SaveModInstaller.ResolveWorldsTarget(Profiles, "RocksDB_v2/{version}/Worlds", null));
        Assert.Equal("Refusing to write under the game-managed save folder \"RocksDB_v2\" — that path is off-limits.", ex.Message);
    }

    [Fact]
    public void No_save_profile_reads_in_full_from_both_places_it_is_thrown()
    {
        // The save folder isn't there at all.
        var missing = Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.ResolveWorldsTarget(Profiles, null, null));
        Assert.Equal("No save profile found — open the game once.", missing.Message);

        // The save folder is there and holds no profile.
        Directory.CreateDirectory(Profiles);
        var empty = Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.ResolveWorldsTarget(Profiles, null, null));
        Assert.Equal("No save profile found — open the game once.", empty.Message);
    }

    [Fact]
    public void Multiple_save_profiles_reads_in_full()
    {
        Directory.CreateDirectory(Path.Combine(Profiles, "a"));
        Directory.CreateDirectory(Path.Combine(Profiles, "b"));
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.ResolveWorldsTarget(Profiles, null, null));
        Assert.Equal("Multiple save profiles found — not yet supported.", ex.Message);
    }

    [Fact]
    public void No_rocksdb_version_reads_in_full_from_both_places_it_is_thrown()
    {
        // A profile with no RocksDB folder.
        Directory.CreateDirectory(Path.Combine(Profiles, "prof"));
        var noFolder = Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.ResolveWorldsTarget(Profiles, null, null));
        Assert.Equal("Could not find a RocksDB save version — open the game once.", noFolder.Message);

        // A RocksDB folder with no version in it.
        Directory.CreateDirectory(Path.Combine(Profiles, "prof", "RocksDB"));
        var noVersion = Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.ResolveWorldsTarget(Profiles, null, null));
        Assert.Equal("Could not find a RocksDB save version — open the game once.", noVersion.Message);
    }

    [Fact]
    public void The_undo_note_reads_in_full()
        => Assert.Equal("626 snapshots this world first, into C:\\snaps\\x. Saves doesn't list those: to undo, unzip the newest one "
                        + "into C:\\saves\\Worlds\\x.",
            SaveModSnapshots.UndoNote(@"C:\snaps\x", @"C:\saves\Worlds\x"));

    // ---------- the store's catches still fire for a bad guid ----------

    [Fact]
    public void A_bad_guid_in_the_store_is_still_caught_by_KeptZip_and_Forget()
    {
        var data = Dir("data5");
        var zip = MakeZip("bad.zip", ("x.txt", "x"));
        var entry = new SaveModEntry("not-a-guid", "bad", zip, DateTime.UtcNow);

        // KeptZip tries the kept folder's place (which refuses the id) and carries on to the other candidates.
        var ex = Record.Exception(() => SaveModStore.KeptZip(data, entry));
        Assert.Null(ex);

        // Forget removes the listing and returns without touching a kept folder it cannot name.
        SaveModStore.Upsert(data, entry);
        Assert.Null(Record.Exception(() => SaveModStore.Forget(data, "not-a-guid")));
        Assert.DoesNotContain(SaveModStore.Load(data), e => e.Guid == "not-a-guid");
    }

    // ---------- reads the table ----------

    [Fact]
    public void The_flow_reasons_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var data = Dir("data6");

        var noGuid = SaveModFlow.Classify(MakeZip("slot.zip", ("slot1.sav", "x")), [".sav"], writeRefusal: null);
        Assert.Equal("[Save mod detected but no world GUID - only Worlds/<GUID> packages auto-install for now.]", noGuid.Reason);

        SaveModStore.Upsert(data, new SaveModEntry(Guid32, "world", Path.Combine(data, "w.zip"), DateTime.UtcNow));
        Assert.Equal($"[World {Guid32} is already installed. Nothing was changed. Reset it to start it over from its kept zip, "
                     + "or remove it first to install this one.]", SaveModFlow.AlreadyInstalledReason(data, Guid32, "d"));
        Assert.StartsWith($"[A world with id {Guid32} is already in the save folder (d), and 626 didn't install it",
            SaveModFlow.AlreadyInstalledReason(Dir("data7"), Guid32, "d"));
    }

    [Fact]
    public void The_typed_exceptions_read_the_table_and_log_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var inGame = new WorldInGameSaveException(Guid32, "F");
        Assert.Equal($"[{WorldInGameEnglish("F")}]", inGame.Message);
        Assert.Equal(WorldInGameEnglish("F"), CoreTextLog.English(inGame));
        Assert.Equal("SaveModInstaller_WorldInGame", ((ICoreText)inGame).TextKey);

        var present = new WorldAlreadyPresentException(Guid32, "D");
        Assert.Equal($"[World {Guid32} is already in the save folder (D). Nothing was changed.]", present.Message);
        Assert.Equal($"World {Guid32} is already in the save folder (D). Nothing was changed.", CoreTextLog.English(present));
        Assert.Equal("SaveModInstaller_WorldAlreadyPresent", ((ICoreText)present).TextKey);
    }

    [Fact]
    public void The_installer_refusals_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var unsafeId = Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.WorldDirFor(Profiles, null, null, "a/b"));
        Assert.Equal("[Unsafe world id \"a/b\" — refusing to touch the save tree.]", unsafeId.Message);
        Assert.Equal("Unsafe world id \"a/b\" — refusing to touch the save tree.", CoreTextLog.English(unsafeId));

        Assert.Equal("[No save profile found — open the game once.]",
            Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.ResolveWorldsTarget(Profiles, null, null)).Message);

        SaveTree();
        Assert.Equal("[Refusing to write under the game-managed save folder \"RocksDB_v2\" — that path is off-limits.]",
            Assert.ThrowsAny<InvalidOperationException>(
                () => SaveModInstaller.ResolveWorldsTarget(Profiles, "RocksDB_v2/{version}/Worlds", null)).Message);

        Directory.CreateDirectory(Path.Combine(Profiles, "second"));
        Assert.Equal("[Multiple save profiles found — not yet supported.]",
            Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.ResolveWorldsTarget(Profiles, null, null)).Message);

        var lone = Dir("lone");
        Directory.CreateDirectory(Path.Combine(lone, "prof"));
        Assert.Equal("[Could not find a RocksDB save version — open the game once.]",
            Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.ResolveWorldsTarget(lone, null, null)).Message);
    }

    [Fact]
    public void The_undo_note_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[626 snapshots this world first, into S. Saves doesn't list those: to undo, unzip the newest one into W.]",
            SaveModSnapshots.UndoNote("S", "W"));
    }

    [Fact]
    public void An_unsafe_world_id_is_still_an_InvalidOperationException_the_store_catches()
    {
        Assert.IsType<CoreInvalidOperationException>(
            Assert.ThrowsAny<InvalidOperationException>(() => SaveModInstaller.WorldDirFor(Profiles, null, null, "not-a-guid")));
    }
}
