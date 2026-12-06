namespace ModManager.Core.AgentTool;

/// <summary>
/// Where one of the launcher's data folders physically is. A Store-only install's AppData writes are
/// redirected into <c>%LOCALAPPDATA%\Packages\&lt;family&gt;\LocalCache\{Roaming,Local}</c> whenever the real
/// folder didn't already exist, and the app can't tell from the path it uses. The agent tool runs outside
/// the package and must be told the physical folder, or it reads an empty registry.
///
/// <para>The test: write a probe through the app's own view, look for it in the LocalCache counterpart,
/// then remove it. A probe is a zero-byte file 626 names and owns, so deleting it is not the file-op law's
/// concern.</para>
/// </summary>
public static class DataRootProbe
{
    public sealed record Resolution(string Root, bool Redirected, string? Note);

    public static string CacheCounterpart(string localAppData, string packageFamilyName, string kind)
        => Path.Combine(localAppData, "Packages", packageFamilyName, "LocalCache", kind, "ModManagerBuilder");

    public static Resolution Resolve(string viewRoot, string? cacheCounterpart, string? probeName = null)
    {
        if (cacheCounterpart is null) return new Resolution(viewRoot, false, null);

        var name = probeName ?? ".626-root-probe-" + Guid.NewGuid().ToString("N");
        var viewProbe = Path.Combine(viewRoot, name);
        try
        {
            Directory.CreateDirectory(viewRoot);
            File.WriteAllText(viewProbe, "");
            var landed = File.Exists(Path.Combine(cacheCounterpart, name));
            return new Resolution(landed ? cacheCounterpart : viewRoot, landed, null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new Resolution(viewRoot, false,
                $"Couldn't check where {viewRoot} really is ({e.GetType().Name}); using it as it is.");
        }
        finally
        {
            try { File.Delete(viewProbe); } catch { /* best effort: a leftover zero-byte probe is harmless */ }
        }
    }
}
