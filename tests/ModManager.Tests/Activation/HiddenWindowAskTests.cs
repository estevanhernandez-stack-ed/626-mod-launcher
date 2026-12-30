namespace ModManager.Tests.Activation;

/// <summary>A hidden 626 never opens a dialog (spec 2026-12-29, section 1). The router predicts every gate, and when a
/// prediction misses, each ask the Play path reaches shows the window first. Source-shape pins: the App cannot load in a
/// headless test.</summary>
public class HiddenWindowAskTests
{
    private static string Window()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "ModManager.App", "MainWindow.xaml.cs")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, "src", "ModManager.App", "MainWindow.xaml.cs"));
    }

    // The text from an assignment or a signature to the end of its first statement block or lambda line.
    private static string From(string text, string start, int length = 600)
    {
        var at = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(at >= 0, $"no '{start}'");
        return text.Substring(at, Math.Min(length, text.Length - at));
    }

    [Theory]
    [InlineData("ViewModel.AskPatchDayAtPlay = async chip =>")]
    [InlineData("ViewModel.AskSaveOffer = async (plan, gameName) =>")]
    [InlineData("ViewModel.ConfirmSaveWrite = async name =>")]
    [InlineData("private async Task<(bool proceed, bool dontWarnAgain)> ConfirmBanRiskEnableAsync(")]
    public void Every_play_path_ask_shows_the_window_before_its_dialog(string start)
    {
        var body = From(Window(), start);
        var shown = body.IndexOf("await ShownRootAsync()", StringComparison.Ordinal);
        Assert.True(shown >= 0, $"'{start}' opens its dialog without showing the window first");
        Assert.DoesNotContain("Content.XamlRoot", body[..shown]);
    }

    [Fact]
    public void The_ban_risk_dialog_roots_on_the_shown_window()
    {
        var body = From(Window(), "private async Task<(bool proceed, bool dontWarnAgain)> ConfirmBanRiskEnableAsync(", 6000);
        var end = body.IndexOf("ShowAsync()", StringComparison.Ordinal);
        Assert.True(end > 0);
        Assert.DoesNotContain("XamlRoot = Content.XamlRoot", body[..end]);
    }
}
