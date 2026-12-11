using ModManager.Core;
using ModManager.Core.RestorePoints;

namespace ModManager.App.Services;

/// <summary>App-side IGameRunningProbe. The logic lives in Core (<see cref="SystemProcessProbe"/>) so the
/// Plugins.txt guard and the agent tool share it.</summary>
public sealed class GameProcessProbe : IGameRunningProbe
{
    private readonly SystemProcessProbe _inner = new();
    public bool AnyRunning(GameEntry game) => _inner.AnyRunning(game);
}
