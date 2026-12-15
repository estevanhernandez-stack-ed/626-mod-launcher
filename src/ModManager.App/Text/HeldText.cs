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

    /// <summary>A line that says earlier held texts again inside its composer. If any part cannot be composed again, the
    /// whole line is fixed, so a switch drops it rather than showing half of it in the old language. An empty part
    /// shows nothing in any language, so it never makes the line fixed.</summary>
    public static HeldText Over(Func<string> compose, params HeldText?[] parts)
        => parts.Any(p => p is { IsFixed: true } && p.Text.Length > 0) ? Fixed(compose()) : From(compose);

    /// <summary>Where a composer's failure is written. The App sets it at startup to its error log; null writes nothing.</summary>
    public static Action<Exception>? FailureLog { get; set; }

    private bool _failureLogged;

    // Once per held text: a line composed again and again (a read-back) must not fill the log.
    private void LogFailure(Exception e)
    {
        if (_failureLogged) return;
        _failureLogged = true;
        try { FailureLog?.Invoke(e); }
        catch { /* the log never breaks the line */ }
    }

    /// <summary>Text that cannot be composed again (an opaque refusal a service returned). Dropped after a switch.</summary>
    public static HeldText Fixed(string text) => new(null, text);

    public string Text { get; }

    public bool IsFixed => _compose is null;

    /// <summary>The text composed now, in the current language. The held text when there is no composer or it throws.</summary>
    public string Compose()
    {
        if (_compose is null) return Text;
        try { return _compose(); }
        catch (Exception e) { LogFailure(e); return Text; }
    }

    /// <summary>A copy composed under the current culture, or null when this text cannot be said again.</summary>
    public HeldText? Recompose()
    {
        if (_compose is null) return null;
        try { return new HeldText(_compose, _compose()); }
        catch (Exception e) { LogFailure(e); return null; }
    }
}
