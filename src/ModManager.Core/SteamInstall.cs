namespace ModManager.Core;

/// <summary>
/// The Steam facts about one installed game that can be read from its own folder: the build Steam says is installed.
/// A Steam game lives at <c>&lt;library&gt;\steamapps\common\&lt;installdir&gt;</c>, and its record at
/// <c>&lt;library&gt;\steamapps\appmanifest_&lt;appid&gt;.acf</c>. Read-only, and never throws: anything unreadable or
/// off Steam answers null.
/// </summary>
public static class SteamInstall
{
    /// <summary>The Steam buildid installed for the game that holds <paramref name="folder"/> (its root or any folder
    /// inside it). With <paramref name="appId"/> its manifest is read directly; otherwise the library's manifests are
    /// matched on <c>installdir</c>. Null when the folder is not under a Steam library or no manifest names it.</summary>
    public static string? BuildIdFor(string? folder, string? appId = null)
    {
        try
        {
            if (string.IsNullOrEmpty(folder)) return null;
            var (steamapps, installDir) = Locate(Path.GetFullPath(folder));
            if (steamapps is null || installDir is null) return null;

            if (!string.IsNullOrEmpty(appId))
            {
                var direct = Path.Combine(steamapps, $"appmanifest_{appId}.acf");   // not-prose: a Steam manifest file name
                if (File.Exists(direct)
                    && SteamParse.ParseAppManifest(File.ReadAllText(direct)) is { } m
                    && string.Equals(m.InstallDir, installDir, StringComparison.OrdinalIgnoreCase))
                    return Blank(m.BuildId);
            }
            foreach (var acf in Directory.EnumerateFiles(steamapps, "appmanifest_*.acf"))
            {
                AppManifest m;
                try { m = SteamParse.ParseAppManifest(File.ReadAllText(acf)); }
                catch { continue; }
                if (string.Equals(m.InstallDir, installDir, StringComparison.OrdinalIgnoreCase)) return Blank(m.BuildId);
            }
            return null;
        }
        catch { return null; }
    }

    // Walk up to the "common" folder whose parent is "steamapps"; the folder just below common is the game's installdir.
    private static (string? SteamApps, string? InstallDir) Locate(string full)
    {
        var dir = new DirectoryInfo(Path.TrimEndingDirectorySeparator(full));
        DirectoryInfo? below = null;
        while (dir is not null)
        {
            if (below is not null && dir.Name.Equals("common", StringComparison.OrdinalIgnoreCase)
                && dir.Parent is { } sa && sa.Name.Equals("steamapps", StringComparison.OrdinalIgnoreCase))
                return (sa.FullName, below.Name);
            below = dir;
            dir = dir.Parent;
        }
        return (null, null);
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
