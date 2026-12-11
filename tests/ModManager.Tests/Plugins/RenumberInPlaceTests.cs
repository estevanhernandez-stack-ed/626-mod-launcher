namespace ModManager.Tests.Plugins;

/// <summary>
/// Live smoke on Game Pass Skyrim SE crashed the app (0xc0000005 in coreclr, stack through
/// <c>Update_OrderValue</c> from <c>Renumber</c>): in Plugins.txt mode <c>Renumber</c> swapped in a fresh
/// <c>Mods</c> collection so OneTime-bound section headers would re-render. The old containers' x:Bind
/// trackers stayed subscribed to the rows, so the next type-to-jump wrote into torn-down elements. Renumber
/// must mutate the list in place, and the headers must bind OneWay so they follow without a swap. The App
/// layer has no headless harness, so this guards the shape in source.
/// </summary>
public class RenumberInPlaceTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.App")))
            dir = dir.Parent!;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string MethodBody(string text, string signature)
    {
        var start = text.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"{signature} not found");
        var open = text.IndexOf('{', start);
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return text[open..(i + 1)];
        }
        throw new InvalidOperationException("unbalanced braces");
    }

    [Fact]
    public void Renumber_never_replaces_the_bound_collection()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "ViewModels", "MainViewModel.cs"));
        var body = MethodBody(text, "public void Renumber()");
        Assert.DoesNotContain("Mods = ", body);
        Assert.DoesNotContain("new ObservableCollection", body);
    }

    /// <summary>Two more failures behind the first, both from treating NumberBox.ValueChanged as typing. Moving
    /// the row inside that event re-parents the box and crashed coreclr. Deferring the move then looped: a trace
    /// showed recycled boxes receiving binding writes that carry ANOTHER row's number (x:Bind's old tracking is
    /// still live while a container is rebound), so no value check can tell a binding from a person. A jump is
    /// the person's own commit (Enter or leaving the box), once per focus, for the row the box held on focus. The row rides on the box (Tag), not in one shared field: the
    /// next box's focus can land before the last one's leave. Enter reads the inner TextBox, because NumberBox.Text
    /// has not taken the typed number yet when the key arrives.</summary>
    [Fact]
    public void Type_to_jump_listens_for_the_persons_commit_not_value_changes()
    {
        var xaml = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "MainWindow.xaml"));
        var box = xaml[xaml.IndexOf("<NumberBox Value=\"{x:Bind OrderValue", StringComparison.Ordinal)..];
        box = box[..box.IndexOf("/>", StringComparison.Ordinal)];
        Assert.DoesNotContain("ValueChanged", box);
        Assert.Contains("GotFocus=\"OnJumpFocus\"", box);
        Assert.Contains("PreviewKeyDown=\"OnJumpKey\"", box);
        Assert.Contains("LostFocus=\"OnJumpLostFocus\"", box);
    }

    [Fact]
    public void Enter_jumps_the_row_in_the_box_and_rearms_it_for_another_number()
    {
        // The box keeps focus after Enter and moves with its row; a second number typed there must still jump.
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "MainWindow.xaml.cs"));
        var body = MethodBody(text, "private void OnJumpKey(");
        Assert.Contains("box.DataContext is not ModRowViewModel row", body);
        Assert.Contains("box.Tag = row", body);
    }

    [Fact]
    public void Leaving_the_box_jumps_only_the_row_it_held_on_focus_and_only_once()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "MainWindow.xaml.cs"));
        var body = MethodBody(text, "private void OnJumpLostFocus(");
        Assert.Contains("box.Tag is not ModRowViewModel row", body);
        Assert.Contains("ReferenceEquals(box.DataContext, row)", body);
        Assert.Contains("box.Tag = null", body);
    }

    [Fact]
    public void A_jump_ignores_the_rows_own_position_and_moves_after_the_event()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "MainWindow.xaml.cs"));
        var body = MethodBody(text, "private void Jump(");
        Assert.Contains("target == row.OrderPosition", body);
        var enqueue = body.IndexOf("DispatcherQueue.TryEnqueue", StringComparison.Ordinal);
        Assert.True(enqueue >= 0 && body.IndexOf("ViewModel.MoveTo", StringComparison.Ordinal) > enqueue);
    }

    [Fact]
    public void The_section_header_binds_one_way_so_it_follows_a_regroup()
    {
        var xaml = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "MainWindow.xaml"));
        Assert.Contains("Text=\"{x:Bind SectionHeader, Mode=OneWay}\"", xaml);
        Assert.Contains("AutomationProperties.AutomationId=\"{x:Bind SectionAutomationId, Mode=OneWay}\"", xaml);

        var row = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "ViewModels", "ModRowViewModel.cs"));
        Assert.DoesNotContain("public string? SectionHeader { get; set; }", row);
        Assert.DoesNotContain("public string SectionAutomationId { get; set; }", row);
    }
}
