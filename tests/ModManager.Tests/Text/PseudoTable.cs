using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English table, wrapped in brackets for any culture but the invariant one. A surface that reads the
/// table comes back wrapped under a non-invariant culture; one that still writes a literal does not.</summary>
internal sealed class PseudoTable : ITextTable
{
    private readonly ITextTable _english = CoreText.DefaultTable;

    /// <summary>No translations, so no culture has a table of its own.</summary>
    public bool HasCulture(CultureInfo culture) => false;

    public string? Get(string key, CultureInfo culture)
    {
        var value = _english.Get(key, CultureInfo.InvariantCulture);
        if (value is null) return null;
        return culture.Equals(CultureInfo.InvariantCulture) ? value : "[" + value + "]";
    }
}

/// <summary>Sets this thread's UI culture and restores it.</summary>
internal sealed class UiCultureScope : IDisposable
{
    private readonly CultureInfo _was = CultureInfo.CurrentUICulture;
    public UiCultureScope(string name) => CultureInfo.CurrentUICulture = new CultureInfo(name);
    public void Dispose() => CultureInfo.CurrentUICulture = _was;
}

/// <summary>What <see cref="CoreText.List"/> and <see cref="CoreText.Sentences"/> return under <see cref="PseudoTable"/>:
/// each pattern the helper reads comes back wrapped, so a test spells the nesting once, here.</summary>
internal static class PseudoText
{
    /// <summary>"a, b, c" read from the table: the last two join first, each earlier item wraps the rest.</summary>
    public static string Plain(params string[] items) => List(", ", ", ", items);

    /// <summary>"a, b and c" read from the table, the end pattern holding the "and".</summary>
    public static string And(params string[] items) => List(" and ", ", ", items);

    /// <summary>"a, b or c" read from the table.</summary>
    public static string Or(params string[] items) => List(" or ", ", ", items);

    /// <summary>"a; b; c" read from the table.</summary>
    public static string Clauses(params string[] items) => List("; ", "; ", items);

    private static string List(string end, string lead, string[] items)
    {
        if (items.Length == 0) return "";
        if (items.Length == 1) return items[0];
        var s = "[" + items[^2] + end + items[^1] + "]";
        for (var i = items.Length - 3; i >= 0; i--) s = "[" + items[i] + lead + s + "]";
        return s;
    }

    /// <summary>Short detail phrases joined in order with the middle dot: each join wraps what came before it.</summary>
    public static string Details(params string[] parts)
    {
        var s = "";
        foreach (var p in parts.Where(p => p.Length > 0)) s = s.Length == 0 ? p : "[" + s + "  ·  " + p + "]";
        return s;
    }

    /// <summary>Whole sentences joined in order: each join wraps what came before it.</summary>
    public static string Sentences(params string[] parts)
    {
        var s = "";
        foreach (var p in parts.Where(p => p.Length > 0)) s = s.Length == 0 ? p : "[" + s + " " + p + "]";
        return s;
    }
}
