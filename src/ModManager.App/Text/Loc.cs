using System.Globalization;
using Microsoft.Windows.ApplicationModel.Resources;
using ModManager.Core.Text;

namespace ModManager.App.Text;

/// <summary>
/// The App's sentences, by key, from Strings/&lt;culture&gt;/Resources.resw (L3 spec, "Loc"). Mirrors CoreText: Get,
/// Format with the data as {0}, {1}, and Plural with the count as {0}. A missing key throws in Debug and returns the
/// key in Release. No culture check before a plural rule: the bootstrap only ever sets a shipped language, so the
/// UI culture always has a table.
/// </summary>
public static class Loc
{
    // Built once. In Debug a failed build throws on every touch (Lazy caches the exception), which is what Debug wants;
    // in Release the failure is logged once and every lookup falls back to its key.
    private static readonly Resettable<ResourceLoader?> Loader = new(Create);

    private static ResourceLoader? Create()
    {
        try { return new ResourceLoader(); }
        catch (Exception e)
        {
            Services.AppDiagnostics.Log("loc", e);
#if DEBUG
            throw new InvalidOperationException("The App's resource table could not be loaded.", e); // not-prose: Debug-only programmer error
#else
            return null;
#endif
        }
    }

    /// <summary>Drop the loader, so the next lookup builds one in the language now applied (L8a). Call it on the UI
    /// thread, after LanguageApply.Apply.</summary>
    public static void Reset() => Loader.Reset();

    public static string Get(string key) => Lookup(key);

    public static string Format(string key, params object?[] args)
        => string.Format(CultureInfo.CurrentCulture, Lookup(key), args);

    public static string Plural(string key, long n, params object?[] args)
    {
        var value = TryGet($"{key}_{Plurals.Category(CultureInfo.CurrentUICulture, n)}")
            ?? Lookup($"{key}_{Plurals.Category(CultureInfo.InvariantCulture, n)}");
        return string.Format(CultureInfo.CurrentCulture, value, [n, .. args]);
    }

    private static string? TryGet(string key)
    {
        var loader = Loader.Value;
        if (loader is null) return null;
        try
        {
            var s = loader.GetString(key);
            return string.IsNullOrEmpty(s) ? null : s;
        }
        catch { return null; } // MRT reports a missing key as an empty string or a COM error, depending on the path
    }

    private static string Lookup(string key)
    {
        if (TryGet(key) is { } s) return s;
#if DEBUG
        throw new KeyNotFoundException(key);
#else
        return key;
#endif
    }
}
