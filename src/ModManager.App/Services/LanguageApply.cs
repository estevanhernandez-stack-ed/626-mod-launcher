using ModManager.Core.Text;

namespace ModManager.App.Services;

/// <summary>Both halves of applying a language (L3b, L8a): the .NET cultures and the MRT override. Program runs it at
/// startup, and LanguageSwitch runs it on the UI thread for a live switch.</summary>
internal static class LanguageApply
{
    /// <summary>The languages the picker lists and startup resolves against. Release: UiLanguage.Shipped. Debug: every
    /// culture with tables beside the exe, so a culture can be tested before it ships.</summary>
    public static IReadOnlyList<string> Available()
    {
#if DEBUG
        return UiLanguage.TableCulturesIn(AppContext.BaseDirectory);
#else
        return UiLanguage.Shipped;
#endif
    }

    public static void Apply(string tag)
    {
        UiLanguage.Apply(tag);
        SetResourceLanguage(tag);
    }

    // The MRT half, which x:Uid and ResourceLoader resolve against. Packaged and unpackaged keep the override in
    // different places (L1 trap 2).
    public static void SetResourceLanguage(string tag)
    {
        if (AgentToolService.PackageFamilyName() is not null)
            Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = tag;
        else
            Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = tag;
        SetMuiLanguage(tag);
    }

    // WinUI's own control text (a text box's context menu, the date picker) loads through Windows' MUI loader, which
    // reads neither the .NET culture nor the MRT override: it follows the preferred UI languages of the thread and the
    // process. Without this a language picked in Settings left those menus in the Windows display language (L8,
    // measured on a Release build). Set on the calling thread, which is the UI thread for a live switch, and for the
    // process, so new threads follow. A failure leaves WinUI in the Windows language and never stops the switch.
    private static void SetMuiLanguage(string tag)
    {
        var list = UiLanguage.WinUiFolder(tag) + "\0\0"; // not-prose: a MUI language list, double-null terminated
        try
        {
            SetProcessPreferredUILanguages(MuiLanguageName, list, out _);
            SetThreadPreferredUILanguages(MuiLanguageName, list, out _);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            AppDiagnostics.Log("language", e);
        }
    }

    private const uint MuiLanguageName = 0x8; // MUI_LANGUAGE_NAME

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern bool SetProcessPreferredUILanguages(uint flags, string languages, out uint count);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern bool SetThreadPreferredUILanguages(uint flags, string languages, out uint count);

    public static IReadOnlyList<string> WindowsLanguages()
    {
        try { return Windows.System.UserProfile.GlobalizationPreferences.Languages.ToList(); }
        catch { return new[] { System.Globalization.CultureInfo.CurrentUICulture.Name }; }
    }
}
