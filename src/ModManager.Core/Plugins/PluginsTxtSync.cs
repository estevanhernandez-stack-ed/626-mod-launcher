using ModManager.Core.Text;

namespace ModManager.Core.Plugins;

public sealed record PluginAnchor(string Plugin, string? Anchor);

/// <summary>The one place the Scanner's toggle and load-order paths reach Plugins.txt. Null from
/// <see cref="For"/> means this game isn't one 626 edits Plugins.txt for, and the caller behaves exactly as
/// it did before this feature.</summary>
public sealed class PluginsTxtSync
{
    public string Path { get; }
    public string SnapshotDir { get; }
    public string DataAbs { get; }
    public BethesdaGame Game { get; }

    private PluginsTxtSync(string path, string snapshotDir, string dataAbs, BethesdaGame game)
        => (Path, SnapshotDir, DataAbs, Game) = (path, snapshotDir, dataAbs, game);

    public static bool InScope(GameContext c)
        => string.Equals(c.Game.Engine, "bethesda", StringComparison.OrdinalIgnoreCase)
           && BethesdaPluginsPath.GameOf(c.Game, c.GameRoot) is not null;

    public static PluginsTxtSync? For(GameContext c)
    {
        if (!string.Equals(c.Game.Engine, "bethesda", StringComparison.OrdinalIgnoreCase)) return null;
        if (BethesdaPluginsPath.GameOf(c.Game, c.GameRoot) is not { } game) return null;
        var store = BethesdaPluginsPath.StoreOf(c.Game.StoreSource, c.GameRoot);
        return new PluginsTxtSync(
            BethesdaPluginsPath.PluginsTxtPath(PluginsTxtEnvironment.LocalAppData, game, store),
            System.IO.Path.Combine(c.DataDir, "plugins-txt"),
            System.IO.Path.GetFullPath(System.IO.Path.Combine(c.GameRoot, "Data")),
            game);
    }

    public bool Governs(ModLocationCtx loc)
        => string.Equals(System.IO.Path.GetFullPath(loc.Abs).TrimEnd('\\', '/'), DataAbs.TrimEnd('\\', '/'),
            StringComparison.OrdinalIgnoreCase);

    /// <summary>The top-level plugin files among a row's entries, in the row's order.</summary>
    public static IReadOnlyList<string> PluginsOf(IEnumerable<string> files)
        => files.Where(f => f.IndexOfAny(new[] { '/', '\\' }) < 0 && LoadOrderSupport.IsPluginFile(f)).ToList();

    public static string RunningMessage(string? gameName)
        => string.IsNullOrWhiteSpace(gameName)
            ? CoreText.Get("PluginsTxt_CloseGame")
            : CoreText.Format("PluginsTxt_CloseGameNamed", gameName);

    /// <summary>Turn-on and reorder guard: those write plugin NAMES into Plugins.txt, so a name the file can't
    /// hold, a missing file and a running game all refuse.</summary>
    public void GuardWritable(GameEntry game, IEnumerable<string> plugins)
    {
        foreach (var p in plugins)
            if (!PluginsTxt.IsSafeName(p)) throw new PluginsTxtException("PluginsTxt_UnsafeName", [p]);
        if (!File.Exists(Path)) throw new PluginsTxtException("PluginsTxt_NoFile", []);
        GuardNotRunning(game);
    }

    /// <summary>Turn-off guard: removing a line never writes a name, so only a running game refuses. A name
    /// the file can't hold and a missing file just mean there is no line of 626's to remove.</summary>
    public void GuardTurnOff(GameEntry game) => GuardNotRunning(game);

    private static void GuardNotRunning(GameEntry game)
    {
        if (!PluginsTxtEnvironment.RunningProbe.AnyRunning(game)) return;
        if (string.IsNullOrWhiteSpace(game.GameName)) throw new PluginsTxtException("PluginsTxt_CloseGame", []);
        throw new PluginsTxtException("PluginsTxt_CloseGameNamed", [game.GameName]);
    }

    /// <summary>Removes each plugin's line in ONE write, after recording what sat above it. A name that fails
    /// <see cref="PluginsTxt.IsSafeName"/> can't have a line 626 wrote and is left alone; with no Plugins.txt
    /// there is nothing to do: no anchors, no write. <c>Before</c> is null then.</summary>
    public (List<PluginAnchor> Anchors, byte[]? Before) Deactivate(IReadOnlyList<string> plugins)
    {
        var anchors = new List<PluginAnchor>();
        if (!File.Exists(Path)) return (anchors, null);
        var safe = plugins.Where(PluginsTxt.IsSafeName).ToList();
        var before = PluginsTxtFile.ReadBytes(Path);
        PluginsTxtFile.Edit(Path, SnapshotDir, t =>
        {
            foreach (var p in safe.Where(t.IsListed)) anchors.Add(new PluginAnchor(p, t.AnchorFor(p)));
            foreach (var p in safe) t.Deactivate(p);
        });
        return (anchors, before);
    }

    /// <summary>Activates each plugin in ONE write: the ones with an anchor first, in the order they were
    /// recorded (so a row's second plugin can anchor on its first), then any without, at the end.</summary>
    public void Activate(IReadOnlyList<string> plugins, IReadOnlyList<PluginAnchor>? anchors)
    {
        var wanted = new HashSet<string>(plugins, StringComparer.OrdinalIgnoreCase);
        var recorded = (anchors ?? Array.Empty<PluginAnchor>()).Where(a => wanted.Contains(a.Plugin)).ToList();
        var rest = plugins.Where(p => !recorded.Any(a => string.Equals(a.Plugin, p, StringComparison.OrdinalIgnoreCase)));
        PluginsTxtFile.Edit(Path, SnapshotDir, t =>
        {
            foreach (var a in recorded) t.Activate(a.Plugin, a.Anchor);
            foreach (var p in rest) t.Activate(p, null);
        });
    }

    /// <summary>Intake: gives each plugin Plugins.txt doesn't list a <c>*</c> line at the end, in ONE write. A line
    /// that is already there belongs to the person or the game (an update must not switch back on a plugin the game
    /// switched off), so it stays exactly as it is.</summary>
    public void ActivateUnlisted(IReadOnlyList<string> plugins)
    {
        var safe = plugins.Where(PluginsTxt.IsSafeName).ToList();
        if (safe.Count == 0) return;
        PluginsTxtFile.Edit(Path, SnapshotDir, t =>
        {
            foreach (var p in safe.Where(p => !t.IsListed(p))) t.Activate(p, null);
        });
    }

    public void RestoreBytes(byte[]? before) { if (before is not null) PluginsTxtFile.WriteBytes(Path, SnapshotDir, before); }
}
