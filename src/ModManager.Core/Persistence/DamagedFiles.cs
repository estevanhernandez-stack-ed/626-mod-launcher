using System.Collections.Immutable;
using ModManager.Core.Text;

namespace ModManager.Core.Persistence;

/// <summary>A per-game state file 626 set aside (<see cref="AsidePath"/> set) or could not read at all (null).</summary>
public sealed record DamagedFileNotice(string Path, string? AsidePath);

/// <summary>
/// Reads small JSON state files so a damaged one can never be saved over. A file that fails to parse is renamed
/// aside to <c>&lt;file&gt;.corrupt-&lt;UTC&gt;</c> (never deleted) and reads as empty, so the next save starts fresh and
/// the old bytes are kept. A file that can't be read at all (locked by another program) is held: it reads as empty,
/// and <see cref="EnsureWritable"/> refuses to write over it until a later read succeeds. That is the rule
/// <c>RegistryStore.Update</c> already follows for games.json, applied to the per-game side stores.
/// </summary>
public static class DamagedFiles
{
    private static readonly object Gate = new();
    private static readonly HashSet<string> Held = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Reported = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<DamagedFileNotice> Pending = new();

    // The paths THIS flow read as empty because they were locked. The global hold is released by any good read, but
    // a reload that already got an empty map from a locked file must still never save it, even after another reload
    // reads the file fine. Copy-on-write, so a sibling flow that inherited the set can't clear this flow's mark.
    private static readonly AsyncLocal<ImmutableHashSet<string>?> FlowHeld = new();

    /// <summary>Read and parse <paramref name="path"/>. Missing, or a literal <c>null</c>, reads as empty.</summary>
    public static T Read<T>(string path, Func<string, T?> parse, Func<T> empty) where T : class
    {
        if (!File.Exists(path)) { Release(path); return empty(); }

        string text;
        try { text = ReadWithRetry(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Hold(path, aside: null);
            MarkFlow(path);
            return empty();
        }
        Release(path);
        UnmarkFlow(path);

        try { return parse(text) ?? empty(); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            var aside = path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'", System.Globalization.CultureInfo.InvariantCulture);
            try { File.Move(path, aside); }
            catch (Exception m) when (m is IOException or UnauthorizedAccessException)
            {
                Hold(path, aside: null); // couldn't move it out of the way, so keep it from being saved over
                MarkFlow(path);
                return empty();
            }
            lock (Gate) Pending.Add(new DamagedFileNotice(path, aside));
            return empty();
        }
    }

    /// <summary>Throws when <paramref name="path"/> is held, so a save never writes over a file 626 couldn't read.</summary>
    public static void EnsureWritable(string path)
    {
        if (IsHeld(path) || FlowHeld.Value?.Contains(Full(path)) == true)
            throw new CoreIOException("DamagedFiles_CouldNotRead", [System.IO.Path.GetFileName(path)]);
    }

    public static bool IsHeld(string path) { lock (Gate) return Held.Contains(Full(path)); }

    /// <summary>Notices not yet shown to the user, oldest first. Each file is reported once per run.</summary>
    public static IReadOnlyList<DamagedFileNotice> TakeNotices()
    {
        lock (Gate) { var all = Pending.ToList(); Pending.Clear(); return all; }
    }

    /// <summary>The one line the app shows for a notice.</summary>
    public static string Sentence(DamagedFileNotice n)
    {
        var name = System.IO.Path.GetFileName(n.Path);
        return n.AsidePath is { } aside
            ? CoreText.Format("DamagedFiles_SetAside", name, System.IO.Path.GetFileName(aside))
            : CoreText.Format("DamagedFiles_CouldNotRead", name);
    }

    /// <summary>The same line in English whatever the UI language, for the error log.</summary>
    public static string SentenceEnglish(DamagedFileNotice n)
    {
        var name = System.IO.Path.GetFileName(n.Path);
        return n.AsidePath is { } aside
            ? CoreText.FormatInvariant("DamagedFiles_SetAside", name, System.IO.Path.GetFileName(aside))
            : CoreText.FormatInvariant("DamagedFiles_CouldNotRead", name);
    }

    private static string ReadWithRetry(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return File.ReadAllText(path); }
            catch (IOException) when (attempt < 3) { Thread.Sleep(40); }
        }
    }

    private static void Hold(string path, string? aside)
    {
        lock (Gate)
        {
            Held.Add(Full(path));
            if (Reported.Add(Full(path))) Pending.Add(new DamagedFileNotice(path, aside));
        }
    }

    private static void Release(string path) { lock (Gate) Held.Remove(Full(path)); }

    private static void MarkFlow(string path) =>
        FlowHeld.Value = (FlowHeld.Value ?? ImmutableHashSet.Create<string>(StringComparer.OrdinalIgnoreCase)).Add(Full(path));

    private static void UnmarkFlow(string path)
    {
        if (FlowHeld.Value is { } set && set.Contains(Full(path))) FlowHeld.Value = set.Remove(Full(path));
    }

    private static string Full(string path)
    {
        try { return System.IO.Path.GetFullPath(path); } catch { return path; }
    }
}
