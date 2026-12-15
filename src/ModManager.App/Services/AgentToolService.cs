using System.Diagnostics;
using ModManager.Core;
using ModManager.Core.AgentTool;
using ModManager.App.Text;

namespace ModManager.App.Services;

/// <summary>The IO half of the agent tool: copy the packaged server out where an MCP client can run it,
/// write the launcher, prune old copies, remove. The rules (paths, launcher text, which folder is real)
/// are Core's and tested there.</summary>
internal static class AgentToolService
{
    internal sealed record Outcome(bool Ok, string Message);

    private static string PackagedServer => Path.Combine(AppContext.BaseDirectory, "mcp", AgentToolInstall.ServerExe); // not-prose: a folder name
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
            if (!IsBundled) return new(false, Loc.Get("AgentTool_NotBundled"));
            if (!AgentToolInstall.CmdCanStart(LauncherPath))
                return new(false, Loc.Get("AgentTool_CmdCannotStart"));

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
                ("USERPROFILE", userProfile), // not-prose: environment variable names
                ("APPDATA", appData), // not-prose: environment variable names
                ("LOCALAPPDATA", localAppData), // not-prose: environment variable names
            };
            var family = PackageFamilyName();
            var data = DataRootProbe.Resolve(
                Path.Combine(appData, "ModManagerBuilder"), // not-prose: a folder name
                family is null ? null : DataRootProbe.CacheCounterpart(localAppData, family, "Roaming")); // not-prose: a folder name
            var local = DataRootProbe.Resolve(
                Path.Combine(localAppData, "ModManagerBuilder"), // not-prose: a folder name
                family is null ? null : DataRootProbe.CacheCounterpart(localAppData, family, "Local")); // not-prose: a folder name
            foreach (var note in new[] { data.Note, local.Note })
                if (note is not null) AppDiagnostics.Log("agent-tool", note); // not-prose: a log source tag

            var bytes = AgentToolInstall.LauncherBytes(stamp,
                AgentToolInstall.ToEnvForm(data.Root, vars), AgentToolInstall.ToEnvForm(local.Root, vars));
            if (bytes is null)
                return new(false, Loc.Get("AgentTool_LauncherUnwritable"));

            // Rewrite only when it changed: a client session may be running this very file.
            var launcher = LauncherPath;
            if (!File.Exists(launcher) || !File.ReadAllBytes(launcher).AsSpan().SequenceEqual(bytes))
                AtomicJson.WriteTextAtomic(launcher, System.Text.Encoding.ASCII.GetString(bytes));

            foreach (var old in AgentToolInstall.PruneCandidates(
                         Directory.GetDirectories(versions).Where(d => !d.Contains(".partial-")), target)) // not-prose: a folder name marker
                AgentToolInstall.TryRemoveVersionDir(old); // a copy a session still runs stays for next time

            return new(true, Loc.Get("AgentTool_SetUp"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDiagnostics.Log("agent-tool", ex); // not-prose: a log source tag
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
        if (!r.Ok) AppDiagnostics.Log("agent-tool", "refresh: " + r.Message); // not-prose: a log line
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
            foreach (var dir in new[] { Path.Combine(Home, "bin"), versions, Home }) // not-prose: a folder name
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);

            return held == 0
                ? new(true, Loc.Format("AgentTool_Removed", AgentToolInstall.ServerName, AgentToolInstall.ServerName))
                : new(true, Loc.Format("AgentTool_RemovedOneHeld", AgentToolInstall.ServerName, AgentToolInstall.ServerName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDiagnostics.Log("agent-tool", ex); // not-prose: a log source tag
            return new(false, ErrorRemedy.Describe(ex));
        }
    }

    internal static string? PackageFamilyName()
    {
        try { return Windows.ApplicationModel.Package.Current.Id.FamilyName; }
        catch { return null; } // unpackaged (Velopack, dev): no redirection to account for
    }
}
