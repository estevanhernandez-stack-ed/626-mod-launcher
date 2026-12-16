using ModManager.App.Services;

namespace ModManager.Tests.Text;

public class SubscriptionsTests
{
    private sealed class Source
    {
        public event EventHandler? Changed;
        public event Action<string, int>? Settled;
        public int Handlers => (Changed?.GetInvocationList().Length ?? 0) + (Settled?.GetInvocationList().Length ?? 0);
        public void Raise() { Changed?.Invoke(this, EventArgs.Empty); Settled?.Invoke("g", 1); }
    }

    [Fact]
    public void Dispose_takes_back_every_handler()
    {
        var src = new Source();
        var hooks = new Subscriptions();
        var seen = 0;
        hooks.Add(hooks.Guard((_, _) => seen++), h => src.Changed += h, h => src.Changed -= h);
        hooks.Add(hooks.Guard<string, int>((_, _) => seen++), h => src.Settled += h, h => src.Settled -= h);
        src.Raise();
        Assert.Equal(2, seen);
        Assert.Equal(2, src.Handlers);

        hooks.Dispose();
        Assert.Equal(0, src.Handlers);
        src.Raise();
        Assert.Equal(2, seen);
    }

    [Fact]
    public void A_guarded_handler_a_source_still_holds_does_nothing_after_dispose()
    {
        var hooks = new Subscriptions();
        var seen = 0;
        var kept = hooks.Guard((_, _) => seen++);
        hooks.Dispose();
        kept(null, EventArgs.Empty);
        Assert.Equal(0, seen);
        Assert.True(hooks.IsDisposed);
    }

    [Fact]
    public void Add_after_dispose_throws_and_dispose_twice_is_safe()
    {
        var hooks = new Subscriptions();
        hooks.Dispose();
        hooks.Dispose();
        Assert.Throws<ObjectDisposedException>(() => hooks.Add<EventHandler>((_, _) => { }, _ => { }, _ => { }));
    }

    [Fact]
    public void An_unsubscribe_that_throws_does_not_stop_the_rest()
    {
        var src = new Source();
        var hooks = new Subscriptions();
        hooks.Add(hooks.Guard((_, _) => { }), h => src.Changed += h, h => src.Changed -= h);
        hooks.Add<EventHandler>((_, _) => { }, _ => { }, _ => throw new InvalidOperationException());
        hooks.Dispose();
        Assert.Equal(0, src.Handlers);
    }
}
