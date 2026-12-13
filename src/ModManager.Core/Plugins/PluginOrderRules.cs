namespace ModManager.Core.Plugins;

public enum PluginGroup { Masters, Plugins }

public sealed record PluginFacts(string Name, PluginHeader? Header);

/// <param name="OffRow">The 626 row holding <paramref name="Master"/> turned off, when there is one. The chip
/// offers "Turn on" only then.</param>
public sealed record MissingMaster(string Plugin, string Master, string? OffRow, bool TurnedOffByGame = false);

/// <summary>The engine's own order rules and nothing more: masters load before regular plugins whatever
/// the file says, and a plugin can't load before a master it names. 626 refuses an order that breaks
/// either, and never sorts one into shape behind the user's back.</summary>
public static class PluginOrderRules
{
    public static PluginGroup GroupOf(string name, PluginHeader? header)
    {
        var ext = Path.GetExtension(name);
        if (ext.Equals(".esm", StringComparison.OrdinalIgnoreCase) || ext.Equals(".esl", StringComparison.OrdinalIgnoreCase))
            return PluginGroup.Masters;
        return header?.IsMaster == true ? PluginGroup.Masters : PluginGroup.Plugins;
    }

    public static string GroupRefusal(string plugin, string master)
        => $"{plugin} is a regular plugin, so it loads after every master. 626 won't place it above {master}.";

    public static string MasterRefusal(string plugin, string master)
        => $"{plugin} needs {master}, so it has to load after it. 626 won't move it above {master}.";

    public static string? Validate(IReadOnlyList<PluginFacts> order)
    {
        var lastMaster = -1;
        for (var i = 0; i < order.Count; i++)
            if (GroupOf(order[i].Name, order[i].Header) == PluginGroup.Masters) lastMaster = i;
        for (var i = 0; i < lastMaster; i++)
            if (GroupOf(order[i].Name, order[i].Header) == PluginGroup.Plugins)
                return GroupRefusal(order[i].Name, order[lastMaster].Name);

        var index = order.Select((f, i) => (f.Name, i))
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().i, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < order.Count; i++)
            foreach (var m in order[i].Header?.Masters ?? Array.Empty<string>())
                if (index.TryGetValue(m, out var j) && j > i)
                    return MasterRefusal(order[i].Name, order[j].Name);
        return null;
    }

    /// <param name="switchedOff">Plugins 626 has on (live in Data) that the game's list holds without its <c>*</c>: what
    /// the game does to a plugin whose master is missing. Checked like the active ones, after them, so the warning
    /// outlives the game's own fix. They don't count as present for anyone else's masters.</param>
    public static IReadOnlyList<MissingMaster> FindMissing(IReadOnlyList<PluginFacts> active,
        Func<string, bool> isImplicit, Func<string, string?> offRowFor, IReadOnlyList<PluginFacts>? switchedOff = null)
    {
        var on = new HashSet<string>(active.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
        var result = new List<MissingMaster>();
        void Check(PluginFacts f, bool byGame)
        {
            foreach (var m in f.Header?.Masters ?? Array.Empty<string>())
                if (!on.Contains(m) && !isImplicit(m))
                    result.Add(new MissingMaster(f.Name, m, offRowFor(m), byGame));
        }
        foreach (var f in active) Check(f, false);
        foreach (var f in switchedOff ?? Array.Empty<PluginFacts>()) Check(f, true);
        return result;
    }
}
