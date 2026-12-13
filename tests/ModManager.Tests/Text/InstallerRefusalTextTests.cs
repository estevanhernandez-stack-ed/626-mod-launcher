using System.IO.Compression;
using ModManager.Core;
using ModManager.Core.Frameworks;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English a person reads from the framework and UE4SS Lua installers' refusals, pinned in full
/// (L2 PR 2a, Task 6), then proved to read the table. Every refusal fires before any write: these are
/// validate-then-extract sites.</summary>
public class InstallerRefusalTextTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "inst-text-" + Guid.NewGuid().ToString("n"));
    public InstallerRefusalTextTests() => Directory.CreateDirectory(_tmp);
    public void Dispose() { try { Directory.Delete(_tmp, recursive: true); } catch { } }

    private static readonly string[] WindroseModLocs = { "R5/Content/Paks/~mods", "R5/Content/Paks/LogicMods" };

    private static KnownFramework Ue4ss() => KnownFramework.Catalog.Single(f => f.FrameworkId == "ue4ss");

    private static KnownFramework Elm() => new(
        FrameworkId: "elden-mod-loader", DisplayName: "Elden Mod Loader", Engine: "fromsoft", SteamAppId: "1245620",
        GetUrl: "https://www.nexusmods.com/eldenring/mods/117", Author: "TechieW",
        ZipFilenameHints: new[] { "elden" }, ZipSignatureFiles: new[] { "dinput8.dll" },
        InstallRoot: "GameRoot", ForbiddenPaths: new[] { "eldenring.exe" });

    private string BuildZip(params (string Path, byte[] Bytes)[] entries)
    {
        var zipPath = Path.Combine(_tmp, $"src-{Guid.NewGuid():n}.zip");
        using var stream = File.Create(zipPath);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        foreach (var (path, bytes) in entries)
        {
            using var es = zip.CreateEntry(path).Open();
            es.Write(bytes, 0, bytes.Length);
        }
        return zipPath;
    }

    private string Dir(string name) { var d = Path.Combine(_tmp, name); Directory.CreateDirectory(d); return d; }
    private static byte[] B(params byte[] b) => b;

    // ---------- FrameworkInstaller ----------

    [Fact]
    public void The_no_game_executable_message_reads_in_full()
        => Assert.Equal("The resolved install folder has no game executable to load UE4SS — nothing was changed. "
                        + "(Expected the game's .exe under the project's Binaries/Win64.)",
            FrameworkInstaller.NoGameExecutableMessage(Ue4ss() with { DisplayName = "UE4SS" }));

    [Fact]
    public void The_no_game_executable_refusal_reads_in_full()
    {
        var gameRoot = Dir("g1");
        Directory.CreateDirectory(Path.Combine(gameRoot, "R5", "Binaries", "Win64"));
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => FrameworkInstaller.Install(
            BuildZip(("dwmapi.dll", B(1))), Ue4ss() with { DisplayName = "UE4SS" }, gameRoot, Dir("d1"), WindroseModLocs));
        Assert.Equal(FrameworkInstaller.NoGameExecutableMessage(Ue4ss() with { DisplayName = "UE4SS" }), ex.Message);
    }

    [Fact]
    public void The_no_project_subfolder_refusal_reads_in_full()
    {
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => FrameworkInstaller.Install(
            BuildZip(("dwmapi.dll", B(1))), Ue4ss() with { DisplayName = "UE4SS" }, Dir("g2"), Dir("d2"), new[] { "Content/Paks/~mods" }));
        Assert.Equal("Couldn't resolve a project subfolder for UE4SS from the game's mod locations — nothing was changed. "
                     + "(Re-scan the game's mod folders and try again.)", ex.Message);
    }

    [Fact]
    public void The_entry_outside_the_install_root_refusal_reads_in_full()
    {
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => FrameworkInstaller.Install(
            BuildZip(("../escaped.dll", B(1)), ("dinput8.dll", B(2))), Elm(), Dir("g3"), Dir("d3")));
        Assert.Equal("Archive entry '../escaped.dll' resolves outside the install root — refusing install.", ex.Message);
    }

    [Fact]
    public void The_forbidden_path_refusal_reads_in_full()
    {
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => FrameworkInstaller.Install(
            BuildZip(("dinput8.dll", B(1)), ("eldenring.exe", B(9))), Elm(), Dir("g4"), Dir("d4")));
        Assert.Equal("Archive contains a forbidden path 'eldenring.exe' — refusing install. "
                     + "Frameworks must never overwrite the game's protected files.", ex.Message);
    }

    [Fact]
    public void The_framework_archive_missing_refusal_is_a_FileNotFoundException_with_its_path()
    {
        var missing = Path.Combine(_tmp, "nope.zip");
        var ex = Assert.ThrowsAny<FileNotFoundException>(() => FrameworkInstaller.Install(missing, Elm(), Dir("g5"), Dir("d5")));
        Assert.Equal("Archive missing.", ex.Message);
        Assert.Equal(missing, ex.FileName);
    }

    // ---------- Ue4ssLuaInstaller ----------

    private string ModsDir(string name) => Dir(Path.Combine(name, "ue4ss", "Mods"));

    private string ShantiesZip() => BuildZip(
        ("Shanties v1/Shanties/enabled.txt", B(1)),
        ("Shanties v1/Shanties/Scripts/main.lua", B(3)));

    [Fact]
    public void The_lua_archive_missing_refusal_is_a_FileNotFoundException_with_its_path()
    {
        var missing = Path.Combine(_tmp, "nope.zip");
        var ex = Assert.ThrowsAny<FileNotFoundException>(() => Ue4ssLuaInstaller.Install(missing, ModsDir("m1")));
        Assert.Equal("Archive missing.", ex.Message);
        Assert.Equal(missing, ex.FileName);
    }

    [Fact]
    public void The_not_a_lua_mod_refusal_reads_in_full()
    {
        var ex = Assert.ThrowsAny<InvalidOperationException>(() =>
            Ue4ssLuaInstaller.Install(BuildZip(("CoolMod_P.pak", B(1))), ModsDir("m2")));
        Assert.Equal("That archive doesn't look like a UE4SS Lua mod (no Scripts/*.lua or enabled.txt+dlls). Nothing was changed.", ex.Message);
    }

    [Fact]
    public void The_mod_already_exists_refusal_reads_in_full()
    {
        var mods = ModsDir("m3");
        Directory.CreateDirectory(Path.Combine(mods, "Shanties"));
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => Ue4ssLuaInstaller.Install(ShantiesZip(), mods));
        Assert.Equal("A mod folder named \"Shanties\" already exists in ue4ss\\Mods — refusing to overwrite. "
                     + "Remove or rename it first. Nothing was changed.", ex.Message);
    }

    [Fact]
    public void The_unsafe_entry_refusal_reads_in_full()
    {
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => Ue4ssLuaInstaller.Install(
            BuildZip(("Mod/Scripts/main.lua", B(1)), ("Mod/../../../../Windows/System32/evil.dll", B(66))), ModsDir("m4")));
        Assert.Equal("Archive entry 'Mod/../../../../Windows/System32/evil.dll' is unsafe (path traversal or absolute) — "
                     + "refusing install. Nothing was changed.", ex.Message);
    }

    // ---------- reads the table ----------

    [Fact]
    public void The_framework_refusals_read_the_table_and_log_English()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());
        var ue = Ue4ss() with { DisplayName = "UE4SS" };

        Assert.Equal("[The resolved install folder has no game executable to load UE4SS — nothing was changed. (Expected the game's .exe under the project's Binaries/Win64.)]",
            FrameworkInstaller.NoGameExecutableMessage(ue));

        var gameRoot = Dir("rg1");
        Directory.CreateDirectory(Path.Combine(gameRoot, "R5", "Binaries", "Win64"));
        var noExe = Assert.ThrowsAny<InvalidOperationException>(() =>
            FrameworkInstaller.Install(BuildZip(("dwmapi.dll", B(1))), ue, gameRoot, Dir("rd1"), WindroseModLocs));
        Assert.StartsWith("[The resolved install folder has no game executable", noExe.Message);
        Assert.StartsWith("The resolved install folder has no game executable", CoreTextLog.English(noExe));

        var noSub = Assert.ThrowsAny<InvalidOperationException>(() => FrameworkInstaller.Install(
            BuildZip(("dwmapi.dll", B(1))), ue, Dir("rg2"), Dir("rd2"), new[] { "Content/Paks/~mods" }));
        Assert.Equal("[Couldn't resolve a project subfolder for UE4SS from the game's mod locations — nothing was changed. (Re-scan the game's mod folders and try again.)]", noSub.Message);

        var outside = Assert.ThrowsAny<InvalidOperationException>(() => FrameworkInstaller.Install(
            BuildZip(("../escaped.dll", B(1))), Elm(), Dir("rg3"), Dir("rd3")));
        Assert.Equal("[Archive entry '../escaped.dll' resolves outside the install root — refusing install.]", outside.Message);
        Assert.Equal("Archive entry '../escaped.dll' resolves outside the install root — refusing install.", CoreTextLog.English(outside));

        var forbidden = Assert.ThrowsAny<InvalidOperationException>(() => FrameworkInstaller.Install(
            BuildZip(("eldenring.exe", B(9))), Elm(), Dir("rg4"), Dir("rd4")));
        Assert.Equal("[Archive contains a forbidden path 'eldenring.exe' — refusing install. Frameworks must never overwrite the game's protected files.]", forbidden.Message);
    }

    [Fact]
    public void The_lua_refusals_read_the_table_and_log_English()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var notLua = Assert.ThrowsAny<InvalidOperationException>(() =>
            Ue4ssLuaInstaller.Install(BuildZip(("CoolMod_P.pak", B(1))), ModsDir("rm1")));
        Assert.Equal("[That archive doesn't look like a UE4SS Lua mod (no Scripts/*.lua or enabled.txt+dlls). Nothing was changed.]", notLua.Message);
        Assert.StartsWith("That archive doesn't look like", CoreTextLog.English(notLua));

        var mods = ModsDir("rm2");
        Directory.CreateDirectory(Path.Combine(mods, "Shanties"));
        var exists = Assert.ThrowsAny<InvalidOperationException>(() => Ue4ssLuaInstaller.Install(ShantiesZip(), mods));
        Assert.Equal("[A mod folder named \"Shanties\" already exists in ue4ss\\Mods — refusing to overwrite. Remove or rename it first. Nothing was changed.]", exists.Message);

        var unsafeEntry = Assert.ThrowsAny<InvalidOperationException>(() => Ue4ssLuaInstaller.Install(
            BuildZip(("Mod/Scripts/main.lua", B(1)), ("Mod/../../../../Windows/System32/evil.dll", B(66))), ModsDir("rm3")));
        Assert.Equal("[Archive entry 'Mod/../../../../Windows/System32/evil.dll' is unsafe (path traversal or absolute) — refusing install. Nothing was changed.]", unsafeEntry.Message);
    }

    [Fact]
    public void The_archive_missing_refusals_read_the_table_log_English_and_keep_the_path()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());
        var missing = Path.Combine(_tmp, "nope.zip");

        var fw = Assert.Throws<CoreFileNotFoundException>(() => FrameworkInstaller.Install(missing, Elm(), Dir("rg5"), Dir("rd5")));
        Assert.Equal("[Archive missing.]", fw.Message);
        Assert.Equal("Archive missing.", CoreTextLog.English(fw));
        Assert.Equal(missing, fw.FileName);

        var lua = Assert.Throws<CoreFileNotFoundException>(() => Ue4ssLuaInstaller.Install(missing, ModsDir("rm4")));
        Assert.Equal("[Archive missing.]", lua.Message);
        Assert.Equal("Archive missing.", CoreTextLog.English(lua));
        Assert.Equal(missing, lua.FileName);
    }

    [Fact]
    public void A_keyed_missing_file_is_still_mapped_by_ErrorRemedy_like_a_plain_one()
    {
        var plain = ErrorRemedy.Describe(new FileNotFoundException("Archive missing.", "x.zip"));
        var keyed = ErrorRemedy.Describe(new CoreFileNotFoundException("FrameworkInstaller_ArchiveMissing", [], "x.zip"));
        Assert.Equal(plain, keyed);
        Assert.StartsWith("a file the launcher expected is missing", keyed);

        // And a catch by the framework type still takes it.
        FileNotFoundException? caught = null;
        try { throw new CoreFileNotFoundException("Ue4ssLua_ArchiveMissing", [], "x.zip"); } catch (FileNotFoundException e) { caught = e; }
        Assert.Equal("x.zip", caught!.FileName);
    }
}
