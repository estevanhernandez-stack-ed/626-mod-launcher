using ModManager.App.Text;

namespace ModManager.Tests.Text;

public class ResettableTests
{
    [Fact]
    public void It_builds_once_until_reset_then_once_more()
    {
        var built = 0;
        var r = new Resettable<object>(() => { built++; return new object(); });
        var first = r.Value;
        Assert.Same(first, r.Value);
        Assert.Equal(1, built);

        r.Reset();
        Assert.NotSame(first, r.Value);
        Assert.Equal(2, built);
    }

    [Fact]
    public void A_failed_build_throws_on_every_touch_until_reset()
    {
        var fail = true;
        var r = new Resettable<string>(() => fail ? throw new InvalidOperationException("no table") : "table");
        Assert.Throws<InvalidOperationException>(() => r.Value);
        fail = false;
        Assert.Throws<InvalidOperationException>(() => r.Value); // the failure is cached, as Lazy did
        r.Reset();
        Assert.Equal("table", r.Value);
    }
}
