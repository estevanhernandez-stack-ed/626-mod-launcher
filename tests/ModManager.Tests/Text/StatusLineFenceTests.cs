using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>Every status line keeps a composer that a language switch can run again (L8a). A composer captures values,
/// never a field or the view model; a line that cannot be composed again says why.</summary>
public class StatusLineFenceTests
{
    private static readonly string[] Files =
    [
        "src/ModManager.App/ViewModels/MainViewModel.cs",
        "src/ModManager.App/MainWindow.xaml.cs",
        "src/ModManager.App/Tools/ToolsPanel.xaml.cs",
    ];

    private static readonly string[] Composers = ["SetStatus", "SetStatusOver", "AmbientStatus", "AnswerStatus", "RefreshThenSayAsync"];

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static IEnumerable<(string File, int Line, string Text)> Lines()
    {
        foreach (var f in Files)
        {
            var lines = File.ReadAllLines(Path.Combine(RepoRoot(), f));
            for (var i = 0; i < lines.Length; i++) yield return (f, i + 1, lines[i]);
        }
    }

    // The argument of each composer call that starts with "() =>", from its open parenthesis to the matching close.
    internal static IEnumerable<(string File, int Line, string Body)> ComposerBodies()
    {
        foreach (var f in Files)
        {
            var text = File.ReadAllText(Path.Combine(RepoRoot(), f));
            foreach (var name in Composers)
            {
                var at = 0;
                while ((at = text.IndexOf(name + "(() =>", at, StringComparison.Ordinal)) >= 0)
                {
                    var open = at + name.Length;
                    var depth = 0;
                    var i = open;
                    for (; i < text.Length; i++)
                    {
                        if (text[i] == '(') depth++;
                        else if (text[i] == ')' && --depth == 0) break;
                    }
                    yield return (f, text[..at].Count(c => c == '\n') + 1, text[open..Math.Min(i + 1, text.Length)]);
                    at = i;
                }
            }
        }
    }

    [Fact]
    public void Nothing_assigns_the_status_text()
        => Assert.Empty(Lines().Where(l => Regex.IsMatch(l.Text, @"\bStatusText\s*=(?![=>])") && !l.Text.TrimStart().StartsWith("//"))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}"));

    [Fact]
    public void A_fixed_status_says_why()
        => Assert.Empty(Lines().Where(l => Regex.IsMatch(l.Text, @"\b(ShowFixedStatus|AnswerFixedStatus|RefreshThenSayFixedAsync)\(")
                && !Regex.IsMatch(l.Text, @"(void|Task) (ShowFixedStatus|AnswerFixedStatus|RefreshThenSayFixedAsync)\(")
                && !Regex.IsMatch(l.Text, @"//\s*fixed:\s*\S"))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}"));

    [Fact]
    public void A_composer_captures_no_field_and_not_the_view_model()
        => Assert.Empty(ComposerBodies().Where(b => Regex.IsMatch(b.Body, @"(?<![\w.""])_[a-z]\w*|\bthis\."))
            .Select(b => $"{b.File}:{b.Line}: {b.Body}"));

    // Task 6 review M3: a line that says an earlier line again composes it from that line's composer. Reading the
    // earlier text, or the status line itself, inside a composer would carry the old language past a switch. A ".Text."
    // is the ModManager.Core.Text namespace, not a read.
    [Fact]
    public void A_composer_never_reads_a_text_back()
        => Assert.Empty(ComposerBodies().Where(b => Regex.IsMatch(b.Body, @"\bStatusText\b|(?<![\w.])Status\b(?!\w)|\.Text\b(?!\.)"))
            .Select(b => $"{b.File}:{b.Line}: {b.Body}"));

    [Fact]
    public void The_read_back_sites_compose_from_the_earlier_held_text()
    {
        var vm = File.ReadAllText(Path.Combine(RepoRoot(), Files[0]));
        Assert.Contains("head?.Compose()", vm);
        Assert.Contains("prior.Compose()", vm);
        Assert.Contains("note.Compose()", vm);
        Assert.Contains("sweptHeld?.Compose()", vm);
        Assert.Contains("adoptionHeld?.Compose()", vm);
        Assert.Contains("identifyHeld?.Compose()", vm);
        Assert.Contains("downloadsHeld?.Compose()", vm);
        Assert.DoesNotContain("head?.Text", vm);
        Assert.DoesNotContain("prior.Text", vm);
        Assert.DoesNotContain("Status.Text", vm);
    }
}
