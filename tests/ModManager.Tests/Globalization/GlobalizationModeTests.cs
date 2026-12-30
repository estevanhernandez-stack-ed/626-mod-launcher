using System.Text.Json;

namespace ModManager.Tests.Globalization;

/// <summary>L3a: the App runs with ICU so a named culture can exist, and pins its cultures before anything formats.
/// The agent tool stays invariant, so its English and its date formats never follow the Windows region.
/// Spec: docs/superpowers/specs/2026-12-14-l3-app-mechanism-design.md.</summary>
public class GlobalizationModeTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.App")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void The_agent_tool_stays_invariant()
    {
        // The test project references ModManager.Mcp, so its built runtimeconfig sits beside this DLL. A missing file
        // fails: a guard that skips when its evidence is gone guards nothing.
        var path = Path.Combine(AppContext.BaseDirectory, "ModManager.Mcp.runtimeconfig.json");
        Assert.True(File.Exists(path), $"missing {path}");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var invariant = doc.RootElement.GetProperty("runtimeOptions").GetProperty("configProperties")
            .GetProperty("System.Globalization.Invariant");
        Assert.True(invariant.GetBoolean());
    }

    [Fact]
    public void The_app_runs_with_icu()
    {
        var csproj = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "ModManager.App.csproj"));
        Assert.Contains("<InvariantGlobalization>false</InvariantGlobalization>", csproj);
    }

    [Fact]
    public void The_app_applies_its_language_before_anything_formats()
    {
        var program = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "Program.cs"));
        var velopack = program.IndexOf("VelopackApp.Build()", StringComparison.Ordinal);
        var pin = program.IndexOf("ApplyLanguage();", StringComparison.Ordinal);
        var redirect = program.IndexOf("if (RedirectedToRunningInstance(force:", StringComparison.Ordinal);
        var manifest = program.IndexOf("ApplyCachedAtStartup();", StringComparison.Ordinal);

        Assert.True(velopack >= 0 && redirect >= 0 && manifest >= 0, "Program.Main's startup calls moved; update this test");
        Assert.True(pin >= 0, "Program.Main never calls ApplyLanguage()");
        Assert.True(velopack < pin && pin < redirect && pin < manifest,
            "ApplyLanguage() must run after Velopack and before any other startup work");

        // L1 trap 3: writing "" to PrimaryLanguageOverride crashes the packaged app. Always a named tag.
        var compact = System.Text.RegularExpressions.Regex.Replace(program, @"\s+", "");
        Assert.DoesNotContain("PrimaryLanguageOverride=\"\"", compact);
        Assert.DoesNotContain("PrimaryLanguageOverride=string.Empty", compact);
    }
}
