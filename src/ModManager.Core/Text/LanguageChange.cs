namespace ModManager.Core.Text;

public enum LanguageChangeKind { Busy, WriteOnly, Switch }

/// <summary>What a pick in the Language picker does, and the language it resolves to.</summary>
public sealed record LanguageChangeDecision(LanguageChangeKind Kind, string Tag);

/// <summary>The Language picker's decisions (L8a). Pure: the App passes the Windows languages and the list.</summary>
public static class LanguageChange
{
    /// <summary>Busy: no swap (a dialog or an operation holds window 1). WriteOnly: the setting changes and the language
    /// does not (Follow Windows on a Windows already in the current language). Switch: rebuild the window in Tag.</summary>
    public static LanguageChangeDecision Decide(string? requested, string current, bool busy,
        IReadOnlyList<string> windowsLanguages, IReadOnlyList<string> available)
    {
        var tag = UiLanguage.Resolve(requested, windowsLanguages, available);
        if (busy) return new(LanguageChangeKind.Busy, tag);
        return string.Equals(tag, current, StringComparison.OrdinalIgnoreCase)
            ? new(LanguageChangeKind.WriteOnly, tag)
            : new(LanguageChangeKind.Switch, tag);
    }

    /// <summary>The picker entry a stored setting selects: its list entry, or "" (Follow Windows) for no setting or a
    /// language the list does not hold.</summary>
    public static string PickerSelection(string? setting, IReadOnlyList<string> available)
        => UiLanguage.Listed(setting, available) ?? "";
}
