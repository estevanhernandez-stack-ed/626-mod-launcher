namespace ModManager.Tests.Text;

/// <summary>
/// The zero for the Settings dialog (L3c). Neither half of SettingsDialog.xaml.cs holds a letter-bearing literal that is
/// not a Loc key or marked not-prose, and the XAML holds no prose literal. A failure lists each line and literal.
/// </summary>
public class SettingsHasNoEnglishTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string App(string file) => Path.Combine(RepoRoot(), "src", "ModManager.App", file);

    [Fact]
    public void The_dialogs_C_sharp_holds_no_unkeyed_literal()
    {
        var left = AppCodeScanner.Unkeyed(File.ReadAllText(App("SettingsDialog.xaml.cs")));
        Assert.True(left.Count == 0,
            $"{left.Count} unkeyed literal(s) in SettingsDialog.xaml.cs:\n"
            + string.Join("\n", left.Select(l => $"  line {l.Line}: \"{l.Literal}\"")));
    }

    [Fact]
    public void The_dialogs_XAML_holds_no_prose_literal()
        => Assert.Equal(0, XamlProseScanner.CountAll(File.ReadAllText(App("SettingsDialog.xaml"))));
}
