using System.Globalization;
using System.Text.Json;
using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>One mod that was on when mods last loaded cleanly. Location plus name, because the same name in two mod
/// folders is two mods.</summary>
public sealed record KnownGoodMod(string Location, string Name);

/// <summary>The setup of the last modded launch where every loader verifiably ran: which mods were on, and the game
/// executable's date then.</summary>
public sealed record KnownGoodSetup(DateTime StampedUtc, DateTime? GameExeUtc, IReadOnlyList<KnownGoodMod> Enabled);

/// <summary>What changed between the last known good setup and now.</summary>
public sealed record KnownGoodDiff(
    DateTime StampedUtc,
    bool GameUpdated,
    IReadOnlyList<string> TurnedOn,
    IReadOnlyList<string> TurnedOff,
    IReadOnlyList<string> Removed)
{
    /// <summary>One plain sentence, or null when nothing changed. Leads with the update, because a game patch is the
    /// likeliest cause and the one the user did not do.</summary>
    public string? Describe()
    {
        var parts = new List<string>();
        if (GameUpdated) parts.Add(CoreText.Get("KnownGood_GameUpdated"));
        if (TurnedOn.Count > 0) parts.Add(CoreText.Format("KnownGood_TurnedOn", KnownGood.List(TurnedOn)));
        if (TurnedOff.Count > 0) parts.Add(CoreText.Format("KnownGood_TurnedOff", KnownGood.List(TurnedOff)));
        if (Removed.Count > 0) parts.Add(CoreText.Format("KnownGood_Removed", KnownGood.List(Removed)));
        if (parts.Count == 0) return null;
        // Invariant "MMM d" until L3 sets CurrentCulture from the UI language (ruling C).
        var when = StampedUtc.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture);
        return CoreText.Format("KnownGood_Since", when, string.Join(CoreText.Get("KnownGood_PartSeparator") + " ", parts));
    }
}

/// <summary>The offer to go back to the last known good setup: the chip's sentence and its button.</summary>
public sealed record KnownGoodOffer(string Detail, string ActionLabel);

/// <summary>
/// "What broke", first slice (research backlog 2026-10-16, bet 3). <see cref="LaunchVerification"/> already knows
/// whether a launch's loaders ran. When every one did, on a modded launch, the setup is stamped as last known good. When
/// a later launch finds one did not, the status line it already writes gains the difference since: the game updated,
/// these mods were turned on, these turned off or removed. That answers "what did I change?", the question a broken
/// launch leaves.
///
/// <para>The first slice is read-only: it records and compares. The second (<see cref="BackPlan"/>, <see cref="Offer"/>)
/// goes back to the known good setup, only on the user's click, as a list of the same reversible toggles a loadout uses. Stored per game at <c>&lt;dataDir&gt;/known-good.json</c>,
/// camelCase, atomic; a missing or torn file reads as "no known good yet", never as an error.</para>
/// </summary>
public static class KnownGood
{
    private const string FileName = "known-good.json";
    private const int ListMax = 3;
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Stamp only a MODDED launch where at least one loader was checked and every one ran. "Could not tell" is
    /// not proof, and a vanilla launch is not the setup a broken modded launch should be compared with.</summary>
    public static bool ShouldStamp(IReadOnlyList<LoaderOutcome>? outcomes, LaunchMode mode)
        => mode == LaunchMode.Modded && outcomes is { Count: > 0 } && outcomes.All(o => o.Verdict == LoadVerdict.Ran);

    /// <summary>The setup as it stands: the mods that are on, leaving out the game's own files (they are always on and
    /// say nothing about what the user changed).</summary>
    public static KnownGoodSetup Snapshot(IEnumerable<Mod> mods, DateTime? gameExeUtc, DateTime stampedUtc)
        => new(stampedUtc, gameExeUtc,
            mods.Where(m => m.Enabled && !m.IsBase).Select(m => new KnownGoodMod(m.Location ?? "", m.Name))
                .Distinct().ToList());

    /// <summary>What changed since <paramref name="then"/>. A mod counts as turned on when it is on now and was not on
    /// then (installed since, or turned on); turned off when it was on and is now present but off; removed when it was
    /// on and is not there at all. The game counts as updated only when both executable dates are known.</summary>
    public static KnownGoodDiff Since(KnownGoodSetup then, IEnumerable<Mod> now, DateTime? gameExeUtcNow)
    {
        var current = now.Where(m => !m.IsBase).ToList();
        var wasOn = then.Enabled.ToHashSet();
        var isOn = current.Where(m => m.Enabled).Select(m => new KnownGoodMod(m.Location ?? "", m.Name)).ToHashSet();
        var present = current.Select(m => new KnownGoodMod(m.Location ?? "", m.Name)).ToHashSet();
        static List<string> Names(IEnumerable<KnownGoodMod> xs)
            => xs.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        return new KnownGoodDiff(
            then.StampedUtc,
            GameUpdated: then.GameExeUtc is { } a && gameExeUtcNow is { } b && b > a,
            TurnedOn: Names(isOn.Where(m => !wasOn.Contains(m))),
            TurnedOff: Names(wasOn.Where(m => present.Contains(m) && !isOn.Contains(m))),
            Removed: Names(wasOn.Where(m => !present.Contains(m))));
    }

    /// <summary>The status line for a finished launch: the verifier's own line, plus what changed since the last known
    /// good setup when some loader did not run. Unchanged otherwise, and unchanged when there is no known good yet.</summary>
    public static string Explain(string line, IReadOnlyList<LoaderOutcome>? outcomes, KnownGoodSetup? then,
        IEnumerable<Mod> now, DateTime? gameExeUtcNow)
    {
        if (then is null || outcomes is null || !outcomes.Any(o => o.Verdict == LoadVerdict.DidNotRun)) return line;
        return Since(then, now, gameExeUtcNow).Describe() is { } changed ? $"{line} {changed}".Trim() : line;
    }

    /// <summary>The toggles that take the current mods back to <paramref name="then"/>: off for each mod on now that was not
    /// on then, on for each that was on then and is present but off now. Disables first, since turning something off can
    /// only make room. The rules a loadout follows (<see cref="Scanner.ProfilePlan"/>): a loader keeps its own warning, the
    /// game's own files are never in it, a folder another tool owns is not 626's to change. A removed mod is not there to
    /// turn on, so it is not in the plan; <see cref="Offer"/> says so.</summary>
    public static IReadOnlyList<(Mod Mod, bool Enable)> BackPlan(KnownGoodSetup then, IEnumerable<Mod> now)
    {
        var wasOn = then.Enabled.ToHashSet();
        var plan = new List<(Mod Mod, bool Enable)>();
        foreach (var m in now)
        {
            if (m.ReadOnly || m.IsBase || m.IsLoader || m.Location == ProxyLoaderRows.LocationTag) continue;
            var want = wasOn.Contains(new KnownGoodMod(m.Location ?? "", m.Name));
            if (m.Enabled != want) plan.Add((m, want));
        }
        return plan.OrderBy(p => p.Enable).ThenBy(p => p.Mod.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The LAST GOOD chip's offer, or null when there is no known good setup or going back would toggle nothing.
    /// The caller decides WHEN to ask (after a modded launch where a loader did not run); this decides what it says.</summary>
    public static KnownGoodOffer? Offer(KnownGoodSetup? then, IEnumerable<Mod> now, DateTime? gameExeUtcNow)
    {
        if (then is null) return null;
        var mods = now.ToList();
        if (BackPlan(then, mods).Count == 0) return null;
        var diff = Since(then, mods, gameExeUtcNow);
        var sentences = new List<string> { CoreText.Get("KnownGood_LoaderDidNotRun") };
        if (diff.Describe() is { } changed) sentences.Add(changed);
        if (diff.Removed.Count > 0)
            sentences.Add(CoreText.Plural("KnownGood_RemovedCantReturn", diff.Removed.Count,
                diff.Removed.Count == 1 ? diff.Removed[0] : List(diff.Removed)));
        if (diff.GameUpdated)
            sentences.Add(CoreText.Get("KnownGood_GameUpdatedSince"));
        var when = then.StampedUtc.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture);
        return new KnownGoodOffer(string.Join(" ", sentences), CoreText.Format("KnownGood_GoBackAction", when));
    }

    public static KnownGoodSetup? Load(string dataDir)
    {
        try
        {
            var path = Path.Combine(dataDir, FileName);
            return File.Exists(path) ? JsonSerializer.Deserialize<KnownGoodSetup>(File.ReadAllText(path), ReadOptions) : null;
        }
        catch { return null; }
    }

    public static void Save(string dataDir, KnownGoodSetup setup)
    {
        Directory.CreateDirectory(dataDir);
        AtomicJson.WriteJsonAtomic(Path.Combine(dataDir, FileName), setup);
    }

    internal static string List(IReadOnlyList<string> names)
    {
        var sep = CoreText.Get("KnownGood_ListSeparator") + " ";
        if (names.Count <= ListMax)
            return names.Count == 1 ? names[0] : CoreText.Format("KnownGood_ListAnd", string.Join(sep, names.Take(names.Count - 1)), names[^1]);
        return CoreText.Plural("KnownGood_ListAndMore", names.Count - ListMax, string.Join(sep, names.Take(ListMax)));
    }
}
