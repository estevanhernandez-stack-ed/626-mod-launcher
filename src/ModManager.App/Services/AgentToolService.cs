using System.Diagnostics;
using ModManager.Core;
using ModManager.Core.AgentTool;

namespace ModManager.App.Services;

/// <summary>The IO half of the agent tool: copy the packaged server out where an MCP client can run it,
/// write the launcher, prune old copies, remove. The rules (paths, launcher text, which folder is real)
/// are Core's and tested there.</summary>
internal static class AgentToolService
{
    internal sealed record Outcome(bool Ok, string Message);

    private static string PackagedServer => Path.Combine(AppContext.BaseDirectory, "mcp", AgentToolInstall.ServerExe);
    private static string Home => AgentToolInstall.HomeDir(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public static bool IsBundled => File.Exists(PackagedServer);
    public static string LauncherPath => AgentToolInstall.LauncherPath(Home);
    public static bool IsSetUp => File.Exists(LauncherPath);

    // One at a time: the startup refresh copies ~80 MB, and a Remove clicked meanwhile must not be undone
    // by the refresh writing the launcher back after it.
    private static readonly object Gate = new();

    public static Outcome SetUp()
    {
        lock (Gate) return SetUpLocked();
    }

    private static Outcome SetUpLocked()
    {
        try
        {
            if (!IsBundled) return new(false, "This build of 626 doesn't include the agent tool.");
            if (!AgentToolInstall.CmdCanStart(LauncherPath))
                return new(false, "626 can't set up the agent tool for this Windows account. The account's folder name "
                                  + "has an & or ^ (or brackets with no space), and Claude can't start a program from a "
                                  + "folder named that way.");

            var stamp = AgentToolInstall.StampName(
                FileVersionInfo.GetVersionInfo(PackagedServer).FileVersion, File.GetLastWriteTimeUtc(PackagedServer));
            var versions = AgentToolInstall.VersionsDir(Home);
            var target = Path.Combine(versions, stamp);
            AgentToolInstall.PlaceVersion(PackagedServer, versions, stamp);

            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var vars = new List<(string, string)>
            {
                ("USERPROFILE", userProfile),
                ("APPDATA", appData),
                ("LOCALAPPDATA", localAppData),
            };
            var family = PackageFamilyName();
            var data = DataRootProbe.Resolve(
                Path.Combine(appData, "ModManagerBuilder"),
                family is null ? null : DataRootProbe.CacheCounterpart(localAppData, family, "Roaming"));
            var local = DataRootProbe.Resolve(
                Path.Combine(localAppData, "ModManagerBuilder"),
                family is null ? null : DataRootProbe.CacheCounterpart(localAppData, family, "Local"));
            foreach (var note in new[] { data.Note, local.Note })
                if (note is not null) AppDiagnostics.Log("agent-tool", note);

            var bytes = AgentToolInstall.LauncherBytes(stamp,
                AgentToolInstall.ToEnvForm(data.Root, vars), AgentToolInstall.ToEnvForm(local.Root, vars));
            if (bytes is null)
                return new(false, "626 couldn't write the launcher: a data folder's path has characters it can't put in one yet.");

            // Rewrite only when it changed: a client session may be running this very file.
            var launcher = LauncherPath;
            if (!File.Exists(launcher) || !File.ReadAllBytes(launcher).AsSpan().SequenceEqual(bytes))
                AtomicJson.WriteTextAtomic(launcher, System.Text.Encoding.ASCII.GetString(bytes));

            foreach (var old in AgentToolInstall.PruneCandidates(
                         Directory.GetDirectories(versions).Where(d => !d.Contains(".partial-")), target))
                AgentToolInstall.TryRemoveVersionDir(old); // a copy a session still runs stays for next time

            return new(true, "The agent tool is set up. Add it to Claude with the command below.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDiagnostics.Log("agent-tool", ex);
            return new(false, ErrorRemedy.Describe(ex));
        }
    }

    /// <summary>After an update, move an existing setup to the new server. Silent: a failure leaves the
    /// previous launcher and copy working, and is logged.</summary>
    public static void RefreshIfSetUp()
    {
        if (!IsSetUp || !IsBundled) return;
        Outcome r;
        lock (Gate)
        {
            if (!IsSetUp) return; // removed while this waited
            r = SetUpLocked();
        }
        if (!r.Ok) AppDiagnostics.Log("agent-tool", "refresh: " + r.Message);
    }

    public static Outcome Remove()
    {
        lock (Gate) return RemoveLocked();
    }

    private static Outcome RemoveLocked()
    {
        try
        {
            if (File.Exists(LauncherPath)) File.Delete(LauncherPath);
            var versions = AgentToolInstall.VersionsDir(Home);
            var held = 0;
            if (Directory.Exists(versions))
                foreach (var d in Directory.GetDirectories(versions))
                    if (!AgentToolInstall.TryRemoveVersionDir(d)) held++;
            foreach (var dir in new[] { Path.Combine(Home, "bin"), versions, Home })
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);

            var tail = $" Claude still lists {AgentToolInstall.ServerName} until you remove it there: "
                       + $"claude mcp remove --scope user {AgentToolInstall.ServerName}.";
            return held == 0
                ? new(true, "The agent tool is removed." + tail)
                : new(true, "The agent tool is removed. One copy is still open in a Claude session and goes the next time you set up or remove." + tail);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDiagnostics.Log("agent-tool", ex);
            return new(false, ErrorRemedy.Describe(ex));
        }
    }

    internal static string? PackageFamilyName()
    {
        try { return Windows.ApplicationModel.Package.Current.Id.FamilyName; }
        catch { return null; } // unpackaged (Velopack, dev): no redirection to account for
    }
}
