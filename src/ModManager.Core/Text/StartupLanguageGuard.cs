namespace ModManager.Core.Text;

/// <summary>Builds the first window at startup. If the build throws in a language other than English, the caller falls
/// back to English (apply it, save it, log the failure) and the window is built once more. A failure in English, or a
/// second failure, is thrown as before: there is no language left to fall back to. Without this, a saved language
/// whose window cannot build stopped 626 at every launch, because nothing ever changed the setting back.</summary>
public static class StartupLanguageGuard
{
    public static T Build<T>(string language, Func<T> build, Action<Exception> fallBackToEnglish)
    {
        try { return build(); }
        catch (Exception e) when (!string.Equals(language, UiLanguage.Fallback, StringComparison.OrdinalIgnoreCase))
        {
            fallBackToEnglish(e);
            return build();
        }
    }
}
