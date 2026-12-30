using Microsoft.Win32;
using Velopack;
using Velopack.Sources;
using ModManager.Core.Activation;

namespace ModManager.App.Services;

/// <summary>Writes and removes a protocol under HKCU on the Velopack build. Never on the Store build (its manifest owns
/// the protocols), never from a dev build (it would point the scheme at bin\Debug), and never from the portable zip (its
/// folder can move or go, and a portable copy leaves no trace on the machine).</summary>
internal static class ProtocolRegistrar
{
    public static bool Applies => AgentToolService.PackageFamilyName() is null && VelopackInstalled();

    private static bool VelopackInstalled()
    {
        try
        {
            var source = new GithubSource(UpdateChecker.GitHubRepoUrl, accessToken: null, prerelease: false);
            var mgr = new UpdateManager(source);
            return mgr.IsInstalled && !mgr.IsPortable;
        }
        catch { return false; }
    }

    public static void EnsureRegistered(string scheme)
    {
        var exe = Environment.ProcessPath;
        if (exe is null) return;
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(ProtocolRegistration.KeyPath(scheme));
            using var command = key.CreateSubKey(@"shell\open\command"); // not-prose: a registry path
            if (string.Equals(command.GetValue(null) as string, ProtocolRegistration.Command(exe), StringComparison.Ordinal)) return;
            key.SetValue(null, ProtocolRegistration.FriendlyName(scheme));
            key.SetValue("URL Protocol", ""); // not-prose: a registry value name
            using (var icon = key.CreateSubKey("DefaultIcon")) icon.SetValue(null, "\"" + exe + "\",0"); // not-prose: registry
            command.SetValue(null, ProtocolRegistration.Command(exe));
        }
        catch (Exception e) { AppDiagnostics.Log("activation", e); } // not-prose: log category
    }

    /// <summary>Removes the scheme only when it still starts this exe.</summary>
    public static void Remove(string scheme)
    {
        var exe = Environment.ProcessPath;
        if (exe is null) return;
        try
        {
            using var command = Registry.CurrentUser.OpenSubKey(ProtocolRegistration.KeyPath(scheme) + @"\shell\open\command"); // not-prose: registry
            if (!ProtocolRegistration.IsOurs(command?.GetValue(null) as string, exe)) return;
            Registry.CurrentUser.DeleteSubKeyTree(ProtocolRegistration.KeyPath(scheme), throwOnMissingSubKey: false);
        }
        catch (Exception e) { AppDiagnostics.Log("activation", e); } // not-prose: log category
    }
}
