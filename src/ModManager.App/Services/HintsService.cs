using ModManager.Core;

namespace ModManager.App.Services;

/// <summary>App-side holder for the dismissed-hint set. One instance (DI singleton) so both slots and
/// Settings see the same state; <see cref="Changed"/> tells the view models to re-pick.</summary>
public sealed class HintsService
{
    private readonly string _path;
    public HintsService(AppSettingsService settings) { _path = settings.Path; Seen = HintsSeenFile.Read(_path); }

    public IReadOnlySet<string> Seen { get; private set; }
    public event EventHandler? Changed;

    public void Dismiss(string id)
    {
        try { HintsSeenFile.Dismiss(_path, id); } catch { /* best-effort persist; the in-memory set still hides it */ }
        Seen = new HashSet<string>(Seen) { id };
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Reset()
    {
        try { HintsSeenFile.Reset(_path); } catch { /* best-effort; the in-memory set is cleared regardless */ }
        Seen = new HashSet<string>();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
