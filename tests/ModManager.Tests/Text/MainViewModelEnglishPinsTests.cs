using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>
/// Pins the English of the main view-models (L5, item 14) that the conversion ledger cannot hold: each plural family and
/// counted phrase, at counts 0, 1, 2 and 21, against the formula the old code used (a "s" suffix chosen by n == 1).
/// </summary>
public class MainViewModelEnglishPinsTests
{
    private static IReadOnlyDictionary<string, string> English()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Catalogs.AppCultures(dir!.FullName)["en-US"];
    }

    private static string Plural(string key, int n, params object[] extra)
    {
        var category = Plurals.Category(CultureInfo.InvariantCulture, n);
        return string.Format(CultureInfo.InvariantCulture, English()[$"{key}_{category}"], [n, .. extra]);
    }

    private static string S(int n) => n == 1 ? "" : "s";

    public static IEnumerable<object[]> Counts() => [[0], [1], [2], [21]];

    [Theory, MemberData(nameof(Counts))]
    public void The_families_that_lead_with_their_count_read_as_before(int n)
    {
        Assert.Equal($"{n} enabled mod{S(n)} may not be co-op-safe.", Plural("MainVm_MpWarning", n));
        Assert.Equal($"(+{n} more pair{S(n)})", Plural("MainVm_ThemeMorePairs", n));
        Assert.Equal($"Detected {n} mod{S(n)} — toggle to enable/disable. Loose-file install, no Mod Engine 2 needed.", Plural("MainVm_Detected", n));
        Assert.Equal($"Backfilled {n} mod{S(n)} from 7 Nexus archives.", Plural("MainVm_Backfilled", n, "7 Nexus archives"));
        Assert.Equal($"Filled in details for {n} mod{S(n)}.", Plural("MainVm_FilledDetails", n));
        Assert.Equal($"Adopted {n} mod{S(n)}. Your files were not moved.", Plural("MainVm_Adopted", n));
        Assert.Equal($"Re-scan done — {n} launch option{S(n)} found.", Plural("MainVm_Rescan", n));
        Assert.Equal($"Re-scan done — {n} launch option{S(n)} found, Mod Engine 2 config linked.", Plural("MainVm_RescanMe2", n));
        Assert.Equal($"Installed {n} save-mod world{S(n)}.", Plural("MainVm_SaveModWorlds", n));
    }

    [Theory, MemberData(nameof(Counts))]
    public void The_counted_phrases_read_as_before(int n)
    {
        Assert.Equal($"{n} variant{S(n)}", Plural("MainVm_VariantCount", n));
        Assert.Equal($"{n} change{S(n)}", Plural("MainVm_ChangeCount", n));
        Assert.Equal($"{n} folder{S(n)}", Plural("MainVm_FolderCount", n));
        Assert.Equal($"{n} mod{S(n)}", Plural("MainVm_ModCount", n));
        Assert.Equal($"{n} update{S(n)}", Plural("MainVm_UpdateCount", n));
        Assert.Equal($"{n} loose mod{S(n)}", Plural("MainVm_LooseModCount", n));
    }

    [Theory, MemberData(nameof(Counts))]
    public void The_set_aside_sentence_agrees_with_its_count(int n)
        => Assert.Equal(
            $"Set {n} mod{S(n)} aside until {(n == 1 ? "it is" : "they are")} updated. Turn {(n == 1 ? "it" : "them")} back on any time.",
            Plural("MainVm_SetAside", n));

    [Theory, MemberData(nameof(Counts))]
    public void The_manual_lua_sentence_agrees_with_its_count(int n)
        => Assert.Equal(
            $"A, B {(n == 1 ? "is a" : "are")} UE4SS Lua mod{S(n)} — install UE4SS first, or drop into ue4ss\\Mods yourself.",
            Plural("MainVm_LuaManual", n, "A, B"));

    [Fact]
    public void The_sentences_that_take_a_counted_phrase_read_as_before()
    {
        var en = English();
        var f = CultureInfo.InvariantCulture;
        Assert.Equal("Uninstalled Faster Ships and 3 variants.", string.Format(f, en["MainVm_UninstalledFamily"], "Faster Ships", "3 variants"));
        Assert.Equal("Back to your Dec 5 setup: 1 change. Launch to check it loads; any mod can be turned back on from its row.",
            string.Format(f, en["MainVm_BackToSetup"], "Dec 5", "1 change"));
        Assert.Equal("Took over 2 folders for Elden Ring — you manage them here now.", string.Format(f, en["MainVm_TookOverGame"], "2 folders", "Elden Ring"));
        Assert.Equal("Refreshed 1 mod, 2 updates available.", string.Format(f, en["MainVm_Refreshed"], "1 mod", "2 updates"));
        Assert.Equal("Identified 2 of 3 loose mods.", string.Format(f, en["MainVm_IdentifiedLoose"], 2, "3 loose mods"));
    }

    [Fact]
    public void The_save_copied_sentence_repeats_the_save_type()
        => Assert.Equal("Copied your Steam save to Game Pass. Your Steam save is untouched; to undo, restore \"snap.zip\" in Saves.",
            string.Format(CultureInfo.InvariantCulture, English()["MainVm_SaveCopied"], "Steam", "Game Pass", "Steam", "snap.zip"));

    [Fact]
    public void The_put_original_sentence_names_the_file_twice()
        => Assert.Equal("Put the game's original a.dll back. Your copy is kept; turn a.dll on to bring it back.",
            string.Format(CultureInfo.InvariantCulture, English()["MainVm_PutOriginalBack"], "a.dll"));

    [Fact]
    public void The_nexus_account_line_keeps_its_tag()
    {
        var en = English();
        Assert.Equal("kit (Premium)", string.Format(CultureInfo.InvariantCulture, en["MainVm_NexusAccountPremium"], "kit"));
        Assert.Equal("kit (Free)", string.Format(CultureInfo.InvariantCulture, en["MainVm_NexusAccountFree"], "kit"));
    }

    [Theory]
    [InlineData("ModRow_MayNeedChip", "MAY NEED UE4SS")]
    [InlineData("ModRow_NeedsChip", "NEEDS UE4SS")]
    public void The_needs_chips_read_as_before(string key, string expected)
        => Assert.Equal(expected, string.Format(CultureInfo.InvariantCulture, English()[key], "UE4SS"));

    [Fact]
    public void The_group_labels_and_chips_read_as_before()
    {
        var en = English();
        Assert.Equal("By source", en["MainVm_GroupBySource"]);
        Assert.Equal("By class", en["MainVm_GroupByClass"]);
        Assert.Equal("By category", en["MainVm_GroupByCategory"]);
        Assert.Equal("WORKS IN MP & SP", en["MainVm_SecWorksInMpSp"]);
        Assert.Equal("SP-ONLY", en["ModRow_BadgeSpOnly"]);
    }
}
