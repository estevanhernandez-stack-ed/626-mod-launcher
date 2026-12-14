namespace ModManager.Core.LibraryCheck;

/// <summary>Small wording helpers for the library check's sentences.</summary>
public static class LibraryCopy
{
    /// <summary>True when a name ends in s or S, so its possessive takes the apostrophe alone ("Monster Hunter Wilds'").
    /// It only picks which whole-sentence key to read; the table holds the apostrophe.</summary>
    public static bool EndsInS(string name) => name.EndsWith('s') || name.EndsWith('S');
}
