using L10n;

return Run(args);

static int Run(string[] args)
{
    const string Usage = "usage: L10n generate --culture <tag> [--root <dir>]\n"
        + "       L10n todo --culture <tag> [--surface <prefix>] [--max <n>] [--skip <n>] [--out <file>] [--root <dir>]\n"
        + "       L10n merge --culture <tag> --in <file> [--root <dir>]\n"
        + "       L10n export --culture <tag> [--surface <prefix>] [--max <n>] [--skip <n>] [--all] [--root <dir>]\n"
        + "       L10n apply --culture <tag> --verdicts <file> [--write] [--root <dir>]\n"
        + "       L10n layout-check --in <folder> [--baseline <file>] [--root <dir>]";
    if (args.Length == 0 || args[0] is not ("generate" or "todo" or "merge" or "export" or "apply" or "layout-check")) { Console.Error.WriteLine(Usage); return 2; }
    string? baseline = null, culture = null, root = null, surface = null, outFile = null, inFile = null, verdicts = null;
    bool all = false, write = false;
    int skip = 0;
    int? max = null;
    for (var i = 1; i < args.Length; i++)
    {
        if (args[i] == "--culture" && i + 1 < args.Length) culture = args[++i];
        else if (args[i] == "--root" && i + 1 < args.Length) root = args[++i];
        else if (args[i] == "--surface" && i + 1 < args.Length && args[0] is "todo" or "export") surface = args[++i];
        else if ((args[i] == "--max" || args[i] == "--skip") && i + 1 < args.Length && args[0] is "todo" or "export")
        {
            var flag = args[i];
            if (!int.TryParse(args[++i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)) { Console.Error.WriteLine($"{flag} takes a whole number."); return 2; }
            if (flag == "--max") max = n; else skip = n;
        }
        else if (args[i] == "--out" && i + 1 < args.Length && args[0] == "todo") outFile = args[++i];
        else if (args[i] == "--in" && i + 1 < args.Length && args[0] is "merge" or "layout-check") inFile = args[++i];
        else if (args[i] == "--baseline" && i + 1 < args.Length && args[0] == "layout-check") baseline = args[++i];
        else if (args[i] == "--verdicts" && i + 1 < args.Length && args[0] == "apply") verdicts = args[++i];
        else if (args[i] == "--all" && args[0] == "export") all = true;
        else if (args[i] == "--write" && args[0] == "apply") write = true;
        else { Console.Error.WriteLine($"unknown argument {args[i]}"); return 2; }
    }
    if (culture is null && args[0] != "layout-check") { Console.Error.WriteLine("--culture is required."); return 2; }
    if (args[0] is "merge" or "layout-check" && inFile is null) { Console.Error.WriteLine("--in is required."); return 2; }
    if (args[0] == "apply" && verdicts is null) { Console.Error.WriteLine("--verdicts is required."); return 2; }
    root ??= FindRoot();
    if (root is null) { Console.Error.WriteLine("Could not find the repo root (a folder holding src/ModManager.Core)."); return 2; }

    switch (args[0])
    {
        case "layout-check":
        {
            var (exit, found) = LayoutCheck.Run(inFile!, baseline ?? Path.Combine(root, "tests", "ModManager.Tests", "Text", "layout-baseline.txt"));
            foreach (var l in found) Console.WriteLine(l);
            return exit;
        }
        case "todo":
        {
            var picked = Todo.Select(root, culture!, surface, skip, max);
            if (picked.Problem is not null) { Console.Error.WriteLine(picked.Problem); return 1; }
            var items = picked.Items;
            if (outFile is not null)
            {
                Todo.WriteStub(items, outFile);
                Console.WriteLine($"{items.Count} items written to {outFile}.");
                return 0;
            }
            foreach (var (group, count) in Todo.Groups(items, surface))
                Console.WriteLine($"{group}\t{count}");
            Console.WriteLine($"total\t{items.Count}");
            return 0;
        }
        case "merge":
        {
            var m = Merge.Into(root, culture!, inFile!);
            foreach (var r in m.Refusals) Console.Error.WriteLine(r);
            Console.WriteLine($"{m.Merged} merged, {m.Refusals.Count} refused.");
            return m.Refusals.Count == 0 ? 0 : 1;
        }
        case "export":
        {
            var e = Export.Write(root, culture!, surface, all, skip: skip, max: max);
            if (e.Problem is not null) { Console.Error.WriteLine(e.Problem); return 1; }
            Console.WriteLine($"{e.Count} fields written to {e.Path}.");
            return 0;
        }
        case "apply":
        {
            var a = Apply.Run(root, culture!, verdicts!, write);
            foreach (var r in a.Refusals) Console.Error.WriteLine("refused: " + r);
            foreach (var h in a.HandFix) Console.Error.WriteLine("hand fix: " + h);
            Console.WriteLine($"{a.Applied} fixes {(write ? "applied" : "applicable (dry run, nothing written)")}, {a.Recorded} fields {(write ? "recorded as reviewed" : "would be recorded")}, {a.Refusals.Count} refused, {a.HandFix.Count} need a hand fix.");
            return a.Refusals.Count == 0 && a.HandFix.Count == 0 ? 0 : 1;
        }
        default:
        {
            var result = Generator.Generate(root, culture!);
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
