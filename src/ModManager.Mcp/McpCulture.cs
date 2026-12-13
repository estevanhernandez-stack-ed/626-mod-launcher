using System.Globalization;

namespace ModManager.Mcp;

/// <summary>
/// The agent tool stays English (ruling D, 2026-12-13): agents read and parse its strings. Core's sentences come from
/// CoreStrings.resx in whatever UI culture the process has, so the tool pins the invariant one and gets the neutral
/// English, the same English the App shows, from the same file. Only the UI culture: numbers and dates in tool output
/// are unchanged.
/// </summary>
public static class McpCulture
{
    public static void Pin()
    {
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
    }
}
