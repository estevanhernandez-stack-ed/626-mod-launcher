using ModManager.Core.Text;

namespace ModManager.App.Services;

/// <summary>Both halves of applying a language (L3b, L8a): the .NET cultures and the MRT override. Program runs it at
/// startup, and LanguageSwitch runs it on the UI thread for a live switch.</summary>
internal static class LanguageApply
{
    /// <summary>The languages the picker lists and startup resolves against. Release: UiLanguage.Shipped. Debug: every
    /// culture with tables beside the exe, so a switch can be tested before L8 widens Shipped.</summary>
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
    }

    public static IReadOnlyList<string> WindowsLanguages()
    {
        try { return Windows.System.UserProfile.GlobalizationPreferences.Languages.ToList(); }
        catch { return new[] { System.Globalization.CultureInfo.CurrentUICulture.Name }; }
    }
}
