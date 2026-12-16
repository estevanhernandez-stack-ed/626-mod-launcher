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

    // Each file's composers, with the names a composer there must not read: the class's own instance members and,
    // for a view, its named controls.
    internal static IEnumerable<(string File, int Line, string Body, HashSet<string> Members)> ComposerBodies()
    {
        foreach (var f in Files)
        {
            var path = Path.Combine(RepoRoot(), f);
            var text = File.ReadAllText(path);
            var members = StatusComposerScanner.InstanceMembers(text);
            var xaml = path.EndsWith(".xaml.cs", StringComparison.Ordinal) ? path[..^3] : null;
            if (xaml is not null) members.UnionWith(StatusComposerScanner.NamedControls(File.ReadAllText(xaml)));
            foreach (var (line, body) in StatusComposerScanner.Bodies(text)) yield return (f, line, body, members);
        }
    }

    [Fact]
    public void Nothing_assigns_the_status_text()
        => Assert.Empty(Lines().Where(l => Regex.IsMatch(l.Text, @"\bStatusText\s*=(?![=>])") && !l.Text.TrimStart().StartsWith("//"))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}"));

    [Fact]
    public void A_fixed_status_says_why()
        => Assert.Empty(Lines().Where(l => Regex.IsMatch(l.Text, @"\b(ShowFixedStatus|AnswerFixedStatus|RefreshThenSayFixedAsync|HeldText\.Fixed)\(")
                && !Regex.IsMatch(l.Text, @"(void|Task) (ShowFixedStatus|AnswerFixedStatus|RefreshThenSayFixedAsync)\(")
                && !Regex.IsMatch(l.Text, @"//\s*fixed:\s*\S"))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}"));

    [Fact]
    public void A_composer_captures_no_field_and_not_the_view_model()
        => Assert.Empty(ComposerBodies()
            .SelectMany(b => StatusComposerScanner.BadCaptures(b.Body, b.Members).Select(why => $"{b.File}:{b.Line}: {why}: {b.Body}")));

    // The capture and read-back fences pass on zero bodies, so a renamed setter would silence them. 197 bodies today.
    [Fact]
    public void The_scan_finds_the_composers()
        => Assert.True(ComposerBodies().Count() >= 180, $"found {ComposerBodies().Count()} composer bodies, expected at least 180");

    [Fact]
    public void The_scan_reads_each_class_members_and_controls()
    {
        var vm = StatusComposerScanner.InstanceMembers(File.ReadAllText(Path.Combine(RepoRoot(), Files[0])));
        Assert.Contains("ActiveGame", vm);       // an [ObservableProperty]
        Assert.Contains("CurrentLaunchMode", vm); // a computed property
        Assert.Contains("ReloadModsAsync", vm);   // an instance method
        Assert.Contains("_ctx", vm);              // a field
        Assert.DoesNotContain("NexusNotConnectedMessage", vm); // static: a composer may read it
        Assert.Contains("AppStatusText", StatusComposerScanner.NamedControls(File.ReadAllText(Path.Combine(RepoRoot(), "src/ModManager.App/MainWindow.xaml"))));
    }

    private const string Planted = """
        public partial class Vm
        {
            [ObservableProperty] public partial GameOption? ActiveGame { get; set; }
            private string _name = "";
            public static string Shared => "";
            private void Say()
            {
                SetStatus(() => Loc.Format("K", ActiveGame!.Name));
                Func<string> status = () => Loc.Format("K", _name);
                var held = HeldText.From(() => this.ToString());
                ViewModel.SetStatus(() => Loc.Format("K", ViewModel.Count));
                SetStatusOver(() => GamePicker.SelectedItem!.ToString()!, head);
                var ok = 1;
                SetStatus(() => Loc.Format("K", ok, Shared, "ActiveGame _name", new Outcome { ActiveGame = ok }.ToString()));
            }
        }
        """;

    [Fact]
    public void A_planted_bad_capture_is_caught_and_a_clean_composer_is_not()
    {
        var members = StatusComposerScanner.InstanceMembers(Planted);
        members.Add("GamePicker");
        var found = StatusComposerScanner.Bodies(Planted)
            .Select(b => (b.Body, Why: StatusComposerScanner.BadCaptures(b.Body, members).ToList())).ToList();
        Assert.Equal(6, found.Count);
        Assert.Equal(["member ActiveGame"], found[0].Why);
        Assert.Equal(["a field"], found[1].Why);
        Assert.Equal(["this"], found[2].Why);
        Assert.Equal(["ViewModel."], found[3].Why);
        Assert.Equal(["member GamePicker"], found[4].Why);
        Assert.Empty(found[5].Why);
        Assert.DoesNotContain("head", found[4].Body);
    }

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
