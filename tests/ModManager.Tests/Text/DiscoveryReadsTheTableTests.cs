using ModManager.Core;
using ModManager.Core.Discovery;
using ModManager.Core.Manifest;
using ModManager.Core.Text;
using ModManager.Plugins.Abstractions;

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

    private const string DriftTailOne = " This is drift, not damage: the mod loads normally; the registration simply describes a mechanism this install does not use.";
    private const string DriftTail = " This is drift, not damage: the mods load normally; the registration simply describes a mechanism this install does not use.";

    [Fact]
    public void A_missing_declared_location_reads_the_table()
    {
        var root = TestSupport.TempDir("rt-shape-missing-");
        using var _ = Pseudo();

        var notes = GameShape.Of(Custom(root)).Notes;

        Assert.Equal(2, notes.Count);
        Assert.Equal($"[Declared mod location 'mods' does not exist on disk ({Path.GetFullPath(Path.Combine(root, "mods"))}).]", notes[0]);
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

        Assert.Equal($"[The launcher's own 'ue4ss-mods' folder is not on disk ({Path.GetFullPath(Path.Combine(win64, "ue4ss", "Mods"))}) — the registration does not declare it and does not need to.]", notes[0]);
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
            "[2 mods are registered and none is currently placed on disk — every one is switched off and held aside. Not the same as having no mods, and nothing here is missing: enabling any of them puts its files back.]",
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
            "[Loader present: " + PseudoText.Plain("REFramework (dinput8.dll)", "ReShade (dxgi.dll)") + " — sibling mods load from its folder, which the registration does not need to declare.]",
            "[Some mods are outside every declared location.]",
        }, shape.Notes);
    }

    [Fact]
    public void Scanner_drift_reads_the_table()
    {
        var (game, _) = DiscoveryEnglishPinsTests.ScannerLoaderGame();
        using var _ = Pseudo();

        var notes = GameShape.Of(game).Notes;

        Assert.Equal("[No mod is inside a declared location — the 1 file was found by the scanner lane instead." + DriftTailOne + "]", notes[1]);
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
        Assert.Equal($"[Declared mod location 'mod' does not exist on disk ({Path.GetFullPath(Path.Combine(root, "mod"))}).]", shape.Notes[0]);
        Assert.Equal($"[Mods resolve under the play folder '{shape.PlayFolder}', not the game root — paths reported relative to the root will look wrong.]", shape.Notes[1]);
        Assert.Equal("[Loader present: DLL mod loader — sibling mods load from its folder, which the registration does not need to declare.]", shape.Notes[2]);
        Assert.Equal("[No mod is inside a declared location — all 2 files were found by the direct-inject lane instead." + DriftTail + "]", shape.Notes[3]);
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

        Assert.Equal(new[] { "[No mod is inside a declared location — the 1 file was found by the Mod Engine 2 config lane instead." + DriftTailOne + "]" }, notes);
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

        Assert.Equal(new[] { "[No mod is inside a declared location — the 1 file was found by the loose-root lane instead." + DriftTailOne + "]" }, notes);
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
        Assert.Equal(PseudoText.Sentences(stale, "[The user marked loaders as checked against this build.]"), GameShape.Of(game).Notes[1]);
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

/// <summary>Every converted branch of the adoption review lines and the name search note comes back wrapped under the
/// pseudo table. The English of each is pinned in DiscoveryEnglishPinsTests.</summary>
public class AdoptionAndNameSearchReadTheTableTests
{
    private static IDisposable Pseudo() => new Both(CoreText.UseTable(new PseudoTable()), new UiCultureScope("de-DE"));

    private sealed class Both(IDisposable a, IDisposable b) : IDisposable
    {
        public void Dispose() { b.Dispose(); a.Dispose(); }
    }

    private static AdoptionProposal Proposal(
        DiscoveryKind kind = DiscoveryKind.Signature, AdoptionEvidence evidence = AdoptionEvidence.None,
        string? title = null, string? author = null, AdoptionReach? reach = null,
        string file = "thing.dll", string rel = "mods/thing.dll")
        => new(new DiscoveryCandidate(rel, file, kind), evidence, null, title, author, null) { Reach = reach };

    [Fact]
    public void Every_headline_reads_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[version.dll — mod loader]", AdoptionReviewText.Headline(Proposal(DiscoveryKind.ProxyLoader, file: "version.dll")));
        Assert.Equal("[a.zip — Cool Mod (downloaded, not installed)]",
            AdoptionReviewText.Headline(Proposal(DiscoveryKind.Archive, AdoptionEvidence.Md5, "Cool Mod", reach: AdoptionReach.NothingToNameYet, file: "a.zip")));
        Assert.Equal("[a.zip — downloaded, not installed]",
            AdoptionReviewText.Headline(Proposal(DiscoveryKind.Archive, reach: AdoptionReach.NothingToNameYet, file: "a.zip")));
        Assert.Equal("[a.pak — Cool Mod]", AdoptionReviewText.Headline(Proposal(evidence: AdoptionEvidence.NameIndex, title: "Cool Mod", file: "a.pak")));
        Assert.Equal("[a.pak — not identified]", AdoptionReviewText.Headline(Proposal(file: "a.pak")));
    }

    [Fact]
    public void Every_detail_reads_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[Found at mods/version.dll. This is the loader other mods ride on, not a mod itself. Several different loaders ship under this filename, so it can't be named from the file alone.]",
            AdoptionReviewText.Detail(Proposal(DiscoveryKind.ProxyLoader, rel: "mods/version.dll")));
        Assert.Equal("[Found at dl/a.zip. This is the download, not an installed mod — nothing from it is in the game folder. Adopting names mods that are already installed, so it can't help here. Drop the file on the window to install it, and it'll be listed.]",
            AdoptionReviewText.Detail(Proposal(DiscoveryKind.Archive, reach: AdoptionReach.NothingToNameYet, rel: "dl/a.zip")));
        Assert.Equal("[Found at mods/a.pak. Already named — nothing to add.]",
            AdoptionReviewText.Detail(Proposal(evidence: AdoptionEvidence.Md5, reach: AdoptionReach.AlreadyNamed, rel: "mods/a.pak")));
        Assert.Equal("[Matched exactly by file hash. mods/a.pak]", AdoptionReviewText.Detail(Proposal(evidence: AdoptionEvidence.Md5, rel: "mods/a.pak")));
        Assert.Equal("[Matched by name · by Yui. mods/a.pak]", AdoptionReviewText.Detail(Proposal(evidence: AdoptionEvidence.NameIndex, author: "Yui", rel: "mods/a.pak")));
        Assert.Equal("[Matched by name. mods/a.pak]", AdoptionReviewText.Detail(Proposal(evidence: AdoptionEvidence.NameSearch, rel: "mods/a.pak")));
        Assert.Equal("[Found at mods/a.pak. Adopt it to manage it anyway.]", AdoptionReviewText.Detail(Proposal(rel: "mods/a.pak")));
    }

    [Fact]
    public void The_name_search_also_line_reads_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[The name search agrees.]", AdoptionReviewText.NameSearchAlso(Proposal(title: "Alpha"), new[] { "alpha" }));
        Assert.Equal("[The name search suggested " + PseudoText.Plain("Beta", "Gamma") + " instead; it is listed below if you'd rather use it.]",
            AdoptionReviewText.NameSearchAlso(Proposal(title: "Alpha"), new[] { "Beta", "Gamma" }));
    }

    [Fact]
    public void The_covered_line_reads_the_table_in_both_forms()
    {
        using var _ = Pseudo();
        Assert.Equal("[Already named by the file-hash match above (a.zip). This applies only if you untick that one.]",
            AdoptionReviewText.CoveredNameMatch(Proposal(evidence: AdoptionEvidence.Md5, file: "a.zip")));
        Assert.Equal("[Already named by the match above (a.pak). This applies only if you untick that one.]",
            AdoptionReviewText.CoveredNameMatch(Proposal(evidence: AdoptionEvidence.NameSearch, file: "a.pak")));
    }

    private static DiscoveryNameSearchResult Result(
        int worth, int searched, int leftByCap = 0, int failed = 0, bool rateLimited = false)
        => new(Array.Empty<AdoptionProposal>(), worth, searched, 0, leftByCap, failed, rateLimited, Array.Empty<SourceSearchHit>());

    [Fact]
    public void Every_name_search_note_reads_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[Nexus rate-limited the name search after 3 of 10 unnamed finds, so the rest are listed as not identified. Try Identify my mods again later.]",
            DiscoveryNameSearch.Note(Result(10, 3, rateLimited: true), auto: false));
        Assert.Equal("[The name search stopped after 4 of 10 unnamed finds; the rest are listed as not identified.]",
            DiscoveryNameSearch.Note(Result(10, 4), auto: false));
        Assert.Equal("[Searched Nexus by name for 50 of 60 unnamed finds; Identify my mods searches more.]",
            DiscoveryNameSearch.Note(Result(60, 50, leftByCap: 10), auto: true));
        Assert.Equal("[Searched Nexus by name for the first 200 of 250 unnamed finds; the rest are listed as not identified.]",
            DiscoveryNameSearch.Note(Result(250, 200, leftByCap: 50), auto: false));
        Assert.Equal("[1 couldn't be searched because Nexus didn't answer in time.]", DiscoveryNameSearch.Note(Result(5, 5, failed: 1), auto: false));
        Assert.Equal("[2 couldn't be searched because Nexus didn't answer in time.]", DiscoveryNameSearch.Note(Result(5, 5, failed: 2), auto: false));
    }

    [Fact]
    public void The_app_shape_twin_reads_the_table_without_the_agent_pin()
    {
        using var _ = Pseudo();
        var root = TestSupport.TempDir("rt-adopt-shape-");
        var game = new GameEntry
        {
            Id = "rt-adopt", GameName = "Read Table", GameRoot = root, Engine = "custom",
            FileExtensions = new[] { "pak" }, GroupingRule = "filename_no_ext",
            ModLocations = new[] { new ModLocation("mods", "Mods", "mods") }, DataDir = Path.Combine(root, "_data"),
        };
        Assert.All(GameShape.Of(game).Notes, n => Assert.StartsWith("[", n));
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

        Assert.Equal(PseudoText.Sentences($"[Declared mod location 'nativePC' does not exist on disk ({Path.GetFullPath(Path.Combine(root, "nativePC"))}).]", "[The game's definition corrected it from 'mods'.]"), notes[0]);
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

/// <summary>The unified identify run's summary sentence under the pseudo table. Touches no manifest state, so it sits
/// outside the serialized ManifestState collection.</summary>
public class IdentifyRunReportReadsTheTableTests
{
    private static IDisposable Pseudo() => new Pair(CoreText.UseTable(new PseudoTable()), new UiCultureScope("de-DE"));

    private sealed class Pair(IDisposable a, IDisposable b) : IDisposable
    {
        public void Dispose() { b.Dispose(); a.Dispose(); }
    }

    [Theory]
    [InlineData(1, "[[Adopted [1 mod].] [Your files were not moved.]]")]
    [InlineData(2, "[[Adopted [2 mods].] [Your files were not moved.]]")]
    public void Identify_adopted_alone_reads_the_table(int n, string expected)
    {
        using var _ = Pseudo();
        Assert.Equal(expected, IdentifyRunReport.Summarize(new IdentifyRunOutcome { Adopted = n }));
    }

    [Theory]
    [InlineData(1, "[Named [1 mod].]")]
    [InlineData(2, "[Named [2 mods].]")]
    public void Identify_named_alone_reads_the_table(int n, string expected)
    {
        using var _ = Pseudo();
        Assert.Equal(expected, IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = n }));
    }

    [Theory]
    [InlineData(1, "[Filled in details for [1 mod].]")]
    [InlineData(2, "[Filled in details for [2 mods].]")]
    public void Identify_filled_alone_reads_the_table(int n, string expected)
    {
        using var _ = Pseudo();
        Assert.Equal(expected, IdentifyRunReport.Summarize(new IdentifyRunOutcome { Filled = n }));
    }

    [Fact]
    public void Identify_two_passes_read_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[[Adopted [1 mod] and named [2 mods].] [Your files were not moved.]]",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Adopted = 1, Named = 2 }));
        Assert.Equal("[Named [2 mods] and filled in details for [1 mod].]",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = 2, Filled = 1 }));
    }

    [Fact]
    public void Identify_three_passes_read_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[[Adopted [2 mods], named [1 mod] and filled in details for [3 mods].] [Your files were not moved.]]",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Adopted = 2, Named = 1, Filled = 3 }));
    }

    [Fact]
    public void Identify_the_fixed_sentences_read_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal("[Nothing was changed.]", IdentifyRunReport.Summarize(new IdentifyRunOutcome()));
        Assert.Equal("[Stopped. Nothing was changed.]",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Stopped = true }));
        Assert.Equal("[[Named [1 mod].] [Stopped early — run it again for the rest.]]",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = 1, Stopped = true }));
        Assert.Equal("Caller's line.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { NothingHappenedLine = "Caller's line." }));
    }

    [Theory]
    [InlineData(1, "[[Named [1 mod].] [1 name match was skipped — that mod was already named earlier in this run.]]")]
    [InlineData(2, "[[Named [1 mod].] [2 name matches were skipped — those mods were already named earlier in this run.]]")]
    public void Identify_dropped_name_matches_read_the_table_in_both_forms(int n, string expected)
    {
        using var _ = Pseudo();
        Assert.Equal(expected, IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = 1, DroppedNameMatches = n }));
    }

    [Fact]
    public void Identify_downloads_notes_read_the_table()
    {
        using var _ = Pseudo();
        Assert.Equal(
            "[Checked the first 40 of 400 archives in that downloads folder — that's the per-run limit on Nexus hash lookups. Point at a smaller folder to check the rest.]",
            IdentifyRunReport.DownloadsFolderNote(400, 40, 3, truncated: true, stopped: false));
        Assert.Equal(
            "[[Checked the first 40 of 400 archives in that downloads folder — that's the per-run limit on Nexus hash lookups. Point at a smaller folder to check the rest.] [None of those matched Nexus.]]",
            IdentifyRunReport.DownloadsFolderNote(400, 40, 0, truncated: true, stopped: false));
        Assert.Equal(
            "[Nothing in that downloads folder matched Nexus — it has to be the ORIGINAL downloaded archives for this game.]",
            IdentifyRunReport.DownloadsFolderNote(12, 12, 0, truncated: false, stopped: false));
    }
}
