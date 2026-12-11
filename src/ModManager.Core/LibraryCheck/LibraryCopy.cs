namespace ModManager.Core.LibraryCheck;

/// <summary>Small wording helpers for the library check's sentences.</summary>
public static class LibraryCopy
{
    /// <summary>"ELDEN RING's", "Monster Hunter Wilds'": a name ending in s takes the apostrophe alone.</summary>
    public static string Possessive(string name)
        => name.EndsWith('s') || name.EndsWith('S') ? name + "'" : name + "'s";
}
