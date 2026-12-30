using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>A language switch builds a new main window that carries the old one's state, and the old window retires
/// (L8a, Task 9). The window, the record and the view models are WinUI types the suite cannot load, so these read the
/// source: every carried field is put back, the retiring window takes back what it hooked, and a swap leaves the
/// relaunch key and the tray to the new window.</summary>
public class WindowCarryTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string Read(string rel) => File.ReadAllText(Path.Combine(RepoRoot(), rel));

    private static string Window() => Read("src/ModManager.App/MainWindow.xaml.cs");

    // The body of the first method whose signature line contains <paramref name="signature"/>, braces matched.
    private static string Body(string text, string signature)
    {
        var at = text.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(at >= 0, $"no '{signature}'");
        var open = text.IndexOf('{', at);
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return text[(open + 1)..i];
        }
        throw new InvalidOperationException($"unbalanced body after '{signature}'");
    }

    private static List<string> RecordFields()
    {
        var record = Read("src/ModManager.App/WindowState.cs");
        var m = Regex.Match(record, @"record WindowState\((?<p>[^;]*)\);", RegexOptions.Singleline);
        Assert.True(m.Success, "no WindowState record");
        return [.. m.Groups["p"].Value.Split(',').Select(p => p.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1])];
    }

    [Fact]
    public void The_record_carries_the_spec_fields()
        => Assert.Equal(
            ["Bounds", "Maximized", "View", "ModFilterText", "LibrarySearch", "SourceFilter", "TierFilter", "BanRiskOnly",
             "ActiveMode", "LoadOrderMode", "Grouping", "ChipsGameId", "ExpandedChip", "DismissedChips",
             "SuppressOwnedToggleWarning", "Status", "CheckMessage", "CheckUndoMessage", "ReopenSettings"],
            RecordFields());

    [Fact]
    public void Every_carried_field_is_put_back()
    {
        var text = Window();
        var used = Body(text, "private async Task AttachCarriedAsync(WindowState s)") + Body(text, "private void ApplyBounds(WindowState s)");
        var dropped = RecordFields().Where(f => !Regex.IsMatch(used, $@"\bs\.{f}\b")).ToList();
        Assert.True(dropped.Count == 0, $"carried but never put back: {string.Join(", ", dropped)}");
    }

    [Fact]
    public void The_status_goes_back_last_and_a_fixed_one_is_dropped()
    {
        var attach = Body(Window(), "private async Task AttachCarriedAsync(WindowState s)");
        var inTry = Body(attach, "try").Trim();
        Assert.EndsWith("ViewModel.CarryStatus(s.Status);", inTry);
        var carry = Body(Read("src/ModManager.App/ViewModels/MainViewModel.cs"), "internal void CarryStatus(HeldText carried)");
        Assert.Contains("carried.Recompose() is { } again", carry);
        Assert.Contains("ShowStatus(again)", carry);
    }

    [Fact]
    public void The_check_messages_and_filters_go_back_through_the_library_view_model()
    {
        var attach = Body(Window(), "private async Task AttachCarriedAsync(WindowState s)");
        Assert.Contains("_libraryVm.RestoreFilters(s.LibrarySearch, s.SourceFilter, s.TierFilter, s.BanRiskOnly);", attach);
        Assert.Contains("_libraryVm.RestoreCheckMessages(s.CheckMessage, s.CheckUndoMessage);", attach);
        Assert.Contains("ViewModel.RestoreChips(s.ChipsGameId, s.DismissedChips, s.ExpandedChip);", attach);
    }

    [Fact]
    public void A_carried_expansion_counts_once_and_only_on_its_game()
    {
        var vm = Read("src/ModManager.App/ViewModels/MainViewModel.cs");
        var restore = Body(vm, "internal void RestoreChips(");
        Assert.Contains("!string.Equals(gameId, _ctx?.Game.Id, StringComparison.Ordinal)) return;", restore);
        var rebuild = Body(vm, "public void RebuildStateChips()");
        // The carried choice comes FIRST: LoadAsync has already set ExpandedChip to the default lead by the time
        // RestoreChips rebuilds, so "ExpandedChip?.Id ?? carried" would never read the carried one (review I1).
        var read = rebuild.IndexOf("var keepExpanded = sameGame ? _carriedExpanded ?? ExpandedChip?.Id : null;", StringComparison.Ordinal);
        Assert.True(read >= 0, "the carried expansion is not read ahead of the current one");
        // Used once: cleared after the read, so a later rebuild does not keep forcing it.
        var clear = rebuild.IndexOf("_carriedExpanded = null;", StringComparison.Ordinal);
        Assert.True(clear > read, "the carried expansion is not cleared after it is read");
        Assert.Single(Regex.Matches(rebuild, @"\b_carriedExpanded\b(?!\s*=)"));
    }

    [Fact]
    public void A_retiring_window_takes_back_its_hooks_and_its_scope()
    {
        var text = Window();
        var retire = Body(text, "internal void Retire()");
        Assert.Contains("_swapping = true;", retire);
        // The handlers and the scope go back FIRST, so a throw in a best-effort step cannot leave the retired window's
        // CloseToTrayChanged or RegistryChanged hooked (review I2).
        var hooks = retire.IndexOf("_hooks.Dispose();", StringComparison.Ordinal);
        var scope = retire.IndexOf("_scope.Dispose();", StringComparison.Ordinal);
        Assert.True(hooks >= 0 && scope > hooks, "Retire does not dispose _hooks, then _scope");
        foreach (var step in new[] { "GetOpenPopupsForXamlRoot", "Bindings.StopTracking()", "_libraryView.StopBindings()", "ToolsRow.StopBindings()" })
        {
            var at = retire.IndexOf(step, StringComparison.Ordinal);
            Assert.True(at > scope, $"{step} runs before the hooks and the scope are given back");
            // Each best-effort step sits in its own try, so one throw cannot skip the rest.
            var line = retire[..at].LastIndexOf('\n');
            Assert.Contains("try {", retire[line..at]);
        }
        // A constructor that fails takes back what it hooked.
        var ctor = Body(text, "internal MainWindow(WindowState? carried, bool startHidden = false)");
        Assert.Contains("_hooks.Dispose(); _scope.Dispose();", ctor);
        // ...then closes itself without the key and rethrows (final review M2, pinned in LanguageSwitchOrderTests).
        Assert.True(ctor.IndexOf("_scope.Dispose();", StringComparison.Ordinal) < ctor.LastIndexOf("throw;", StringComparison.Ordinal));
        // ...and the blooms it attached (review M2): the mark is read before the try, dropped from in the catch.
        var mark = ctor.IndexOf("var bloomMark = Services.Bloom.Mark;", StringComparison.Ordinal);
        Assert.True(mark >= 0 && mark < ctor.IndexOf("try\n", StringComparison.Ordinal), "the bloom mark is not read before the try");
        Assert.Contains("Services.Bloom.DetachFrom(bloomMark);", ctor[ctor.LastIndexOf("\n        catch\n", StringComparison.Ordinal)..]);
    }

    [Fact]
    public void A_swap_leaves_the_key_and_the_tray_to_the_new_window()
    {
        var text = Window();
        Assert.Contains("Closed += (_, _) => { if (!_swapping) ReleaseInstanceKey(); _tray?.Dispose(); _tray = null; };", text);
        Assert.Contains("if (_quitting || _swapping || _tray is not { IsAdded: true }) return;", text);
        var release = Body(text, "internal void ReleaseTray()");
        Assert.Contains("_tray?.Dispose();", release);
        // The process keeps the relaunch key across a swap: WinAppSDK 2.1.3 never lets a process that unregistered the
        // key register it again in a way another launch can find (measured, Task 11 Step 8).
        Assert.DoesNotContain("ReleaseInstanceKey", release);
        Assert.DoesNotContain("UnregisterKey", Body(text, "private void ApplyCloseToTray(bool on)"));
        var reclaim = Body(text, "internal void ReclaimTray()");
        Assert.Contains("ApplyCloseToTray(", reclaim);
        // A failed new window may have pointed the library check at its disposed view model (review M1).
        Assert.Contains("WireLibraryCheck();", reclaim);
    }

    [Fact]
    public void The_library_check_and_a_relaunch_ask_the_current_window()
    {
        var app = Read("src/ModManager.App/App.xaml.cs");
        Assert.DoesNotContain("OperationInProgress =", app);
        Assert.DoesNotContain("MoveExecutor =", app);
        Assert.DoesNotContain("shell.ShowFromTray", app);
        Assert.Contains("internal static void SetMainWindow(Window window) => MainWindow = window;", app);
        // Nothing roots the first window past OnLaunched (review M4).
        Assert.DoesNotContain("_window", app);
        var wire = Body(Window(), "private void WireLibraryCheck()");
        Assert.Contains("check.OperationInProgress =", wire);
        Assert.Contains("check.MoveExecutor =", wire);
    }

    [Fact]
    public void The_status_line_is_addressable()
        => Assert.Matches(@"x:Name=""AppStatusText""[^>]*AutomationProperties\.AutomationId=""AppStatusText""|AutomationProperties\.AutomationId=""AppStatusText""[^>]*x:Name=""AppStatusText""",
            Read("src/ModManager.App/MainWindow.xaml"));
}
