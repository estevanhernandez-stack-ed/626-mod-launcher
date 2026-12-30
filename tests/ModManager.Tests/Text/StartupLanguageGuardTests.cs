using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The first window at startup. A saved language whose window throws used to stop 626 at every launch;
/// now it falls back to English once and builds again.</summary>
public class StartupLanguageGuardTests
{
    [Fact]
    public void A_window_that_builds_is_returned_and_nothing_falls_back()
    {
        var fellBack = 0;
        var window = StartupLanguageGuard.Build("de-DE", () => "window", _ => fellBack++);

        Assert.Equal("window", window);
        Assert.Equal(0, fellBack);
    }

    [Fact]
    public void A_failure_in_another_language_falls_back_once_and_builds_again()
    {
        var boom = new InvalidOperationException("boom");
        var calls = 0;
        Exception? seen = null;

        var window = StartupLanguageGuard.Build("ru-RU",
            () => ++calls == 1 ? throw boom : "english window",
            e => seen = e);

        Assert.Equal("english window", window);
        Assert.Equal(2, calls);
        Assert.Same(boom, seen);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("EN-us")]
    public void A_failure_in_English_is_not_retried(string language)
    {
        var fellBack = 0;
        var calls = 0;

        Assert.Throws<InvalidOperationException>(() => StartupLanguageGuard.Build<string>(language,
            () => { calls++; throw new InvalidOperationException("boom"); },
            _ => fellBack++));
        Assert.Equal(1, calls);
        Assert.Equal(0, fellBack);
    }

    [Fact]
    public void A_second_failure_after_the_fall_back_is_thrown()
    {
        var fellBack = 0;

        var thrown = Assert.Throws<InvalidOperationException>(() => StartupLanguageGuard.Build<string>("zh-Hans",
            () => throw new InvalidOperationException("still broken"),
            _ => fellBack++));
        Assert.Equal("still broken", thrown.Message);
        Assert.Equal(1, fellBack);
    }
}
