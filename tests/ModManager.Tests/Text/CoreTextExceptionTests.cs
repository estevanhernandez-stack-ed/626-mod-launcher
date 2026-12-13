using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class CoreTextExceptionTests
{
    [Fact]
    public void The_message_is_in_the_UI_language_and_the_log_copy_is_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var e = new CoreUserException("CoreText_ProbeError", ["Alpha"]);

        Assert.Equal("[Couldn't probe Alpha.]", e.Message);
        Assert.Equal("Couldn't probe Alpha.", e.EnglishMessage);
        Assert.Equal("CoreText_ProbeError", e.TextKey);
        Assert.Equal(new object?[] { "Alpha" }, e.TextArgs);
    }

    [Fact]
    public void The_log_line_names_the_type_the_English_and_the_key()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Exception thrown;
        try { throw new CoreUserException("CoreText_ProbeError", ["Alpha"], new IOException("disk")); }
        catch (Exception e) { thrown = e; }

        var line = CoreTextLog.Describe(thrown);

        Assert.StartsWith("ModManager.Core.Text.CoreUserException: Couldn't probe Alpha. [CoreText_ProbeError]", line);
        Assert.Contains("---> System.IO.IOException: disk", line);
        Assert.DoesNotContain("[Couldn't", line);
        Assert.Contains(nameof(The_log_line_names_the_type_the_English_and_the_key), line); // the stack trace rides along
    }

    [Fact]
    public void Any_other_exception_logs_as_it_always_did()
    {
        var e = new InvalidOperationException("plain");
        Assert.Equal(e.ToString(), CoreTextLog.Describe(e));
    }
}
