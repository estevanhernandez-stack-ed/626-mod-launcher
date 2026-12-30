namespace ModManager.Core.Activation;

/// <summary>How a protocol is registered for the current user on the Velopack build (HKCU\Software\Classes). Pure; the
/// App's ProtocolRegistrar writes it. The Store build declares its protocols in Package.appxmanifest instead, because
/// a packaged app's HKCU writes land in a virtual hive (RoRoRo, 2026-08-30).</summary>
public static class ProtocolRegistration
{
    public static string KeyPath(string scheme) => @"Software\Classes\" + scheme; // not-prose: a registry path
    private const char Q = (char)34; // not-prose: a quote char
    public static string Command(string exe) => Q + exe + Q + " " + Q + "%1" + Q; // not-prose: a shell command template
    public static string FriendlyName(string scheme) => "URL:" + scheme; // not-prose: the shell's protocol label

    /// <summary>True when <paramref name="command"/> starts <paramref name="exe"/>: only then may 626 remove the key.
    /// Another manager's registration (Vortex's nxm) is never touched.</summary>
    public static bool IsOurs(string? command, string exe)
    {
        if (string.IsNullOrWhiteSpace(command)) return false;
        var c = command.TrimStart();
        var first = c.StartsWith(Q) ? c[1..Math.Max(1, c.IndexOf(Q, 1))] : c.Split(' ')[0];
        return string.Equals(Path.GetFullPath(first), Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase);
    }
}
