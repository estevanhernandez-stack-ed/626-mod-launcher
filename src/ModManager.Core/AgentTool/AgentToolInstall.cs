using System.Globalization;
using System.Text;
using System.Text.Json;

namespace ModManager.Core.AgentTool;

/// <summary>
/// The pure half of putting the agent tool where an outside client can run it. The App copies the
/// packaged server into <see cref="VersionsDir"/> under a fresh <see cref="StampName"/> and points the
/// <see cref="LauncherPath"/> at it; a running client session keeps its own copy open, so an update never
/// fights a lock (Sanduhr's shipped answer to update-under-lock).
///
/// <para>The launcher holds no absolute path. cmd reads a batch file in the OEM code page, so a user name
/// like "José" written literally would arrive garbled; <c>%~dp0</c> and the user's own folder variables
/// expand at run time and keep the file ASCII.</para>
/// </summary>
public static class AgentToolInstall
{
    public const string ServerExe = "ModManager.Mcp.exe";
    public const string LauncherName = "626-mcp.cmd";
    public const string ServerName = "626-mod-launcher";

    public static string HomeDir(string userProfile) => Path.Combine(userProfile, ".626modlauncher");
    public static string VersionsDir(string home) => Path.Combine(home, "mcp");
    public static string LauncherPath(string home) => Path.Combine(home, "bin", LauncherName);

    public static string StampName(string? fileVersion, DateTime exeWriteUtc)
        => "v" + (string.IsNullOrWhiteSpace(fileVersion) ? "0" : fileVersion.Trim())
           + "-" + exeWriteUtc.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

    /// <summary>The path as a cmd expression: the longest matching folder variable as a prefix, literal
    /// <c>%</c> in the rest doubled. A path no variable covers comes back literal (escaped).</summary>
    public static string ToEnvForm(string path, IReadOnlyList<(string Var, string Value)> vars)
    {
        var p = Path.TrimEndingDirectorySeparator(path);
        foreach (var (name, value) in vars.OrderByDescending(v => v.Value.Length))
        {
            var v = Path.TrimEndingDirectorySeparator(value);
            if (v.Length == 0) continue;
            if (p.Equals(v, StringComparison.OrdinalIgnoreCase)) return "%" + name + "%";
            if (p.StartsWith(v + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return "%" + name + "%" + Escape(p[v.Length..]);
        }
        return Escape(p);
    }

    private static string Escape(string literal) => literal.Replace("%", "%%");

    /// <summary>The launcher file's bytes: ASCII, CRLF, no BOM. Null when an expression still holds a
    /// character outside ASCII (a data folder no variable covers), which cmd could not read back.
    ///
    /// <para>The exec line ends with <c>&amp; exit /b</c>: cmd re-reads a running batch file from disk after
    /// each command, so a launcher rewritten during a client session would otherwise have the old cmd run
    /// whatever sits at its old offset in the new file. With the exit on the same line it reads nothing
    /// further.</para></summary>
    public static byte[]? LauncherBytes(string stampName, string dataRootExpr, string localRootExpr)
    {
        var text =
            "@echo off\r\n" +
            "rem 626 Mod Launcher agent tool. 626 rewrites this file when it updates; edits are replaced.\r\n" +
            $"\"%~dp0..\\mcp\\{stampName}\\{ServerExe}\" --data-root \"{dataRootExpr}\" --local-root \"{localRootExpr}\" %* & exit /b\r\n";
        return text.All(c => c < 0x80) ? Encoding.ASCII.GetBytes(text) : null;
    }

    /// <summary>Through <c>cmd /c</c>: Node-based clients refuse to spawn a .cmd without a shell
    /// (the CVE-2024-27980 fix).</summary>
    public static string ClaudeCodeCommand(string launcherPath)
        => $"claude mcp add --scope user {ServerName} -- cmd /c \"{launcherPath}\"";

    public static string ClaudeDesktopJson(string launcherPath)
        => JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["mcpServers"] = new Dictionary<string, object>
                {
                    [ServerName] = new Dictionary<string, object>
                    {
                        ["command"] = "cmd",
                        ["args"] = new[] { "/c", launcherPath },
                    },
                },
            },
            new JsonSerializerOptions { WriteIndented = true });

    public static IReadOnlyList<string> PruneCandidates(IEnumerable<string> versionDirs, string keepDir)
        => versionDirs.Where(d => !string.Equals(
                Path.TrimEndingDirectorySeparator(d), Path.TrimEndingDirectorySeparator(keepDir),
                StringComparison.OrdinalIgnoreCase))
            .ToList();

    /// <summary>Remove one old server copy, or leave it whole. The exe goes first: if a client session
    /// still runs it, that delete fails and nothing else in the folder is touched, so a pinned copy is
    /// never left half-removed. These are 626's own binaries outside any game folder; the move-not-delete
    /// law covers user and game files, not these.</summary>
    public static bool TryRemoveVersionDir(string dir)
    {
        try
        {
            var exe = Path.Combine(dir, ServerExe);
            if (File.Exists(exe)) File.Delete(exe);
            Directory.Delete(dir, recursive: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
