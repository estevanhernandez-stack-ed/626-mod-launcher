using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ModManager.Core.Stores;

/// <summary>
/// A Game Pass / Microsoft Store install, read from the <c>MicrosoftGame.config</c> every such install carries (in the
/// game root or its <c>Content\</c> folder). It says which package the folder belongs to, so 626 can launch it the way
/// Windows does (<c>shell:AppsFolder\&lt;family&gt;!&lt;app&gt;</c>) and never through a Steam id a curated pick carried in.
/// Pure: a file read, no package API. Null when the folder isn't one, or its config doesn't read cleanly.
/// </summary>
public sealed record MicrosoftStoreInstall(string PackageFamilyName, string? StoreId, string? AppId)
{
    public const string StoreSource = "xbox";
    public const string LaunchLabel = "Play (Xbox app)"; // not-prose: a launch-target label, persisted in games.json and compared by value (LibraryChecker.SameTargets)

    private const string ConfigName = "MicrosoftGame.config";
    private const string Crockford = "0123456789abcdefghjkmnpqrstvwxyz";

    // Package names and app ids are letters, digits, dots and dashes. Both end up inside a shell: link, so nothing
    // else is trusted.
    private static readonly Regex PackagePart = new("^[A-Za-z0-9.-]{1,64}$", RegexOptions.CultureInvariant);
    private static readonly Regex StoreIdShape = new("^[0-9A-Z]{12}$", RegexOptions.CultureInvariant);

    /// <summary>The link Windows starts this game with, or null when the config names no executable id.</summary>
    public string? LaunchUri => AppId is null ? null : $@"shell:AppsFolder\{PackageFamilyName}!{AppId}"; // not-prose: a launch URI

    public static MicrosoftStoreInstall? Read(string? gameRoot)
    {
        if (string.IsNullOrWhiteSpace(gameRoot)) return null;
        foreach (var dir in new[] { gameRoot, Path.Combine(gameRoot, "Content") })
        {
            var path = Path.Combine(dir, ConfigName);
            try
            {
                if (!File.Exists(path)) continue;
                return Parse(XDocument.Load(path));
            }
            catch { return null; }
        }
        return null;
    }

    private static MicrosoftStoreInstall? Parse(XDocument doc)
    {
        XElement? First(string name) => doc.Descendants().FirstOrDefault(e => e.Name.LocalName == name);

        var identity = First("Identity");
        var name = identity?.Attribute("Name")?.Value.Trim();
        var publisher = identity?.Attribute("Publisher")?.Value.Trim();
        if (name is null || !PackagePart.IsMatch(name) || string.IsNullOrEmpty(publisher)) return null;

        var storeId = First("StoreId")?.Value.Trim();
        var appId = doc.Descendants().Where(e => e.Name.LocalName == "Executable")
            .Select(e => e.Attribute("Id")?.Value.Trim()).FirstOrDefault(id => id is not null && PackagePart.IsMatch(id));

        return new MicrosoftStoreInstall(
            $"{name}_{PublisherId(publisher)}",
            storeId is not null && StoreIdShape.IsMatch(storeId) ? storeId : null,
            appId);
    }

    /// <summary>The 13-character publisher id Windows appends to a package name: the first 8 bytes of SHA-256 over the
    /// publisher string in UTF-16LE, as Crockford base32 (65 bits, the last padded with zeros).</summary>
    public static string PublisherId(string publisher)
    {
        var hash = SHA256.HashData(Encoding.Unicode.GetBytes(publisher));
        ulong v = 0;
        for (var i = 0; i < 8; i++) v = (v << 8) | hash[i];
        var sb = new StringBuilder(13);
        for (var i = 0; i < 12; i++) sb.Append(Crockford[(int)((v >> (59 - 5 * i)) & 0x1F)]);
        sb.Append(Crockford[(int)((v & 0xF) << 1)]);   // last 4 bits, then one zero bit
        return sb.ToString();
    }
}
