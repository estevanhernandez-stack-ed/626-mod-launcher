using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The launch sentences and labels, pinned whole in English before PR 7b moves any of them into the table.
/// Tests run under the invariant culture (CultureTestEnvironment), so the English table and these literals are the same.
/// The labels are data (games.json, restore points, the library check's fingerprint), so they are pinned again under a
/// pseudo table and a German UI culture: they must never follow the language.</summary>
public class LaunchEnglishPinsTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-launchpins-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private const string Elden = "1245620";
    private const string Ac8 = "2288340";

    // --- LaunchOptions --------------------------------------------------------------------------------

    [Fact]
    public void Elden_Ring_option_title_and_detail_are_pinned_whole()
    {
        var o = Assert.Single(LaunchOptions.For(Elden));   // tests build FULL, so the anti-cheat toggle is present

        Assert.Equal("Online vs offline mode (anti-cheat)", o.Title);
        Assert.Equal(
            "EasyAntiCheat blocks file-based Elden Ring mods. The trade: anti-cheat ON means official online multiplayer works "
            + "but mods don't load; anti-cheat OFF means Play launches in offline mode with mods loaded. Seamless Co-op is its "
            + "own path \u2014 it ships a bypass and runs its own multiplayer, so Seamless works either way. Fully reversible.",
            o.Detail);
    }

    [Fact]
    public void Ac8_option_title_and_detail_are_pinned_whole()
    {
        var o = Assert.Single(LaunchOptions.For(Ac8));

        Assert.Equal("Play modded (offline, no anti-cheat)", o.Title);
        Assert.Equal(
            "Starts ACE COMBAT 8 directly, offline, so UE4SS mods load. EasyAntiCheat doesn't run, so stay out of online modes "
            + "while modded. Play vanilla sets the mod loader aside and starts the game through Steam with anti-cheat, for online play.",
            o.Detail);
    }

    // --- LaunchVerification ---------------------------------------------------------------------------

    private static readonly DateTime Launch = new(2026, 8, 18, 15, 29, 0, DateTimeKind.Utc);
    // Mid-day UTC on the 14th: the local date is the 14th in every US zone, and in every zone from UTC-11 to UTC+11.
    private static readonly DateTime StaleWritten = new(2026, 8, 14, 12, 0, 0, DateTimeKind.Utc);

    private static LoaderEvidence Ev(string name, string[]? loaded = null, DateTime? log = null)
        => new(name, new[] { "UE4SS.dll" }, loaded ?? Array.Empty<string>(), log);

    [Fact]
    public void Loaded_detail_is_pinned_whole()
        => Assert.Equal("UE4SS is loaded in the game (UE4SS.dll).",
            LaunchVerification.For(Launch, Ev("UE4SS", loaded: new[] { @"C:\game\Binaries\Win64\UE4SS.dll" })).Detail);

    [Fact]
    public void Wrote_log_detail_is_pinned_whole()
        => Assert.Equal("UE4SS wrote its log during this launch.",
            LaunchVerification.For(Launch, Ev("UE4SS", log: Launch)).Detail);

    [Fact]
    public void Stale_log_detail_is_pinned_whole_with_the_date_as_month_then_day()
    {
        var o = LaunchVerification.For(Launch, Ev("UE4SS", log: StaleWritten));

        Assert.Equal(LoadVerdict.DidNotRun, o.Verdict);
        Assert.Equal("UE4SS did not load \u2014 the last time it ran was Aug 14.", o.Detail);
    }

    [Theory]
    [InlineData("de-DE", "14. Aug.")]
    [InlineData("zh-Hans", "8月14日")]
    public void Stale_log_date_follows_the_formatting_culture(string culture, string date)
    {
        var was = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(culture);
            Assert.Contains($"the last time it ran was {date}", LaunchVerification.For(Launch, Ev("UE4SS", log: StaleWritten)).Detail);
            Assert.Contains($"the last time it ran was {date}", LaunchVerification.For(Launch, Ev(" ", log: StaleWritten)).Detail);
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = was; }
    }

    [Fact]
    public void Not_among_open_files_detail_is_pinned_whole()
        => Assert.Equal("UE4SS did not load \u2014 it is not among the files the game has open.",
            LaunchVerification.For(Launch, Ev("UE4SS", loaded: new[] { @"C:\game\other.dll" })).Detail);

    [Fact]
    public void Unknown_detail_is_pinned_whole()
        => Assert.Equal("Whether UE4SS loaded could not be determined.", LaunchVerification.For(Launch, Ev("UE4SS")).Detail);

    [Fact]
    public void A_blank_name_reads_this_loader_in_each_sentence()
    {
        Assert.Equal("This loader is loaded in the game (UE4SS.dll).",
            LaunchVerification.For(Launch, Ev(" ", loaded: new[] { @"C:\game\UE4SS.dll" })).Detail);
        Assert.Equal("This loader wrote its log during this launch.", LaunchVerification.For(Launch, Ev("", log: Launch)).Detail);
        Assert.Equal("This loader did not load \u2014 the last time it ran was Aug 14.",
            LaunchVerification.For(Launch, Ev(" ", log: StaleWritten)).Detail);
        Assert.Equal("This loader did not load \u2014 it is not among the files the game has open.",
            LaunchVerification.For(Launch, Ev(" ", loaded: new[] { @"C:\game\other.dll" })).Detail);
        Assert.Equal("Whether this loader loaded could not be determined.", LaunchVerification.For(Launch, Ev(" ")).Detail);
    }

    [Fact]
    public void Summarize_with_one_failed_loader_is_the_head_then_its_detail()
    {
        var failed = LaunchVerification.For(Launch, Ev("UE4SS", loaded: new[] { @"C:\game\other.dll" }));
        var ran = new LoaderOutcome("ReShade", LoadVerdict.Ran, "ReShade wrote its log during this launch.");

        Assert.Equal("ELDEN RING started. UE4SS did not load \u2014 it is not among the files the game has open.",
            LaunchVerification.Summarize("ELDEN RING", new[] { ran, failed }));
    }

    [Theory]
    [InlineData(1, "ELDEN RING started, and its loader loaded.")]
    [InlineData(2, "ELDEN RING started, and all 2 loaders loaded.")]
    [InlineData(21, "ELDEN RING started, and all 21 loaders loaded.")]
    public void Summarize_when_every_loader_ran_counts_them(int count, string expected)
    {
        var all = Enumerable.Range(0, count).Select(i => new LoaderOutcome($"L{i}", LoadVerdict.Ran, "x")).ToList();

        Assert.Equal(expected, LaunchVerification.Summarize("ELDEN RING", all));
    }

    // --- LaunchStatus and LongOperationSlot -----------------------------------------------------------

    [Fact]
    public void Launch_status_without_mods_and_no_label_is_pinned_whole()
    {
        Assert.Equal("Launched ELDEN RING without mods.", LaunchStatus.Launched("ELDEN RING", null, LaunchMode.Vanilla));
        Assert.Equal("Launched ELDEN RING without mods.", LaunchStatus.Launched("ELDEN RING", "  ", LaunchMode.Vanilla));
    }

    [Fact]
    public void Launch_status_with_mods_and_through_a_label_is_pinned_whole()
    {
        Assert.Equal("Launched ELDEN RING with mods.", LaunchStatus.Launched("ELDEN RING", null, LaunchMode.Modded));
        Assert.Equal("Launched ELDEN RING with mods, through Play (Seamless Co-op).",
            LaunchStatus.Launched("ELDEN RING", " Play (Seamless Co-op) ", LaunchMode.Modded));
        Assert.Equal("Launched ELDEN RING without mods, through Play vanilla (Steam).",
            LaunchStatus.Launched("ELDEN RING", " Play vanilla (Steam) ", LaunchMode.Vanilla));
    }

    [Fact]
    public void A_refusal_names_the_holder_when_it_has_a_name()
    {
        var slot = new LongOperationSlot();
        slot.TryClaim("Identify");

        Assert.Equal("Identify is already running \u2014 let it finish, or press Stop.", slot.RefusalMessage);
    }

    [Fact]
    public void A_refusal_with_no_holder_name_says_another_operation()
    {
        var slot = new LongOperationSlot();
        slot.TryClaim("");

        Assert.Equal("Another operation is already running \u2014 let it finish, or press Stop.", slot.RefusalMessage);
    }

    // --- Launch-target labels: data, English under every culture --------------------------------------

    private string Dir(params string[] parts)
    {
        var p = Path.Combine(new[] { _root }.Concat(parts).ToArray());
        Directory.CreateDirectory(p);
        return p;
    }

    private string EldenFixture()
    {
        var root = Dir("er");
        File.WriteAllText(Path.Combine(Dir("er", "ModEngine"), ModEngine2.LauncherExe), "exe");
        File.WriteAllText(Path.Combine(Dir("er", "Game"), "ersc_launcher.exe"), "exe");
        return root;
    }

    private string Ac8Fixture()
    {
        var root = Dir("ac8");
        File.WriteAllText(Path.Combine(Dir("ac8", "Game", "Binaries", "Win64"), "AceCombat8.exe"), "exe");
        return root;
    }

    private static readonly string[] EldenLabels = { "Play with mods (Mod Engine 2)", "Play (Seamless Co-op)", "Play vanilla (Steam)" };
    private static readonly string[] Ac8Labels = { "Play modded (offline, no anti-cheat)", "Play vanilla (Steam)" };

    private void AssertDetectedLabelsAreEnglish()
    {
        Assert.Equal(EldenLabels, LaunchScan.Detect(EldenFixture(), "fromsoft", Elden).Targets.Select(t => t.Label));
        Assert.Equal(Ac8Labels, LaunchScan.Detect(Ac8Fixture(), "ue-pak", Ac8).Targets.Select(t => t.Label));
    }

    private static void AssertPickerLabelsAreEnglish()
    {
        var withUrl = new GameEntry { Id = "a", GameName = "A", LaunchUrl = "steam://rungameid/1" };
        var withId = new GameEntry { Id = "b", GameName = "B", SteamAppId = "2" };
        var withExe = new GameEntry { Id = "c", GameName = "C", LaunchExe = @"C:\game\game.exe" };

        Assert.Equal("Play vanilla", LaunchTargetPicker.Pick(withUrl, LaunchMode.Vanilla, false)!.Label);
        Assert.Equal("Play vanilla (Steam)", LaunchTargetPicker.Pick(withId, LaunchMode.Vanilla, false)!.Label);
        Assert.Equal("Play vanilla", LaunchTargetPicker.Pick(withExe, LaunchMode.Vanilla, false)!.Label);
    }

    [Fact]
    public void Detected_labels_are_English()
        => AssertDetectedLabelsAreEnglish();

    [Fact]
    public void Picker_labels_are_English()
        => AssertPickerLabelsAreEnglish();

    [Fact]
    public void Detected_and_picker_labels_stay_English_under_the_pseudo_table_and_a_German_UI()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        AssertDetectedLabelsAreEnglish();
        AssertPickerLabelsAreEnglish();
    }

    // --- Review Focus 1: a language change, then the library check ------------------------------------

    private static IReadOnlyList<LibraryFinding> Check(GameEntry g)
        => LibraryChecker.Find(new GameRegistry { Games = { g } }, Array.Empty<GameManifestEntry>(), Array.Empty<InstalledGame>());

    private GameEntry RegisteredElden() => GameRegistration.Redetected(new GameEntry
    {
        Id = "elden-ring", GameName = "ELDEN RING", Engine = "fromsoft", GameRoot = EldenFixture(), SteamAppId = Elden,
    });

    [Fact]
    public void A_game_registered_in_English_raises_no_launch_stale_under_the_pseudo_table()
    {
        var game = RegisteredElden();
        Assert.Equal(EldenLabels, game.LaunchTargets.Select(t => t.Label));
        Assert.DoesNotContain(Check(game), f => f.Kind == LibraryFindingKinds.LaunchStale);   // control: quiet in English

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.DoesNotContain(Check(game), f => f.Kind == LibraryFindingKinds.LaunchStale);
    }

    [Fact]
    public void A_skips_fingerprint_is_the_same_under_the_pseudo_table()
    {
        // A stale game: it was registered before Seamless was installed, so the check offers the new launch targets.
        var root = Dir("er2");
        File.WriteAllText(Path.Combine(Dir("er2", "ModEngine"), ModEngine2.LauncherExe), "exe");
        var game = GameRegistration.Redetected(new GameEntry
        {
            Id = "elden-ring", GameName = "ELDEN RING", Engine = "fromsoft", GameRoot = root, SteamAppId = Elden,
        });
        File.WriteAllText(Path.Combine(Dir("er2", "Game"), "ersc_launcher.exe"), "exe");

        var english = Assert.Single(Check(game), f => f.Kind == LibraryFindingKinds.LaunchStale);
        Assert.Contains("Play (Seamless Co-op)", english.Fingerprint);

        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        var pseudo = Assert.Single(Check(game), f => f.Kind == LibraryFindingKinds.LaunchStale);
        Assert.Equal(english.Fingerprint, pseudo.Fingerprint);
    }
}
