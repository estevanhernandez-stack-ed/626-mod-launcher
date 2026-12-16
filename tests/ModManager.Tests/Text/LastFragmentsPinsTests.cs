using System.Globalization;
using System.Text.RegularExpressions;

using ModManager.Core;
using ModManager.Core.Transport;

namespace ModManager.Tests.Text;

/// <summary>
/// L6 task 6, round 2: the last sentences built from parts. A reason that fills a "{0}: {1}" slot ends in its own period, so
/// the code adds nothing and trims nothing. The status line joins whole sentences. The held-backup sentences are one key per
/// shape, so the verb agrees with the count. The App cannot run headless, so each App branch is pinned against the table and
/// against the call site read from the source.
/// </summary>
public class LastFragmentsPinsTests
{
    private const string Dash = "\u2014";

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.App"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static IReadOnlyDictionary<string, string> App() => Catalogs.AppCultures(Root())["en-US"];
    private static IReadOnlyDictionary<string, string> Core() => Catalogs.CoreCultures(Root())["en-US"];
    private static string AppSource(string relative) => File.ReadAllText(Path.Combine(Root(), "src", "ModManager.App", relative));
    private static string AppFormat(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture, App()[key], args);

    // ---------- a reason fills a "{0}: {1}" slot, so it ends in a period ----------

    /// <summary>Keys whose text fills the reason slot of a whole sentence, or is shown after a colon.</summary>
    public static IEnumerable<object[]> ReasonKeys() =>
    [
        ["Scanner_EnableManagedElsewhere"], ["Scanner_EnableNoMeta"], ["Scanner_EnableEmptyMeta"], ["Scanner_EnableTargetOwned"],
        ["Scanner_EnableFilesRemain"], ["PatchDay_SnapshotNotWritten"],
        ["RestorePoint_NameNotPlain"], ["RestorePoint_GameNotFound"], ["RestorePoint_ResetUnfinished"],
        ["RestorePoint_DriveUnavailable"], ["RestorePoint_IdNotUsable"], ["RestorePoint_AlreadyExists"],
        // The restore warnings' "{3}" slot takes these too, beside the Scanner reasons.
        ["Engine_Reason_PathOutsideDataFolder"], ["Engine_Reason_CopyMissing"], ["Engine_Reason_CopyDamaged"],
        ["Engine_Reason_CouldntPutBack"], ["Engine_Reason_AlreadyOnDifferentCopy"], ["Engine_Reason_DifferentCopy"],
        ["Engine_Reason_BanRiskLeftOff"], ["Engine_Reason_SomeFilesDidntComeBack"], ["Engine_Reason_DidntComeBackOn"],
        // The Plugins.txt reasons fill the same slot. PluginsTxtError ends in a foreign message and is left out.
        ["Engine_Reason_PluginsTxtCopyMissing"], ["Engine_Reason_PluginsTxtNotSupported"], ["Engine_Reason_PluginsTxtMismatch"],
        ["Engine_Reason_PluginsTxtNoAdd"],
    ];

    [Theory, MemberData(nameof(ReasonKeys))]
    public void A_reason_that_fills_a_slot_ends_in_a_period(string key)
        => Assert.EndsWith(".", Core()[key]);

    [Fact]
    public void Every_save_mod_reason_ends_in_a_period()
    {
        var reasons = Core().Where(kv => Regex.IsMatch(kv.Key, "^(SaveMod|SaveWrite|SaveModFlow|SaveModInstaller)_")).ToList();
        Assert.NotEmpty(reasons);
        Assert.All(reasons, kv => Assert.True(kv.Value.TrimEnd().EndsWith('.') || kv.Value.TrimEnd().EndsWith('!') || kv.Value.TrimEnd().EndsWith('?'), kv.Key));
    }

    /// <summary>
    /// A keyed exception's message reaches <c>ErrorRemedy.Describe</c>, which joins it to the try-again sentence as it is.
    /// So every key a keyed exception throws ends in a period (or in ".)", the period of a sentence that ends in a
    /// parenthesis). Two kinds are exempt, and each says why.
    /// </summary>
    private static readonly HashSet<string> EndsInAForeignMessage = new(StringComparer.Ordinal)
    {
        // The last hole is the inner exception's own message, shown as it is: the key adds no period of its own.
        "Scanner_EnableFailed", "Scanner_DisableFailed", "ToolRegistry_ReadFailed", "ToolRegistry_Malformed",
        "Scanner_ProfileApplyFailed",
    };

    private static readonly HashSet<string> ClauseInsideAnotherSentence = new(StringComparer.Ordinal)
    {
        // Embedded through CoreTextArg.MessageOf inside the parentheses of a restore warning, never shown on its own.
        "Engine_ChecksumAfterCopyBack", "Engine_ChecksumIntoRestorePoint", "Engine_UncopyableName", "Remainder_ChecksumAfterCopy",
    };

    private static bool EndsAsASentence(string v)
    {
        var t = v.TrimEnd();
        return t.EndsWith('.') || t.EndsWith(".)") || t.EndsWith('?') || t.EndsWith('!');
    }

    [Fact]
    public void Every_key_a_keyed_exception_throws_ends_in_a_period()
    {
        var core = Core();
        var thrown = new SortedSet<string>(StringComparer.Ordinal);
        var rx = new Regex("Exception(?:\\.Plural)?\\(\\s*\"([A-Za-z0-9]+_[A-Za-z0-9_]+)\"");
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root(), "src", "ModManager.Core"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
            foreach (Match m in rx.Matches(File.ReadAllText(file))) thrown.Add(m.Groups[1].Value);
        }
        Assert.True(thrown.Count > 50, "the scan found the thrown keys");

        var bad = new List<string>();
        foreach (var key in thrown.Where(k => !EndsInAForeignMessage.Contains(k) && !ClauseInsideAnotherSentence.Contains(k)))
        {
            foreach (var k in new[] { key, key + "_one", key + "_other" })
                if (core.TryGetValue(k, out var v) && !EndsAsASentence(v)) bad.Add($"{k} = {v}");
        }
        Assert.Empty(bad);
    }

    // ---------- the App's reason slots add and trim nothing ----------

    [Fact]
    public void The_turn_on_failed_and_still_off_sentences_show_the_reason_as_it_is()
    {
        Assert.Equal("626 couldn't turn on Skyrim.esm: managed by another tool.", AppFormat("MainVm_TurnOnFailed", "Skyrim.esm", "managed by another tool."));
        Assert.Equal("Cool Mod is still off: managed by another tool.", AppFormat("MainVm_StillOff", "Cool Mod", "managed by another tool."));

        var cs = AppSource(Path.Combine("ViewModels", "MainViewModel.cs"));
        Assert.Contains("Loc.Format(\"MainVm_TurnOnFailed\", master, outcome.Reason)", cs);
        // L8a: the status composer captures locals, so the reason is copied as it is, then shown as it is.
        Assert.Contains("var reason = outcome.Reason;", cs);
        Assert.Contains("Loc.Format(\"MainVm_StillOff\", modName, reason)", cs);
        Assert.Contains("Loc.Format(\"MainVm_NameError\", Path.GetFileName(v.SourcePath), v.Reason)", cs);
        Assert.DoesNotContain("TrimEnd('.')", cs);
    }

    [Fact]
    public void The_restore_point_failed_sentence_shows_the_stored_error_as_it_is()
    {
        Assert.Equal("Couldn't save a restore point: disk full.", string.Format(CultureInfo.InvariantCulture, Core()["PatchDay_RestorePointFailed"], "disk full."));
        var strip = File.ReadAllText(Path.Combine(Root(), "src", "ModManager.Core", "GameStateStrip.cs"));
        Assert.DoesNotContain("TrimEnd('.')", strip);
    }

    [Fact]
    public void The_error_remedy_joins_a_failure_message_to_the_try_again_sentence_as_it_is()
    {
        var src = File.ReadAllText(Path.Combine(Root(), "src", "ModManager.Core", "ErrorRemedy.cs"));
        Assert.DoesNotContain("Sentence(e.Message)", src);
        Assert.DoesNotContain("private static string Sentence(", src);
        Assert.Equal("Couldn't read tools.json: boom. If it keeps happening, try again after a Refresh.",
            ErrorRemedy.Describe(new ModManager.Core.Text.CoreIOException("ToolRegistry_ReadFailed", ["boom."])));
    }

    // ---------- the drop status line joins whole sentences ----------

    [Fact]
    public void The_drop_counts_and_identified_sentences_are_whole_and_end_in_one_period()
    {
        Assert.Equal("Updated 0, added 2, skipped 1.", AppFormat("MainVm_DropCounts", 0, 2, 1));
        Assert.Equal($"Updated 1, added 2, skipped 1 {Dash} old versions kept, revert anytime.", AppFormat("MainVm_DropCountsKept", 1, 2, 1));
        Assert.Equal("Identified 3 on CurseForge.", AppFormat("MainVm_DropIdentifiedCf", 3));
        Assert.Equal("Identified 2 on Nexus.", AppFormat("MainVm_DropIdentifiedNexus", 2));
        Assert.Equal("Identified 3 on CurseForge, 2 on Nexus.", AppFormat("MainVm_DropIdentifiedBoth", 3, 2));
        Assert.Equal($"Heads up: this mod needs UE4SS {Dash} get it at github.com.", AppFormat("MainVm_DepHint", "UE4SS", "github.com"));
        Assert.False(App().ContainsKey("MainVm_DropCountsLower"));
        Assert.False(App().ContainsKey("MainVm_DropKept"));
    }

    [Fact]
    public void The_status_line_is_joined_with_the_sentence_join_and_not_a_literal()
    {
        var cs = AppSource(Path.Combine("ViewModels", "MainViewModel.cs"));
        Assert.DoesNotContain("string.Join(\". \"", cs);
        Assert.Contains("ShowFixedStatus(CoreText.Sentences([.. statusParts]));", cs);
        Assert.Contains("ShowFixedStatus(CoreText.Sentences([.. frameworkOutcome.StatusParts]));", cs);
        Assert.Contains("CoreText.Sentences(DropCountsSentence(", cs);
        Assert.Contains("(> 0, > 0) => Loc.Format(\"MainVm_DropIdentifiedBoth\", curseForge, nexus),", cs);
        Assert.Contains("updated > 0 ? Loc.Format(\"MainVm_DropCountsKept\"", cs);
    }

    [Theory]
    [InlineData("MainVm_SaveModWorlds_one"), InlineData("MainVm_SaveModWorlds_other"), InlineData("MainVm_SaveNotInstalled")]
    [InlineData("MainVm_LuaInstalled"), InlineData("MainVm_LuaManual_one"), InlineData("MainVm_LuaManual_other")]
    [InlineData("MainVm_ToolInstalled"), InlineData("MainVm_FrameworkSkipped"), InlineData("MainVm_FrameworkInstalled_one")]
    [InlineData("MainVm_FrameworkInstalled_other"), InlineData("MainVm_ArchiveSkipped")]
    public void A_status_part_is_a_whole_sentence_with_its_own_period(string key)
        => Assert.EndsWith(".", App()[key]);

    // ---------- the held-backup sentences: one whole key per shape ----------

    private static HeldGame H(int mods, int saves) => new("g", "G", "p", 4_000_000_000, saves > 0, mods, saves, null);

    private static string Detail(HeldGame h) => PendingRestore.StripDetail(h);

    [Fact]
    public void The_held_backup_strip_sentence_agrees_with_the_count_in_every_shape()
    {
        const string Tail = $"from an earlier backup";
        Assert.Equal($"Settings {Tail} are waiting for this game {Dash} nothing is put back until you say so.", Detail(H(0, 0)));
        Assert.Equal($"1 mod file {Tail} is waiting for this game {Dash} nothing is put back until you say so.", Detail(H(1, 0)));
        Assert.Equal($"12 mod files {Tail} are waiting for this game {Dash} nothing is put back until you say so.", Detail(H(12, 0)));
        Assert.Equal($"1 save file {Tail} is waiting for this game {Dash} nothing is put back until you say so.", Detail(H(0, 1)));
        Assert.Equal($"79 save files {Tail} are waiting for this game {Dash} nothing is put back until you say so.", Detail(H(0, 79)));
        Assert.Equal($"12 mod files and 79 save files {Tail} are waiting for this game {Dash} nothing is put back until you say so.", Detail(H(12, 79)));
        Assert.Equal($"1 mod file and 1 save file {Tail} are waiting for this game {Dash} nothing is put back until you say so.", Detail(H(1, 1)));
        Assert.DoesNotContain("GB", Detail(H(12, 79)));
    }

    [Fact]
    public void The_held_backup_strip_chip_carries_the_whole_sentence_unchanged()
    {
        var sentence = $"1 mod file from an earlier backup is waiting for this game {Dash} nothing is put back until you say so.";
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions { HeldBackup = sentence }));
        Assert.Equal("backup-waiting", chip.Id);
        Assert.Equal(sentence, chip.Detail);
    }

    [Theory]
    [InlineData("Settings", 0, 0)]
    [InlineData("Mods", 1, 0)]
    [InlineData("Saves", 0, 1)]
    [InlineData("Both", 1, 1)]
    public void The_shape_of_a_held_backup_is_named_by_what_it_carries(string shape, int mods, int saves)
        => Assert.Equal(shape, PendingRestore.Shape(H(mods, saves)).ToString());

    private const string AllTail = "into this install. Your saves are snapshotted first, and mods are added over what is there rather than clearing it \u2014 nothing is deleted.";
    private const string HeldTail = "for this game. Its mods and settings will be put back, added over what is there rather than clearing it. Its saves stay held: this game's saves sync to EA's cloud, so the launcher doesn't write into them yet.";

    [Fact]
    public void The_put_back_dialog_reads_one_whole_sentence_per_shape()
    {
        var a = App();
        Assert.Equal($"Settings will be put back {AllTail}", a["Main_PutBackAllSettings"]);
        Assert.Equal($"{{0:N0}} mod file will be put back {AllTail}", a["Main_PutBackAllMods_one"]);
        Assert.Equal($"{{0:N0}} mod files will be put back {AllTail}", a["Main_PutBackAllMods_other"]);
        Assert.Equal($"{{0:N0}} save file will be put back {AllTail}", a["Main_PutBackAllSaves_one"]);
        Assert.Equal($"{{0:N0}} save files will be put back {AllTail}", a["Main_PutBackAllSaves_other"]);
        Assert.Equal($"{{0}} and {{1}} will be put back {AllTail}", a["Main_PutBackAllBoth"]);

        Assert.Equal($"Settings are held {HeldTail}", a["Main_PutBackSavesHeldSettings"]);
        Assert.Equal($"{{0:N0}} mod file is held {HeldTail}", a["Main_PutBackSavesHeldMods_one"]);
        Assert.Equal($"{{0:N0}} mod files are held {HeldTail}", a["Main_PutBackSavesHeldMods_other"]);
        Assert.Equal($"{{0:N0}} save file is held {HeldTail}", a["Main_PutBackSavesHeldSaves_one"]);
        Assert.Equal($"{{0:N0}} save files are held {HeldTail}", a["Main_PutBackSavesHeldSaves_other"]);
        Assert.Equal($"{{0}} and {{1}} are held {HeldTail}", a["Main_PutBackSavesHeldBoth"]);

        foreach (var gone in new[] { "Main_PutBackAll", "Main_PutBackSavesHeld" }) Assert.False(a.ContainsKey(gone), gone);
    }

    [Fact]
    public void The_put_back_dialog_picks_its_sentence_by_shape_at_the_call_site()
    {
        var cs = AppSource("MainWindow.xaml.cs");
        foreach (var stem in new[] { "Main_PutBackAll", "Main_PutBackSavesHeld" })
        {
            Assert.Contains($"PendingRestore.Shape(held) switch", cs);
            Assert.Contains($"HeldShape.Settings => Loc.Get(\"{stem}Settings\"),", cs);
            Assert.Contains($"HeldShape.Mods => Loc.Plural(\"{stem}Mods\", held.ModFileCount),", cs);
            Assert.Contains($"HeldShape.Saves => Loc.Plural(\"{stem}Saves\", held.SaveFileCount),", cs);
            Assert.Contains($"HeldShape.Both => Loc.Format(\"{stem}Both\", PendingRestore.ModFilesPhrase(held), PendingRestore.SaveFilesPhrase(held)),", cs);
        }
        var vm = AppSource(Path.Combine("ViewModels", "MainViewModel.cs"));
        Assert.Contains("PendingRestore.StripDetail(h)", vm);
    }

    [Fact]
    public void The_identify_summary_is_one_whole_sentence_per_combination_of_passes()
    {
        static string S(int a, int n, int f) => ModManager.Core.Discovery.IdentifyRunReport.Summarize(new ModManager.Core.Discovery.IdentifyRunOutcome { Adopted = a, Named = n, Filled = f });
        Assert.StartsWith("Adopted 1 mod and filled in details for 2 mods.", S(1, 0, 2));
        Assert.StartsWith("Named 2 mods and filled in details for 1 mod.", S(0, 2, 1));
        Assert.StartsWith("Adopted 2 mods, named 1 mod and filled in details for 3 mods.", S(2, 1, 3));
        Assert.Equal("Named 1 mod.", S(0, 1, 0));
        Assert.False(Core().ContainsKey("Identify_Did_Two"));
    }

    // ---------- the App's thrown keys end in a period too ----------

    private static readonly HashSet<string> AppEndsInClauseList = new(StringComparer.Ordinal)
    {
        // The last hole is a list of "{mod}: {reason}" clauses, and each reason is a Core reason that ends in its own period.
        "MainVm_ApplyFailed",
    };

    [Fact]
    public void Every_key_the_App_throws_ends_in_a_period()
    {
        var app = App();
        var rx = new Regex("throw new [A-Za-z]+Exception\\(\\s*Loc\\.(?:Get|Format|Plural)\\(\\s*\"([A-Za-z0-9]+_[A-Za-z0-9_]+)\"");
        var thrown = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root(), "src", "ModManager.App"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
            foreach (Match m in rx.Matches(File.ReadAllText(file))) thrown.Add(m.Groups[1].Value);
        }
        Assert.True(thrown.Count >= 8, "the scan found the App's thrown keys");
        var bad = new List<string>();
        foreach (var key in thrown.Where(k => !AppEndsInClauseList.Contains(k)))
            foreach (var k in new[] { key, key + "_one", key + "_other" })
                if (app.TryGetValue(k, out var v) && !EndsAsASentence(v)) bad.Add($"{k} = {v}");
        Assert.Empty(bad);
    }

    // ---------- the load-order reasons keep their own punctuation ----------

    [Fact]
    public void A_load_order_failure_shows_its_message_as_it_is_inside_the_parentheses()
    {
        var undo = new ModManager.Core.LoadOrderUndoResult(0, [], [("a.pak", "disk full.")], false);
        Assert.Contains("a.pak (disk full.)", undo.Describe());
        var src = File.ReadAllText(Path.Combine(Root(), "src", "ModManager.Core", "LoadOrderSupport.cs"));
        Assert.DoesNotContain("TrimEnd('.')", src);
    }

    [Fact]
    public void Remove_game_asks_about_this_game_without_quotes()
    {
        Assert.StartsWith("Remove this game from the launcher?", App()["Main_RemoveGameBodyThisGame"]);
    }
}
