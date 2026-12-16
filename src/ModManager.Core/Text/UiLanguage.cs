using System.Globalization;

namespace ModManager.Core.Text;

/// <summary>
/// Which language the App speaks (L3 spec, "Resolving a language"). Resolve picks one shipped tag from the setting, then
/// from the Windows languages, then English. Apply sets the .NET half of it. Pure: the App reads the setting and the
/// Windows list and sets the MRT half.
/// </summary>
public static class UiLanguage
{
    public const string Fallback = "en-US";

    /// <summary>The languages the App has a full table for. Must equal the manifest's Resource list and the
    /// csproj's ShippedUiLanguage items (ShippedLanguagesAgreeTests). Widened only with a translation (L6/L8).</summary>
    public static readonly IReadOnlyList<string> Shipped = new[] { Fallback, "de-DE", "ru-RU", "zh-Hans" };

    /// <summary>The folder name WinUI keeps its own control text under for <paramref name="tag"/>, which Windows' MUI
    /// loader is asked for (L8). Mostly the tag itself; WinUI's Simplified Chinese is zh-CN. The csproj's
    /// ShippedUiLanguage Mui names must agree (ShippedLanguagesAgreeTests).</summary>
    public static string WinUiFolder(string tag)
        => tag.Equals("zh-Hans", StringComparison.OrdinalIgnoreCase) ? "zh-CN" : tag;

    // A BCP-47 tag is short. Anything longer is not one, and ICU need not be asked.
    private const int MaxTagLength = 85;

    public static string Resolve(string? setting, IReadOnlyList<string> windowsLanguages, IReadOnlyList<string> shipped)
    {
        if (Match(setting, shipped) is { } fromSetting) return fromSetting;
        foreach (var w in windowsLanguages)
            if (Match(w, shipped) is { } fromWindows) return fromWindows;
        return Fallback;
    }

    /// <summary>Set both .NET cultures, on this thread and as the default for every new one. CoreText and every
    /// ToString read these.</summary>
    public static CultureInfo Apply(string tag)
    {
        var c = CultureInfo.GetCultureInfo(tag);
        CultureInfo.DefaultThreadCurrentCulture = c;
        CultureInfo.DefaultThreadCurrentUICulture = c;
        CultureInfo.CurrentCulture = c;
        CultureInfo.CurrentUICulture = c;
        return c;
    }

    /// <summary>A culture the layout harness names, as its canonical name, or null for blank, unknown or over-long text.
    /// Not limited to <see cref="Shipped"/>: the App reads it in Debug builds only.</summary>
    public static string? ParseOverride(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxTagLength) return null;
        try { return CultureInfo.GetCultureInfo(value.Trim(), predefinedOnly: true).Name; }
        catch (CultureNotFoundException) { return null; }
    }

    /// <summary>The satellite each culture's Core table compiles to. A folder beside the exe that holds it is a culture
    /// with tables (the App's own tables compile into resources.pri and leave no folder).</summary>
    public const string CoreSatellite = "ModManager.Core.resources.dll"; // not-prose: file name

    // Each language named in its own language, the same in every table, so a person who cannot read the current
    // language can still find their own. Data, not table keys (L8a spec, "The picker").
    private static readonly Dictionary<string, string> OwnNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en-US"] = "English", // not-prose: a language's own name
        ["de-DE"] = "Deutsch", // not-prose: a language's own name
        ["ru-RU"] = "\u0420\u0443\u0441\u0441\u043a\u0438\u0439", // not-prose: a language's own name
        ["zh-Hans"] = "\u7b80\u4f53\u4e2d\u6587", // not-prose: a language's own name
    };

    public static bool HasOwnName(string tag) => OwnNames.ContainsKey(tag);

    /// <summary>The language's name in that language. A culture without an entry gives ICU's native name.</summary>
    public static string NativeName(string tag)
        => OwnNames.TryGetValue(tag, out var name) ? name : CultureInfo.GetCultureInfo(tag).NativeName;

    /// <summary>The cultures that have tables, from folder names: English first, then the rest in ordinal order. A name
    /// that is not a predefined culture is skipped.</summary>
    public static IReadOnlyList<string> TableCultures(IEnumerable<string> cultureFolders)
    {
        var rest = cultureFolders.Select(ParseOverride).OfType<string>()
            .Where(c => !string.Equals(c, Fallback, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.Ordinal);
        return [Fallback, .. rest];
    }

    /// <summary><see cref="TableCultures"/> for the folders under <paramref name="baseDirectory"/> that hold
    /// <see cref="CoreSatellite"/>. A folder that cannot be read gives <see cref="Shipped"/>.</summary>
    public static IReadOnlyList<string> TableCulturesIn(string baseDirectory)
    {
        try
        {
            return TableCultures(Directory.EnumerateDirectories(baseDirectory)
                .Where(d => File.Exists(Path.Combine(d, CoreSatellite)))
                .Select(d => Path.GetFileName(d)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Shipped; }
    }

    /// <summary>The entry of <paramref name="available"/> that <paramref name="tag"/> picks, or null.</summary>
    public static string? Listed(string? tag, IReadOnlyList<string> available) => Match(tag, available);

    // The most specific match wins: the tag itself, then each parent, against each shipped tag's own chain.
    private static string? Match(string? tag, IReadOnlyList<string> shipped)
    {
        foreach (var name in Chain(tag))
            foreach (var s in shipped)
                if (Chain(s).Contains(name, StringComparer.OrdinalIgnoreCase)) return s;
        return null;
    }

    private static bool HasScript(string name)
        => name.Split('-').Any(seg => seg.Length == 4 && seg.All(char.IsLetter));

    // The tag and its parents, most specific first, without the invariant culture. A chain with a script level (a
    // 4-letter subtag: zh-TW -> zh-Hant -> zh, or zh-Hant -> zh) drops its bare language, so Traditional never matches
    // Simplified through "zh". Never throws: a tag ICU rejects is an empty chain, and one ICU makes up matches nothing.
    private static List<string> Chain(string? tag)
    {
        var names = new List<string>();
        if (string.IsNullOrWhiteSpace(tag) || tag.Length > MaxTagLength) return names;
        CultureInfo c;
        try { c = CultureInfo.GetCultureInfo(tag.Trim()); }
        catch { return names; }
        for (; !string.IsNullOrEmpty(c.Name); c = c.Parent) names.Add(c.Name);
        if (names.Any(HasScript)) names.RemoveAt(names.Count - 1);
        return names;
    }
}
