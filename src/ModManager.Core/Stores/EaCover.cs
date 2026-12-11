using System.Text.RegularExpressions;
using ModManager.Core.Manifest;

namespace ModManager.Core.Stores;

/// <summary>
/// The cover for an EA app game is the same game's Steam poster. The EA app keeps only landscape key art, and
/// cutting a portrait out of that is not the box art. The manifest entry that names a game's EA content id also
/// names its Steam app id, and Steam's library capsule is the real 2:3 poster, fetched like any Steam game's.
/// A game the manifest gives no Steam id keeps its placeholder.
/// </summary>
public static class EaCover
{
    // A Steam app id becomes a cover file name and a CDN path, so only digits pass.
    private static readonly Regex SteamIdShape = new("^[0-9]{1,10}$", RegexOptions.CultureInvariant);

    private static int _generation = -1;
    private static IReadOnlyDictionary<string, string> _byContentId = new Dictionary<string, string>();
    private static readonly object Gate = new();

    /// <summary>The Steam app id the manifest gives for an EA content id, or null when there is none.</summary>
    public static string? SteamAppIdFor(string? contentId, IReadOnlyList<GameManifestEntry> games)
    {
        if (string.IsNullOrEmpty(contentId)) return null;
        foreach (var g in games)
            if (string.Equals(g.Stores.EaContentId, contentId, StringComparison.Ordinal)
                && g.Stores.SteamAppId is { } steam && SteamIdShape.IsMatch(steam))
                return steam;
        return null;
    }

    /// <summary><see cref="SteamAppIdFor(string?, IReadOnlyList{GameManifestEntry})"/> against the effective manifest,
    /// indexed once per manifest generation so a library of rows doesn't re-merge the feed per row.</summary>
    public static string? SteamAppIdFor(string? contentId)
    {
        if (string.IsNullOrEmpty(contentId)) return null;
        var gen = EffectiveManifest.Generation;
        lock (Gate)
        {
            if (gen != _generation)
            {
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var g in EffectiveManifest.Current.Games)
                    if (g.Stores.EaContentId is { Length: > 0 } ea && !map.ContainsKey(ea)
                        && SteamAppIdFor(ea, new[] { g }) is { } steam)
                        map[ea] = steam;
                _byContentId = map;
                _generation = gen;
            }
            return _byContentId.TryGetValue(contentId, out var id) ? id : null;
        }
    }
}
