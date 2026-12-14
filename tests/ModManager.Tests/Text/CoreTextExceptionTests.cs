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

    [Fact]
    public void A_wrapper_around_a_Core_exception_still_logs_the_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Exception thrown;
        try
        {
            try { throw new CoreUserException("CoreText_ProbeError", ["Alpha"]); }
            catch (Exception inner) { throw new InvalidOperationException("wrapped", inner); }
        }
        catch (Exception e) { thrown = e; }

        var line = CoreTextLog.Describe(thrown);

        Assert.StartsWith("System.InvalidOperationException: wrapped", line);
        Assert.Contains("---> ModManager.Core.Text.CoreUserException: Couldn't probe Alpha. [CoreText_ProbeError]", line);
        Assert.DoesNotContain("[", line.Replace("[CoreText_ProbeError]", ""));
    }

    [Fact]
    public void Describe_never_throws_when_the_English_cannot_be_composed()
    {
        using var table = CoreText.UseTable(new BrokenEnglishTable());
        using var _ = new UiCultureScope("de-DE");
        var e = new CoreUserException("CoreText_ProbeError", ["Alpha"]); // composes fine in German

        var line = CoreTextLog.Describe(e); // English template wants {1}: FormatException inside

        Assert.Equal(e.ToString(), line);
    }

    /// <summary>Fine in any culture but the invariant one, where the template asks for an argument nobody passed.</summary>
    private sealed class BrokenEnglishTable : ITextTable
    {
        public bool HasCulture(System.Globalization.CultureInfo culture) => false;
        public string? Get(string key, System.Globalization.CultureInfo culture)
            => culture.Equals(System.Globalization.CultureInfo.InvariantCulture) ? "{0} {1}" : "ok {0}";
    }

    [Fact]
    public void Inner_stack_traces_survive_in_a_chain_with_a_Core_link()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var thrown = Wrap();

        var line = CoreTextLog.Describe(thrown);

        Assert.Contains(nameof(ThrowCore), line);   // the inner trace
        Assert.Contains(nameof(Wrap), line);        // the outer trace
        Assert.Contains("   --- End of inner exception stack trace ---", line);
        Assert.DoesNotContain("[", line.Replace("[CoreText_ProbeError]", ""));
    }

    [Fact]
    public void The_layout_matches_ToString_marker_for_marker()
    {
        Exception thrown;
        try { WrapPlain(); throw new System.Diagnostics.UnreachableException(); }
        catch (Exception e) { thrown = e; }

        Assert.Equal(thrown.ToString(), CoreTextLog.ComposeChain(thrown));
    }

    [Fact]
    public void The_invalid_data_stand_in_keeps_its_base_type_and_logs_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var e = new CoreInvalidDataException("CoreText_ProbeError", ["Alpha"]);

        Assert.IsAssignableFrom<IOException>(e);
        Assert.Equal("[Couldn't probe Alpha.]", e.Message);
        Assert.Equal("Couldn't probe Alpha.", e.EnglishMessage);
        Assert.Equal("CoreText_ProbeError", e.TextKey);
        Assert.Equal(new object?[] { "Alpha" }, e.TextArgs);
        Assert.StartsWith("ModManager.Core.Text.CoreInvalidDataException: Couldn't probe Alpha. [CoreText_ProbeError]", CoreTextLog.Describe(e));
    }

    private static Exception Wrap()
    {
        try { ThrowCore(); }
        catch (Exception inner)
        {
            try { throw new InvalidOperationException("wrapped", inner); }
            catch (Exception e) { return e; }
        }
        throw new System.Diagnostics.UnreachableException();
    }

    private static void ThrowCore() => throw new CoreUserException("CoreText_ProbeError", ["Alpha"]);

    private static void WrapPlain()
    {
        try { throw new IOException("disk"); }
        catch (Exception inner) { throw new InvalidOperationException("wrapped", inner); }
    }

    [Fact]
    public void A_Plugins_txt_refusal_is_localized_logged_in_English_and_stays_its_own_type()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var e = new ModManager.Core.Plugins.PluginsTxtException("PluginsTxt_NoFile", []);

        Assert.Equal("[Launch the game once first, so it creates its plugin list.]", e.Message);
        Assert.Equal("Launch the game once first, so it creates its plugin list.", e.EnglishMessage);
        Assert.Equal("Launch the game once first, so it creates its plugin list.", CoreTextLog.English(e));
        Assert.Equal("Launch the game once first, so it creates its plugin list.", ModManager.Core.ErrorRemedy.DescribeEnglish(e));
        Assert.Equal("[Launch the game once first, so it creates its plugin list.]", ModManager.Core.ErrorRemedy.Describe(e));
        Assert.Equal("PluginsTxt_NoFile", e.TextKey);
        Assert.IsAssignableFrom<InvalidOperationException>(e);
    }
}
