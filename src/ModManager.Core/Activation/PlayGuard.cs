using ModManager.Core.RestorePoints;

namespace ModManager.Core.Activation;

/// <summary>Whether a Play path may move files for <paramref name="game"/> now. Never under a running game: step-aside
/// and bring-back move the files the game has open (spec section 2, row 2). A probe that fails counts as running.</summary>
public static class PlayGuard
{
    public static bool MayMoveFiles(GameEntry game, IGameRunningProbe probe)
    {
        try { return !probe.AnyRunning(game); }
        catch { return false; }
    }
}
