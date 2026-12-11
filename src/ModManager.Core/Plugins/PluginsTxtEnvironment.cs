using ModManager.Core.RestorePoints;

namespace ModManager.Core.Plugins;

/// <summary>Where 626 looks for Plugins.txt and how it asks whether the game is running. Process-wide
/// defaults for the app and the agent tool; a per-flow override for tests, which must never touch the
/// real LocalAppData.</summary>
public static class PluginsTxtEnvironment
{
    private static readonly AsyncLocal<string?> LocalOverride = new();
    private static readonly AsyncLocal<IGameRunningProbe?> ProbeOverride = new();

    public static string? DefaultLocalAppData { get; set; }
    public static IGameRunningProbe DefaultProbe { get; set; } = new SystemProcessProbe();

    public static string LocalAppData => LocalOverride.Value ?? DefaultLocalAppData
        ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    public static IGameRunningProbe RunningProbe => ProbeOverride.Value ?? DefaultProbe;

    public static IDisposable Use(string? localAppData = null, IGameRunningProbe? probe = null)
    {
        var (oldLocal, oldProbe) = (LocalOverride.Value, ProbeOverride.Value);
        if (localAppData is not null) LocalOverride.Value = localAppData;
        if (probe is not null) ProbeOverride.Value = probe;
        return new Restore(() => { LocalOverride.Value = oldLocal; ProbeOverride.Value = oldProbe; });
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
