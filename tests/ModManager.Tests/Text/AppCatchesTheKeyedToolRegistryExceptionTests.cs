using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>The App reloads its tool list inside a try around <c>ToolRegistry.Load</c>. Load throws a keyed
/// <c>CoreInvalidDataException</c> (an IOException, because InvalidDataException is sealed), so a catch of the old type
/// would let a malformed tools.json escape the reload. The App is headless-untestable, so this reads the source.</summary>
public class AppCatchesTheKeyedToolRegistryExceptionTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void The_try_around_ToolRegistry_Load_catches_CoreInvalidDataException_and_not_the_old_type()
    {
        var src = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "ViewModels", "MainViewModel.cs"));
        var load = src.IndexOf("ToolRegistry.Load(", StringComparison.Ordinal);
        Assert.True(load >= 0, "ToolRegistry.Load is no longer called in MainViewModel.cs; update this test.");

        // The try block is the text from the nearest preceding "try" to the first catch after the Load call.
        var after = src[load..];
        var m = Regex.Match(after, @"\}\s*catch\s*\(\s*([\w.]+)\s*\)");
        Assert.True(m.Success, "No catch follows ToolRegistry.Load.");
        var tryAt = src.LastIndexOf("try", load, StringComparison.Ordinal);
        Assert.True(tryAt >= 0 && load - tryAt < 200, "ToolRegistry.Load is not directly inside a try.");

        Assert.Equal("CoreInvalidDataException", m.Groups[1].Value.Split('.')[^1]);

        Assert.DoesNotContain("catch (InvalidDataException)", after[..(m.Index + m.Length + 400)].Replace("catch (CoreInvalidDataException)", ""));
    }
}
