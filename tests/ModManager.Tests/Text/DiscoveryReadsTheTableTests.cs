using ModManager.Core;
using ModManager.Core.Discovery;
using ModManager.Core.Manifest;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Every converted branch of game shape and stale loaders comes back wrapped under the pseudo table: proof each
/// sentence reads CoreStrings and not a literal. The English of each is pinned in DiscoveryEnglishPinsTests.</summary>
public class DiscoveryReadsTheTableTests
{
    private static readonly DateTime LoaderDate = new DateTime(2025, 3, 10, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
    private static readonly DateTime GameDate = new DateTime(2026, 8, 17, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();

    private static IDisposable Pseudo() => new Both(CoreText.UseTable(new PseudoTable()), new UiCultureScope("de-DE"));

    private sealed class Both(IDisposable a, IDisposable b) : IDisposable
    {
        public void Dispose() { b.Dispose(); a.Dispose(); }
    }

    private static GameEntry Custom(string root, string id = "rt-shape", string modPath = "mods") => new()
    {
        Id = id,
        GameName = "Read Table",
        GameRoot = root,
        Engine = "custom",
        FileExtensions = new[] { "pak" },
        GroupingRule = "filename_no_ext",
        ModLocations = new[] { new ModLocation("mods", "Mods", modPath) },
        DataDir = Path.Combine(root, "_data"),
    };

    private static void Put(string root, string rel, DateTime? utc = null, int bytes = 1)
    {
        var p = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, new byte[bytes]);
        if (utc is { } t) File.SetLastWriteTimeUtc(p, t);
    }

    private const string DriftTail = " This is drift, not damage: the mods load normally; the registration simply describes a mechanism this install does not use.";

    [Fact]
    public void A_missing_declared_location_reads_the_table()
    {
        var root = TestSupport.TempDir("rt-shape-missing-");
        using var _ = Pseudo();

        var notes = GameShape.Of(Custom(root)).Notes;

        Assert.Equal(2, notes.Count);
        Assert.StartsWith("[Declared mod location 'mods' does not exist on disk (", notes[0]);
        Assert.EndsWith(").]", notes[0]);
        Assert.Equal("[No mods detected for this game.]", notes[1]);
    }

    [Fact]
    public void A_missing_derived_folder_reads_the_table()
    {
        var root = TestSupport.TempDir("rt-shape-derived-");
        var win64 = Path.Combine(root, "R5", "Binaries", "Win64");
        Directory.CreateDirectory(win64);
        Directory.CreateDirectory(Path.Combine(root, "R5", "Content", "Paks", "~mods"));
        var game = Custom(root, "rt-derived", "R5/Content/Paks/~mods");
        ModManager.Tests.Discovery.GameShapeTests.WriteUe4ssManifest(game.DataDir!, win64);
        using var _ = Pseudo();

        var notes = GameShape.Of(game).Notes;

        Assert.StartsWith("[The launcher's own 'ue4ss-mods' folder is not on disk (", notes[0]);
        Assert.EndsWith(") — the registration does not declare it and does not need to.]", notes[0]);
    }

    [Fact]
    public void The_alignment_lines_read_the_table()
    {
        using var _ = Pseudo();

        var none = TestSupport.TempDir("rt-shape-nomods-");
        Directory.CreateDirectory(Path.Combine(none, "mods"));
        Assert.Equal(new[] { "[No mods detected for this game.]" }, GameShape.Of(Custom(none)).Notes);

        var held = TestSupport.TempDir("rt-shape-held-");
        Directory.CreateDirectory(Path.Combine(held, "mods"));
        var heldGame = Custom(held);
        Put(heldGame.DataDir!, "disabled/h/h.pak");
        Put(heldGame.DataDir!, "disabled/i/i.pak");
        Assert.Equal(new[]
        {
            "[2 mod(s) are registered and none is currently placed on disk — every one is switched off and held aside. Not the same as having no mods, and nothing here is missing: enabling any of them puts its files back.]",
        }, GameShape.Of(heldGame).Notes);

        var aligned = TestSupport.TempDir("rt-shape-aligned-");
        Put(aligned, "mods/CoolMod.pak");
        Assert.Equal(new[] { "[Mods are where the registration says they are.]" }, GameShape.Of(Custom(aligned)).Notes);
    }

    [Fact]
    public void Partial_with_loaders_reads_the_table()
    {
        var (game, root) = DiscoveryEnglishPinsTests.ScannerLoaderGame(second: true);
        Put(root, "mods/CoolMod.pak");
        using var _ = Pseudo();

        var shape = GameShape.Of(game);

        Assert.Equal(LocationAlignment.Partial, shape.Alignment);
        Assert.Equal(new[]
        {
            "[Loader present: REFramework (dinput8.dll), ReShade (dxgi.dll) — sibling mods load from its folder, which the registration does not need to declare.]",
            "[Some mods are outside every declared location.]",
        }, shape.Notes);
    }

    [Fact]
    public void Scanner_drift_reads_the_table()
    {
        var (game, _) = DiscoveryEnglishPinsTests.ScannerLoaderGame();
        using var _ = Pseudo();

        var notes = GameShape.Of(game).Notes;

        Assert.Equal("[No mod is inside a declared location — all 1 file(s) were found by the scanner lane instead." + DriftTail + "]", notes[1]);
    }

    [Fact]
    public void Direct_inject_drift_and_the_play_folder_read_the_table()
    {
        var root = TestSupport.TempDir("rt-shape-fromsoft-");
        var play = Path.Combine(root, "Game");
        Directory.CreateDirectory(play);
        File.WriteAllText(Path.Combine(play, "eldenring.exe"), "x");
        File.WriteAllText(Path.Combine(play, "dinput8.dll"), "loader");
        Directory.CreateDirectory(Path.Combine(play, "mods"));
        File.WriteAllText(Path.Combine(play, "mods", "SkipTheIntro.dll"), "x");
        var game = new GameEntry
        {
            Id = "rt-elden",
            GameName = "ELDEN RING",
            GameRoot = root,
            Engine = "fromsoft",
            FileExtensions = Array.Empty<string>(),
            GroupingRule = "by_folder",
            ModLocations = new[] { new ModLocation("mods", "mods", "mod") },
            DataDir = Path.Combine(root, "_data"),
        };
        using var _ = Pseudo();

        var shape = GameShape.Of(game);

        Assert.Equal(ListingMechanism.DirectInject, shape.Mechanism);
        Assert.Equal(4, shape.Notes.Count);
        Assert.StartsWith("[Declared mod location 'mod' does not exist on disk (", shape.Notes[0]);
        Assert.Equal($"[Mods resolve under the play folder '{shape.PlayFolder}', not the game root — paths reported relative to the root will look wrong.]", shape.Notes[1]);
        Assert.Equal("[Loader present: DLL mod loader — sibling mods load from its folder, which the registration does not need to declare.]", shape.Notes[2]);
        Assert.Equal("[No mod is inside a declared location — all 2 file(s) were found by the direct-inject lane instead." + DriftTail + "]", shape.Notes[3]);
    }

    [Fact]
    public void Mod_engine_2_drift_reads_the_table()
    {
        var root = TestSupport.TempDir("rt-shape-me2-");
        var toml = Path.Combine(root, "config.toml");
        File.WriteAllText(toml, "[extension.mod_loader]\nmods = [\n  { enabled = true, name = \"Alpha\", path = \"Alpha\" },\n]\n");
        Directory.CreateDirectory(Path.Combine(root, "Alpha"));
        Directory.CreateDirectory(Path.Combine(root, "mod"));
        var game = new GameEntry
        {
            Id = "rt-me2",
            GameName = "ELDEN RING",
            GameRoot = root,
            Engine = "fromsoft",
            ModEngineConfig = toml,
            FileExtensions = Array.Empty<string>(),
            GroupingRule = "by_folder",
            ModLocations = new[] { new ModLocation("mods", "mods", "mod") },
            DataDir = Path.Combine(root, "_data"),
        };
        using var _ = Pseudo();

        var notes = GameShape.Of(game).Notes;

        Assert.Equal(new[] { "[No mod is inside a declared location — all 1 file(s) were found by the Mod Engine 2 config lane instead." + DriftTail + "]" }, notes);
    }

    [Fact]
    public void Loose_root_drift_reads_the_table()
    {
        var root = TestSupport.TempDir("rt-shape-loose-");
        Put(root, "DS2.exe");
        Put(root, "Zipliner_v1.1.asi");
        Directory.CreateDirectory(Path.Combine(root, "mods"));
        var game = new GameEntry
        {
            Id = "rt-decima",
            GameName = "Death Stranding 2",
            GameRoot = root,
            Engine = "decima",
            ModLocations = new[] { new ModLocation("mods", "mods", "mods") },
            DataDir = Path.Combine(root, "_data"),
        };
        using var _ = Pseudo();

        var notes = GameShape.Of(game).Notes;

        Assert.Equal(new[] { "[No mod is inside a declared location — all 1 file(s) were found by the loose-root lane instead." + DriftTail + "]" }, notes);
    }

    [Fact]
    public void The_stale_loader_sentence_and_its_checked_suffix_read_the_table()
    {
        var (game, _) = DiscoveryEnglishPinsTests.ScannerLoaderGame(withExe: true);
        using var _ = Pseudo();

        var stale = GameShape.Of(game).Notes[1];
        Assert.Equal(
            "[REFramework (dinput8.dll, 2025-03-10) is older than the game's executable (Pin.exe, 2026-08-17). "
            + "REFramework usually needs a new release after a game patch; if the game has been patched since you installed it, "
            + "update it before launching (https://github.com/praydog/REFramework/releases).]", stale);

        game.LoaderCheckedExeUtc = GameDate;
        Assert.Equal(stale + " [The user marked loaders as checked against this build.]", GameShape.Of(game).Notes[1]);
    }

    [Fact]
    public void The_stale_loader_sentence_without_a_url_reads_the_table()
    {
        using var _ = Pseudo();
        var report = new StaleLoaderReport(Path.Combine("C:", "games", "Pin", "Pin.exe"), GameDate,
            [new StaleLoader("Mod Engine 2", Path.Combine("C:", "games", "Pin", "modengine2_launcher.exe"), LoaderDate, null)]);

        Assert.Equal(
            "[Mod Engine 2 (modengine2_launcher.exe, 2025-03-10) is older than the game's executable (Pin.exe, 2026-08-17). "
            + "Mod Engine 2 usually needs a new release after a game patch; if the game has been patched since you installed it, "
            + "update it before launching.]", Assert.Single(report.Sentences));
    }
}

/// <summary>The two shape sentences that need the game definition to correct a stored path (the model is
/// DiscoveryCorrectedShapeEnglishPinsTests). Mutates the process-global EffectiveManifest, so it joins the serialized
/// ManifestState collection.</summary>
[Collection("ManifestState")]
public class DiscoveryCorrectedShapeReadsTheTableTests : IDisposable
{
    private const string Id = "rt-shape-corrected";

    public void Dispose() => EffectiveManifest.SetRemote(null);

    private static void FeedSays(string modPath)
        => EffectiveManifest.SetRemote(new GameManifest
        {
            Games = new[]
            {
                new GameManifestEntry
                {
                    Id = Id,
                    Name = "Read Table Corrected",
                    Engine = "custom",
                    ModPath = modPath,
                    FileExtensions = new[] { "arc" },
                    Provenance = new ManifestProvenance { Sources = new[] { "known-engines" } },
                },
            },
        });

    private static GameEntry Game(string root) => new()
    {
        Id = Id,
        GameName = "Read Table Corrected",
        GameRoot = root,
        Engine = "custom",
        FileExtensions = new[] { "pak" },
        GroupingRule = "filename_no_ext",
        ModLocations = new[] { new ModLocation("mods", "Mods", "mods") },
        DataDir = Path.Combine(root, "_data"),
    };

    [Fact]
    public void The_correction_clause_is_its_own_key_joined_with_a_space()
    {
        FeedSays("nativePC");
        var root = TestSupport.TempDir("rt-shape-corrected-missing-");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var notes = GameShape.Of(Game(root)).Notes;

        Assert.StartsWith("[Declared mod location 'nativePC' does not exist on disk (", notes[0]);
        Assert.EndsWith(").] [The game's definition corrected it from 'mods'.]", notes[0]);
    }

    [Theory]
    [InlineData(1, "[The registration's own 'mods' folder holds 1 file the launcher no longer reads.]")]
    [InlineData(2, "[The registration's own 'mods' folder holds 2 files the launcher no longer reads.]")]
    public void The_leftover_line_reads_the_table_in_both_forms(int files, string expected)
    {
        FeedSays("nativePC");
        var root = TestSupport.TempDir("rt-shape-corrected-left-");
        for (var i = 0; i < files; i++)
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(root, "mods")).FullName, $"Old{i}.pak"), "x");
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal(expected, GameShape.Of(Game(root)).Notes[0]);
    }
}
