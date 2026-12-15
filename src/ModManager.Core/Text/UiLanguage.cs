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
    public static readonly IReadOnlyList<string> Shipped = [Fallback];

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
