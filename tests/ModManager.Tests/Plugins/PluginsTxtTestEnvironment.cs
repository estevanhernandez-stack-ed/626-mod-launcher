using System.Runtime.CompilerServices;
using ModManager.Core;
using ModManager.Core.Plugins;
using ModManager.Core.RestorePoints;

namespace ModManager.Tests.Plugins;

/// <summary>No test may ever read or write the real %LOCALAPPDATA% Plugins.txt (Neb has a live Skyrim SE),
/// or ask the real process list. Set once for the whole test assembly; a test that needs a Plugins.txt
/// uses <see cref="PluginsTxtEnvironment.Use"/> with its own temp folder.</summary>
internal static class PluginsTxtTestEnvironment
{
    [ModuleInitializer]
    internal static void Init()
    {
        PluginsTxtEnvironment.DefaultLocalAppData = TestSupport.TempDir("mmb-localappdata-");
        PluginsTxtEnvironment.DefaultProbe = new FixedProbe(false);
    }

    internal sealed class FixedProbe(bool running) : IGameRunningProbe
    {
        public bool AnyRunning(GameEntry game) => running;
    }
}
