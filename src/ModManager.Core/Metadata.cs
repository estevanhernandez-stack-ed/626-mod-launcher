using System.Text.RegularExpressions;

namespace ModManager.Core;

/// <summary>
/// Pure mod-metadata helpers. A per-game metadata map keys a mod's BASE name to a real
/// title/description/author/links. When absent, the display name is auto-prettified from
/// the filename. Curated entries win. Mirrors metadata-core.js.
/// </summary>
public static partial class Metadata
{
    [GeneratedRegex(@"[_-]+")]
    private static partial Regex SepRe();

    [GeneratedRegex(@"([a-z0-9])([A-Z])")]
    private static partial Regex CamelRe();

    [GeneratedRegex(@"([A-Za-z])(\d)")]
    private static partial Regex LetterDigitRe();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WsRe();

    [GeneratedRegex(@"\b\w")]
    private static partial Regex WordStartRe();

    public static string Prettify(string? name)
    {
        var original = name ?? "";
        var s = SepRe().Replace(original, " ");
        s = CamelRe().Replace(s, "$1 $2");
        s = LetterDigitRe().Replace(s, "$1 $2");
        s = WsRe().Replace(s, " ").Trim();
        s = WordStartRe().Replace(s, m => m.Value.ToUpperInvariant());
        return s.Length > 0 ? s : original;
    }

    /// <summary>The game's own file on a direct-inject game (Elden Ring's regulation.bin) is named by its file, never by
    /// the mod signature that matched it ("Modded regulation.bin") and never by a mod title in metadata: it is not a
    /// mod. Null for every other row.</summary>
    private static string? GameFileTitle(Mod m)
        => m.IsBase && m.Location == "direct-inject" && m.Files.Count == 1 ? Path.GetFileName(m.Files[0]) : null;

    /// <summary>A direct-inject row's name is already a display name, written in the catalog ("ERSS2 Frame Gen") or
    /// prettified at detection, so it is shown as written. Prettifying it again title-cased file extensions
    /// ("Regulation.Bin") and split model numbers ("ERSS 2").</summary>
    private static string DefaultTitle(Mod m, string source)
        => m.Location == "direct-inject" ? source : Prettify(source);

    /// <summary>
    /// Attach display/credit/link fields to each mod. metaMap is keyed by base (preferred)
    /// or full mod name. Variant suffix is appended to the display title. Mutates and returns.
    /// </summary>
    public static IReadOnlyList<Mod> MergeMetadata(IEnumerable<Mod> mods, IReadOnlyDictionary<string, ModMeta>? metaMap)
    {
        metaMap ??= new Dictionary<string, ModMeta>();
        var list = new List<Mod>();
        foreach (var m in mods)
        {
            ModMeta? e = null;
            if (!string.IsNullOrEmpty(m.Base) && metaMap.TryGetValue(m.Base, out var byBase)) e = byBase;
            else if (metaMap.TryGetValue(m.Name, out var byName)) e = byName;

            var baseSource = string.IsNullOrEmpty(m.Base) ? m.Name : m.Base;
            var baseTitle = GameFileTitle(m) ?? (!string.IsNullOrEmpty(e?.Title) ? e!.Title! : DefaultTitle(m, baseSource));
            m.BaseTitle = baseTitle;
            m.DisplayName = !string.IsNullOrEmpty(m.Variant) ? $"{baseTitle} ({m.Variant})" : baseTitle;
            // Curated description wins, but never wipe an existing one — LooseRootListing rows carry
            // load-bearing text (the unrestorable sentinel's "move back by hand from <dir>" guidance,
            // the "Detected: <evidence>" line) that must survive the merge when no meta entry exists.
            m.Description = e?.Description ?? m.Description;
            m.Author = e?.Author;
            m.AuthorUrl = e?.AuthorUrl;
            m.ModUrl = e?.Url;
            m.Source = e?.Source;
            m.Donate = e?.Donate;
            m.Image = e?.Image;
            m.Downloads = e?.Downloads;
            m.EndorsementCount = e?.EndorsementCount;
            m.Available = e?.Available;
            m.Category = e?.Category;
            m.Version = e?.Version;
            m.NexusLatestVersion = e?.NexusLatestVersion;
            // Nexus's own per-user update flag. Outranks the version compare on the row —
            // see Mod.UpdateAvailable for why an authoritative flag beats a string diff.
            m.NexusUpdateAvailable = e?.NexusUpdateAvailable;
            m.Endorsed = e?.Endorsed;
            m.HasMeta = e is not null;
            if (e is null && m.Builtin && Ue4ssBuiltins.Lookup(m.Name) is { } b)
            {
                m.BaseTitle = b.Title;
                m.DisplayName = !string.IsNullOrEmpty(m.Variant) ? $"{b.Title} ({m.Variant})" : b.Title;
                m.Description = b.Description;
                m.Source = b.DocsUrl;   // shows as the source/docs link
                m.HasMeta = true;        // so the credit line (with the docs link) renders
            }
            list.Add(m);
        }
        return list;
    }
}
