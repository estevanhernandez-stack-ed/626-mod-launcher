using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ModManager.Core.Stores;

/// <summary>
/// Covers for Game Pass / Microsoft Store installs. Every such install carries a <c>MicrosoftGame.config</c> naming its
/// Store id, and Microsoft's public product catalog (no key, the endpoint the Store itself reads) answers that id with a
/// 720x1080 "Poster", the same portrait shape as a Steam cover. Pure: the App fetches the URLs and caches the bytes.
/// </summary>
public static class MicrosoftStoreArt
{
    /// <summary>Prefix that marks a cover key as a Store id rather than a Steam app id (always digits).</summary>
    public const string KeyPrefix = "ms-";

    private const string ConfigName = "MicrosoftGame.config";
    private const string ImageHost = "store-images.s-microsoft.com";

    // Store product ids are 12 upper-case letters and digits (9P03JGQ4S1GC). Anything else never reaches a file name
    // or a URL.
    private static readonly Regex StoreIdShape = new("^[0-9A-Z]{12}$", RegexOptions.CultureInvariant);

    /// <summary>The cover key for a game: its Steam app id when it has one, else <c>ms-&lt;StoreId&gt;</c> from its
    /// install, else the Steam app id the manifest gives an EA app game (<see cref="EaCover"/>), else null (the row
    /// keeps its placeholder).</summary>
    public static string? CoverKeyFor(GameEntry game)
    {
        if (!string.IsNullOrEmpty(game.SteamAppId)) return game.SteamAppId;
        if (StoreIdFor(game.GameRoot) is { } id) return KeyPrefix + id;
        return EaCover.SteamAppIdFor(game.EaContentId);
    }

    /// <summary><see cref="CoverKeyFor(GameEntry)"/> against a given manifest instead of the effective one.</summary>
    public static string? CoverKeyFor(GameEntry game, IReadOnlyList<ModManager.Core.Manifest.GameManifestEntry> manifest)
    {
        if (!string.IsNullOrEmpty(game.SteamAppId)) return game.SteamAppId;
        if (StoreIdFor(game.GameRoot) is { } id) return KeyPrefix + id;
        return EaCover.SteamAppIdFor(game.EaContentId, manifest);
    }

    /// <summary>The Store id a cover key names, or null for a Steam key or anything malformed.</summary>
    public static string? StoreIdOfKey(string? key)
        => key is not null && key.StartsWith(KeyPrefix, StringComparison.Ordinal) && IsStoreId(key[KeyPrefix.Length..])
            ? key[KeyPrefix.Length..] : null;

    /// <summary>The Store id from the install's <c>MicrosoftGame.config</c>, in the game root or its <c>Content</c>
    /// folder (a Game Pass install root holds <c>Content\</c>). Null when there is none or it doesn't read cleanly.
    /// Never throws.</summary>
    public static string? StoreIdFor(string? gameRoot)
    {
        if (string.IsNullOrWhiteSpace(gameRoot)) return null;
        foreach (var dir in new[] { gameRoot, Path.Combine(gameRoot, "Content") })
        {
            var path = Path.Combine(dir, ConfigName);
            try
            {
                if (!File.Exists(path)) continue;
                var id = XDocument.Load(path).Descendants().FirstOrDefault(e => e.Name.LocalName == "StoreId")?.Value.Trim();
                return id is not null && IsStoreId(id) ? id : null;
            }
            catch { return null; }
        }
        return null;
    }

    public static string CatalogUrl(string storeId)
        => $"https://displaycatalog.mp.microsoft.com/v7.0/products/{storeId}?market=US&languages=en-US";   // not-prose: a Microsoft Store catalog URL; market and languages are the API's parameters

    /// <summary>The Poster image from a catalog answer, as an https URL on Microsoft's image host. No poster, a
    /// different host, or an answer that doesn't parse: null. A square BoxArt or a screenshot would sit wrong in a
    /// portrait slot, so they are never used. Never throws.</summary>
    public static string? PosterUrlFrom(string? catalogJson)
    {
        if (string.IsNullOrWhiteSpace(catalogJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(catalogJson);
            if (!doc.RootElement.TryGetProperty("Product", out var product) || product.ValueKind != JsonValueKind.Object) return null;
            if (!product.TryGetProperty("LocalizedProperties", out var props) || props.ValueKind != JsonValueKind.Array) return null;
            foreach (var prop in props.EnumerateArray())
            {
                if (!prop.TryGetProperty("Images", out var images) || images.ValueKind != JsonValueKind.Array) continue;
                foreach (var img in images.EnumerateArray())
                {
                    if (!img.TryGetProperty("ImagePurpose", out var purpose) || purpose.GetString() != "Poster") continue;
                    if (!img.TryGetProperty("Uri", out var uri) || uri.GetString() is not { } raw) continue;
                    var url = raw.StartsWith("//", StringComparison.Ordinal) ? "https:" + raw : raw;
                    if (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
                        && string.Equals(u.Host, ImageHost, StringComparison.OrdinalIgnoreCase))
                        return u.ToString();
                }
            }
            return null;
        }
        catch { return null; }
    }

    private static bool IsStoreId(string s) => StoreIdShape.IsMatch(s);
}
