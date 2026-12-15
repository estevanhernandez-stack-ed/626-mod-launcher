using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>A view model or window that hangs a handler on a singleton takes it back on dispose (L8a). Every such
/// subscription goes through Subscriptions, guarded, so a language switch leaves nothing hooked.</summary>
public class ViewModelUnhookTests
{
    // The singletons these files subscribe to, by the name each file holds them under.
    private const string Singletons = "_hints|_patchDay|appSettings|_appSettings|_check|feed|launcherService|_svc";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Theory]
    [InlineData("src/ModManager.App/ViewModels/MainViewModel.cs")]
    [InlineData("src/ModManager.App/ViewModels/LibraryViewModel.cs")]
    [InlineData("src/ModManager.App/MainWindow.xaml.cs")]
    public void Every_singleton_subscription_is_taken_back(string file)
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), file));
        var subs = Regex.Matches(text, $@"\b(?<obj>{Singletons})\.(?<evt>[A-Z]\w*)\s*\+=\s*(?<rhs>[^;),]+)");
        var bad = new List<string>();
        foreach (Match m in subs)
        {
            var (obj, evt, rhs) = (m.Groups["obj"].Value, m.Groups["evt"].Value, m.Groups["rhs"].Value.Trim());
            if (rhs != "h") bad.Add($"{obj}.{evt} += {rhs} (subscribe through _hooks.Add)");
            else if (!text.Contains($"h => {obj}.{evt} -= h", StringComparison.Ordinal)) bad.Add($"{obj}.{evt} has no -= h");
        }
        Assert.Empty(bad);
        var adds = Regex.Matches(text, @"_hooks\.Add(<[^>]+>)?\(").Count;
        var guarded = Regex.Matches(text, @"_hooks\.Add(<[^>]+>)?\(\s*_hooks\.Guard").Count;
        Assert.Equal(adds, guarded);
        Assert.True(adds >= subs.Count);
    }
}
