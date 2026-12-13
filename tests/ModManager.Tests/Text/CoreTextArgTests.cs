using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class CoreTextArgTests
{
    [Fact]
    public void A_wrapped_keyed_failure_shows_localized_and_logs_English_all_the_way_in()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());
        var inner = new CoreIOException("CoreText_ProbeError", ["inner"]);
        var outer = new CoreInvalidOperationException("CoreText_ProbeFormat", ["outer", CoreTextArg.MessageOf(inner)], inner);

        Assert.Equal("[Probe with outer and [Couldn't probe inner.].]", outer.Message);
        Assert.Equal("Probe with outer and Couldn't probe inner..", CoreTextLog.English(outer));
    }

    [Fact]
    public void A_plain_inner_failure_reads_the_same_both_ways()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());
        var inner = new IOException("The process cannot access the file.");
        var outer = new CoreInvalidOperationException("CoreText_ProbeFormat", ["x", CoreTextArg.MessageOf(inner)], inner);

        Assert.Equal("Probe with x and The process cannot access the file..", CoreTextLog.English(outer));
        Assert.Contains("The process cannot access the file.", outer.Message);
    }

    [Fact]
    public void TrimPeriod_drops_one_trailing_period_both_ways()
    {
        var inner = new IOException("Access denied.");
        Assert.Equal("Probe with x and Access denied.",
            CoreText.FormatInvariant("CoreText_ProbeFormat", "x", CoreTextArg.MessageOf(inner, trimPeriod: true)));
        Assert.Equal("Probe with x and Access denied.",
            CoreText.Format("CoreText_ProbeFormat", "x", CoreTextArg.MessageOf(inner, trimPeriod: true)));
    }

    [Fact]
    public void English_composition_formats_numbers_invariantly_whatever_the_current_culture()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("Probe with 1.5 and 12345.", CoreText.FormatInvariant("CoreText_ProbeFormat", 1.5, 12345));
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }

    [Fact]
    public void A_typed_exceptions_parts_compose_an_embedded_keyed_message_in_English()
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());
        var inner = new CoreIOException("CoreText_ProbeError", ["inner"]);
        var parts = new CoreTextParts("CoreText_ProbeFormat", ["p", CoreTextArg.MessageOf(inner)]);

        Assert.Equal("Probe with p and Couldn't probe inner..", parts.English);
        Assert.Equal("[Probe with p and [Couldn't probe inner.].]", parts.Localized);
    }
}
