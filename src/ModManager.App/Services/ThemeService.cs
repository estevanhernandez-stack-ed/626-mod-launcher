using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using ModManager.Core;
using Windows.UI;
using CoreThemes = ModManager.Core.Themes;
using ModManager.App.Text;

namespace ModManager.App.Services;

/// <summary>
/// Applies a Core <see cref="Theme"/> to the app's shared brushes (single instances referenced
/// via {StaticResource}, so setting Color re-themes the live UI with no reload). Also loads
/// user themes from the data dir and imports new ones (validated against the 15-color contract).
/// </summary>
public sealed class ThemeService
{
    private List<Theme> _themes;

    public ThemeService() => _themes = BuildList();

    public IReadOnlyList<Theme> Themes => _themes;
    // 626 Labs (navy) is what a first run opens on. Forge shipped as the default with the
    // vibe-glow reveal in 0.17.0 and was reverted here: the flagship look is a strong opinion to
    // impose on someone who has not asked for one, and the live Store listing's screenshots are
    // the navy set, so an unchosen install now matches what a user was shown before installing.
    // Forge is unchanged and one click away in Settings — this is about what we pick FOR people,
    // not about which theme is better.
    //
    // The user's saved pick outranks this at launch (AppSettingsService.ThemeId, restored in
    // MainViewModel's ctor — F-080); Default covers first-run, a cleared setting, and a deleted
    // user theme. Anyone on 0.17.0 who never chose a theme will move to navy on update, which is
    // the intended effect.
    public Theme Default => CoreThemes.PickActive(_themes, null).Active;

    private static string UserDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ModManagerBuilder", "themes"); // not-prose: folder names

    private static List<Theme> BuildList()
        => CoreThemes.BuildThemeList(CoreThemes.BuiltinThemes, LoadUserThemes()).ToList();

    // Core reads the folder, so the agent's list_themes lists exactly what this list holds.
    private static IEnumerable<(string Id, RawTheme Data)> LoadUserThemes() => CoreThemes.LoadUserThemes(UserDir).Themes;

    public void Reload() => _themes = BuildList();

    /// <summary>Validate + persist a theme from LLM-returned JSON; reload and return the new theme.</summary>
    public Theme ImportUserTheme(string json)
    {
        var raw = CoreThemes.ParseRawTheme(json);
        var name = raw.Tokens.TryGetValue("name", out var n) && !string.IsNullOrWhiteSpace(n) ? n : "Custom"; // not-prose: a default theme name, written to disk as the theme id
        var id = CoreThemes.UserThemeId(name);
        var normalized = CoreThemes.NormalizeTheme(id, raw)
            ?? throw new InvalidOperationException(Loc.Get("Theme_JsonIncomplete"));
        Directory.CreateDirectory(UserDir);
        File.WriteAllText(Path.Combine(UserDir, id + ".json"), json); // not-prose: a file extension
        Reload();
        return _themes.FirstOrDefault(t => t.Id == id) ?? normalized;
    }

    public void Apply(Theme t)
    {
        var res = Application.Current.Resources;
        Set(res, "ThemeBg", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeTitleBg", t["title_bg"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeBarBg", t["bar_bg"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeFooterBg", t["footer_bg"]); // not-prose: a theme resource key and token name
        Set(res, "ThemePanel", t["glass"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeBorder", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeAccent", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeDanger", t["danger"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeWarning", t["warning"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeInk", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeInkSoft", t["text_secondary"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeInkMuted", t["text_muted"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeInkDim", t["text_dim"]); // not-prose: a theme resource key and token name
        Set(res, "ThemeInfo", t["info"]); // not-prose: a theme resource key and token name

        // Presenter-generated text (wave 3, F-047): button/checkbox content, ComboBox display,
        // TextBox input/header/placeholder — reached via system keys, not TextBlock styles.
        Set(res, "ButtonForeground", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ButtonForegroundPointerOver", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ButtonForegroundPressed", t["text_secondary"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxForegroundUnchecked", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxForegroundUncheckedPointerOver", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxForegroundUncheckedPressed", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxForegroundChecked", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxForegroundCheckedPointerOver", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxForegroundCheckedPressed", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxForeground", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxForegroundPointerOver", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxForegroundPressed", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxForegroundFocused", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxForegroundFocusedPressed", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxHeaderForeground", t["text_secondary"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxPlaceHolderForeground", t["text_muted"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxPlaceHolderForegroundPointerOver", t["text_muted"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxPlaceHolderForegroundPressed", t["text_muted"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxPlaceHolderForegroundFocused", t["text_muted"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxPlaceHolderForegroundFocusedPressed", t["text_muted"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxForegroundIndeterminate", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxForegroundIndeterminatePointerOver", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxForegroundIndeterminatePressed", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "TextControlForeground", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "TextControlForegroundPointerOver", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "TextControlForegroundFocused", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "TextControlPlaceholderForeground", t["text_muted"]); // not-prose: a theme resource key and token name
        Set(res, "TextControlPlaceholderForegroundPointerOver", t["text_muted"]); // not-prose: a theme resource key and token name
        Set(res, "TextControlPlaceholderForegroundFocused", t["text_muted"]); // not-prose: a theme resource key and token name
        Set(res, "TextControlHeaderForeground", t["text_secondary"]); // not-prose: a theme resource key and token name

        // ContentDialog + AccentButton resource overrides (declared in App.xaml). Same in-place
        // mutation pattern: WinUI's default popup templates look up these specific keys, and
        // because we re-color them in lockstep with the rest of the theme, every dialog in the
        // app re-themes live without needing an explicit RequestedTheme on each one.
        Set(res, "ContentDialogBackground", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "ContentDialogForeground", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ContentDialogBorderBrush", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "ContentDialogTopOverlay", t["glass"]); // not-prose: a theme resource key and token name
        Set(res, "ContentDialogSeparatorBorderBrush", t["border"]); // not-prose: a theme resource key and token name

        Set(res, "AccentButtonBackground", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "AccentButtonBackgroundPointerOver", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "AccentButtonBackgroundPressed", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "AccentButtonBackgroundDisabled", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "AccentButtonForeground", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "AccentButtonForegroundPointerOver", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "AccentButtonForegroundPressed", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "AccentButtonForegroundDisabled", t["text_secondary"]); // not-prose: a theme resource key and token name

        // Wave-1 system-brush overrides (plain app-level instances; dialogs additionally get the
        // same instances element-scoped via DialogTheming — see App.xaml field notes).
        Set(res, "AccentFillColorDefaultBrush", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "AccentFillColorSecondaryBrush", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "AccentFillColorTertiaryBrush", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "TextOnAccentFillColorPrimaryBrush", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleSwitchFillOn", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleSwitchFillOnPointerOver", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleSwitchFillOnPressed", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleSwitchStrokeOn", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleSwitchStrokeOnPointerOver", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleSwitchStrokeOnPressed", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleSwitchKnobFillOn", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleSwitchKnobFillOnPointerOver", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleSwitchKnobFillOnPressed", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleButtonBackgroundChecked", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleButtonBackgroundCheckedPointerOver", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleButtonBackgroundCheckedPressed", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleButtonForegroundChecked", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleButtonForegroundCheckedPointerOver", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "ToggleButtonForegroundCheckedPressed", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxCheckBackgroundFillChecked", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxCheckBackgroundFillCheckedPointerOver", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxCheckBackgroundFillCheckedPressed", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxCheckBackgroundStrokeChecked", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxCheckBackgroundStrokeCheckedPointerOver", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxCheckBackgroundStrokeCheckedPressed", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxCheckGlyphForegroundChecked", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxCheckGlyphForegroundCheckedPointerOver", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "CheckBoxCheckGlyphForegroundCheckedPressed", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "TextControlBorderBrushFocused", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "TextControlSelectionHighlightColor", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "HyperlinkButtonForeground", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "HyperlinkButtonForegroundPointerOver", t["info"]); // not-prose: a theme resource key and token name
        Set(res, "HyperlinkButtonForegroundPressed", t["accent"]); // not-prose: a theme resource key and token name
        Set(res, "HyperlinkButtonForegroundDisabled", t["text_muted"]); // not-prose: a theme resource key and token name
        Set(res, "TextFillColorPrimaryBrush", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "TextFillColorSecondaryBrush", t["text_secondary"]); // not-prose: a theme resource key and token name

        // ComboBox flyout (game picker + VIEW dropdown).
        Set(res, "ComboBoxDropDownBackground", t["glass"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxDropDownBackgroundPointerOver", t["glass"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxDropDownBackgroundPointerPressed", t["glass"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxDropDownBorderBrush", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxDropDownForeground", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxItemBackgroundSelected", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxItemBackgroundSelectedPointerOver", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxItemBackgroundSelectedPressed", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxItemBackgroundPointerOver", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxItemForegroundSelected", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxItemForegroundSelectedPointerOver", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "ComboBoxItemForegroundPointerOver", t["text"]); // not-prose: a theme resource key and token name

        // MenuFlyout (THEME dropdown, ... More menu, per-row right-click menus).
        Set(res, "MenuFlyoutPresenterBackground", t["glass"]); // not-prose: a theme resource key and token name
        Set(res, "MenuFlyoutPresenterBorderBrush", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "MenuFlyoutItemForeground", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "MenuFlyoutItemBackgroundPointerOver", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "MenuFlyoutItemBackgroundPressed", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "MenuFlyoutItemForegroundPointerOver", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "MenuFlyoutItemForegroundPressed", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "MenuFlyoutSeparatorBackground", t["border"]); // not-prose: a theme resource key and token name

        // InfoBar error severity (F-049) — panel body, danger badge, themed text.
        Set(res, "InfoBarErrorSeverityBackgroundBrush", t["glass"]); // not-prose: a theme resource key and token name
        Set(res, "InfoBarErrorSeverityIconBackground", t["danger"]); // not-prose: a theme resource key and token name
        Set(res, "InfoBarErrorSeverityIconForeground", t["bg"]); // not-prose: a theme resource key and token name
        Set(res, "InfoBarTitleForeground", t["text"]); // not-prose: a theme resource key and token name
        Set(res, "InfoBarMessageForeground", t["text_secondary"]); // not-prose: a theme resource key and token name

        // Row hover glass (F-023).
        Set(res, "ListViewItemBackgroundPointerOver", t["glass"]); // not-prose: a theme resource key and token name
        Set(res, "ListViewItemBackgroundPressed", t["glass"]); // not-prose: a theme resource key and token name

        // Button hover glass (Este's flash catch): hover = glass, pressed = border tone.
        Set(res, "ButtonBackgroundPointerOver", t["glass"]); // not-prose: a theme resource key and token name
        Set(res, "ButtonBackgroundPressed", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "ButtonBorderBrushPointerOver", t["border"]); // not-prose: a theme resource key and token name
        Set(res, "ButtonBorderBrushPressed", t["border"]); // not-prose: a theme resource key and token name

        // Glow rule (F-002): restyle every attached bloom from this theme's accent_bloom token.
        // A theme with alpha 0 reads flat — that's the token doing its job, not a bug.
        Bloom.OnThemeChanged(Parse(t["accent"]), Parse(t["danger"]), t.AccentBloom.Blur, t.AccentBloom.Alpha); // not-prose: theme token names
    }

    private static void Set(ResourceDictionary res, string key, string hex)
    {
        if (res.TryGetValue(key, out var v) && v is SolidColorBrush brush) brush.Color = Parse(hex);
    }

    private static Color Parse(string hex)
    {
        hex = hex.TrimStart('#');
        var r = Convert.ToByte(hex.Substring(0, 2), 16);
        var g = Convert.ToByte(hex.Substring(2, 2), 16);
        var b = Convert.ToByte(hex.Substring(4, 2), 16);
        return Color.FromArgb(255, r, g, b);
    }
}
