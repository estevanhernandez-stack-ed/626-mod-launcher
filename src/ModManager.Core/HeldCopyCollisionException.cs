using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>
/// A toggle refused because two copies of the same mod would collide: one live in the game folder,
/// one turned off and held. Nothing was moved, and both copies are where they were.
///
/// <para>Its own type so <see cref="ErrorRemedy"/> can pass the message through as written. The generic
/// advice ("try again after a Refresh") would send the user round in a circle: refreshing changes
/// nothing, because the fix is choosing which copy to keep.</para>
/// </summary>
public sealed class HeldCopyCollisionException : InvalidOperationException, ICoreText
{
    private readonly CoreTextParts? _parts;

    /// <summary>A message already composed (the sites that have not moved to the table yet). Its log text is the message.</summary>
    public HeldCopyCollisionException(string message) : base(message) { }

    /// <summary>A sentence from the table: read in the person's language, logged in English.</summary>
    public HeldCopyCollisionException(string key, object?[] args) : this(new CoreTextParts(key, args)) { }

    private HeldCopyCollisionException(CoreTextParts parts) : base(parts.Localized) => _parts = parts;

    /// <summary>The table key, or empty for a message composed outside the table.</summary>
    public string TextKey => _parts?.Key ?? "";
    public IReadOnlyList<object?> TextArgs => _parts?.Args ?? [];
    public string EnglishMessage => _parts?.English ?? Message;
}
