using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English a person reads from the mod uninstall refusals and the held-folder sentences, pinned in full
/// (L2 PR 2a, Task 5), then proved to read the table.</summary>
public class ModToggleUninstallTextTests
{
    private static Mod Row(string name, Action<Mod>? set = null)
    {
        var m = new Mod { Name = name, Location = "mods", Enabled = true, Files = new List<string>() };
        set?.Invoke(m);
        return m;
    }

    private static UninstallPreview Several(params UninstallHeldFolder[] held)
        => new(new[] { new UninstallPreviewMod("A", ["A.archive"]), new UninstallPreviewMod("B", ["B.archive"]) }, held);

    // ---------- the refusals ----------

    [Fact]
    public void The_loose_files_refusal_reads_in_full()
    {
        foreach (var lane in new[] { ListingMechanism.DirectInject, ListingMechanism.LooseRoot })
        {
            var why = ModUninstall.Refusal(lane, Row("Loose Thing"))!;
            Assert.Equal(UninstallBlock.LooseFiles, why.Kind);
            Assert.Equal("\"Loose Thing\" is loose files in the game folder, which 626 never deletes. Turn it off instead "
                         + "(its files move aside and can come back), or remove them by hand.", why.Message);
        }
    }

    [Fact]
    public void The_managed_by_another_tool_refusal_reads_in_full()
    {
        var why = ModUninstall.Refusal(ListingMechanism.ModEngine2, Row("Vortex Thing", m => m.ReadOnly = true))!;
        Assert.Equal(UninstallBlock.ManagedByAnotherTool, why.Kind);
        Assert.Equal("\"Vortex Thing\" is managed by another tool. Uninstall it there.", why.Message);
    }

    [Fact]
    public void The_loader_or_library_refusal_reads_in_full()
    {
        var why = ModUninstall.Refusal(ListingMechanism.ModEngine2, Row("Some Loader", m => m.Class = "library"))!;
        Assert.Equal(UninstallBlock.NotAnInstalledMod, why.Kind);
        Assert.Equal("\"Some Loader\" is a loader or shared library 626 lists alongside your mods, not an installed mod. "
                     + "Turn it off instead.", why.Message);
    }

    // ---------- the held sentence: the branches no existing pin reaches ----------

    [Fact]
    public void An_unreadable_folder_for_several_mods_says_them()
        => Assert.Equal(@"626 couldn't read D:\d\disabled-trees\A to see what it's holding for them; anything there will be deleted too.",
            Several(new UninstallHeldFolder("A", @"D:\d\disabled-trees\A", Array.Empty<string>(), true)).HeldSentence());

    // ---------- the left-behind message ----------

    [Fact]
    public void The_left_behind_message_reads_for_one_two_and_three_mods()
    {
        Assert.Equal(@"A was uninstalled, but 626 couldn't delete everything it was holding for it in D:\h\A. "
                     + "Close anything using those files and delete the folder, or try again.",
            HeldFolderLeftException.MessageFor(new[] { ("A", @"D:\h\A") }));
        Assert.Equal(@"A and B were uninstalled, but 626 couldn't delete everything it was holding for them in D:\h\A and D:\h\B. "
                     + "Close anything using those files and delete the folders, or try again.",
            HeldFolderLeftException.MessageFor(new[] { ("A", @"D:\h\A"), ("B", @"D:\h\B") }));
        Assert.Equal(@"A, B and C were uninstalled, but 626 couldn't delete everything it was holding for them in D:\h\A, D:\h\B and D:\h\C. "
                     + "Close anything using those files and delete the folders, or try again.",
            HeldFolderLeftException.MessageFor(new[] { ("A", @"D:\h\A"), ("B", @"D:\h\B"), ("C", @"D:\h\C") }));
    }

    [Fact]
    public void The_left_behind_exception_is_still_caught_by_its_own_type_and_as_an_IOException()
    {
        var inner = new IOException("in use");
        var thrown = new HeldFolderLeftException(new[] { ("A", @"D:\h\A"), ("B", @"D:\h\B") }, new[] { @"D:\h\C" }, inner);

        HeldFolderLeftException? byType = null;
        try { throw thrown; } catch (HeldFolderLeftException e) { byType = e; }
        Assert.Same(thrown, byType);

        IOException? asIo = null;
        try { throw thrown; } catch (IOException e) { asIo = e; }
        Assert.Same(thrown, asIo);

        Assert.Equal(new[] { @"D:\h\A", @"D:\h\B" }, byType!.Left);
        Assert.Equal(new[] { @"D:\h\C" }, byType.Deleted);
        Assert.Same(inner, byType.InnerException);
        Assert.Equal(HeldFolderLeftException.MessageFor(new[] { ("A", @"D:\h\A"), ("B", @"D:\h\B") }), byType.Message);
    }

    // ---------- reads the table ----------

    [Fact]
    public void The_three_refusals_read_the_table()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        Assert.Equal("[\"X\" is loose files in the game folder, which 626 never deletes. Turn it off instead (its files move aside and can come back), or remove them by hand.]",
            ModUninstall.Refusal(ListingMechanism.LooseRoot, Row("X"))!.Message);
        Assert.Equal("[\"X\" is managed by another tool. Uninstall it there.]",
            ModUninstall.Refusal(ListingMechanism.ModEngine2, Row("X", m => m.ReadOnly = true))!.Message);
        Assert.Equal("[\"X\" is a loader or shared library 626 lists alongside your mods, not an installed mod. Turn it off instead.]",
            ModUninstall.Refusal(ListingMechanism.ModEngine2, Row("X", m => m.Class = "library"))!.Message);
    }

    [Fact]
    public void The_no_name_refusal_reads_the_table_and_logs_English()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var e = Assert.ThrowsAny<InvalidOperationException>(() => ModUninstall.RunAll(null!, [Row(" ")]));

        Assert.Equal("[626 can't uninstall a mod with no name. Nothing was deleted.]", e.Message);
        Assert.Equal("626 can't uninstall a mod with no name. Nothing was deleted.", CoreTextLog.English(e));
    }

    [Fact]
    public void The_held_sentences_read_the_table_for_one_mod_and_for_several()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var one = new UninstallPreview([new UninstallPreviewMod("A", ["A.archive"])], [
            new UninstallHeldFolder("A", @"D:\h\A", ["r6/scripts"], false),
            new UninstallHeldFolder("A", @"D:\h\B", [], false),
            new UninstallHeldFolder("A", @"D:\h\C", [], true)]);
        Assert.Equal(PseudoText.Sentences(@"[626 is also holding some of its files in r6/scripts, and will delete those too.]",
                     @"[626 is also holding files for it in D:\h\B and will delete those too.]",
                     @"[626 couldn't read D:\h\C to see what it's holding for it; anything there will be deleted too.]"), one.HeldSentence());

        var many = Several(
            new UninstallHeldFolder("A", @"D:\h\A", ["r6/scripts"], false),
            new UninstallHeldFolder("A", @"D:\h\B", [], false),
            new UninstallHeldFolder("B", @"D:\h\C", [], true));
        Assert.Equal(PseudoText.Sentences(@"[626 is also holding some of their files in r6/scripts, and will delete those too.]",
                     @"[626 is also holding files for them in D:\h\B and will delete those too.]",
                     @"[626 couldn't read D:\h\C to see what it's holding for them; anything there will be deleted too.]"), many.HeldSentence());
    }

    [Fact]
    public void The_left_behind_exception_reads_the_table_and_logs_English()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var one = new HeldFolderLeftException([("A", @"D:\h\A")], [], null);
        Assert.Equal(@"[A was uninstalled, but 626 couldn't delete everything it was holding for it in D:\h\A. Close anything using those files and delete the folder, or try again.]", one.Message);
        Assert.Equal(@"A was uninstalled, but 626 couldn't delete everything it was holding for it in D:\h\A. Close anything using those files and delete the folder, or try again.", CoreTextLog.English(one));
        Assert.Equal("ModUninstall_Left_one", one.TextKey);

        var two = new HeldFolderLeftException([("A", @"D:\h\A"), ("B", @"D:\h\B")], [], null);
        Assert.StartsWith("[[A and B] were uninstalled,", two.Message);
        Assert.StartsWith("A and B were uninstalled,", CoreTextLog.English(two));
        Assert.Equal("ModUninstall_Left_other", two.TextKey);
    }

    [Fact]
    public void The_collision_refusal_reads_the_table_and_logs_English()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var e = new HeldCopyCollisionException("ModToggle_GameFileInTheWay", ["Mod", "regulation.bin", @"D:\h"]);

        Assert.StartsWith("[Couldn't turn \"Mod\" back on: regulation.bin in the game folder", e.Message);
        Assert.StartsWith("Couldn't turn \"Mod\" back on: regulation.bin in the game folder", CoreTextLog.English(e));
        Assert.Equal("ModToggle_GameFileInTheWay", e.TextKey);
        Assert.IsAssignableFrom<InvalidOperationException>(e);
        // The log line carries the real key, never an empty "[]".
        Assert.Contains("[ModToggle_GameFileInTheWay]", CoreTextLog.Describe(e));
        Assert.DoesNotContain("[]", CoreTextLog.Describe(e));
    }

    // A table whose language has a distinct "few" and "many": proves the real count reaches the plural rule.
    private sealed class RussianLikeTable : ITextTable
    {
        public bool HasCulture(System.Globalization.CultureInfo culture) => culture.TwoLetterISOLanguageName == "ru";
        public string? Get(string key, System.Globalization.CultureInfo culture)
            => key.StartsWith("ModUninstall_HeldTrees_") ? key.Split('_')[^1].ToUpperInvariant() + " {1}"
             : key.StartsWith("ModUninstall_Left_") ? key.Split('_')[^1].ToUpperInvariant() + " {1}|{2}"
             : CoreText.DefaultTable.Get(key, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static UninstallPreview Count(int mods)
        => new(Enumerable.Range(0, mods).Select(i => new UninstallPreviewMod("M" + i, ["f"])).ToArray(),
               [new UninstallHeldFolder("M0", @"D:\h\M0", ["r6/scripts"], false)]);

    [Fact]
    public void The_held_sentence_picks_its_form_from_the_real_count()
    {
        using var _c = new UiCultureScope("ru-RU");
        using var _t = CoreText.UseTable(new RussianLikeTable());

        Assert.Equal("MANY r6/scripts", Count(5).HeldSentence());
        Assert.Equal("FEW r6/scripts", Count(2).HeldSentence());
        Assert.Equal("ONE r6/scripts", Count(1).HeldSentence());
        Assert.Equal("ONE r6/scripts", Count(21).HeldSentence());
    }

    [Fact]
    public void The_left_behind_message_picks_its_form_from_the_real_count()
    {
        using var _c = new UiCultureScope("ru-RU");
        using var _t = CoreText.UseTable(new RussianLikeTable());

        string Msg(int n) => HeldFolderLeftException.MessageFor(Enumerable.Range(0, n).Select(i => ("M" + i, "P" + i)).ToArray());
        Assert.StartsWith("MANY ", Msg(5));
        Assert.StartsWith("FEW ", Msg(3));
        Assert.StartsWith("ONE ", Msg(1));
    }
}
