using ModManager.Core;
using ModManager.Core.Activation;

namespace ModManager.Tests.Activation;

public class ActivationRequestTests
{
    [Theory]
    [InlineData("mod626://play/elden-ring?mode=modded", "elden-ring", LaunchMode.Modded)]
    [InlineData("mod626://play/elden-ring?mode=vanilla", "elden-ring", LaunchMode.Vanilla)]
    [InlineData("MOD626://play/ace-combat-8-wings-of-theve?mode=MODDED", "ace-combat-8-wings-of-theve", LaunchMode.Modded)]
    [InlineData("mod626://play/game-2/?mode=vanilla", "game-2", LaunchMode.Vanilla)]
    public void A_play_link_names_the_game_and_the_mode(string url, string id, LaunchMode mode)
        => Assert.Equal(new PlayRequest(id, mode), ActivationRequest.Parse(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://play/elden-ring?mode=modded")]
    [InlineData("mod626://play/elden-ring")]
    [InlineData("mod626://play/elden-ring?mode=both")]
    [InlineData("mod626://play/?mode=modded")]
    [InlineData("mod626://launch/elden-ring?mode=modded")]
    [InlineData("mod626://play/..%2F..%2Fwindows?mode=modded")]
    [InlineData("mod626://play/../x?mode=modded")]
    [InlineData("mod626://play/Elden Ring?mode=modded")]
    [InlineData("mod626://play/C:\\x?mode=modded")]
    [InlineData("mod626://play/elden-ring/extra?mode=modded")]
    [InlineData("mod626://play/elden-ring\n?mode=modded")]
    [InlineData("mod626://play/elden\nring?mode=modded")]
    [InlineData("mod626://play/elden-ring\r?mode=modded")]
    [InlineData("mod626://play/elden-ring\t?mode=modded")]
    public void Anything_else_is_not_understood(string? url) => Assert.Null(ActivationRequest.Parse(url));

    [Fact]
    public void A_link_past_the_length_cap_is_not_understood()
        => Assert.Null(ActivationRequest.Parse("mod626://play/" + new string('a', ActivationRequest.MaxLength) + "?mode=modded"));

    [Fact]
    public void A_Nexus_link_carries_its_ids_key_and_expiry()
        => Assert.Equal(new NexusDownloadRequest("skyrimspecialedition", 266, 444038, "AbC-12_x", 1798600000, 4242),
            ActivationRequest.Parse("nxm://skyrimspecialedition/mods/266/files/444038?key=AbC-12_x&expires=1798600000&user_id=4242"));

    [Fact]
    public void A_Nexus_link_without_a_user_id_still_reads()
        => Assert.Equal(new NexusDownloadRequest("eldenring", 1, 2, "k", 3, null),
            ActivationRequest.Parse("nxm://eldenring/mods/1/files/2?key=k&expires=3"));

    [Theory]
    [InlineData("nxm://eldenring/mods/1/files/2?expires=3")]
    [InlineData("nxm://eldenring/mods/1/files/2?key=k")]
    [InlineData("nxm://eldenring/mods/x/files/2?key=k&expires=3")]
    [InlineData("nxm://eldenring/mods/1/files/-2?key=k&expires=3")]
    [InlineData("nxm://eldenring/mods/1/files/2?key=k&expires=soon")]
    [InlineData("nxm://elden ring/mods/1/files/2?key=k&expires=3")]
    [InlineData("nxm://../mods/1/files/2?key=k&expires=3")]
    [InlineData("nxm://eldenring/collections/abc/revisions/3")]
    [InlineData("nxm://eldenring\n/mods/1/files/2?key=k&expires=3")]
    [InlineData("nxm://elden\nring/mods/1/files/2?key=k&expires=3")]
    [InlineData("nxm://eldenring\r/mods/1/files/2?key=k&expires=3")]
    [InlineData("nxm://eldenring\t/mods/1/files/2?key=k&expires=3")]
    public void A_broken_Nexus_link_is_not_understood(string url) => Assert.Null(ActivationRequest.Parse(url));

    [Fact]
    public void The_url_is_found_in_an_argument_list_and_Velopack_arguments_are_ignored()
    {
        Assert.Equal("mod626://play/a?mode=modded", ActivationRequest.UrlIn(["--veloapp-firstrun", "mod626://play/a?mode=modded"]));
        Assert.Null(ActivationRequest.UrlIn(["--veloapp-install", "1.0.0"]));
        Assert.Null(ActivationRequest.UrlIn([]));
    }

    [Theory]
    [InlineData("\"C:\\626\\ModManager.App.exe\" \"mod626://play/a?mode=vanilla\"", "mod626://play/a?mode=vanilla")]
    [InlineData("mod626://play/a?mode=vanilla", "mod626://play/a?mode=vanilla")]
    [InlineData("\"nxm://eldenring/mods/1/files/2?key=k&expires=3\"", "nxm://eldenring/mods/1/files/2?key=k&expires=3")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void The_url_is_found_in_a_redirected_command_line(string? line, string? url)
        => Assert.Equal(url, ActivationRequest.UrlInCommandLine(line));
}
