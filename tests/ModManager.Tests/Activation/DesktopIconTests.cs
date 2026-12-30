using ModManager.Core;
using ModManager.Core.Activation;

namespace ModManager.Tests.Activation;

public class DesktopIconTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "626-icon-" + Guid.NewGuid().ToString("N"));
    public DesktopIconTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void The_url_is_the_play_link_the_parser_reads_back()
    {
        var url = DesktopIcon.Url("elden-ring", LaunchMode.Vanilla);
        Assert.Equal("mod626://play/elden-ring?mode=vanilla", url);
        Assert.Equal(new PlayRequest("elden-ring", LaunchMode.Vanilla), ActivationRequest.Parse(url));
    }

    [Fact]
    public void The_file_text_is_an_internet_shortcut_with_the_games_icon()
        => Assert.Equal(
            "[InternetShortcut]\r\nURL=mod626://play/elden-ring?mode=modded\r\nIconFile=C:\\Games\\ELDEN RING\\eldenring.exe\r\nIconIndex=0\r\n",
            DesktopIcon.FileText("elden-ring", LaunchMode.Modded, @"C:\Games\ELDEN RING\eldenring.exe"));

    [Fact]
    public void With_no_icon_file_the_lines_are_left_out()
        => Assert.Equal("[InternetShortcut]\r\nURL=mod626://play/g?mode=modded\r\n", DesktopIcon.FileText("g", LaunchMode.Modded, null));

    [Theory]
    [InlineData("ELDEN RING (modded)", "ELDEN RING (modded).url")]
    [InlineData("Baldur's Gate 3: Mods (vanilla)", "Baldur's Gate 3 Mods (vanilla).url")]
    [InlineData("A/B\\C*D?\"E<F>G| (modded)", "ABCDEFG (modded).url")]
    [InlineData("Ночь (с модами)", "Ночь (с модами).url")]
    [InlineData("  trailing dots... ", "trailing dots.url")]
    [InlineData("CON", "CON game.url")]
    [InlineData("NUL.beta", "NUL.beta game.url")]
    public void The_file_name_keeps_only_what_Windows_allows(string label, string expected)
        => Assert.Equal(expected, DesktopIcon.FileName(label));

    [Fact]
    public void A_very_long_name_is_cut_to_a_safe_length()
        => Assert.True(DesktopIcon.FileName(new string('a', 400)).Length <= 120);

    [Fact]
    public void A_line_break_in_the_icon_path_leaves_the_icon_lines_out()
    {
        var text = DesktopIcon.FileText("g", LaunchMode.Modded, "C:\\a.exe\r\nURL=evil://x");
        Assert.Equal("[InternetShortcut]\r\nURL=mod626://play/g?mode=modded\r\n", text);
    }

    [Fact]
    public void A_NUL_in_the_icon_path_leaves_the_icon_lines_out()
        => Assert.Equal(
            "[InternetShortcut]\r\nURL=mod626://play/g?mode=modded\r\n",
            DesktopIcon.FileText("g", LaunchMode.Modded, "C:\\a\0.exe"));

    [Theory]
    [InlineData("../evil")]
    [InlineData("Elden")]
    [InlineData("a b")]
    [InlineData("")]
    public void A_game_id_outside_the_registry_shape_is_refused(string gameId)
        => Assert.Throws<ArgumentException>(() => DesktopIcon.Url(gameId, LaunchMode.Modded));

    [Theory]
    [InlineData("elden-ring", true)]
    [InlineData("a.b_c-1", true)]
    [InlineData("Elden", false)]
    [InlineData("a b", false)]
    [InlineData("../evil", false)]
    [InlineData("", false)]
    [InlineData("a\n", false)]
    public void IsGameId_agrees_with_what_Url_accepts(string gameId, bool expected)
    {
        Assert.Equal(expected, DesktopIcon.IsGameId(gameId));
        if (expected) Assert.NotNull(DesktopIcon.Url(gameId, LaunchMode.Modded));
        else Assert.Throws<ArgumentException>(() => DesktopIcon.Url(gameId, LaunchMode.Modded));
    }

    [Fact]
    public void A_long_game_name_keeps_the_label_suffix_so_the_two_files_differ()
    {
        var name = new string('a', 200);
        var modded = DesktopIcon.FileNameFor(name, n => n + " (modded)");
        var vanilla = DesktopIcon.FileNameFor(name, n => n + " (vanilla)");
        Assert.EndsWith(" (modded).url", modded);
        Assert.EndsWith(" (vanilla).url", vanilla);
        Assert.NotEqual(modded, vanilla);
        Assert.True(modded.Length <= 120 && vanilla.Length <= 120);
    }

    [Fact]
    public void A_name_that_already_fits_is_left_alone_by_FileNameFor()
        => Assert.Equal("ELDEN RING (modded).url", DesktopIcon.FileNameFor("ELDEN RING", n => n + " (modded)"));

    [Fact]
    public void FileNameFor_does_not_cut_a_surrogate_pair_in_the_game_name()
    {
        var name = new string('a', 105) + "\U0001F600\U0001F600\U0001F600\U0001F600";
        var file = DesktopIcon.FileNameFor(name, n => n + " (modded)");
        Assert.EndsWith(" (modded).url", file);
        for (var i = 0; i < file.Length; i++)
            if (char.IsSurrogate(file[i]))
            {
                Assert.True(char.IsHighSurrogate(file[i]) && i + 1 < file.Length && char.IsLowSurrogate(file[i + 1]), "lone surrogate");
                i++;
            }
    }

    [Fact]
    public void A_long_name_does_not_leave_a_lone_surrogate()
    {
        var name = DesktopIcon.FileName(new string('a', 115) + "\U0001F600");
        Assert.DoesNotContain(name, c => char.IsSurrogate(c));
        Assert.True(name.Length <= 120);
    }

    [Fact]
    public void A_failed_write_leaves_no_temp_file_behind()
    {
        var target = Path.Combine(_dir, "g.url");
        File.WriteAllText(target, "old");
        using (new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            // Windows reports a locked target as UnauthorizedAccessException from Move, and IOException elsewhere.
            var ex = Record.Exception(() => DesktopIcon.Write(_dir, "g.url", "new text"));
            Assert.True(ex is IOException or UnauthorizedAccessException, ex?.GetType().FullName);
        }
        Assert.DoesNotContain(Directory.GetFiles(_dir), f => f.Contains(".tmp-", StringComparison.Ordinal));
    }

    [Fact]
    public void Write_replaces_an_existing_file_whole()
    {
        File.WriteAllText(Path.Combine(_dir, "g.url"), "old");
        DesktopIcon.Write(_dir, "g.url", "new text");
        Assert.Equal("new text", File.ReadAllText(Path.Combine(_dir, "g.url")));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void A_non_Latin_path_survives_the_round_trip()
    {
        var text = DesktopIcon.FileText("g", LaunchMode.Modded, @"C:\Игры\Ночь.exe");
        DesktopIcon.Write(_dir, "g.url", text);
        Assert.Equal(text, File.ReadAllText(Path.Combine(_dir, "g.url")));
    }
}
