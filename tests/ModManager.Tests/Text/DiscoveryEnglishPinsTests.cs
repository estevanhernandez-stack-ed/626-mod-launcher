using ModManager.Core;
using ModManager.Core.Discovery;
using ModManager.Core.Manifest;
using ModManager.Core.LooseMods;
using ModManager.Plugins.Abstractions;

namespace ModManager.Tests.Text;

/// <summary>
/// Every sentence game shape, stale loaders, the adoption review, the identify run and the name search SHOW a
/// person, pinned in today's English before L2 PR 4 moves them into CoreStrings.resx. Whole-string Equal on each;
/// none may change to pass. A pin that goes red after a conversion is a conversion bug, never a reason to edit it.
///
/// <para>Where a sentence carries a path, the path is the one the shape itself reports for that location (the temp
/// folder is the only part that varies); every word around it is a literal here. Where a sentence carries a date,
/// the file dates are built in the local zone so the day the sentence prints cannot move with the machine.</para>
///
/// <para>The groups follow the plan's later tasks: Shape_ (game shape and its stale-loader notes), then
/// AdoptionReviewText, IdentifyRunReport and DiscoveryNameSearch.</para>
///
/// <para>Not reachable without a src change, and so not pinned here: nothing in the sentences listed in the plan.
/// Two shapes are reachable only in combination (see the report): the loose-root drift and the Mod Engine 2 drift
/// are pinned with the fixtures the live games use, and the scanner drift through the loader row that sits at the
/// game root, because a scanner game's own mods always sit inside a declared location.</para>
/// </summary>
public class DiscoveryEnglishPinsTests
{
    // ---------------------------------------------------------------------------------------------
    // Fixtures
    // ---------------------------------------------------------------------------------------------

    private static readonly DateTime LoaderDate = new DateTime(2025, 3, 10, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
    private static readonly DateTime GameDate = new DateTime(2026, 8, 17, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();

    private static GameEntry Custom(string root, string id = "pin-shape", string modPath = "mods") => new()
    {
        Id = id,
        GameName = "Pin Shape",
        GameRoot = root,
        Engine = "custom",
        FileExtensions = new[] { "pak" },
        GroupingRule = "filename_no_ext",
        ModLocations = new[] { new ModLocation("mods", "Mods", modPath) },
        DataDir = Path.Combine(root, "_data"),
    };

    private static string Put(string root, string rel, DateTime? utc = null, int bytes = 1)
    {
        var p = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, new byte[bytes]);
        if (utc is { } t) File.SetLastWriteTimeUtc(p, t);
        return p;
    }

    private static void HeldMod(GameEntry game, string name)
        => Put(game.DataDir!, $"disabled/{name}/{name}.pak");

    private static string Abs(GameShape shape, int i = 0) => shape.DeclaredLocations[i].Absolute;

    /// <summary>A scanner-lane game with REFramework's proxy and sibling folder at the game root: one loader, and
    /// the only mod the scanner can list is that loader's row, which sits outside the declared folder.</summary>
    internal static (GameEntry Game, string Root) ScannerLoaderGame(bool second = false, bool withExe = false)
    {
        var root = TestSupport.TempDir("pin-shape-scanner-");
        Directory.CreateDirectory(Path.Combine(root, "mods"));
        Put(root, "dinput8.dll", LoaderDate);
        Directory.CreateDirectory(Path.Combine(root, "reframework"));
        if (second)
        {
            Put(root, "dxgi.dll", LoaderDate);
            Directory.CreateDirectory(Path.Combine(root, "reshade-shaders"));
        }
        if (withExe) Put(root, "Pin.exe", GameDate, bytes: 4096);
        return (Custom(root), root);
    }

    private static (GameEntry Game, string Root) FromSoft()
    {
        var root = TestSupport.TempDir("pin-shape-fromsoft-");
        var play = Path.Combine(root, "Game");
        Directory.CreateDirectory(play);
        File.WriteAllText(Path.Combine(play, "eldenring.exe"), "x");
        File.WriteAllText(Path.Combine(play, "dinput8.dll"), "loader");
        Directory.CreateDirectory(Path.Combine(play, "mods"));
        File.WriteAllText(Path.Combine(play, "mods", "SkipTheIntro.dll"), "x");
        var game = new GameEntry
        {
            Id = "pin-elden",
            GameName = "ELDEN RING",
            GameRoot = root,
            Engine = "fromsoft",
            FileExtensions = Array.Empty<string>(),
            GroupingRule = "by_folder",
            ModLocations = new[] { new ModLocation("mods", "mods", "mod") },
            DataDir = Path.Combine(root, "_data"),
        };
        return (game, root);
    }

    // ---------------------------------------------------------------------------------------------
    // Shape: declared and derived locations
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void Shape_a_missing_declared_location_without_a_correction()
    {
        var root = TestSupport.TempDir("pin-shape-missing-");

        var shape = GameShape.Of(Custom(root));

        Assert.Equal(new[]
        {
            $"Declared mod location 'mods' does not exist on disk ({Abs(shape)}).",
            "No mods detected for this game.",
        }, shape.Notes);
    }

    [Fact]
    public void Shape_a_missing_derived_folder()
    {
        var root = TestSupport.TempDir("pin-shape-derived-");
        var win64 = Path.Combine(root, "R5", "Binaries", "Win64");
        Directory.CreateDirectory(win64);
        Directory.CreateDirectory(Path.Combine(root, "R5", "Content", "Paks", "~mods"));
        var game = Custom(root, "pin-derived", "R5/Content/Paks/~mods");
        ModManager.Tests.Discovery.GameShapeTests.WriteUe4ssManifest(game.DataDir!, win64);

        var shape = GameShape.Of(game);

        Assert.Equal(new[]
        {
            $"The launcher's own 'ue4ss-mods' folder is not on disk ({Abs(shape, 1)}) — the registration does not declare it and does not need to.",
            "No mods detected for this game.",
        }, shape.Notes);
    }

    // ---------------------------------------------------------------------------------------------
    // Shape: alignments
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void Shape_no_mods()
    {
        var root = TestSupport.TempDir("pin-shape-nomods-");
        Directory.CreateDirectory(Path.Combine(root, "mods"));

        Assert.Equal(new[] { "No mods detected for this game." }, GameShape.Of(Custom(root)).Notes);
    }

    [Theory]
    [InlineData(1, "1 mod(s) are registered and none is currently placed on disk — every one is switched off and held aside. Not the same as having no mods, and nothing here is missing: enabling any of them puts its files back.")]
    [InlineData(2, "2 mod(s) are registered and none is currently placed on disk — every one is switched off and held aside. Not the same as having no mods, and nothing here is missing: enabling any of them puts its files back.")]
    public void Shape_all_disabled(int mods, string expected)
    {
        var root = TestSupport.TempDir("pin-shape-alldisabled-");
        Directory.CreateDirectory(Path.Combine(root, "mods"));
        var game = Custom(root);
        for (var i = 0; i < mods; i++) HeldMod(game, "held" + i);

        var shape = GameShape.Of(game);

        Assert.Equal(LocationAlignment.AllDisabled, shape.Alignment);
        Assert.Equal(new[] { expected }, shape.Notes);
    }

    [Fact]
    public void Shape_aligned()
    {
        var root = TestSupport.TempDir("pin-shape-aligned-");
        Put(root, "mods/CoolMod.pak");

        var shape = GameShape.Of(Custom(root));

        Assert.Equal(LocationAlignment.Aligned, shape.Alignment);
        Assert.Equal(new[] { "Mods are where the registration says they are." }, shape.Notes);
    }

    [Fact]
    public void Shape_partial_with_one_loader()
    {
        var (game, root) = ScannerLoaderGame();
        Put(root, "mods/CoolMod.pak");

        var shape = GameShape.Of(game);

        Assert.Equal(LocationAlignment.Partial, shape.Alignment);
        Assert.Equal(new[]
        {
            "Loader present: REFramework (dinput8.dll) — sibling mods load from its folder, which the registration does not need to declare.",
            "Some mods are outside every declared location.",
        }, shape.Notes);
    }

    [Fact]
    public void Shape_two_loaders_are_joined_with_a_comma()
    {
        var (game, root) = ScannerLoaderGame(second: true);
        Put(root, "mods/CoolMod.pak");

        var shape = GameShape.Of(game);

        Assert.Equal(2, shape.Loaders.Count);
        Assert.Equal(
            "Loader present: REFramework (dinput8.dll), ReShade (dxgi.dll) — sibling mods load from its folder, which the registration does not need to declare.",
            shape.Notes[0]);
        Assert.Equal(new[] { "REFramework (dinput8.dll)", "ReShade (dxgi.dll)" }, shape.Loaders);
        Assert.Equal("Some mods are outside every declared location.", shape.Notes[1]);
        Assert.Equal(2, shape.Notes.Count);
    }

    // ---------------------------------------------------------------------------------------------
    // Shape: drift, one line per mechanism
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void Shape_drift_through_the_scanner_lane()
    {
        var (game, _) = ScannerLoaderGame();

        var shape = GameShape.Of(game);

        Assert.Equal(ListingMechanism.Scanner, shape.Mechanism);
        Assert.Equal(LocationAlignment.Drifted, shape.Alignment);
        Assert.Equal(new[]
        {
            "Loader present: REFramework (dinput8.dll) — sibling mods load from its folder, which the registration does not need to declare.",
            "No mod is inside a declared location — all 1 file(s) were found by the scanner lane instead. This is drift, not damage: the mods load normally; the registration simply describes a mechanism this install does not use.",
        }, shape.Notes);
    }

    [Fact]
    public void Shape_drift_through_direct_inject_with_the_play_folder_and_a_loader()
    {
        var (game, _) = FromSoft();

        var shape = GameShape.Of(game);

        Assert.Equal(ListingMechanism.DirectInject, shape.Mechanism);
        Assert.Equal(LocationAlignment.Drifted, shape.Alignment);
        Assert.Equal(new[]
        {
            $"Declared mod location 'mod' does not exist on disk ({Abs(shape)}).",
            $"Mods resolve under the play folder '{shape.PlayFolder}', not the game root — paths reported relative to the root will look wrong.",
            "Loader present: DLL mod loader — sibling mods load from its folder, which the registration does not need to declare.",
            "No mod is inside a declared location — all 2 file(s) were found by the direct-inject lane instead. This is drift, not damage: the mods load normally; the registration simply describes a mechanism this install does not use.",
        }, shape.Notes);
        Assert.Equal(new[] { "DLL mod loader" }, shape.Loaders);
    }

    [Fact]
    public void Shape_drift_through_mod_engine_2()
    {
        var root = TestSupport.TempDir("pin-shape-me2-");
        var toml = Put(root, "config.toml");
        File.WriteAllText(toml, "[extension.mod_loader]\nmods = [\n  { enabled = true, name = \"Alpha\", path = \"Alpha\" },\n]\n");
        Directory.CreateDirectory(Path.Combine(root, "Alpha"));
        Directory.CreateDirectory(Path.Combine(root, "mod"));
        var game = new GameEntry
        {
            Id = "pin-me2",
            GameName = "ELDEN RING",
            GameRoot = root,
            Engine = "fromsoft",
            ModEngineConfig = toml,
            FileExtensions = Array.Empty<string>(),
            GroupingRule = "by_folder",
            ModLocations = new[] { new ModLocation("mods", "mods", "mod") },
            DataDir = Path.Combine(root, "_data"),
        };

        var shape = GameShape.Of(game);

        Assert.Equal(ListingMechanism.ModEngine2, shape.Mechanism);
        Assert.Equal(LocationAlignment.Drifted, shape.Alignment);
        Assert.Equal(new[]
        {
            "No mod is inside a declared location — all 1 file(s) were found by the Mod Engine 2 config lane instead. This is drift, not damage: the mods load normally; the registration simply describes a mechanism this install does not use.",
        }, shape.Notes);
    }

    [Fact]
    public void Shape_drift_through_loose_root()
    {
        var root = TestSupport.TempDir("pin-shape-loose-");
        Put(root, "DS2.exe");
        Put(root, "Zipliner_v1.1.asi");
        Directory.CreateDirectory(Path.Combine(root, "mods"));
        var game = new GameEntry
        {
            Id = "pin-decima",
            GameName = "Death Stranding 2",
            GameRoot = root,
            Engine = "decima",
            ModLocations = new[] { new ModLocation("mods", "mods", "mods") },
            DataDir = Path.Combine(root, "_data"),
        };

        var shape = GameShape.Of(game);

        Assert.Equal(ListingMechanism.LooseRoot, shape.Mechanism);
        Assert.Equal(LocationAlignment.Drifted, shape.Alignment);
        Assert.Equal(new[]
        {
            "No mod is inside a declared location — all 1 file(s) were found by the loose-root lane instead. This is drift, not damage: the mods load normally; the registration simply describes a mechanism this install does not use.",
        }, shape.Notes);
    }

    // ---------------------------------------------------------------------------------------------
    // Stale loaders
    // ---------------------------------------------------------------------------------------------

    private static StaleLoaderReport Report(params StaleLoader[] loaders)
        => new(Path.Combine("C:", "games", "Pin", "Pin.exe"), GameDate, loaders);

    [Fact]
    public void StaleLoader_one_with_a_url()
    {
        var sentence = Assert.Single(Report(new StaleLoader("REFramework", Path.Combine("C:", "games", "Pin", "dinput8.dll"), LoaderDate,
            "https://github.com/praydog/REFramework/releases")).Sentences);

        Assert.Equal(
            "REFramework (dinput8.dll, 2025-03-10) is older than the game's executable (Pin.exe, 2026-08-17). "
            + "REFramework usually needs a new release after a game patch; if the game has been patched since you installed it, "
            + "update it before launching (https://github.com/praydog/REFramework/releases).", sentence);
    }

    [Fact]
    public void StaleLoader_one_without_a_url()
    {
        var sentence = Assert.Single(Report(new StaleLoader("Mod Engine 2", Path.Combine("C:", "games", "Pin", "modengine2_launcher.exe"), LoaderDate, null)).Sentences);

        Assert.Equal(
            "Mod Engine 2 (modengine2_launcher.exe, 2025-03-10) is older than the game's executable (Pin.exe, 2026-08-17). "
            + "Mod Engine 2 usually needs a new release after a game patch; if the game has been patched since you installed it, "
            + "update it before launching.", sentence);
    }

    [Fact]
    public void StaleLoader_the_chip_text_joins_the_sentences_with_a_space()
    {
        var report = Report(
            new StaleLoader("A", Path.Combine("C:", "a.dll"), LoaderDate, null),
            new StaleLoader("B", Path.Combine("C:", "b.dll"), LoaderDate, null));

        Assert.Equal(string.Join(" ", report.Sentences), report.Summary(null));
        Assert.Equal(2, report.Sentences.Count);
    }

    [Fact]
    public void StaleLoader_the_shape_note_carries_the_sentence_and_the_checked_suffix()
    {
        var (game, _) = ScannerLoaderGame(withExe: true);

        var unchecked_ = GameShape.Of(game).Notes;
        var stale = unchecked_[1];
        Assert.Equal(
            "REFramework (dinput8.dll, 2025-03-10) is older than the game's executable (Pin.exe, 2026-08-17). "
            + "REFramework usually needs a new release after a game patch; if the game has been patched since you installed it, "
            + "update it before launching (https://github.com/praydog/REFramework/releases).", stale);

        game.LoaderCheckedExeUtc = GameDate;
        var @checked = GameShape.Of(game).Notes;
        Assert.Equal(stale + " The user marked loaders as checked against this build.", @checked[1]);
    }

    // ---------------------------------------------------------------------------------------------
    // AdoptionReviewText
    // ---------------------------------------------------------------------------------------------

    private static AdoptionProposal Proposal(
        DiscoveryKind kind = DiscoveryKind.Signature, AdoptionEvidence evidence = AdoptionEvidence.None,
        string? title = null, string? author = null, AdoptionReach? reach = null,
        string file = "thing.dll", string rel = "mods/thing.dll")
        => new(new DiscoveryCandidate(rel, file, kind), evidence, null, title, author, null) { Reach = reach };

    [Fact]
    public void Adoption_headline_a_loader()
        => Assert.Equal("version.dll — mod loader",
            AdoptionReviewText.Headline(Proposal(DiscoveryKind.ProxyLoader, file: "version.dll")));

    [Fact]
    public void Adoption_headline_downloaded_with_a_title()
        => Assert.Equal("a.zip — Cool Mod (downloaded, not installed)",
            AdoptionReviewText.Headline(Proposal(DiscoveryKind.Archive, AdoptionEvidence.Md5, "Cool Mod", reach: AdoptionReach.NothingToNameYet, file: "a.zip")));

    [Fact]
    public void Adoption_headline_downloaded_without_a_title()
        => Assert.Equal("a.zip — downloaded, not installed",
            AdoptionReviewText.Headline(Proposal(DiscoveryKind.Archive, AdoptionEvidence.None, reach: AdoptionReach.NothingToNameYet, file: "a.zip")));

    [Fact]
    public void Adoption_headline_titled()
        => Assert.Equal("a.pak — Cool Mod",
            AdoptionReviewText.Headline(Proposal(evidence: AdoptionEvidence.NameIndex, title: "Cool Mod", file: "a.pak")));

    [Fact]
    public void Adoption_headline_not_identified()
        => Assert.Equal("a.pak — not identified", AdoptionReviewText.Headline(Proposal(file: "a.pak")));

    [Fact]
    public void Adoption_detail_a_loader()
        => Assert.Equal(
            "Found at mods/version.dll. This is the loader other mods ride on, not a mod itself. Several different loaders ship under this filename, so it can't be named from the file alone.",
            AdoptionReviewText.Detail(Proposal(DiscoveryKind.ProxyLoader, rel: "mods/version.dll")));

    [Fact]
    public void Adoption_detail_a_download()
        => Assert.Equal(
            "Found at dl/a.zip. This is the download, not an installed mod — nothing from it is in the game folder. Adopting names mods that are already installed, so it can't help here. Drop the file on the window to install it, and it'll be listed.",
            AdoptionReviewText.Detail(Proposal(DiscoveryKind.Archive, reach: AdoptionReach.NothingToNameYet, rel: "dl/a.zip")));

    [Fact]
    public void Adoption_detail_already_named()
        => Assert.Equal("Found at mods/a.pak. Already named — nothing to add.",
            AdoptionReviewText.Detail(Proposal(evidence: AdoptionEvidence.Md5, reach: AdoptionReach.AlreadyNamed, rel: "mods/a.pak")));

    [Fact]
    public void Adoption_detail_an_md5_match()
        => Assert.Equal("Matched exactly by file hash. mods/a.pak",
            AdoptionReviewText.Detail(Proposal(evidence: AdoptionEvidence.Md5, rel: "mods/a.pak")));

    [Theory]
    [InlineData(AdoptionEvidence.NameIndex)]
    [InlineData(AdoptionEvidence.NameSearch)]
    public void Adoption_detail_a_name_match_with_an_author(AdoptionEvidence evidence)
        => Assert.Equal("Matched by name · by Yui. mods/a.pak",
            AdoptionReviewText.Detail(Proposal(evidence: evidence, author: "Yui", rel: "mods/a.pak")));

    [Fact]
    public void Adoption_detail_a_name_match_without_an_author()
        => Assert.Equal("Matched by name. mods/a.pak",
            AdoptionReviewText.Detail(Proposal(evidence: AdoptionEvidence.NameIndex, rel: "mods/a.pak")));

    [Fact]
    public void Adoption_detail_the_default()
        => Assert.Equal("Found at mods/a.pak. Adopt it to manage it anyway.",
            AdoptionReviewText.Detail(Proposal(rel: "mods/a.pak")));

    [Fact]
    public void Adoption_the_name_search_says_nothing_with_no_names()
        => Assert.Equal("", AdoptionReviewText.NameSearchAlso(Proposal(title: "Alpha"), new[] { "", " " }));

    [Fact]
    public void Adoption_the_name_search_agrees()
        => Assert.Equal(" The name search agrees.",
            AdoptionReviewText.NameSearchAlso(Proposal(title: "Alpha"), new[] { "alpha", "ALPHA" }));

    [Fact]
    public void Adoption_the_name_search_disagrees_with_one_title()
        => Assert.Equal(" The name search suggested Beta instead; it is listed below if you'd rather use it.",
            AdoptionReviewText.NameSearchAlso(Proposal(title: "Alpha"), new[] { "Beta" }));

    [Fact]
    public void Adoption_the_name_search_disagrees_with_two_titles()
        => Assert.Equal(" The name search suggested Beta, Gamma instead; it is listed below if you'd rather use it.",
            AdoptionReviewText.NameSearchAlso(Proposal(title: "Alpha"), new[] { "Beta", "Gamma" }));

    [Fact]
    public void Adoption_covered_by_an_md5_match()
        => Assert.Equal("Already named by the file-hash match above (a.zip). This applies only if you untick that one.",
            AdoptionReviewText.CoveredNameMatch(Proposal(evidence: AdoptionEvidence.Md5, file: "a.zip")));

    [Fact]
    public void Adoption_covered_by_a_name_match()
        => Assert.Equal("Already named by the match above (a.pak). This applies only if you untick that one.",
            AdoptionReviewText.CoveredNameMatch(Proposal(evidence: AdoptionEvidence.NameSearch, file: "a.pak")));

    // ---------------------------------------------------------------------------------------------
    // IdentifyRunReport
    // ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(1, "Adopted 1 mod. Your files were not moved.")]
    [InlineData(2, "Adopted 2 mods. Your files were not moved.")]
    public void Identify_adopted_alone(int n, string expected)
        => Assert.Equal(expected, IdentifyRunReport.Summarize(new IdentifyRunOutcome { Adopted = n }));

    [Theory]
    [InlineData(1, "Named 1 mod.")]
    [InlineData(2, "Named 2 mods.")]
    public void Identify_named_alone(int n, string expected)
        => Assert.Equal(expected, IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = n }));

    [Theory]
    [InlineData(1, "Filled in details for 1 mod.")]
    [InlineData(2, "Filled in details for 2 mods.")]
    public void Identify_filled_alone(int n, string expected)
        => Assert.Equal(expected, IdentifyRunReport.Summarize(new IdentifyRunOutcome { Filled = n }));

    [Fact]
    public void Identify_two_passes_in_every_pair()
    {
        Assert.Equal("Adopted 1 mod and named 2 mods. Your files were not moved.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Adopted = 1, Named = 2 }));
        Assert.Equal("Adopted 2 mods and filled in details for 1 mod. Your files were not moved.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Adopted = 2, Filled = 1 }));
        Assert.Equal("Named 1 mod and filled in details for 2 mods.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = 1, Filled = 2 }));
    }

    [Fact]
    public void Identify_all_three_passes()
        => Assert.Equal("Adopted 2 mods, named 1 mod and filled in details for 3 mods. Your files were not moved.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Adopted = 2, Named = 1, Filled = 3 }));

    [Fact]
    public void Identify_nothing_happened_without_a_line()
        => Assert.Equal("Nothing was changed.", IdentifyRunReport.Summarize(new IdentifyRunOutcome()));

    [Fact]
    public void Identify_nothing_happened_with_the_callers_line()
        => Assert.Equal("Nothing needed naming.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { NothingHappenedLine = "Nothing needed naming." }));

    [Fact]
    public void Identify_stopped_with_nothing()
        => Assert.Equal("Stopped. Nothing was changed.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Stopped = true, NothingHappenedLine = "Nothing needed naming." }));

    [Fact]
    public void Identify_stopped_with_something()
        => Assert.Equal("Named 1 mod. Stopped early — run it again for the rest.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = 1, Stopped = true }));

    [Fact]
    public void Identify_an_explanation_stands_in_for_the_nothing_line()
        => Assert.Equal("Adoption wrote nothing.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { AdoptionNote = "Adoption wrote nothing." }));

    [Fact]
    public void Identify_dropped_name_matches_at_one()
        => Assert.Equal("Named 1 mod. 1 name match was skipped — that mod was already named earlier in this run.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = 1, DroppedNameMatches = 1 }));

    [Fact]
    public void Identify_dropped_name_matches_at_two()
        => Assert.Equal("Named 1 mod. 2 name matches were skipped — those mods were already named earlier in this run.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = 1, DroppedNameMatches = 2 }));

    [Fact]
    public void Identify_the_identify_note_alone_follows_the_count()
        => Assert.Equal("Named 1 mod. I-note",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = 1, IdentifyNote = "I-note" }));

    [Fact]
    public void Identify_the_downloads_note_alone_follows_the_count()
        => Assert.Equal("Named 1 mod. D-note",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome { Named = 1, DownloadsNote = "D-note" }));

    [Fact]
    public void Identify_the_notes_are_appended_in_order()
        => Assert.Equal(
            "Adopted 1 mod. Your files were not moved. A-note 1 name match was skipped — that mod was already named earlier in this run. I-note D-note N-note Stopped early — run it again for the rest.",
            IdentifyRunReport.Summarize(new IdentifyRunOutcome
            {
                Adopted = 1, DroppedNameMatches = 1, Stopped = true,
                AdoptionNote = "A-note", IdentifyNote = "I-note", DownloadsNote = "D-note", NameSearchNote = "N-note",
            }));

    [Fact]
    public void Identify_downloads_truncated_with_a_match()
        => Assert.Equal(
            "Checked the first 40 of 400 archives in that downloads folder — that's the per-run limit on Nexus hash lookups. Point at a smaller folder to check the rest.",
            IdentifyRunReport.DownloadsFolderNote(400, 40, 3, truncated: true, stopped: false));

    [Fact]
    public void Identify_downloads_truncated_with_no_match()
        => Assert.Equal(
            "Checked the first 40 of 400 archives in that downloads folder — that's the per-run limit on Nexus hash lookups. Point at a smaller folder to check the rest. None of those matched Nexus.",
            IdentifyRunReport.DownloadsFolderNote(400, 40, 0, truncated: true, stopped: false));

    [Fact]
    public void Identify_downloads_untruncated_with_no_match()
        => Assert.Equal(
            "Nothing in that downloads folder matched Nexus — it has to be the ORIGINAL downloaded archives for this game.",
            IdentifyRunReport.DownloadsFolderNote(12, 12, 0, truncated: false, stopped: false));

    [Fact]
    public void Identify_downloads_untruncated_with_a_match_says_nothing()
        => Assert.Null(IdentifyRunReport.DownloadsFolderNote(12, 12, 2, truncated: false, stopped: false));

    [Fact]
    public void Identify_downloads_stopped_says_nothing()
    {
        Assert.Null(IdentifyRunReport.DownloadsFolderNote(400, 40, 0, truncated: true, stopped: true));
        Assert.Null(IdentifyRunReport.DownloadsFolderNote(12, 5, 0, truncated: false, stopped: true));
    }

    // ---------------------------------------------------------------------------------------------
    // DiscoveryNameSearch.Note
    // ---------------------------------------------------------------------------------------------

    private static DiscoveryNameSearchResult Result(
        int worth, int searched, int leftByCap = 0, int failed = 0, bool rateLimited = false)
        => new(Array.Empty<AdoptionProposal>(), worth, searched, 0, leftByCap, failed, rateLimited, Array.Empty<SourceSearchHit>());

    [Fact]
    public void NameSearch_a_complete_run_says_nothing()
        => Assert.Null(DiscoveryNameSearch.Note(Result(worth: 5, searched: 5), auto: true));

    [Fact]
    public void NameSearch_rate_limited()
        => Assert.Equal(
            "Nexus rate-limited the name search after 3 of 10 unnamed finds, so the rest are listed as not identified. Try Identify my mods again later.",
            DiscoveryNameSearch.Note(Result(worth: 10, searched: 3, rateLimited: true), auto: false));

    [Fact]
    public void NameSearch_stopped()
        => Assert.Equal(
            "The name search stopped after 4 of 10 unnamed finds; the rest are listed as not identified.",
            DiscoveryNameSearch.Note(Result(worth: 10, searched: 4), auto: false));

    [Fact]
    public void NameSearch_searched_in_the_auto_sweep()
        => Assert.Equal(
            "Searched Nexus by name for 50 of 60 unnamed finds; Identify my mods searches more.",
            DiscoveryNameSearch.Note(Result(worth: 60, searched: 50, leftByCap: 10), auto: true));

    [Fact]
    public void NameSearch_searched_in_the_requested_run()
        => Assert.Equal(
            "Searched Nexus by name for the first 200 of 250 unnamed finds; the rest are listed as not identified.",
            DiscoveryNameSearch.Note(Result(worth: 250, searched: 200, leftByCap: 50), auto: false));

    [Fact]
    public void NameSearch_failed_at_one()
        => Assert.Equal("1 couldn't be searched because Nexus didn't answer in time.",
            DiscoveryNameSearch.Note(Result(worth: 5, searched: 5, failed: 1), auto: false));

    [Fact]
    public void NameSearch_failed_at_two()
        => Assert.Equal("2 couldn't be searched because Nexus didn't answer in time.",
            DiscoveryNameSearch.Note(Result(worth: 5, searched: 5, failed: 2), auto: false));

    [Fact]
    public void NameSearch_a_cap_note_and_a_failure_note_join_with_a_space()
        => Assert.Equal(
            "Searched Nexus by name for 50 of 60 unnamed finds; Identify my mods searches more. 2 couldn't be searched because Nexus didn't answer in time.",
            DiscoveryNameSearch.Note(Result(worth: 60, searched: 50, leftByCap: 10, failed: 2), auto: true));
}

/// <summary>The two shape sentences that need the game definition to correct a stored path. Mutates the
/// process-global EffectiveManifest, so it joins the serialized ManifestState collection and resets the remote on
/// the way out (the model is GameShapeCorrectedPathTests).</summary>
[Collection("ManifestState")]
public class DiscoveryCorrectedShapeEnglishPinsTests : IDisposable
{
    private const string Id = "pin-shape-corrected";

    public void Dispose() => EffectiveManifest.SetRemote(null);

    private static void FeedSays(string modPath)
        => EffectiveManifest.SetRemote(new GameManifest
        {
            Games = new[]
            {
                new GameManifestEntry
                {
                    Id = Id,
                    Name = "Pin Shape Corrected",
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
        GameName = "Pin Shape Corrected",
        GameRoot = root,
        Engine = "custom",
        FileExtensions = new[] { "pak" },
        GroupingRule = "filename_no_ext",
        ModLocations = new[] { new ModLocation("mods", "Mods", "mods") },
        DataDir = Path.Combine(root, "_data"),
    };

    [Fact]
    public void Shape_a_missing_declared_location_with_a_correction()
    {
        FeedSays("nativePC");
        var root = TestSupport.TempDir("pin-shape-corrected-missing-");

        var shape = GameShape.Of(Game(root));

        Assert.Equal(new[]
        {
            $"Declared mod location 'nativePC' does not exist on disk ({shape.DeclaredLocations[0].Absolute}). The game's definition corrected it from 'mods'.",
            "No mods detected for this game.",
        }, shape.Notes);
    }

    [Theory]
    [InlineData(1, "The registration's own 'mods' folder holds 1 file the launcher no longer reads.")]
    [InlineData(2, "The registration's own 'mods' folder holds 2 files the launcher no longer reads.")]
    public void Shape_leftover_files_in_the_corrected_from_folder(int files, string expected)
    {
        FeedSays("nativePC");
        var root = TestSupport.TempDir("pin-shape-corrected-left-");
        for (var i = 0; i < files; i++)
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(root, "mods")).FullName, $"Old{i}.pak"), "x");

        var shape = GameShape.Of(Game(root));

        Assert.Equal(new[]
        {
            expected,
            $"Declared mod location 'nativePC' does not exist on disk ({shape.DeclaredLocations[0].Absolute}). The game's definition corrected it from 'mods'.",
            "No mods detected for this game.",
        }, shape.Notes);
    }
}
