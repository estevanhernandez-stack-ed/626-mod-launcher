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
