using System.Runtime.CompilerServices;

namespace ModManager.Tests;

/// <summary>Every temp file a test run makes lands in one folder, and that folder goes when the run ends.
///
/// <para>Tests here never cleaned up: hundreds of them ask for a temp folder and walk away. On a dev machine that
/// left 27 GB behind in three days (the Elden Ring save fixtures are 25 MB each). Rather than teach every test
/// to tidy up, the test process points its own TMP and TEMP at a folder under <c>%TEMP%\mm-tests</c>, so
/// <see cref="Path.GetTempPath"/> lands there for every caller, including tests that never heard of this class.</para>
///
/// <para>The run holds a lock file open next to its folder for as long as the process lives. The folder is deleted
/// when the process exits. A run that was stopped before it could do that leaves its folder behind without a held
/// lock, and the next run sweeps it. A folder whose lock is held belongs to a run that is still going (another
/// worktree, another terminal) and is left alone.</para></summary>
internal static class TestTempRoot
{
    internal const string ParentName = "mm-tests";

    // Held for the life of the process. Its only job is to be open: that is what marks this run as live.
    private static readonly FileStream? Held;

    /// <summary>This run's temp folder. <see cref="Path.GetTempPath"/> returns it for the whole test process.</summary>
    public static string Dir { get; }

    static TestTempRoot()
    {
        var parent = Path.Combine(Path.GetTempPath(), ParentName);
        Directory.CreateDirectory(parent);
        Sweep(parent);

        string dir;
        while (true)
        {
            dir = Path.Combine(parent, Guid.NewGuid().ToString("N")[..12]);
            if (Directory.Exists(dir)) continue;
            // The lock comes first, then the folder: a folder is never seen without its lock while its run lives.
            try { Held = Claim(dir); break; }
            catch (IOException) { /* another run took that name this instant; pick another */ }
        }
        Directory.CreateDirectory(dir);
        Dir = dir;

        // Path.GetTempPath reads TMP then TEMP on Windows and TMPDIR elsewhere, each time it is called.
        Environment.SetEnvironmentVariable("TMP", dir);
        Environment.SetEnvironmentVariable("TEMP", dir);
        Environment.SetEnvironmentVariable("TMPDIR", dir);

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            DeleteTree(dir);
            Held?.Dispose();
        };
    }

    /// <summary>Runs before any test, so tests that call <see cref="Path.GetTempPath"/> directly are covered too.</summary>
    [ModuleInitializer]
    internal static void Init() => _ = Dir;

    internal static string LockPathFor(string dir) => dir + ".lock";

    /// <summary>Marks <paramref name="dir"/> as belonging to a live run until the returned handle is disposed.
    /// The lock file deletes itself when the handle closes, which Windows also does for a process that was killed.</summary>
    internal static FileStream Claim(string dir)
        => new(LockPathFor(dir), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);

    /// <summary>True when a run still holds <paramref name="dir"/>'s lock.</summary>
    internal static bool IsLive(string dir)
    {
        var lockPath = LockPathFor(dir);
        if (!File.Exists(lockPath)) return false;
        try
        {
            using var probe = new FileStream(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (FileNotFoundException) { return false; }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    /// <summary>Deletes every run folder under <paramref name="parent"/> that no live run holds.</summary>
    internal static void Sweep(string parent)
    {
        string[] dirs;
        try { dirs = Directory.GetDirectories(parent); }
        catch (IOException) { return; }
        catch (UnauthorizedAccessException) { return; }

        foreach (var dir in dirs)
        {
            if (IsLive(dir)) continue;
            DeleteTree(dir);
            try { File.Delete(LockPathFor(dir)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Deletes <paramref name="path"/> and everything in it, as far as it can. A link (junction or
    /// symlink) is removed as a link: what it points at is never entered and never touched. Read-only files go
    /// too. Anything that cannot be deleted is left for a later sweep, and the rest still goes.</summary>
    internal static void DeleteTree(string path)
    {
        var dir = new DirectoryInfo(path);
        if (!dir.Exists) return;

        if (!dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            IEnumerable<FileSystemInfo> entries;
            try { entries = dir.EnumerateFileSystemInfos().ToList(); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }

            foreach (var entry in entries)
            {
                if (entry is DirectoryInfo) DeleteTree(entry.FullName);
                else Remove(entry);
            }
        }
        Remove(dir);
    }

    // For a folder this is the non-recursive delete, so a link goes without its target and a folder that still
    // holds something it could not delete simply stays.
    private static void Remove(FileSystemInfo entry)
    {
        try
        {
            if (entry.Attributes.HasFlag(FileAttributes.ReadOnly))
                entry.Attributes &= ~FileAttributes.ReadOnly;
            entry.Delete();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
