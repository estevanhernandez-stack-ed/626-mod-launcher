using System.Text.RegularExpressions;

namespace ModManager.Core.Activation;

/// <summary>A request that arrived from outside 626 as a URL: a desktop icon's <c>mod626:</c> link or a Nexus
/// <c>nxm:</c> link (spec 2026-12-29-outside-activation-design, section 1). Pure. Nothing in a URL is ever used as a
/// path: a game id is a registry lookup key, and a Nexus domain is matched against the registered games.</summary>
public abstract record ActivationRequest
{
    public const int MaxLength = 2048;
    public const string AppScheme = "mod626"; // not-prose: a URL scheme
    public const string NexusScheme = "nxm"; // not-prose: a URL scheme

    // A registry id: what Slugify and UniqueId produce, plus '.' and '_' for older entries. Never a path separator.
    private static readonly Regex GameId = new("^[a-z0-9][a-z0-9._-]{0,99}\\z", RegexOptions.CultureInvariant);
    private static readonly Regex Domain = new("^[a-z0-9][a-z0-9-]{0,79}\\z", RegexOptions.CultureInvariant);

    public static ActivationRequest? Parse(string? url)
    {
        if (string.IsNullOrEmpty(url) || url.Length > MaxLength) return null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme.Equals(AppScheme, StringComparison.OrdinalIgnoreCase)) return ParsePlay(uri);
        if (uri.Scheme.Equals(NexusScheme, StringComparison.OrdinalIgnoreCase)) return ParseNexus(uri);
        return null;
    }

    private static ActivationRequest? ParsePlay(Uri uri)
    {
        if (!uri.Host.Equals("play", StringComparison.OrdinalIgnoreCase)) return null; // not-prose: a URL host
        // OriginalString, not the normalized path: Uri collapses "../" and decodes "%2F", which would let a hostile
        // link pass the id check. The raw segment must already be a plain id.
        var raw = RawPath(uri.OriginalString).Trim('/');
        if (raw.Contains('/') || !GameId.IsMatch(raw)) return null;
        var mode = Query(uri, "mode")?.ToLowerInvariant() switch // not-prose: a query key
        {
            "modded" => LaunchMode.Modded, // not-prose: a query value
            "vanilla" => LaunchMode.Vanilla, // not-prose: a query value
            _ => (LaunchMode?)null,
        };
        return mode is { } m ? new PlayRequest(raw, m) : null;
    }

    private static ActivationRequest? ParseNexus(Uri uri)
    {
        var domain = uri.Host.ToLowerInvariant();
        if (!Domain.IsMatch(domain)) return null;
        var parts = RawPath(uri.OriginalString).Trim('/').Split('/');
        if (parts.Length != 4 || parts[0] != "mods" || parts[2] != "files") return null; // not-prose: URL path segments
        if (!PositiveLong(parts[1], out var modId) || !PositiveLong(parts[3], out var fileId)) return null;
        var key = Query(uri, "key"); // not-prose: a query key
        if (string.IsNullOrEmpty(key) || !long.TryParse(Query(uri, "expires"), System.Globalization.NumberStyles.None, // not-prose: a query key
                System.Globalization.CultureInfo.InvariantCulture, out var expires)) return null;
        long? userId = PositiveLong(Query(uri, "user_id"), out var u) ? u : null; // not-prose: a query key
        return new NexusDownloadRequest(domain, modId, fileId, key, expires, userId);
    }

    /// <summary>The path as written, between the authority and the query, never decoded.</summary>
    private static string RawPath(string original)
    {
        var afterScheme = original.IndexOf("://", StringComparison.Ordinal);
        if (afterScheme < 0) return "";
        var rest = original[(afterScheme + 3)..];
        var q = rest.IndexOf('?');
        if (q >= 0) rest = rest[..q];
        var slash = rest.IndexOf('/');
        return slash < 0 ? "" : rest[slash..];
    }

    private static string? Query(Uri uri, string name)
    {
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            if (eq <= 0) continue;
            if (pair[..eq].Equals(name, StringComparison.OrdinalIgnoreCase)) return Uri.UnescapeDataString(pair[(eq + 1)..]);
        }
        return null;
    }

    private static bool PositiveLong(string? s, out long value)
        => long.TryParse(s, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out value) && value > 0;

    /// <summary>The first argument that is a mod626: or nxm: URL. Velopack's own arguments never are.</summary>
    public static string? UrlIn(IEnumerable<string> args)
        => args.FirstOrDefault(a => IsOurScheme(a.Trim('"')))?.Trim('"');

    /// <summary>The URL inside a redirected activation's command line (WinAppSDK hands it over as one string).</summary>
    public static string? UrlInCommandLine(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine)) return null;
        foreach (var token in Tokens(commandLine)) if (IsOurScheme(token)) return token;
        return null;
    }

    private static IEnumerable<string> Tokens(string line)
    {
        var i = 0;
        while (i < line.Length)
        {
            while (i < line.Length && line[i] == ' ') i++;
            if (i >= line.Length) yield break;
            int end;
            if (line[i] == '"') { end = line.IndexOf('"', i + 1); if (end < 0) end = line.Length; yield return line[(i + 1)..end]; i = end + 1; } // not-prose: char quote delimiters, not a sentence
            else { end = line.IndexOf(' ', i); if (end < 0) end = line.Length; yield return line[i..end]; i = end; }
        }
    }

    private static bool IsOurScheme(string s)
        => s.StartsWith(AppScheme + ":", StringComparison.OrdinalIgnoreCase)
           || s.StartsWith(NexusScheme + ":", StringComparison.OrdinalIgnoreCase);
}

public sealed record PlayRequest(string GameId, LaunchMode Mode) : ActivationRequest;

public sealed record NexusDownloadRequest(string Domain, long ModId, long FileId, string Key, long Expires, long? UserId)
    : ActivationRequest;
