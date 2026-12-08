using ModManager.Core;
using ModManager.Core.AgentTool;
using ModManager.Core.Plugins;

namespace ModManager.App.Services;

/// <summary>Store build only: did 626's Plugins.txt edit land in the package's LocalCache instead of the real
/// %LOCALAPPDATA%? Unpackaged builds have no LocalCache and always answer false.</summary>
public static class PluginsTxtWriteCheck
{
    public const string RedirectedMessage =
        "626's change to Plugins.txt landed in the Store app's private copy, so the game won't see it. Nothing in your game was changed.";

    public static bool Redirected(GameContext c)
    {
        var family = AgentToolService.PackageFamilyName();
        if (family is null || PluginsTxtSync.For(c) is not { } sync) return false;
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return PluginsTxtRedirect.IsRedirected(localAppData, DataRootProbe.CacheCounterpart(localAppData, family, "Local"), sync.Path);
    }
}
