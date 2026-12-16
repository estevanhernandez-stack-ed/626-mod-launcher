using System.Globalization;

using ModManager.Core;

namespace ModManager.Tests.Text;

/// <summary>
/// L6 task 6, the App half: sentences that were built from parts in code are whole keys now. The App cannot run headless,
/// so each branch is pinned two ways. The English is the string the old code produced, and the call site is read from the
/// source so a swapped field or a swapped branch fails here and not on a screen.
/// </summary>
public class WholeSentenceAppPinsTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.App"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static IReadOnlyDictionary<string, string> English() => Catalogs.AppCultures(Root())["en-US"];

    private static string Source(string relative) => File.ReadAllText(Path.Combine(Root(), "src", "ModManager.App", relative));

    private static string Format(string key, params object[] args) => string.Format(CultureInfo.InvariantCulture, English()[key], args);

    // ---------- GameSetupDialog: one whole sentence per field ----------

    public static IEnumerable<object[]> Fields() =>
    [
        ["GameEntry.UserSetFileExtensions", "FileExtensions", "file extensions"],
        ["GameEntry.UserSetGroupingRule", "GroupingRule", "grouping rule"],
        ["GameEntry.UserSetModLocations", "ModFolder", "mod folder"],
        ["GameEntry.UserSetGameRoot", "GameFolder", "game folder"],
        ["GameEntry.FieldGameName", "GameName", "game name"],
        ["GameEntry.FieldEngine", "Engine", "engine"],
        ["GameEntry.FieldSteamAppId", "SteamAppId", "Steam App ID"],
        ["GameEntry.FieldRequiredLauncher", "RequiredLauncher", "required launcher"],
    ];

    [Theory, MemberData(nameof(Fields))]
    public void The_setup_dialog_names_each_field_in_a_whole_update_and_lock_in_sentence(string constant, string suffix, string noun)
    {
        Assert.Equal($"update the {noun}", English()[$"GameSetup_Update{suffix}"]);
        Assert.Equal($"lock in your {noun}, so future definition updates leave it alone", English()[$"GameSetup_LockIn{suffix}"]);

        var cs = Source("GameSetupDialog.xaml.cs");
        Assert.Contains($"{constant} => Loc.Get(\"GameSetup_Update{suffix}\"),", cs);
        Assert.Contains($"{constant} => Loc.Get(\"GameSetup_LockIn{suffix}\"),", cs);
    }

    [Fact]
    public void A_field_with_no_name_of_its_own_reads_as_its_identifier()
    {
        Assert.Equal("update the saveDir", Format("GameSetup_Update", "saveDir"));
        Assert.Equal("lock in your saveDir, so future definition updates leave it alone", Format("GameSetup_LockIn", "saveDir"));
    }

    // ---------- the Nexus catalog, named and unnamed ----------

    [Fact]
    public void The_catalog_dialog_reads_whole_sentences_for_a_named_and_an_unnamed_game()
    {
        Assert.Equal("No Nexus mods found for Elden Ring.", Format("NexusCatalog_NoMods", "Elden Ring"));
        Assert.Equal("No Nexus mods found for this game.", English()["NexusCatalog_NoModsThisGame"]);
        Assert.Equal("Search Nexus for Elden Ring mods.", Format("NexusCatalog_Initial", "Elden Ring"));
        Assert.Equal("Search Nexus for this game's mods.", English()["NexusCatalog_InitialThisGame"]);
        Assert.Equal("Loading Elden Ring mods…", Format("NexusCatalog_Loading", "Elden Ring"));
        Assert.Equal("Loading this game's mods…", English()["NexusCatalog_LoadingThisGame"]);

        var cs = Source("NexusCatalogDialog.xaml.cs");
        Assert.Contains("_gameName is null ? Loc.Get(\"NexusCatalog_NoModsThisGame\") : Loc.Format(\"NexusCatalog_NoMods\", _gameName)", cs);
        Assert.Contains("_gameName is null ? Loc.Get(\"NexusCatalog_InitialThisGame\") : Loc.Format(\"NexusCatalog_Initial\", _gameName)", cs);
        Assert.Contains("_gameName is null ? Loc.Get(\"NexusCatalog_LoadingThisGame\") : Loc.Format(\"NexusCatalog_Loading\", _gameName)", cs);
    }

    [Fact]
    public void The_catalog_view_reads_whole_sentences_for_a_named_and_an_unnamed_game()
    {
        Assert.Equal("BROWSE NEXUS — ELDEN RING", Format("NexusCatalogView_Title", "ELDEN RING"));
        Assert.Equal("BROWSE NEXUS — THIS GAME", English()["NexusCatalogView_TitleThisGame"]);
        Assert.Equal("Loading Elden Ring mods…", Format("NexusCatalogView_Loading", "Elden Ring"));
        Assert.Equal("Loading this game's mods…", English()["NexusCatalogView_LoadingThisGame"]);
        Assert.Equal("No Armor mods found for Elden Ring.", Format("NexusCatalogView_NoCategoryMods", "Armor", "Elden Ring"));
        Assert.Equal("No Armor mods found for this game.", Format("NexusCatalogView_NoCategoryModsThisGame", "Armor"));
        Assert.Equal("No Nexus mods found for Elden Ring.", Format("NexusCatalogView_NoMods", "Elden Ring"));
        Assert.Equal("No Nexus mods found for this game.", English()["NexusCatalogView_NoModsThisGame"]);

        var cs = Source("NexusCatalogView.xaml.cs");
        Assert.Contains("_gameName is null ? Loc.Get(\"NexusCatalogView_TitleThisGame\") : Loc.Format(\"NexusCatalogView_Title\", _gameName.ToUpperInvariant())", cs);
        Assert.Contains("_gameName is null ? Loc.Get(\"NexusCatalogView_LoadingThisGame\") : Loc.Format(\"NexusCatalogView_Loading\", _gameName)", cs);
        Assert.Contains("_gameName is null ? Loc.Format(\"NexusCatalogView_NoCategoryModsThisGame\", c) : Loc.Format(\"NexusCatalogView_NoCategoryMods\", c, _gameName)", cs);
        Assert.Contains("_gameName is null ? Loc.Get(\"NexusCatalogView_NoModsThisGame\") : Loc.Format(\"NexusCatalogView_NoMods\", _gameName)", cs);
    }

    [Fact]
    public void The_window_hands_the_catalog_a_name_or_nothing_never_a_phrase()
    {
        var cs = Source("MainWindow.xaml.cs");
        Assert.Contains("new NexusCatalogDialog(ViewModel, ViewModel.ActiveGame?.Name)", cs);
        Assert.Contains("new NexusCatalogView(ViewModel, ViewModel.ActiveGame?.Name)", cs);
        Assert.DoesNotContain("Main_ThisGame", cs);
    }

    [Fact]
    public void Removing_a_game_reads_a_whole_body_for_a_named_and_an_unnamed_game()
    {
        const string tail = " from the launcher? Your mod files stay on disk — this only stops managing it here. Any disabled mods remain in the launcher's data folder.";
        Assert.Equal("Remove \"Elden Ring\"" + tail, Format("Main_RemoveGameBody", "Elden Ring"));
        Assert.Equal("Remove this game" + tail, English()["Main_RemoveGameBodyThisGame"]);
        Assert.Contains("name is null ? Loc.Get(\"Main_RemoveGameBodyThisGame\") : Loc.Format(\"Main_RemoveGameBody\", name)", Source("MainWindow.xaml.cs"));
    }

    // ---------- the main view-model ----------

    [Theory]
    [InlineData(1, "1 enabled mod may not be co-op-safe.", "_one")]
    [InlineData(3, "3 enabled mods may not be co-op-safe.", "_other")]
    public void The_co_op_warning_is_one_whole_sentence_with_its_own_period(int n, string expected, string form)
    {
        Assert.Equal(expected, Format("MainVm_MpWarning" + form, n));
        Assert.Contains("MpWarning = MpRiskyEnabledCount > 0 ? MpWarningText : null,", Source(Path.Combine("ViewModels", "MainViewModel.cs")));
    }

    [Fact]
    public void The_curseforge_line_is_a_whole_sentence_per_branch()
    {
        Assert.Equal("Matched 2 of 5 on CurseForge.", Format("MainVm_CfMatched", 2, 5));
        Assert.Equal("Matched 2 of 5 on CurseForge, +3 from Vortex/Nexus.", Format("MainVm_CfMatchedVortex", 2, 5, 3));
        Assert.Contains("vortex > 0 ? Loc.Format(\"MainVm_CfMatchedVortex\", matched, total, vortex)", Source(Path.Combine("ViewModels", "MainViewModel.cs")));
    }

    [Theory]
    [InlineData(1, "_one", "launch option found")]
    [InlineData(2, "_other", "launch options found")]
    public void The_rescan_line_is_a_whole_sentence_with_and_without_the_mod_engine_config(int n, string form, string noun)
    {
        Assert.Equal($"Re-scan done — {n} {noun}.", Format("MainVm_Rescan" + form, n));
        Assert.Equal($"Re-scan done — {n} {noun}, Mod Engine 2 config linked.", Format("MainVm_RescanMe2" + form, n));
        var cs = Source(Path.Combine("ViewModels", "MainViewModel.cs"));
        Assert.Contains("var me2 = g?.ModEngineConfig is not null;", cs);
        Assert.Contains(": me2 ? Loc.Plural(\"MainVm_RescanMe2\", found)", cs);
        Assert.Contains(": Loc.Plural(\"MainVm_Rescan\", found));", cs);
    }

    // ---------- Core, read from the App ----------

    [Fact]
    public void The_no_mod_lane_drag_caption_is_the_first_sentence_as_its_own_key()
    {
        Assert.Equal("The launcher doesn't turn mods on or off for this game yet.", ModListEmptyState.NoModLaneCaption);
        Assert.StartsWith(ModListEmptyState.NoModLaneCaption, ModListEmptyState.NoModLane);
        Assert.DoesNotContain("Split('.')", Source("MainWindow.xaml.cs"));
    }
}
