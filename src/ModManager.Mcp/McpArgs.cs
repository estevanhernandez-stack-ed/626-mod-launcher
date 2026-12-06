namespace ModManager.Mcp;

/// <summary>The two folder arguments the launcher passes. The app knows where its data really is (on a
/// Store-only install, in the package's LocalCache) and this server, started by an outside client, cannot
/// see that. Anything wrong with an argument falls back to the default and is reported, never thrown: a
/// bad launcher line must still give the user a server that answers.</summary>
public static class McpArgs
{
    public sealed record Result(string DataRoot, string LocalRoot, IReadOnlyList<string> Notes);

    public static Result Parse(IReadOnlyList<string> args, string defaultDataRoot, string defaultLocalRoot)
    {
        string data = defaultDataRoot, local = defaultLocalRoot;
        var notes = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            var flag = args[i];
            if (flag is not ("--data-root" or "--local-root")) continue;
            if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                notes.Add($"{flag} was given no folder; using the default.");
                continue;
            }
            var value = args[++i];
            if (!Directory.Exists(value))
            {
                notes.Add($"{flag} \"{value}\" does not exist; using the default.");
                continue;
            }
            if (flag == "--data-root") data = value; else local = value;
        }
        return new Result(data, local, notes);
    }
}
