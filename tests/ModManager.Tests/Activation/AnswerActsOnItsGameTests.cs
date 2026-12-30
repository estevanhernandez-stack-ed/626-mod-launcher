using System.Text.RegularExpressions;

namespace ModManager.Tests.Activation;

/// <summary>An answer acts on the game it was asked about (final review C1, M3, M4). While a dialog waits on the person,
/// a click on a desktop icon could switch the game on screen; the answer would then record a ban-risk acknowledgment
/// for the other game, or move its mods while it runs. The router moves nothing under an open dialog, and every Play
/// path that asks captures its game first, checks it again after each answer, and asks the play guard again right
/// before it moves. Source-shape pins: the App cannot load in a headless test.</summary>
public class AnswerActsOnItsGameTests
{
    private static string Source(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "ModManager.App", "MainWindow.xaml.cs")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine([dir!.FullName, "src", .. parts]));
    }

    private static string ViewModel() => Source("ModManager.App", "ViewModels", "MainViewModel.cs");

    // A member's text, from its signature to the brace that closes it at four spaces of indent.
    private static string Member(string text, string signature)
    {
        var at = text.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(at >= 0, $"no '{signature}'");
        var end = Regex.Match(text[at..], @"\r?\n    }\r?\n");
        Assert.True(end.Success, $"no end for '{signature}'");
        return text.Substring(at, end.Index + end.Length);
    }

    private static int At(string body, string what)
    {
        var i = body.IndexOf(what, StringComparison.Ordinal);
        Assert.True(i >= 0, $"no '{what}'");
        return i;
    }

    // The captured game is the only one the member reads once it has captured it.
    private static void CapturesItsGameFirst(string body)
    {
        var capture = At(body, "var ctx = _ctx;");
        var firstAwait = body.IndexOf("await ", StringComparison.Ordinal);
        Assert.True(firstAwait < 0 || capture < firstAwait, "the game is captured after the first await");
        var after = body[(capture + "var ctx = _ctx;".Length)..];
        Assert.False(Regex.IsMatch(after, @"\b_ctx\b"), "the member reads _ctx again after capturing it");
    }

    public static TheoryData<string> Moving => new()
    {
        "public async Task<bool> StepAsideAndLaunchAsync(",
        "public async Task<bool> RestoreAndLaunchAsync(",
        "public async Task BringModsBackAsync(",
        "private async Task PatchDayBringBackAsync(",
    };

    [Theory]
    [MemberData(nameof(Moving))]
    public void A_moving_path_captures_its_game_and_asks_the_guard_again_right_before_it_moves(string signature)
    {
        var body = Member(ViewModel(), signature);
        CapturesItsGameFirst(body);
        var busy = At(body, "IsBusy = true;");
        var before = body[..busy].TrimEnd();
        Assert.Matches(@"if \(!MayMoveNow\(ctx\)\) return( false)?;$", before);
    }

    [Theory]
    [InlineData("private async Task<bool> GateBanRiskEnableAsync()", "await ConfirmBanRiskEnable(", "BanRiskAckStore.Ack(")]
    [InlineData("private async Task<bool> GateSaveWriteAsync()", "await ConfirmSaveWrite(", "BanRiskAckStore.Ack(")]
    [InlineData("private async Task<bool> OfferSaveCopyAsync(", "await ask(", "SaveOfferCopy.Run(")]
    [InlineData("private async Task<bool> TryAskPatchDayAsync()", "await ask(", "RunPatchDayActionAsync(")]
    public void An_answer_is_checked_against_the_game_it_was_asked_about(string signature, string ask, string act)
    {
        var body = Member(ViewModel(), signature);
        CapturesItsGameFirst(body);
        var asked = At(body, ask);
        var acted = At(body, act);
        Assert.True(asked < acted);
        Assert.Contains("StillOn(ctx)", body[asked..acted]);
    }

    [Fact]
    public void MayMoveNow_checks_the_game_and_the_play_guard()
    {
        var body = Member(ViewModel(), "private bool MayMoveNow(GameContext ctx)");
        Assert.Contains("StillOn(ctx)", body);
        Assert.Contains("PlayGuard.MayMoveFiles(ctx.Game, _running)", body);
        Assert.Contains("MainVm_GameRunningNothingMoved", body);
    }

    [Fact]
    public void StillOn_compares_the_game_and_says_why_nothing_moved()
    {
        var body = Member(ViewModel(), "private bool StillOn(GameContext ctx)");
        Assert.Contains("ctx.Game.Id", body);
        Assert.Contains("StringComparison.Ordinal", body);
        Assert.Contains("MainVm_GameChangedNothingMoved", body);
    }

    private static string RouterPlay() => Member(Source("ModManager.App", "Services", "ActivationRouter.cs"),
        "private async Task PlayAsync(PlayRequest play)");

    [Theory]
    [InlineData("LongOpRefusal")]
    [InlineData("IsBusy")]
    [InlineData("HasOpenDialog")]
    [InlineData("IconPlayKind.NoVanillaWay")]
    public void The_router_refuses_before_it_switches_the_game(string refusal)
    {
        var body = RouterPlay();
        var refused = At(body, refusal);
        foreach (var move in new[] { "SetActiveGame(", "OpenGame(", "OpenToPlay(" })
        {
            var i = body.IndexOf(move, StringComparison.Ordinal);
            Assert.True(i < 0 || refused < i, $"'{refusal}' is checked after '{move}'");
        }
    }

    [Fact]
    public void An_open_dialog_leaves_the_window_forward_and_a_sentence_on_the_status_line()
    {
        var body = RouterPlay();
        var open = At(body, "HasOpenDialog");
        var rest = body[open..];
        var branch = rest[..At(rest, "return;")];
        Assert.Contains("ShowForRequest()", branch);
        Assert.Contains("Activation_FinishWhatIsOpen", branch);
    }

    [Fact]
    public void The_window_counts_a_dialog_or_popup_on_its_own_root()
    {
        var body = Member(Source("ModManager.App", "MainWindow.xaml.cs"), "internal bool HasOpenDialog");
        Assert.Contains("GetOpenPopupsForXamlRoot", body);
    }
}
