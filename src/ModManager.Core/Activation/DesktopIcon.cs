using System.Text;
using System.Text.RegularExpressions;

namespace ModManager.Core.Activation;

/// <summary>A desktop icon is a .url Internet Shortcut that opens a mod626: play link (spec section 2). It carries no
/// exe path of 626's, so it survives Store updates; its icon is the game's own executable.</summary>
public static class DesktopIcon
{
    private const int MaxNameLength = 116; // + ".url" stays under 120, well inside MAX_PATH on a deep Desktop path

    // The same shape ActivationRequest accepts for a game id. A value outside it would break the URL, so it is refused.
    private static readonly Regex GameId = new("^[a-z0-9][a-z0-9._-]{0,99}\\z", RegexOptions.CultureInvariant); // not-prose: a regex

    /// <summary>Whether <see cref="Url"/> accepts this id. The menu asks it first, so it never offers an icon that throws.</summary>
    public static bool IsGameId(string gameId) => GameId.IsMatch(gameId);

    public static string Url(string gameId, LaunchMode mode)
    {
        if (!IsGameId(gameId)) throw new ArgumentException("Not a registry game id.", nameof(gameId)); // not-prose: a programmer-error guard
        return ActivationRequest.AppScheme + "://play/" + gameId + "?mode=" + (mode == LaunchMode.Vanilla ? "vanilla" : "modded"); // not-prose: a URL
    }

    public static string FileText(string gameId, LaunchMode mode, string? iconFile)
    {
        var sb = new StringBuilder("[InternetShortcut]\r\n").Append("URL=").Append(Url(gameId, mode)).Append("\r\n"); // not-prose: file format
        // A line break or NUL in the path would start a new INI line, so such a path leaves the icon lines out.
        if (!string.IsNullOrEmpty(iconFile) && iconFile.IndexOfAny(new[] { '\r', '\n', '\0' }) < 0)
            sb.Append("IconFile=").Append(iconFile).Append("\r\nIconIndex=0\r\n"); // not-prose: file format
        return sb.ToString();
    }

    private static readonly string[] Reserved = ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", // not-prose: device names
        "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"]; // not-prose: device names

    public static string FileName(string label)
    {
        var kept = Clean(label);
        if (kept.Length > MaxNameLength)
        {
            kept = kept[..MaxNameLength];
            if (char.IsHighSurrogate(kept[^1])) kept = kept[..^1]; // a cut between a surrogate pair leaves a lone half
            kept = kept.TrimEnd('.', ' ');
        }
        return kept + ".url"; // not-prose: a file extension
    }

    /// <summary>The file name for a label built around a game name. A long game name is shortened first, so the label's own
    /// words (the "(modded)" or "(vanilla)" tail, in any language) survive and the two icons never share a name.</summary>
    public static string FileNameFor(string gameName, Func<string, string> label)
    {
        var name = gameName;
        while (name.Length > 0 && Clean(label(name)).Length > MaxNameLength)
        {
            name = name[..^1];
            if (name.Length > 0 && char.IsHighSurrogate(name[^1])) name = name[..^1];
        }
        return FileName(label(name));
    }

    private static string Clean(string label)
    {
        var bad = Path.GetInvalidFileNameChars().Concat([':']).ToHashSet();
        var kept = new string(label.Where(c => !bad.Contains(c)).ToArray());
        kept = string.Join(' ', kept.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim().TrimEnd('.', ' ');
        if (kept.Length == 0) kept = "626"; // not-prose: a fallback file name
        // Windows reserves the part before the first dot too, so "NUL.beta" is as unsafe as "NUL".
        var stem = kept.Split('.')[0];
        if (Reserved.Contains(stem, StringComparer.OrdinalIgnoreCase)) kept += " game"; // not-prose: a file-name suffix
        return kept;
    }

    /// <summary>Temp file, then rename over the target, so a desktop never holds half an icon. UTF-16 with a BOM: the
    /// shell reads .url files as INI, which takes UTF-16 but not UTF-8 for a non-Latin path. A failed write deletes its
    /// temp file, so the folder never keeps a half-made icon.</summary>
    public static void Write(string folder, string fileName, string text)
    {
        var target = Path.Combine(folder, fileName);
        var temp = target + ".tmp-" + Guid.NewGuid().ToString("N"); // not-prose: a temp suffix
        try
        {
            File.WriteAllText(temp, text, Encoding.Unicode);
            File.Move(temp, target, overwrite: true);
        }
        catch
        {
            try { File.Delete(temp); } catch { } // best effort: the original failure is the one to report
            throw;
        }
    }
}
