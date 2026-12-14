using System.Text.Json;
using ModManager.Core;
using ModManager.Core.Catalog;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Persistence;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Persistence;

// #458: a per-game state file that fails to parse used to read as empty, and the next save wrote the empty
// version over it. Now a damaged file is set aside (renamed, never deleted) before anything is saved, and a file
// that can't be read at all is held: nothing writes over it until a later read succeeds.
public class DamagedFilesTests
{
    private const string Garbage = "{\"modA\": {\"title\": \"A\", \"nexusMod";   // torn mid-write

    private static GameContext Game()
    {
        var root = TestSupport.TempDir("damaged-");
        var gameRoot = Path.Combine(root, "game");
        Directory.CreateDirectory(gameRoot);
        return Scanner.GameContext(new GameEntry
        {
            Id = "t", GameName = "T", GameRoot = gameRoot,
            ModLocations = new[] { new ModLocation("mods", "mods", "mods") },
            FileExtensions = new[] { "pak" },
        });
    }

    private static string[] AsideCopies(string path)
        => Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".corrupt-*");

    private static void WriteTorn(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Garbage);
    }

    [Fact]
    public void Damaged_metadata_is_set_aside_with_its_bytes_and_a_later_save_does_not_touch_the_copy()
    {
        var c = Game();
        WriteTorn(c.MetadataPath);

        Assert.Empty(Scanner.LoadMetadata(c));

        var aside = Assert.Single(AsideCopies(c.MetadataPath));
        Assert.Equal(Garbage, File.ReadAllText(aside));
        Assert.False(File.Exists(c.MetadataPath));

        Scanner.SaveMetadata(c, new Dictionary<string, ModMeta> { ["modB"] = new ModMeta { Title = "B" } });
        Assert.Equal(Garbage, File.ReadAllText(aside));
        Assert.Equal("B", Scanner.LoadMetadata(c)["modB"].Title);
    }

    [Fact]
    public async Task Damaged_classification_survives_a_listing_which_saves_classification_every_time()
    {
        var c = Game();
        WriteTorn(c.ClassificationPath);

        _ = await Scanner.ListWithClassAsync(c);

        Assert.Equal(Garbage, File.ReadAllText(Assert.Single(AsideCopies(c.ClassificationPath))));
    }

    [Fact]
    public void Damaged_direct_inject_overrides_are_set_aside()
    {
        var c = Game();
        var path = Path.Combine(c.DataDir, "direct-inject", "config-overrides.json");
        WriteTorn(path);

        Assert.Empty(DirectInjectConfigOverrides.Load(c.DataDir).OverridesByModId);
        Assert.Equal(Garbage, File.ReadAllText(Assert.Single(AsideCopies(path))));
    }

    [Fact]
    public void Direct_inject_overrides_save_replaces_the_file_atomically_and_in_camelCase()
    {
        var c = Game();
        var o = new DirectInjectConfigOverrides(new Dictionary<string, Dictionary<string, string>>
            { ["seamless"] = new() { ["settings.ini"] = @"D:\x\settings.ini" } });
        DirectInjectConfigOverrides.Save(c.DataDir, DirectInjectConfigOverrides.Empty);
        DirectInjectConfigOverrides.Save(c.DataDir, o);

        var dir = Path.Combine(c.DataDir, "direct-inject");
        Assert.Contains("\"overridesByModId\"", File.ReadAllText(Path.Combine(dir, "config-overrides.json")));
        Assert.Equal(@"D:\x\settings.ini", DirectInjectConfigOverrides.Load(c.DataDir).OverridesByModId["seamless"]["settings.ini"]);
        Assert.Single(Directory.GetFiles(dir)); // no temp file left behind
    }

    [Fact]
    public void A_damaged_installed_plugins_record_is_set_aside()
    {
        var path = Path.Combine(TestSupport.TempDir("plugins-"), "installed.json");
        WriteTorn(path);

        Assert.Empty(InstalledPluginsStore.Read(path));
        Assert.Equal(Garbage, File.ReadAllText(Assert.Single(AsideCopies(path))));
    }

    [Fact]
    public void A_damaged_library_check_log_is_set_aside()
    {
        var root = TestSupport.TempDir("lclog-");
        var path = Path.Combine(root, "library-check.json");
        WriteTorn(path);

        Assert.Empty(LibraryCheckLog.Read(root).Applied);
        Assert.Equal(Garbage, File.ReadAllText(Assert.Single(AsideCopies(path))));
    }

    [Fact]
    public void A_file_that_cannot_be_read_is_held_and_never_saved_over_until_it_reads_again()
    {
        var c = Game();
        Scanner.SaveMetadata(c, new Dictionary<string, ModMeta> { ["modA"] = new ModMeta { Title = "A" } });
        var before = File.ReadAllText(c.MetadataPath);

        using (new FileStream(c.MetadataPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Empty(Scanner.LoadMetadata(c));
            Assert.True(DamagedFiles.IsHeld(c.MetadataPath));
        }
        Assert.ThrowsAny<IOException>(() => Scanner.SaveMetadata(c, new Dictionary<string, ModMeta>()));
        Assert.Equal(before, File.ReadAllText(c.MetadataPath));
        Assert.Empty(AsideCopies(c.MetadataPath)); // a locked file isn't damaged

        Assert.Equal("A", Scanner.LoadMetadata(c)["modA"].Title);
        Assert.False(DamagedFiles.IsHeld(c.MetadataPath));
        Scanner.SaveMetadata(c, new Dictionary<string, ModMeta>());
    }

    [Fact]
    public async Task A_read_that_hit_a_lock_still_cannot_save_after_another_reload_reads_the_file_fine()
    {
        // Audit finding: holds were per path, so reload Y's good read released the hold while reload X still had
        // the empty map it got from the locked file, and X's save then wrote it over the real file.
        var c = Game();
        Scanner.SaveMetadata(c, new Dictionary<string, ModMeta> { ["modA"] = new ModMeta { Title = "A" } });
        var gotLock = new TaskCompletionSource();
        var otherReadDone = new TaskCompletionSource();

        var x = Task.Run(async () =>
        {
            Dictionary<string, ModMeta> stale;
            using (new FileStream(c.MetadataPath, FileMode.Open, FileAccess.Read, FileShare.None))
                stale = Scanner.LoadMetadata(c);
            gotLock.SetResult();
            await otherReadDone.Task;
            Scanner.SaveMetadata(c, stale);
        });

        await gotLock.Task;
        await Task.Run(() => Assert.Equal("A", Scanner.LoadMetadata(c)["modA"].Title));
        otherReadDone.SetResult();

        await Assert.ThrowsAnyAsync<IOException>(() => x);
        Assert.Equal("A", Scanner.LoadMetadata(c)["modA"].Title);
        await Task.Run(() => Scanner.SaveMetadata(c, Scanner.LoadMetadata(c))); // a fresh flow saves fine
    }

    [Fact]
    public void A_missing_file_and_a_literal_null_read_as_empty_without_a_notice()
    {
        var c = Game();
        Assert.Empty(Scanner.LoadMetadata(c));
        Directory.CreateDirectory(c.DataDir);
        File.WriteAllText(c.MetadataPath, "null");
        Assert.Empty(Scanner.LoadMetadata(c));
        Assert.Empty(AsideCopies(c.MetadataPath));
    }

    [Fact]
    public void The_notice_names_the_file_and_says_the_old_copy_is_kept()
    {
        var aside = new DamagedFileNotice(@"C:\d\games\t\metadata.json", @"C:\d\games\t\metadata.json.corrupt-20261212T200000000Z");
        Assert.Equal("626 found a damaged metadata.json and set it aside as metadata.json.corrupt-20261212T200000000Z. "
                     + "It starts fresh; the old copy is kept.", DamagedFiles.Sentence(aside));

        var held = new DamagedFileNotice(@"C:\d\games\t\metadata.json", null);
        Assert.Equal("626 couldn't read metadata.json, so it won't save over it until it can.", DamagedFiles.Sentence(held));
    }
}
