namespace ModManager.App.Services;

/// <summary>The handlers an object hung on longer-lived services, so Dispose can take every one back (L8a). A handler
/// wrapped by Guard does nothing once the set is disposed, so a callback already in flight lands on nothing.</summary>
public sealed class Subscriptions : IDisposable
{
    private readonly List<Action> _undo = [];
    private bool _disposed;

    public bool IsDisposed => Volatile.Read(ref _disposed);

    /// <summary>Subscribe now and remember how to unsubscribe.</summary>
    public void Add<THandler>(THandler handler, Action<THandler> subscribe, Action<THandler> unsubscribe) where THandler : Delegate
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        subscribe(handler);
        lock (_undo) _undo.Add(() => unsubscribe(handler));
    }

    public EventHandler Guard(EventHandler handler) => (s, e) => { if (!IsDisposed) handler(s, e); };

    public Action Guard(Action handler) => () => { if (!IsDisposed) handler(); };

    public Action<T1, T2> Guard<T1, T2>(Action<T1, T2> handler) => (a, b) => { if (!IsDisposed) handler(a, b); };

    public void Dispose()
    {
        if (IsDisposed) return;
        Volatile.Write(ref _disposed, true);
        List<Action> undo;
        lock (_undo) { undo = [.. _undo]; _undo.Clear(); }
        for (var i = undo.Count - 1; i >= 0; i--)
        {
            try { undo[i](); }
            catch { /* one service refusing must not keep the rest hooked */ }
        }
    }
}
