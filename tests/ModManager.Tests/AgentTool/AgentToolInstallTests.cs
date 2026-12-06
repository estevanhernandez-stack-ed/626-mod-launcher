using System.Text;
using System.Text.Json;
using ModManager.Core.AgentTool;
using Xunit;

namespace ModManager.Tests.AgentTool;

public class AgentToolInstallTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "agenttool-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private static readonly (string, string)[] Vars =
    {
        ("USERPROFILE", @"C:\Users\José"),
        ("APPDATA", @"C:\Users\José\AppData\Roaming"),
        ("LOCALAPPDATA", @"C:\Users\José\AppData\Local"),
    };

    [Fact]
    public void Paths_and_stamp_have_the_agreed_shape()
    {
        var home = AgentToolInstall.HomeDir(@"C:\Users\u");
        Assert.Equal(@"C:\Users\u\.626modlauncher", home);
        Assert.Equal(@"C:\Users\u\.626modlauncher\mcp", AgentToolInstall.VersionsDir(home));
        Assert.Equal(@"C:\Users\u\.626modlauncher\bin\626-mcp.cmd", AgentToolInstall.LauncherPath(home));
        Assert.Equal("v0.30.0.0-20261206173005",
            AgentToolInstall.StampName("0.30.0.0", new DateTime(2026, 12, 6, 17, 30, 5, DateTimeKind.Utc)));
        Assert.Equal("v0-20261206173005",
            AgentToolInstall.StampName(null, new DateTime(2026, 12, 6, 17, 30, 5, DateTimeKind.Utc)));
    }

    [Fact]
    public void A_path_becomes_an_env_expression_longest_folder_first()
    {
        Assert.Equal(@"%LOCALAPPDATA%\Packages\F\LocalCache\Roaming\ModManagerBuilder",
            AgentToolInstall.ToEnvForm(@"C:\Users\José\AppData\Local\Packages\F\LocalCache\Roaming\ModManagerBuilder", Vars));
        Assert.Equal(@"%APPDATA%\ModManagerBuilder",
            AgentToolInstall.ToEnvForm(@"c:\users\josé\appdata\roaming\ModManagerBuilder\", Vars));
        Assert.Equal(@"D:\Elsewhere", AgentToolInstall.ToEnvForm(@"D:\Elsewhere", Vars));
        // A prefix that isn't a whole folder is not a match.
        Assert.Equal(@"C:\Users\JoséX\data", AgentToolInstall.ToEnvForm(@"C:\Users\JoséX\data", Vars));
    }

    [Fact]
    public void A_literal_percent_is_doubled()
    {
        var v = new[] { ("USERPROFILE", @"C:\Users\u") };
        Assert.Equal(@"%USERPROFILE%\50%%off", AgentToolInstall.ToEnvForm(@"C:\Users\u\50%off", v));
        Assert.Equal(@"D:\a%%b", AgentToolInstall.ToEnvForm(@"D:\a%b", v));
    }

    [Fact]
    public void Launcher_stays_ascii_for_a_non_ascii_user_name()
    {
        var data = AgentToolInstall.ToEnvForm(@"C:\Users\José\AppData\Roaming\ModManagerBuilder", Vars);
        var local = AgentToolInstall.ToEnvForm(@"C:\Users\José\AppData\Local\ModManagerBuilder", Vars);
        var bytes = AgentToolInstall.LauncherBytes("v1-20261206000000", data, local);
        Assert.NotNull(bytes);
        Assert.All(bytes!, b => Assert.True(b < 0x80));
        var text = Encoding.ASCII.GetString(bytes!);
        Assert.Contains(@"""%~dp0..\mcp\v1-20261206000000\ModManager.Mcp.exe""", text);
        Assert.Contains(@"--data-root ""%APPDATA%\ModManagerBuilder""", text);
        Assert.Contains(@"--local-root ""%LOCALAPPDATA%\ModManagerBuilder""", text);
    }

    [Fact]
    public void Launcher_has_no_bom_and_crlf_lines()
    {
        var bytes = AgentToolInstall.LauncherBytes("v1-x", "%APPDATA%\\M", "%LOCALAPPDATA%\\M")!;
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        var text = Encoding.ASCII.GetString(bytes);
        Assert.StartsWith("@echo off\r\n", text);
        Assert.DoesNotContain("\n", text.Replace("\r\n", ""));
    }

    [Fact]
    public void The_exec_line_ends_the_batch()
    {
        // cmd re-reads a running batch file after each command; a rewrite during a session must never
        // be read by the old cmd. The exec line carries its own exit so cmd reads nothing after it.
        var text = Encoding.ASCII.GetString(AgentToolInstall.LauncherBytes("v1-x", "%APPDATA%\\M", "%LOCALAPPDATA%\\M")!);
        var exec = text.Split("\r\n").Single(l => l.Contains("ModManager.Mcp.exe"));
        Assert.EndsWith("%* & exit /b", exec);
    }

    [Fact]
    public void Non_ascii_that_no_env_var_covers_is_refused()
        => Assert.Null(AgentToolInstall.LauncherBytes("v1-x", @"D:\Données\M", "%LOCALAPPDATA%\\M"));

    [Fact]
    public void Setup_text_quotes_the_launcher_and_round_trips_as_json()
    {
        var launcher = @"C:\Users\José Q\.626modlauncher\bin\626-mcp.cmd";
        Assert.Equal(@"claude mcp add --scope user 626-mod-launcher -- cmd /d /c ""C:\Users\José Q\.626modlauncher\bin\626-mcp.cmd""",
            AgentToolInstall.ClaudeCodeCommand(launcher));

        using var doc = JsonDocument.Parse(AgentToolInstall.ClaudeDesktopJson(launcher));
        var server = doc.RootElement.GetProperty("mcpServers").GetProperty("626-mod-launcher");
        Assert.Equal("cmd", server.GetProperty("command").GetString());
        Assert.Equal(new[] { "/d", "/c", launcher }, server.GetProperty("args").EnumerateArray().Select(a => a.GetString()).ToArray());
    }

    [Fact]
    public void Prune_keeps_the_current_version_only()
    {
        var keep = @"C:\h\mcp\v2-b";
        Assert.Equal(new[] { @"C:\h\mcp\v1-a", @"C:\h\mcp\v0-z" },
            AgentToolInstall.PruneCandidates(new[] { @"C:\h\mcp\v1-a", @"c:\H\MCP\V2-B", @"C:\h\mcp\v0-z" }, keep));
    }

    [Fact]
    public void A_locked_version_folder_is_left_whole()
    {
        var dir = Directory.CreateDirectory(Path.Combine(_root, "v1-a")).FullName;
        var exe = Path.Combine(dir, AgentToolInstall.ServerExe);
        File.WriteAllText(exe, "x");
        File.WriteAllText(Path.Combine(dir, "other.txt"), "y");
        using (new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read)) // a running session
        {
            Assert.False(AgentToolInstall.TryRemoveVersionDir(dir));
            Assert.True(File.Exists(exe));
            Assert.True(File.Exists(Path.Combine(dir, "other.txt")), "nothing removed while the exe is held");
        }
        Assert.True(AgentToolInstall.TryRemoveVersionDir(dir));
        Assert.False(Directory.Exists(dir));
    }
}
