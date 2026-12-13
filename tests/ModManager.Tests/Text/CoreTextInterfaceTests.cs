using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class CoreTextInterfaceTests
{
    private sealed class HeldThing(string name)
        : IOException(new CoreTextParts("CoreText_ProbeError", [name]).Localized), ICoreText
    {
        private readonly CoreTextParts _parts = new("CoreText_ProbeError", [name]);
        public string TextKey => _parts.Key;
        public IReadOnlyList<object?> TextArgs => _parts.Args;
        public string EnglishMessage => _parts.English;
    }

    [Fact]
    public void A_typed_exception_keeps_its_base_and_logs_English()
    {
        using var _ = CoreText.UseTable(new PseudoTable());
        using var __ = new UiCultureScope("de");
        Exception ex = new HeldThing("Thing");
        Assert.IsAssignableFrom<IOException>(ex);
        Assert.StartsWith("[", ex.Message);
        Assert.DoesNotContain("[Couldn't", CoreTextLog.Describe(ex));
        Assert.Contains("Couldn't probe Thing. [CoreText_ProbeError]", CoreTextLog.Describe(ex));
    }

    [Fact]
    public void CoreInvalidOperationException_is_still_an_InvalidOperationException()
    {
        using var _ = CoreText.UseTable(new PseudoTable());
        using var __ = new UiCultureScope("de");
        Exception ex = new CoreInvalidOperationException("CoreText_ProbeError", ["Thing"]);
        Assert.IsAssignableFrom<InvalidOperationException>(ex);
        Assert.StartsWith("[", ex.Message);
        Assert.Equal(((ICoreText)ex).EnglishMessage, CoreTextLog.English(ex));
    }

    [Fact]
    public void The_log_header_names_the_real_exception_type()
    {
        Exception ex = new CoreInvalidOperationException("CoreText_ProbeError", ["Thing"]);
        Assert.Contains("ModManager.Core.Text.CoreInvalidOperationException: Couldn't probe Thing. [CoreText_ProbeError]",
            CoreTextLog.Describe(ex));
    }

    [Fact]
    public void English_is_the_message_for_an_exception_with_no_key()
        => Assert.Equal("plain", CoreTextLog.English(new IOException("plain")));

    [Fact]
    public void A_wrapper_around_a_typed_exception_logs_its_English()
    {
        using var _ = CoreText.UseTable(new PseudoTable());
        using var __ = new UiCultureScope("de");
        var wrapped = new InvalidOperationException("outer", new HeldThing("Thing"));
        Assert.DoesNotContain("[Couldn't", CoreTextLog.Describe(wrapped));
        Assert.Contains("Couldn't probe Thing.", CoreTextLog.Describe(wrapped));
    }
}
