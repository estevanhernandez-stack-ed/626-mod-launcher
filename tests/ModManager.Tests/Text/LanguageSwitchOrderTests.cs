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
        var mark = At(s, "bloomMark = Bloom.Mark;");
        var ctor = At(s, "new MainWindow(state)");
        Assert.True(mark < ctor);
        // Only comments and the declaration of the try sit between them.
        var between = s[(mark + "bloomMark = Bloom.Mark;".Length)..ctor];
        Assert.DoesNotContain("(", between.Replace("try { fresh = ", ""));
        Assert.True(At(s, "Bloom.DetachBefore(bloomMark)") > ctor);
    }

    [Fact]
    public void The_language_and_the_table_change_before_the_new_window_builds()
    {
        var s = Switch();
        var ctor = At(s, "new MainWindow(state)");
        Assert.True(At(s, "LanguageApply.Apply(decision.Tag);") < ctor);
        Assert.True(At(s, "Loc.Reset();") < ctor);
    }

    [Fact]
    public void The_state_is_captured_first_and_every_step_that_changes_something_can_roll_back()
    {
        // Review M1: CaptureState only reads, so it runs before anything changes. Apply, Loc.Reset and ReleaseTray sit in
        // the same try as the constructor, so one rollback covers them all.
        var s = Switch();
        var capture = At(s, "var state = old.CaptureState();");
        var tryAt = s.IndexOf("try\n", capture, StringComparison.Ordinal);
        Assert.True(tryAt > capture);
        Assert.True(capture < At(s, "LanguageApply.Apply(decision.Tag);"));
        Assert.True(tryAt < At(s, "LanguageApply.Apply(decision.Tag);"));
        Assert.True(At(s, "LanguageApply.Apply(decision.Tag);") < At(s, "old.ReleaseTray();"));
        Assert.True(At(s, "old.ReleaseTray();") < At(s, "new MainWindow(state)"));
        var firstCatch = s.IndexOf("catch (Exception e)", tryAt, StringComparison.Ordinal);
        Assert.True(At(s, "new MainWindow(state)") < firstCatch);
        Assert.Contains("RollBack(", s[firstCatch..s.IndexOf("return;", firstCatch, StringComparison.Ordinal)]);
    }

    [Fact]
    public void The_new_window_activates_before_the_old_one_retires()
    {
        // Review M2: Retire and DetachBefore wait for a successful Activate, so a failed Activate can still hand back a
        // whole old window. SetMainWindow comes first: activation's attach path reads App.MainWindow.
        var s = Switch();
        Assert.True(At(s, "App.SetMainWindow(fresh);") < At(s, "fresh.Activate();"));
        Assert.True(At(s, "fresh.Activate();") < At(s, "old.Retire();"));
        Assert.True(At(s, "old.Retire();") < At(s, "Bloom.DetachBefore(bloomMark)"));
        Assert.True(At(s, "old.Retire();") < At(s, "old.CloseForSwap();"));
    }

    [Fact]
    public void Every_failure_writes_the_old_setting_back_and_never_closes_a_window_that_holds_the_key()
    {
        // Controller ruling on review I1: a failed switch puts the old language back on disk too, so a language that
        // breaks the window build cannot break every later launch.
        var s = Switch();
        var rollback = s[At(s, "private static void RollBack(")..];
        Assert.Contains("SetLanguage(previousSetting)", rollback);
        Assert.Contains("LanguageApply.Apply(before)", rollback);
        Assert.Contains("old.ReclaimTray()", rollback);
        Assert.Contains("App.SetMainWindow(old)", rollback);
        // The Activate arm takes the fresh window apart: tray, handlers and blooms. Retire sets _swapping, so closing it
        // releases no key.
        var activateCatch = s.IndexOf("catch (Exception e)", At(s, "fresh.Activate();"), StringComparison.Ordinal);
        var arm = s[activateCatch..s.IndexOf("return;", activateCatch, StringComparison.Ordinal)];
        Assert.True(At(arm, "fresh.ReleaseTray()") < At(arm, "fresh.Retire()"));
        Assert.True(At(arm, "fresh.Retire()") < At(arm, "fresh.CloseForSwap()"));
        // Re-review N2: each step in its own try, so a throw in one never skips the close.
        foreach (var step in new[] { "try { fresh.ReleaseTray(); }", "try { fresh.Retire(); }", "try { fresh.CloseForSwap(); }" })
            Assert.Contains(step, arm);
        Assert.Contains("Bloom.DetachFrom(bloomMark)", arm);
        Assert.Contains("RollBack(", arm);
        // The constructor arm never touches the half-built window.
        var ctorCatch = s.IndexOf("catch (Exception e)", At(s, "new MainWindow(state)"), StringComparison.Ordinal);
        Assert.DoesNotContain("fresh.", s[ctorCatch..s.IndexOf("return;", ctorCatch, StringComparison.Ordinal)]);
        // A hand-off that cannot be posted writes it back too.
        var w = Read("src/ModManager.App/MainWindow.xaml.cs");
        var handOff = w[At(w, "if (dialog.LanguageChangeRequested)")..At(w, "if (dialog.ConnectNexusRequested)")];
        Assert.Contains("appSettings.SetLanguage(previous)", handOff);
    }

    [Fact]
    public void The_hand_off_is_posted_and_is_the_last_thing_Settings_does()
    {
        var w = Read("src/ModManager.App/MainWindow.xaml.cs");
        var at = At(w, "if (dialog.LanguageChangeRequested)");
        var block = w[at..w.IndexOf("\n        }\n", at, StringComparison.Ordinal)];
        Assert.Contains("DispatcherQueue.TryEnqueue(() => Services.LanguageSwitch.Run(this, requested, previous))", block);
        Assert.Contains("return;", block);
        // Review M3: the guard is cleared before the post, so a Busy or WriteOnly reopen is never swallowed by it.
        Assert.True(At(block, "_settingsOpen = false;") < At(block, "DispatcherQueue.TryEnqueue("));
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
    [Fact]
    public void A_reopen_lands_on_the_language_row()
    {
        // Final review I1: ShowSettingsAsync dropped focusLanguage, so every reopen opened Settings at the top.
        var w = Read("src/ModManager.App/MainWindow.xaml.cs");
        var showAt = At(w, "private async Task ShowSettingsAsync(bool focusLanguage = false)");
        var show = w[showAt..w.IndexOf("await dialog.ShowAsync();", showAt, StringComparison.Ordinal)];
        Assert.Contains("new SettingsDialog(hwnd, avatars, themes, appSettings, ViewModel, focusLanguage)", show);
        Assert.DoesNotContain("SettingsDialog takes it in Task 10", w);
    }

    [Fact]
    public void A_failed_switch_reopens_Settings_last()
    {
        // Final review M1: a failed switch is not silent. Settings comes back on the Language row with the old language.
        var s = Switch();
        var rollback = s[At(s, "private static void RollBack(")..];
        Assert.True(At(rollback, "SetLanguage(previousSetting)") < At(rollback, "old.ReopenSettings()"));
    }

    [Fact]
    public void A_constructor_that_throws_closes_its_own_window_without_the_key()
    {
        // Final review M2: a constructed window nobody closes may keep the process alive. _swapping first, so the close
        // releases no key; the close in its own try, so the rethrow still happens.
        var w = Read("src/ModManager.App/MainWindow.xaml.cs");
        var catchAt = At(w, "// A constructor that fails takes back what it hooked");
        var arm = w[catchAt..w.IndexOf("throw;", catchAt, StringComparison.Ordinal)];
        Assert.True(At(arm, "_swapping = true;") < At(arm, "try { Close(); }"));
    }
}
