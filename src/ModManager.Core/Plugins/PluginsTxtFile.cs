using ModManager.Core.Text;

namespace ModManager.Core.Plugins;

/// <summary>A Plugins.txt refusal. Its own type, so <see cref="ErrorRemedy"/> shows the sentence as written (no
/// "try again" tail) and the callers catch it by name. The sentence is read in the person's language and logged in English.</summary>
public sealed class PluginsTxtException : InvalidOperationException, ICoreText
{
    private readonly CoreTextParts _parts;

    public PluginsTxtException(string key, object?[] args) : this(new CoreTextParts(key, args)) { }

    private PluginsTxtException(CoreTextParts parts) : base(parts.Localized) => _parts = parts;

    public string TextKey => _parts.Key;
    public IReadOnlyList<object?> TextArgs => _parts.Args;
    public string EnglishMessage => _parts.English;
}

/// <summary>Reads and writes Plugins.txt. Every edit re-reads the file first (the game rewrites it on every
/// launch, so a copy read earlier may be stale), snapshots the old bytes, then writes atomically. 626
/// never creates the file: the game does, on first launch.</summary>
public static class PluginsTxtFile
{
    public static string NoFileMessage => CoreText.Get("PluginsTxt_NoFile");
    /// <summary>A batch (Enable all, a restore point) writes once per row, and a snapshot is a few KB.</summary>
    internal const int KeepSnapshots = 50;

    [ThreadStatic] internal static Action<string>? BeforeWriteForTests;

    public static byte[] ReadBytes(string path)
    {
        if (!File.Exists(path)) throw new PluginsTxtException("PluginsTxt_NoFile", []);
        return File.ReadAllBytes(path);
    }

    public static PluginsTxt Read(string path) => PluginsTxt.Parse(ReadBytes(path));

    public static void Edit(string path, string snapshotDir, Action<PluginsTxt> change)
    {
        var before = ReadBytes(path);
        var t = PluginsTxt.Parse(before);
        change(t);
        var after = t.Serialize();
        if (after.AsSpan().SequenceEqual(before)) return;
        Write(path, snapshotDir, before, after);
    }

    public static void WriteBytes(string path, string snapshotDir, byte[] bytes)
    {
        var before = File.Exists(path) ? File.ReadAllBytes(path) : null;
        if (before is not null && before.AsSpan().SequenceEqual(bytes)) return;
        Write(path, snapshotDir, before, bytes);
    }

    private static void Write(string path, string snapshotDir, byte[]? before, byte[] after)
    {
        if (before is not null) Snapshot(snapshotDir, before);
        BeforeWriteForTests?.Invoke(path);
        AtomicJson.WriteBytesAtomic(path, after);
    }

    private static void Snapshot(string dir, byte[] bytes)
    {
        Directory.CreateDirectory(dir);
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        var file = Path.Combine(dir, stamp + ".txt");
        // Zero-padded so "-010" sorts after "-009" ordinally.
        for (var n = 1; File.Exists(file); n++) file = Path.Combine(dir, $"{stamp}-{n:D3}.txt");
        AtomicJson.WriteBytesAtomic(file, bytes);
        // Prune 626's own snapshots only: this folder holds nothing else, and the live file is elsewhere.
        // Sort on the name WITHOUT the extension: with it, "<stamp>.txt" outranks "<stamp>-001.txt" ('.' is
        // above '-'), so a collision would keep the older snapshot and delete the newer one.
        foreach (var old in Directory.GetFiles(dir, "*.txt")
                     .OrderByDescending(f => Path.GetFileNameWithoutExtension(f), StringComparer.Ordinal)
                     .Skip(KeepSnapshots))
            try { File.Delete(old); } catch { /* a kept extra snapshot is harmless */ }
    }
}
