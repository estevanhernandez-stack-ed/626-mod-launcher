using System.Globalization;

namespace ModManager.Core.Text;

/// <summary>Arguments a keyed sentence needs to treat specially.</summary>
public static class CoreTextArg
{
    /// <summary>An inner exception's message, embedded in an outer sentence. Shown, it is the message itself (OS text
    /// is already in the person's language). Composed in English for a log or a file on disk, it is
    /// <see cref="CoreTextLog.English"/>, so a keyed inner failure never leaves German inside an English record.</summary>
    public static object MessageOf(Exception e, bool trimPeriod = false) => new EmbeddedMessage(e, trimPeriod);

    /// <summary>A list of names embedded in a sentence an exception keeps as key and arguments. Shown, it is
    /// <see cref="CoreText.List"/> in the person's language. Composed in English for a log or a file on disk, it is
    /// <see cref="CoreText.ListInvariant"/>, so a list read from a German table never leaves German inside an English record.</summary>
    public static object ListOf(IEnumerable<string> items, ListKind kind = ListKind.And) => new EmbeddedList([.. items], kind);

    private sealed class EmbeddedList(IReadOnlyList<string> items, ListKind kind) : IFormattable
    {
        public string ToString(string? format, IFormatProvider? provider)
            => provider is EnglishFormat ? CoreText.ListInvariant(items, kind) : CoreText.List(items, kind);

        public override string ToString() => CoreText.List(items, kind);
    }

    private sealed class EmbeddedMessage(Exception inner, bool trimPeriod) : IFormattable
    {
        public string ToString(string? format, IFormatProvider? provider)
            => Trim(provider is EnglishFormat ? CoreTextLog.English(inner) : CoreTextLog.Shown(inner));

        public override string ToString() => Trim(CoreTextLog.Shown(inner));

        private string Trim(string s) => trimPeriod && s.EndsWith('.') ? s[..^1] : s;
    }
}

/// <summary>The provider <see cref="CoreText.FormatInvariant"/> formats through: the invariant culture's formats,
/// under a type of its own so an argument can tell "composing English" from "the current culture happens to be
/// invariant" (the tests, and today's App, run with an invariant formatting culture).</summary>
internal sealed class EnglishFormat : IFormatProvider
{
    public static readonly EnglishFormat Instance = new();
    private EnglishFormat() { }
    public object? GetFormat(Type? formatType) => CultureInfo.InvariantCulture.GetFormat(formatType);
}
