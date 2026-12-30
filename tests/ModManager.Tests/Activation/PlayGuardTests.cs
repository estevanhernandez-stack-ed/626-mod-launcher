using ModManager.Core;
using ModManager.Core.Activation;
using ModManager.Core.RestorePoints;

namespace ModManager.Tests.Activation;

public class PlayGuardTests
{
    private sealed class Probe(bool running) : IGameRunningProbe { public bool AnyRunning(GameEntry game) => running; }
    private static readonly GameEntry Game = new() { Id = "g", GameName = "G", GameRoot = @"C:\G" };

    [Fact] public void A_running_game_stops_every_move() => Assert.False(PlayGuard.MayMoveFiles(Game, new Probe(true)));
    [Fact] public void A_stopped_game_lets_the_move_go_ahead() => Assert.True(PlayGuard.MayMoveFiles(Game, new Probe(false)));

    [Fact]
    public void A_probe_that_fails_counts_as_running()
        => Assert.False(PlayGuard.MayMoveFiles(Game, new ThrowingProbe()));

    private sealed class ThrowingProbe : IGameRunningProbe { public bool AnyRunning(GameEntry game) => throw new InvalidOperationException(); }
}
