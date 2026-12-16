namespace ModManager.Tests.Text;

/// <summary>The live switch's order (L8a, Task 11). LanguageSwitch and MainWindow are WinUI types the suite cannot load,
/// so these read the source. They pin the order the Task 9 reviews named; the live smoke is the behavior check.</summary>
public class LanguageSwitchOrderTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string Read(string rel) => File.ReadAllText(Path.Combine(RepoRoot(), rel)).Replace("\r\n", "\n");

    private static string Switch() => Read("src/ModManager.App/Services/LanguageSwitch.cs");

    private static int At(string text, string needle)
    {
        var i = text.IndexOf(needle, StringComparison.Ordinal);
        Assert.True(i >= 0, $"no '{needle}'");
        return i;
    }

    [Fact]
    public void The_switch_never_awaits()
    {
        // The cultures ride an AsyncLocal: an await inside the switch would undo the culture it applies.
        // Code only: the doc comment says "never await".
        var s = System.Text.RegularExpressions.Regex.Replace(Switch(), "//.*", "");
        Assert.DoesNotContain("await ", s);
        Assert.DoesNotContain("async ", s);
    }

    [Fact]
    public void The_bloom_mark_is_read_right_before_the_new_window()
    {
        var s = Switch();
        var mark = At(s, "var bloomMark = Bloom.Mark;");
        var ctor = At(s, "new MainWindow(state)");
        Assert.True(mark < ctor);
        // Only comments and the declaration of the try sit between them.
        var between = s[(mark + "var bloomMark = Bloom.Mark;".Length)..ctor];
        Assert.DoesNotContain("(", between.Replace("try { fresh = ", ""));
        Assert.True(At(s, "Bloom.DetachBefore(bloomMark)") > ctor);
    }

    [Fact]
    public void The_new_window_becomes_the_main_window_before_it_activates()
    {
        var s = Switch();
        Assert.True(At(s, "App.SetMainWindow(fresh);") < At(s, "fresh.Activate();"));
        Assert.True(At(s, "fresh.Activate();") < At(s, "old.CloseForSwap();"));
    }

    [Fact]
    public void A_failed_new_window_is_never_closed()
    {
        // Its Closed handler would release the instance key the old window reclaims.
        var s = Switch();
        var catchAt = At(s, "catch (Exception e)");
        var failure = s[catchAt..At(s, "old.Retire();")];
        Assert.Contains("old.ReclaimTray();", failure);
        Assert.DoesNotContain("fresh.", failure);
        Assert.DoesNotContain("Close(", failure);
        Assert.DoesNotContain("CloseForSwap", failure);
    }

    [Fact]
    public void The_hand_off_is_posted_and_is_the_last_thing_Settings_does()
    {
        var w = Read("src/ModManager.App/MainWindow.xaml.cs");
        var at = At(w, "if (dialog.LanguageChangeRequested)");
        var block = w[at..w.IndexOf("\n        }\n", at, StringComparison.Ordinal)];
        Assert.Contains("DispatcherQueue.TryEnqueue(() => Services.LanguageSwitch.Run(this, requested, previous))", block);
        Assert.Contains("return;", block);
        // Before every other post-close hand-off, so nothing after it touches the disposed view model.
        Assert.True(at < At(w, "if (dialog.ConnectNexusRequested)"));
        Assert.True(at > At(w, "if (dialog.RestoreHappened)"));
    }
    [Fact]
    public void Settings_reopens_only_once_the_window_has_a_root_and_never_after_retire()
    {
        // Found live (Task 11, Step 8): the new window reopened Settings from its first activation, before its content
        // had a XamlRoot, and ContentDialog.ShowAsync threw.
        var w = Read("src/ModManager.App/MainWindow.xaml.cs");
        var gate = w[At(w, "private void ReopenSettingsWhenRooted(int attempt)")..At(w, "private async void OpenSettingsAtLanguage()")];
        Assert.Contains("internal void ReopenSettings() => ReopenSettingsWhenRooted(0);", w);
        Assert.True(At(gate, "if (_retired) return;") < At(gate, "root.XamlRoot is null"));
        Assert.True(At(gate, "root.XamlRoot is null") < At(gate, "OpenSettingsAtLanguage();"));
        // The Loaded hook takes itself off before it does anything else.
        Assert.True(At(gate, "root.Loaded -= OnRootLoaded;") < At(gate, "ReopenSettingsWhenRooted(attempt + 1);"));
        Assert.Contains("attempt >= RootRetries", gate);
        var retireAt = At(w, "internal void Retire()");
        var retire = w[retireAt..w.IndexOf("_hooks.Dispose();", retireAt, StringComparison.Ordinal)];
        Assert.Contains("_retired = true;", retire);
        // Only the gate opens the dialog: no other caller reaches past it.
        Assert.Equal(2, w.Split("OpenSettingsAtLanguage()").Length - 1);
    }
}
