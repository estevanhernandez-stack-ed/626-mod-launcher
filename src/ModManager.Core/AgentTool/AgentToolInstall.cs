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

    /// <summary>Through <c>cmd /d /c</c>: Node-based clients refuse to spawn a .cmd without a shell
    /// (the CVE-2024-27980 fix), and <c>/d</c> skips the user's cmd AutoRun, whose output would land on
    /// stdout ahead of the server and corrupt the JSON-RPC channel.</summary>
    public static string ClaudeCodeCommand(string launcherPath)
        => $"claude mcp add --scope user {ServerName} -- cmd /d /c \"{launcherPath}\"";

    /// <summary>Whether an MCP client can start this launcher through <c>cmd /d /c</c>. With no space in the
    /// path cmd strips the quotes the client added and parses <c>&amp;</c>, <c>^</c> and brackets; with a space
    /// it keeps them, and only <c>&amp;</c> and <c>^</c> still break it. Measured through Node's spawn, which
    /// both Claude clients use; no quoting form survives its argument escaping, so a path that fails here
    /// can't be fixed by escaping.</summary>
    public static bool CmdCanStart(string launcherPath)
    {
        if (launcherPath.IndexOfAny(['&', '^']) >= 0) return false;
        var hasSpace = launcherPath.Any(char.IsWhiteSpace);
        return hasSpace || launcherPath.IndexOfAny(['(', ')']) < 0;
    }

    public static string ClaudeDesktopJson(string launcherPath)
        => JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["mcpServers"] = new Dictionary<string, object>
                {
                    [ServerName] = new Dictionary<string, object>
                    {
                        ["command"] = "cmd",
                        ["args"] = new[] { "/d", "/c", launcherPath },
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
    /// <summary>How long a <c>.partial-</c> folder may sit before it counts as a dead copy rather than one
    /// another setup is still writing.</summary>
    public static readonly TimeSpan PartialMaxAge = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Put the server under <paramref name="stamp"/>: copy beside, then rename into place, so the name the
    /// launcher points at never holds a half-copied exe. A failed copy takes its partial folder with it.
    /// A stamp folder that exists without its exe (a prune whose exe went but whose folder was held open)
    /// is filled by moving just the exe in, which works even when the folder itself can't be renamed.
    /// Losing a race to another setup that landed the same stamp is success. Dead partial folders from a
    /// crash are swept; a fresh one may be another setup mid-copy and is left alone.
    /// </summary>
    public static void PlaceVersion(string sourceExe, string versionsDir, string stamp, Action<string, string>? copy = null)
    {
        copy ??= (s, d) => File.Copy(s, d);
        var target = Path.Combine(versionsDir, stamp);
        var targetExe = Path.Combine(target, ServerExe);
        Directory.CreateDirectory(versionsDir);
        SweepDeadPartials(versionsDir);
        if (File.Exists(targetExe)) return;

        var partial = target + ".partial-" + Guid.NewGuid().ToString("N");
        try
        {
            Directory.CreateDirectory(partial);
            var partialExe = Path.Combine(partial, ServerExe);
            copy(sourceExe, partialExe);
            if (File.Exists(targetExe)) return; // another setup landed it while this one copied
            if (Directory.Exists(target))
            {
                File.Move(partialExe, targetExe); // fill a folder left without its exe
                return;
            }
            try
            {
                Directory.Move(partial, target);
            }
            catch (IOException) when (File.Exists(targetExe))
            {
                // lost the race between the check and the rename: the other copy is whole
            }
        }
        finally
        {
            if (Directory.Exists(partial)) TryDeleteDir(partial);
        }
    }

    private static void SweepDeadPartials(string versionsDir)
    {
        var cutoff = DateTime.UtcNow - PartialMaxAge;
        foreach (var d in Directory.GetDirectories(versionsDir, "*.partial-*"))
            if (Directory.GetLastWriteTimeUtc(d) < cutoff) TryDeleteDir(d);
    }

    private static void TryDeleteDir(string dir)
    {
        try { Directory.Delete(dir, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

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
