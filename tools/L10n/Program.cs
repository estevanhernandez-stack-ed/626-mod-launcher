using L10n;

return Run(args);

static int Run(string[] args)
{
    if (args.Length == 0 || args[0] != "generate")
    {
        Console.Error.WriteLine("usage: L10n generate --culture <tag> [--root <dir>]");
        return 2;
    }
    string? culture = null, root = null;
    for (var i = 1; i < args.Length; i++)
    {
        if (args[i] == "--culture" && i + 1 < args.Length) culture = args[++i];
        else if (args[i] == "--root" && i + 1 < args.Length) root = args[++i];
        else { Console.Error.WriteLine($"unknown argument {args[i]}"); return 2; }
    }
    if (culture is null) { Console.Error.WriteLine("--culture is required."); return 2; }
    root ??= FindRoot();
    if (root is null) { Console.Error.WriteLine("Could not find the repo root (a folder holding src/ModManager.Core)."); return 2; }

    var result = Generator.Generate(root, culture);
    foreach (var r in result.Refusals) Console.Error.WriteLine(r);
    return result.Written ? 0 : 1;
}

static string? FindRoot()
{
    for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d is not null; d = d.Parent)
        if (Directory.Exists(Path.Combine(d.FullName, "src", "ModManager.Core"))) return d.FullName;
    return null;
}
