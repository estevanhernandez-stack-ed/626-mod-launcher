namespace ModManager.Core.Plugins;

/// <summary>A packaged (Store) 626 may have its AppData writes redirected into its own LocalCache, where the
/// game never looks. A Plugins.txt there means 626's edit missed the real file.</summary>
public static class PluginsTxtRedirect
{
    public static bool IsRedirected(string localAppData, string cacheCounterpartLocal, string pluginsTxtPath)
        => File.Exists(Path.Combine(cacheCounterpartLocal, Path.GetRelativePath(localAppData, pluginsTxtPath)));
}
