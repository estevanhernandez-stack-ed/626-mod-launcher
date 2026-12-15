using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>L8a Task 7, fix round 1: a load-order line over reasons Core already composed is fixed as a whole (I2), a bulk
/// refusal's reason follows the language of the moment (M2), and the status line has no public way past the fences
/// (M3, M5).</summary>
public class StatusRound1Tests
{
    private static readonly LoadOrderSupport Renames = new(LoadOrderMechanism.PrefixRename, null);

    private static string App(string rel)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core"))) dir = dir.Parent;
        return File.ReadAllText(Path.Combine(dir!.FullName, "src", "ModManager.App", rel));
    }

    [Fact]
    public void An_apply_holds_composed_reasons_only_when_it_says_one()
    {
        Assert.False(new LoadOrderApplyResult(Renames, 3, [], true).HoldsComposedReasons);
        Assert.False(new LoadOrderApplyResult(Renames, 0, [], false).HoldsComposedReasons);
        Assert.True(new LoadOrderApplyResult(Renames, 2, [("Mod", "a reason")], true).HoldsComposedReasons);
        Assert.True(new LoadOrderApplyResult(new LoadOrderSupport(LoadOrderMechanism.NotSupported, "a reason"), 0, [], false).HoldsComposedReasons);
        Assert.True(new LoadOrderApplyResult(Renames, 0, [], false, Refusal: "refused").HoldsComposedReasons);
    }

    [Fact]
    public void An_undo_holds_composed_reasons_only_when_a_rename_failed()
    {
        var taken = new LoadOrderUndoItem("mods", "0010__A.pak", "A.pak", ["mods"], Collision: true);
        Assert.False(new LoadOrderUndoResult(2, [], [], true).HoldsComposedReasons);
        Assert.False(new LoadOrderUndoResult(0, [taken], [], false).HoldsComposedReasons); // WhyLeft composes when read
        Assert.True(new LoadOrderUndoResult(1, [], [("0010__A.pak", "denied")], false).HoldsComposedReasons);
    }

    [Fact]
    public void The_load_order_lines_are_fixed_when_they_hold_a_composed_reason()
    {
        var vm = App(Path.Combine("ViewModels", "MainViewModel.cs"));
        Assert.Contains("if (result.HoldsComposedReasons) ShowFixedStatus(result.Describe());", vm);
        Assert.Contains("else SetStatus(() => result.Describe());", vm);
        Assert.Contains("status = result.HoldsComposedReasons ? HeldText.Fixed(result.Describe()) : HeldText.From(() => result.Describe());", vm);
        Assert.DoesNotContain("status = () => result.Describe();", vm);
    }

    [Fact]
    public void A_bulk_refusal_reason_follows_the_language_of_the_moment()
    {
        var refusal = new ModToggle.BulkRefusal("Some Mod", new CoreInvalidOperationException("LibraryCheck_LaunchStale", ["ELDEN RING"]));
        var english = refusal.Error;
        using (CoreText.UseTable(new PseudoTable()))
        using (new UiCultureScope("de-DE"))
        {
            Assert.StartsWith("[", refusal.Error);
            Assert.NotEqual(english, refusal.Error);
        }
        Assert.Equal(english, refusal.Error);
    }

    [Fact]
    public void The_status_line_has_no_public_way_past_the_fences()
    {
        var vm = App(Path.Combine("ViewModels", "MainViewModel.cs"));
        Assert.DoesNotContain("public void ShowStatus(", vm);
        Assert.Contains("private void ShowStatus(HeldText held)", vm);
    }

    [Fact]
    public void The_framework_uninstall_line_is_said_after_the_reload()
    {
        var panel = App(Path.Combine("Tools", "ToolsPanel.xaml.cs"));
        Assert.Contains("await ViewModel.RefreshThenSayFixedAsync(ViewModel.UninstallFramework(m.FrameworkId));", panel);
        Assert.DoesNotContain("ViewModel.ShowFixedStatus(ViewModel.UninstallFramework(", panel);
    }
}
