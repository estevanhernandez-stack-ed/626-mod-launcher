namespace ModManager.Mcp;

/// <summary>Where the MCP reads the launcher's on-disk state. Defaults to the launcher's data root
/// (<c>%APPDATA%/ModManagerBuilder</c>); settable so tests and alternate installs can point elsewhere.</summary>
public static class McpConfig
{
    public static string DataRoot { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ModManagerBuilder");

    /// <summary>Where the launcher keeps its machine-local state (the cached game-definition feed, logs).
    /// Defaults to <c>%LOCALAPPDATA%/ModManagerBuilder</c>. On a Store-only install the app's copy lives in
    /// the package's LocalCache instead, and the launcher passes it with <c>--local-root</c>.</summary>
    public static string LocalRoot { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModManagerBuilder");
}
