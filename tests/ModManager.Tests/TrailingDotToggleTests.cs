using ModManager.Core;

namespace ModManager.Tests;

/// <summary>
/// A folder mod holding a file whose real name ends in a dot (or a space). Only a <c>\\?\</c>-aware tool can make
/// one, and archives can carry them. Turning the mod off moves the folder whole, so the odd name survives; turning
/// it back on copied each file through a plain path join, which Windows normalises: <c>notes.</c> became
/// <c>notes</c>, the copy failed with "Could not find file", and the mod could not come back.
/// </summary>
public class TrailingDotToggleTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-trailing-dot-");
    private string GameRoot => Path.Combine(_root, "game");
    private string Mods => Path.Combine(GameRoot, "mod");
    private string ModDir => Path.Combine(Mods, "Odd Mod");

    public void Dispose() { try { Directory.Delete(@"\\?\" + _root, recursive: true); } catch { } }

    private GameContext Ctx() => Scanner.GameContext(new GameEntry
    {
        Id = "td", GameName = "TD", GameRoot = GameRoot, Engine = "generic",
        DataDir = Path.Combine(_root, "data"),
        FileExtensions = Array.Empty<string>(), GroupingRule = "by_folder",
        ModLocations = new[] { new ModLocation("mods", "mods", "mod") },
    });

    private static string Exact(string path) => @"\\?\" + path;

    private void Put(string relative, string text)
    {
        var path = Exact(Path.Combine(ModDir, relative));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    [WindowsTheory]
    [InlineData("notes.")]
    [InlineData("notes ")]
    [InlineData(@"sub.\inner.txt")]
    [InlineData(@"sub\deep.")]
    public async Task A_folder_mod_with_an_odd_inner_name_turns_off_and_back_on_intact(string odd)
    {
        Put("plain.txt", "PLAIN");
        Put(odd, "ODD");

        await Scanner.DisableModAsync("Odd Mod", Ctx());
        Assert.False(Directory.Exists(ModDir));

        await Scanner.EnableModAsync("Odd Mod", Ctx());

        Assert.Equal("PLAIN", File.ReadAllText(Path.Combine(ModDir, "plain.txt")));
        Assert.Equal("ODD", File.ReadAllText(Exact(Path.Combine(ModDir, odd))));
        var held = Path.Combine(_root, "data", "disabled", "Odd Mod");
        Assert.False(Directory.Exists(held));
    }
}
