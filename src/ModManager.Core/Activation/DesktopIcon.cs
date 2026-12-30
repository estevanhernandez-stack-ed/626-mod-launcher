using System.Text;

namespace ModManager.Core.Activation;

/// <summary>A desktop icon is a .url Internet Shortcut that opens a 626mod: play link (spec section 2). It carries no
/// exe path of 626's, so it survives Store updates; its icon is the game's own executable.</summary>
public static class DesktopIcon
{
    private const int MaxNameLength = 116; // + ".url" stays under 120, well inside MAX_PATH on a deep Desktop path

    public static string Url(string gameId, LaunchMode mode)
        => ActivationRequest.AppScheme + "://play/" + gameId + "?mode=" + (mode == LaunchMode.Vanilla ? "vanilla" : "modded"); // not-prose: a URL

    public static string FileText(string gameId, LaunchMode mode, string? iconFile)
    {
        var sb = new StringBuilder("[InternetShortcut]\r\n").Append("URL=").Append(Url(gameId, mode)).Append("\r\n"); // not-prose: file format
        if (!string.IsNullOrEmpty(iconFile)) sb.Append("IconFile=").Append(iconFile).Append("\r\nIconIndex=0\r\n"); // not-prose: file format
        return sb.ToString();
    }

    private static readonly string[] Reserved = ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", // not-prose: device names
        "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"]; // not-prose: device names

    public static string FileName(string label)
    {
        var bad = Path.GetInvalidFileNameChars().Concat([':']).ToHashSet();
        var kept = new string(label.Where(c => !bad.Contains(c)).ToArray());
        kept = string.Join(' ', kept.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim().TrimEnd('.', ' ');
        if (kept.Length == 0) kept = "626"; // not-prose: a fallback file name
        if (Reserved.Contains(kept, StringComparer.OrdinalIgnoreCase)) kept += " game"; // not-prose: a file-name suffix
        if (kept.Length > MaxNameLength) kept = kept[..MaxNameLength].TrimEnd('.', ' ');
        return kept + ".url"; // not-prose: a file extension
    }

    /// <summary>Temp file, then rename over the target, so a desktop never holds half an icon. UTF-16 with a BOM: the
    /// shell reads .url files as INI, which takes UTF-16 but not UTF-8 for a non-Latin path.</summary>
    public static void Write(string folder, string fileName, string text)
    {
        var target = Path.Combine(folder, fileName);
        var temp = target + ".tmp-" + Guid.NewGuid().ToString("N"); // not-prose: a temp suffix
        File.WriteAllText(temp, text, Encoding.Unicode);
        File.Move(temp, target, overwrite: true);
    }
}
