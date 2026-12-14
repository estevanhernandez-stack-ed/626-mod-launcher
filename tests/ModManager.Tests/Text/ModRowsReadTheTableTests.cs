using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every sentence a mod row says comes back wrapped: proof it reads CoreStrings, not a
/// literal. Data the caller passes in (a folder, a mod name, a path) is never wrapped on its own, only the sentence
/// around it. Organised by surface: the "also in" line and its tooltip first.</summary>
public class ModRowsReadTheTableTests
{
    private static readonly string[] None = [];
    private static readonly HeldTree[] NoHeld = [];

    private static HeldTree[] Held(HeldReason reason, params string[] trees)
        => trees.Select(t => new HeldTree(t, reason)).ToArray();

    private static T Pseudo<T>(Func<T> build)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        return build();
    }

    // ---- ModTreesText: the "also in" line, its tooltip and the leftover status ----

    [Fact]
    public void Also_has_and_the_moving_tooltip_read_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(["r6/scripts", "r6/tweaks"], NoHeld, None));
        Assert.Equal("[Also has files in r6/scripts, r6/tweaks]", t.Line);
        Assert.Equal("[626 turns these on and off with the mod.]", t.Tooltip);
    }

    [Fact]
    public void Also_off_and_its_tooltip_read_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(None, NoHeld, ["r6/scripts"]));
        Assert.Equal("[Also turned off in r6/scripts]", t.Line);
        Assert.Equal("[626 turned these off with the mod. Turning it on puts them back.]", t.Tooltip);
    }

    [Fact]
    public void The_row_not_moved_tooltip_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(None, Held(HeldReason.RowNotMoved, "r6/scripts"), None));
        Assert.Equal("[Also has files in r6/scripts]", t.Line);
        Assert.Equal("[626 doesn't move this mod's files in these folders. They stay where they are, on or off.]",
            t.Tooltip);
    }

    [Fact]
    public void Held_in_an_unknown_folder_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(None, NoHeld, None, null, new TreeLeftover("disabled-trees/Mod", true)));
        Assert.Equal("[Some files are held in disabled-trees/Mod.]", t.Line);
        Assert.Equal("[626 can't tell which folders these came from.]", t.Tooltip);
    }

    [Fact]
    public void A_folder_626_couldnt_read_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(None, NoHeld, None, null, new TreeLeftover("disabled-trees/Mod", false)));
        Assert.Equal("[626 couldn't read disabled-trees/Mod.]", t.Line);
        Assert.Equal("[626 couldn't check whether this mod's other files are held here.]", t.Tooltip);
    }

    [Fact]
    public void Still_on_alone_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(None, NoHeld, None, ["r6/scripts", "r6/tweaks"]));
        Assert.Equal("[Files in r6/scripts, r6/tweaks are still on.]", t.Line);
        Assert.Equal("[These files didn't move when the mod was turned off. Turn it on and off again to move them.]",
            t.Tooltip);
    }

    [Fact]
    public void Held_plus_still_on_joins_two_bracketed_sentences_with_a_full_stop_between()
    {
        var t = Pseudo(() => ModTreesText.For(None, NoHeld, ["r6/scripts"], ["r6/tweaks"]));
        Assert.Equal("[Also turned off in r6/scripts]. [Files in r6/tweaks are still on.]", t.Line);
        Assert.Equal("[626 turned these off with the mod. Turning it on puts them back.] "
            + "[Files in r6/tweaks didn't move when the mod was turned off. Turn it on and off again to move them.]",
            t.Tooltip);
    }

    [Fact]
    public void Cant_tell_all_and_some_read_the_table()
    {
        var all = Pseudo(() => ModTreesText.For(None, Held(HeldReason.Contested, "a", "b"), None));
        Assert.Equal("[Files in a, b stay where they are: 626 can't tell they belong only to this mod.]", all.Tooltip);

        var some = Pseudo(() => ModTreesText.For(["a"], Held(HeldReason.Protected, "a"), None));
        Assert.Equal("[626 turns these on and off with the mod.] "
            + "[Some files in a stay where they are: 626 can't tell they belong only to this mod.]", some.Tooltip);
    }

    [Fact]
    public void Owned_all_and_some_read_the_table_at_one_and_two_folders()
    {
        var all1 = Pseudo(() => ModTreesText.For(None, Held(HeldReason.OwnedTree, "a"), None));
        Assert.Equal("[Files in a stay where they are: another tool manages that folder.]", all1.Tooltip);

        var all2 = Pseudo(() => ModTreesText.For(None, Held(HeldReason.OwnedTree, "a", "b"), None));
        Assert.Equal("[Files in a, b stay where they are: another tool manages those folders.]", all2.Tooltip);

        var some1 = Pseudo(() => ModTreesText.For(["a"], Held(HeldReason.OwnedTree, "a"), None));
        Assert.Equal("[626 turns these on and off with the mod.] "
            + "[Some files in a stay where they are: another tool manages that folder.]", some1.Tooltip);

        var some2 = Pseudo(() => ModTreesText.For(["a", "b"], Held(HeldReason.OwnedTree, "a", "b"), None));
        Assert.Equal("[626 turns these on and off with the mod.] "
            + "[Some files in a, b stay where they are: another tool manages those folders.]", some2.Tooltip);
    }

    [Fact]
    public void Both_reasons_each_get_their_own_bracketed_sentence()
    {
        var held = Held(HeldReason.Contested, "x").Concat(Held(HeldReason.OwnedTree, "y")).ToArray();
        var t = Pseudo(() => ModTreesText.For(None, held, None));
        Assert.Equal("[Files in x stay where they are: 626 can't tell they belong only to this mod.] "
            + "[Files in y stay where they are: another tool manages that folder.]", t.Tooltip);
    }

    [Fact]
    public void The_held_leftover_on_an_empty_line_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.None.WithHeldLeftover("disabled-trees/Mod"));
        Assert.Equal("[Some files are held in disabled-trees/Mod.]", t.Line);
        Assert.Equal("[626 can't tell which folders these came from.]", t.Tooltip);
    }

    [Fact]
    public void The_held_leftover_after_a_line_reads_the_table()
    {
        var t = Pseudo(() => ModTreesText.For(["r6/scripts"], NoHeld, None).WithHeldLeftover("disabled-trees/Mod"));
        Assert.Equal("[Also has files in r6/scripts]. [Some files are held in disabled-trees/Mod.]", t.Line);
        Assert.Equal("[626 turns these on and off with the mod.] [626 can't tell which folders these came from.]",
            t.Tooltip);
    }

    [Fact]
    public void The_leftover_status_reads_the_table_with_the_name_and_path_unbracketed()
    {
        var held = Pseudo(() => ModTreesText.LeftoverStatus("Cool Mod", new TreeLeftover("disabled-trees/Cool", true)));
        Assert.Equal("[Cool Mod is on, but some of its files are still held in disabled-trees/Cool. "
            + "626 couldn't tell where they go.]", held);

        var unreadable = Pseudo(() => ModTreesText.LeftoverStatus("Cool Mod", new TreeLeftover("disabled-trees/Cool", false)));
        Assert.Equal("[Cool Mod is on, but 626 couldn't read disabled-trees/Cool to check for leftover files.]",
            unreadable);
    }
}
