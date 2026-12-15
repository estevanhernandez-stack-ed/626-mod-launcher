namespace ModManager.App.Text;

/// <summary>A sentence 626 composed and keeps showing: the status line, the library check's lines (L8a). It keeps its
/// composer, so a language switch can say it again in the new language. A composer captures values, never the view
/// model, so it still works after the view model that made it is disposed.</summary>
public sealed class HeldText
{
    private readonly Func<string>? _compose;

    private HeldText(Func<string>? compose, string text)
    {
        _compose = compose;
        Text = text;
    }

    public static HeldText Empty { get; } = new(null, "");

    /// <summary>Compose now and keep the composer.</summary>
    public static HeldText From(Func<string> compose) => new(compose, compose());

    /// <summary>Text that cannot be composed again (an opaque refusal a service returned). Dropped after a switch.</summary>
    public static HeldText Fixed(string text) => new(null, text);

    public string Text { get; }

    public bool IsFixed => _compose is null;

    /// <summary>The text composed now, in the current language. The held text when there is no composer or it throws.</summary>
    public string Compose()
    {
        if (_compose is null) return Text;
        try { return _compose(); }
        catch { return Text; }
    }

    /// <summary>A copy composed under the current culture, or null when this text cannot be said again.</summary>
    public HeldText? Recompose()
    {
        if (_compose is null) return null;
        try { return new HeldText(_compose, _compose()); }
        catch { return null; }
    }
}
