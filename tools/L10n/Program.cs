using L10n;

return Run(args);

static int Run(string[] args)
{
    const string Usage = "usage: L10n generate --culture <tag> [--root <dir>]\n"
        + "       L10n todo --culture <tag> [--surface <s>] [--out <file>] [--root <dir>]\n"
        + "       L10n merge --culture <tag> --in <file> [--root <dir>]\n"
        + "       L10n export --culture <tag> [--surface <s>] [--all] [--root <dir>]\n"
        + "       L10n apply --culture <tag> --verdicts <file> [--write] [--root <dir>]";
    if (args.Length == 0 || args[0] is not ("generate" or "todo" or "merge" or "export" or "apply")) { Console.Error.WriteLine(Usage); return 2; }
    string? culture = null, root = null, surface = null, outFile = null, inFile = null, verdicts = null;
    bool all = false, write = false;
    for (var i = 1; i < args.Length; i++)
    {
        if (args[i] == "--culture" && i + 1 < args.Length) culture = args[++i];
        else if (args[i] == "--root" && i + 1 < args.Length) root = args[++i];
        else if (args[i] == "--surface" && i + 1 < args.Length && args[0] is "todo" or "export") surface = args[++i];
        else if (args[i] == "--out" && i + 1 < args.Length && args[0] == "todo") outFile = args[++i];
        else if (args[i] == "--in" && i + 1 < args.Length && args[0] == "merge") inFile = args[++i];
        else if (args[i] == "--verdicts" && i + 1 < args.Length && args[0] == "apply") verdicts = args[++i];
        else if (args[i] == "--all" && args[0] == "export") all = true;
        else if (args[i] == "--write" && args[0] == "apply") write = true;
        else { Console.Error.WriteLine($"unknown argument {args[i]}"); return 2; }
    }
    if (culture is null) { Console.Error.WriteLine("--culture is required."); return 2; }
    if (args[0] == "merge" && inFile is null) { Console.Error.WriteLine("--in is required."); return 2; }
    if (args[0] == "apply" && verdicts is null) { Console.Error.WriteLine("--verdicts is required."); return 2; }
    root ??= FindRoot();
    if (root is null) { Console.Error.WriteLine("Could not find the repo root (a folder holding src/ModManager.Core)."); return 2; }

    switch (args[0])
    {
        case "todo":
        {
            var items = Todo.For(root, culture, surface);
            if (outFile is not null)
            {
                Todo.WriteStub(items, outFile);
                Console.WriteLine($"{items.Count} items written to {outFile}.");
                return 0;
            }
            foreach (var g in items.GroupBy(x => (x.Catalog, Surface: Todo.SurfaceOf(x.Key))).OrderBy(g => g.Key.Catalog).ThenBy(g => g.Key.Surface, StringComparer.Ordinal))
                Console.WriteLine($"{g.Key.Catalog}\t{g.Key.Surface}\t{g.Count()}");
            Console.WriteLine($"total\t{items.Count}");
            return 0;
        }
        case "merge":
        {
            var m = Merge.Into(root, culture, inFile!);
            foreach (var r in m.Refusals) Console.Error.WriteLine(r);
            Console.WriteLine($"{m.Merged} merged, {m.Refusals.Count} refused.");
            return m.Refusals.Count == 0 ? 0 : 1;
        }
        case "export":
        {
            var e = Export.Write(root, culture, surface, all);
            Console.WriteLine($"{e.Count} fields written to {e.Path}.");
            return 0;
        }
        case "apply":
        {
            var a = Apply.Run(root, culture, verdicts!, write);
            foreach (var r in a.Refusals) Console.Error.WriteLine("refused: " + r);
            foreach (var h in a.HandFix) Console.Error.WriteLine("hand fix: " + h);
            Console.WriteLine($"{a.Applied} fixes {(write ? "applied" : "applicable (dry run, nothing written)")}, {a.Recorded} fields {(write ? "recorded as reviewed" : "would be recorded")}, {a.Refusals.Count} refused, {a.HandFix.Count} need a hand fix.");
            return a.Refusals.Count == 0 && a.HandFix.Count == 0 ? 0 : 1;
        }
        default:
        {
            var result = Generator.Generate(root, culture);
            foreach (var r in result.Refusals) Console.Error.WriteLine(r);
            return result.Written ? 0 : 1;
        }
    }
}

static string? FindRoot()
{
    for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d is not null; d = d.Parent)
        if (Directory.Exists(Path.Combine(d.FullName, "src", "ModManager.Core"))) return d.FullName;
    return null;
}
