using ModManager.Core;

namespace ModManager.Tests;

/// <summary>
/// What the status line says once Play has launched the game. Before this, a plain Play wrote nothing, so the line kept
/// whatever came last ("Your mods are back. Nothing launched.") while the game was running.
/// </summary>
public class LaunchStatusTests
{
    [Fact]
    public void A_modded_launch_names_the_game_and_how_it_started()
        => Assert.Equal("Launched ELDEN RING with mods, through Seamless Co-op.",
            LaunchStatus.Launched("ELDEN RING", "Seamless Co-op", LaunchMode.Modded));

    [Fact]
    public void A_vanilla_launch_says_without_mods()
        => Assert.Equal("Launched ELDEN RING without mods, through Steam.",
            LaunchStatus.Launched("ELDEN RING", "Steam", LaunchMode.Vanilla));

    [Fact]
    public void With_no_target_label_it_leaves_the_how_out()
    {
        Assert.Equal("Launched Palworld with mods.", LaunchStatus.Launched("Palworld", null, LaunchMode.Modded));
        Assert.Equal("Launched Palworld with mods.", LaunchStatus.Launched("Palworld", "  ", LaunchMode.Modded));
    }
}
