namespace ModManager.Tests.Activation;

/// <summary>Where a start finds its link, and where 626 writes its link scheme (final review M2, M5). Source-shape pins:
/// the App cannot load in a headless test.</summary>
public class LinkStartTests
{
    private static string Source(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "ModManager.App", "MainWindow.xaml.cs")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine([dir!.FullName, "src", .. parts]));
    }

    // A member's text, from its signature to the brace that closes it at four spaces of indent.
    private static string Member(string text, string signature)
    {
        var at = text.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(at >= 0, $"no '{signature}'");
        var end = System.Text.RegularExpressions.Regex.Match(text[at..], @"\r?\n    }\r?\n|;\r?\n\r?\n");
        Assert.True(end.Success, $"no end for '{signature}'");
        return text.Substring(at, end.Index + end.Length);
    }

    [Fact]
    public void The_portable_zip_never_writes_the_link_scheme()
        => Assert.Contains("!mgr.IsPortable", Source("ModManager.App", "Services", "ProtocolRegistrar.cs"));

    [Fact]
    public void A_cold_Store_start_reads_its_protocol_activation_when_the_command_line_has_no_link()
    {
        var program = Source("ModManager.App", "Program.cs");
        Assert.Contains("ActivationRequest.UrlIn(args) ?? ActivatedUrl()", program);
        var body = Member(program, "private static string? ActivatedUrl()");
        Assert.Contains("GetActivatedEventArgs()", body);
        Assert.Contains("App.UrlOf(", body);
        var urlOf = Member(Source("ModManager.App", "App.xaml.cs"), "internal static string? UrlOf(");
        Assert.Contains("ExtendedActivationKind.Protocol", urlOf);
    }
}
