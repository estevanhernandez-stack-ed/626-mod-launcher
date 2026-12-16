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
        Assert.Contains("var keepExpanded = sameGame ? ExpandedChip?.Id ?? _carriedExpanded : null;", rebuild);
        Assert.Contains("_carriedExpanded = null;", rebuild);
    }

    [Fact]
    public void A_retiring_window_takes_back_its_hooks_and_its_scope()
    {
        var text = Window();
        var retire = Body(text, "internal void Retire()");
        Assert.Contains("_hooks.Dispose();", retire);
        Assert.Contains("_scope.Dispose();", retire);
        Assert.Contains("_swapping = true;", retire);
        // A constructor that fails takes back what it hooked.
        Assert.Contains("_hooks.Dispose(); _scope.Dispose(); throw; }", Body(text, "internal MainWindow(WindowState? carried)"));
    }

    [Fact]
    public void A_swap_leaves_the_key_and_the_tray_to_the_new_window()
    {
        var text = Window();
        Assert.Contains("Closed += (_, _) => { if (!_swapping) ReleaseInstanceKey(); _tray?.Dispose(); _tray = null; };", text);
        Assert.Contains("if (_quitting || _swapping || _tray is not { IsAdded: true }) return;", text);
        var release = Body(text, "internal void ReleaseTray()");
        Assert.Contains("_tray?.Dispose();", release);
        Assert.Contains("ReleaseInstanceKey();", release);
        Assert.Contains("ApplyCloseToTray(", Body(text, "internal void ReclaimTray()"));
    }

    [Fact]
    public void The_library_check_and_a_relaunch_ask_the_current_window()
    {
        var app = Read("src/ModManager.App/App.xaml.cs");
        Assert.DoesNotContain("OperationInProgress =", app);
        Assert.DoesNotContain("MoveExecutor =", app);
        Assert.DoesNotContain("shell.ShowFromTray", app);
        Assert.Contains("internal static void SetMainWindow(Window window) => MainWindow = window;", app);
        var wire = Body(Window(), "private void WireLibraryCheck()");
        Assert.Contains("check.OperationInProgress =", wire);
        Assert.Contains("check.MoveExecutor =", wire);
    }

    [Fact]
    public void The_status_line_is_addressable()
        => Assert.Matches(@"x:Name=""AppStatusText""[^>]*AutomationProperties\.AutomationId=""AppStatusText""|AutomationProperties\.AutomationId=""AppStatusText""[^>]*x:Name=""AppStatusText""",
            Read("src/ModManager.App/MainWindow.xaml"));
}
