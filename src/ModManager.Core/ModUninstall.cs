using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>Why a mod can't be uninstalled.</summary>
public enum UninstallBlock
{
    /// <summary>Loose files in the game folder (direct-inject, loose-root): 626 never deletes those.</summary>
    LooseFiles,
    /// <summary>A mod another tool manages: uninstall it there.</summary>
    ManagedByAnotherTool,
    /// <summary>A row the listing appends that is not an installed mod (a proxy loader DLL, a shared
    /// library): there is nothing of its own to delete by name. Turn it off instead.</summary>
    NotAnInstalledMod,
    /// <summary>The row is the game's own files (<see cref="Mod.IsBase"/>): 626 never removes them.</summary>
    GameFile,
}

public sealed record UninstallRefusal(UninstallBlock Kind, string Message, string? TextKey = null, object?[]? TextArgs = null)
{
    /// <summary>The sentence in English, whatever the culture: for an audit line or a log, never for a person. A refusal
    /// that did not come from the table is already the sentence it is.</summary>
    public string EnglishMessage => TextKey is null ? Message : CoreText.FormatInvariant(TextKey, TextArgs ?? []);

}

/// <summary>One mod an uninstall will delete: its name and its files, as the listing reports them.</summary>
public sealed record UninstallPreviewMod(string Name, IReadOnlyList<string> Files);

/// <summary>
/// A mod's <c>disabled-trees/&lt;Mod&gt;</c> folder (B4 stage two) that an uninstall will delete with it.
/// <paramref name="Trees"/> are the declared extra trees it holds entries under, in the manifest's spelling;
/// empty when its files fit no tree the game still declares. <paramref name="Unreadable"/> means the folder
/// could not be read, so what it holds is unknown, and it is listed rather than guessed about.
/// </summary>
public sealed record UninstallHeldFolder(string ModName, string Path, IReadOnlyList<string> Trees, bool Unreadable);

/// <summary>What an uninstall will delete, worked out before asking the user. Read-only.</summary>
public sealed record UninstallPreview(IReadOnlyList<UninstallPreviewMod> Mods, IReadOnlyList<UninstallHeldFolder> HeldFolders)
{
    /// <summary>True when any held folder couldn't be read.</summary>
    public bool HeldFolderUnreadable => HeldFolders.Any(h => h.Unreadable);

    /// <summary>
    /// The confirm dialog's sentences about held folders, or null when nothing is held. Readable folders with
    /// trees make one sentence naming the trees (a family's merged, each once). A readable folder whose files
    /// fit no declared tree gets its own sentence naming its path, never spliced into the tree list. Each
    /// unreadable folder adds a sentence naming its path. "its"/"it" for one mod, "their"/"them" for several.
    /// </summary>
    public string? HeldSentence()
    {
        // The real count picks the form: "its"/"it" against "their"/"them" in English, a language's own categories elsewhere.
        var n = Mods.Count;
        var sentences = new List<string>();
        var trees = HeldFolders.Where(h => !h.Unreadable).SelectMany(h => h.Trees)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (trees.Count > 0)
            sentences.Add(CoreText.Plural("ModUninstall_HeldTrees", n, string.Join(", ", trees)));
        foreach (var h in HeldFolders.Where(h => !h.Unreadable && h.Trees.Count == 0))
            sentences.Add(CoreText.Plural("ModUninstall_HeldFiles", n, h.Path));
        foreach (var h in HeldFolders.Where(h => h.Unreadable))
            sentences.Add(CoreText.Plural("ModUninstall_HeldUnreadable", n, h.Path));
        return sentences.Count == 0 ? null : string.Join(" ", sentences);
    }
}

/// <summary>
/// Uninstalling a mod: whether it may be, what it will delete, and doing it. The one destructive mod
/// operation. The app's row (whether it offers Uninstall), its uninstall and family uninstall, and the
/// agent's uninstall_mod all ask here, so the agent can never delete what the app would not (E1, fifth slice).
///
/// <para>B4 stage two holds a turned-off mod's extra-tree entries in <c>disabled-trees/&lt;Mod&gt;</c>, and a live
/// mod can have leftovers there. Uninstall used to refuse such a mod. Este, 2026-10-02: "let them know what
/// it's going to do and let them choose to cancel or to proceed." So <see cref="Preview(GameContext, IReadOnlyList{Mod})"/>
/// names the held folder before the confirm, and <see cref="RunAll"/> deletes it with the mod.</para>
/// </summary>
public static class ModUninstall
{
    /// <summary>Why this mod can't be uninstalled, or null when it can.</summary>
    public static UninstallRefusal? Refusal(GameContext ctx, Mod mod) => Refusal(ModListing.MechanismFor(ctx.Game, ctx), mod);

    /// <summary>The lane's rules, for the row deciding whether to offer Uninstall without touching disk per
    /// row. Held extra-tree files are not a refusal: the preview names them and the uninstall deletes them.</summary>
    /// <param name="lane">The game's lane, worked out once by a caller asking about many mods.</param>
    public static UninstallRefusal? Refusal(ListingMechanism lane, Mod mod)
    {
        if (lane is ListingMechanism.DirectInject or ListingMechanism.LooseRoot)
            return new(UninstallBlock.LooseFiles, CoreText.Format("ModUninstall_LooseFiles", mod.Name), "ModUninstall_LooseFiles", [mod.Name]);
        // The game's own files, live or held. Named by the file, the same sentence the scanner's uninstall
        // throws, so the app, the agent and the scanner refuse alike.
        if (mod.IsBase)
        {
            var file = BaseFileName(mod);
            return new(UninstallBlock.GameFile, BaseGameFiles.RemoveRefusal(file), "BaseGameFiles_RemoveRefused", [file]);
        }
        if (mod.ReadOnly)
            return new(UninstallBlock.ManagedByAnotherTool, CoreText.Format("ModUninstall_ManagedByAnotherTool", mod.Name), "ModUninstall_ManagedByAnotherTool", [mod.Name]);
        // Appended by the listing on any lane, so the scanner's uninstall cannot find them by name and
        // would report success having deleted nothing (the trap ModToggle routes around for toggles).
        if (mod.Location == ProxyLoaderRows.LocationTag || mod.Class == "library")
            return new(UninstallBlock.NotAnInstalledMod, CoreText.Format("ModUninstall_NotAnInstalledMod", mod.Name), "ModUninstall_NotAnInstalledMod", [mod.Name]);
        return null;
    }

    // The row's game file for the refusal sentence, without touching disk. A row that holds a plugin is the
    // game's by a plugin (BaseGameFiles.Judge.BaseFileOfRow), so a plugin is named: a base master by name, else
    // the first plugin (Creation Club content, which only the game's list names). A row of archives names the
    // first archive a name-only rule calls the game's, else its first file.
    private static string BaseFileName(Mod mod)
    {
        var names = mod.Files.Select(Path.GetFileName).OfType<string>().ToList();
        var plugins = names.Where(BaseGameFiles.IsPlugin).ToList();
        return plugins.FirstOrDefault(BaseGameFiles.IsBethesdaBaseMaster)
               ?? plugins.FirstOrDefault()
               ?? names.FirstOrDefault(f => BaseGameFiles.IsBethesdaBaseFile(f, EmptySet, falloutArchives: true)
                                            || BaseGameFiles.IsBaseGameArchive(f, 0))
               ?? (names.Count > 0 ? names[0] : mod.Name);
    }

    private static readonly IReadOnlySet<string> EmptySet = new HashSet<string>();

    /// <summary>What uninstalling this mod will delete. See <see cref="Preview(GameContext, IReadOnlyList{Mod})"/>.</summary>
    public static UninstallPreview Preview(GameContext ctx, Mod mod) => Preview(ctx, new[] { mod });

    /// <summary>
    /// What uninstalling these mods will delete: each mod's files, and each <c>disabled-trees/&lt;Mod&gt;</c>
    /// folder that holds files, with the declared trees it holds them under. A folder whose files fit no
    /// declared tree is listed anyway, with no trees. A folder that can't be read is listed as
    /// <see cref="UninstallHeldFolder.Unreadable"/> rather than skipped: uninstall will still try to delete it.
    /// Read-only. Throws <see cref="InvalidOperationException"/> for a mod name that would resolve outside the
    /// holding root, as <see cref="RunAll"/> does.
    /// </summary>
    public static UninstallPreview Preview(GameContext ctx, IReadOnlyList<Mod> mods)
    {
        var listed = mods.Select(m => new UninstallPreviewMod(m.Name, m.Files.ToArray())).ToArray();
        var held = new List<UninstallHeldFolder>();
        foreach (var m in mods)
        {
            if (string.IsNullOrWhiteSpace(m.Name)) continue;   // refused by the run, with the no-name message
            if (HeldDir(ctx, m.Name) is not { } dir) continue;   // a name too long to hold has no folder
            try
            {
                TreeHolding.BeforeReadForTests?.Invoke(dir);
                if (!HeldPresent(ctx, m.Name)) continue;
                // The same no-following rule as the delete: a link counts as something held, but nothing
                // behind it is read, so no tree is named from a link's target.
                if (!LinkSafeDelete.HoldsAnything(dir)) continue;
                var trees = LinkSafeDelete.IsLink(new DirectoryInfo(dir))
                    ? Array.Empty<string>()
                    : TreeHolding.Held(ctx, m.Name, ctx.ExtraModTrees)
                        .Where(e => !ThroughLink(dir, e.AbsPath))
                        .Select(e => e.Tree).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                held.Add(new UninstallHeldFolder(m.Name, dir, trees, Unreadable: false));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                held.Add(new UninstallHeldFolder(m.Name, dir, Array.Empty<string>(), Unreadable: true));
            }
        }
        return new UninstallPreview(listed, held.ToArray());
    }

    // True when the entry, or any folder between the held folder and it, is a link.
    private static bool ThroughLink(string heldDir, string path)
    {
        for (var p = path; p is not null && p.Length > heldDir.Length; p = Path.GetDirectoryName(p))
        {
            FileAttributes attrs;
            try { attrs = File.GetAttributes(p); }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { continue; }
            if (attrs.HasFlag(FileAttributes.ReparsePoint)) return true;
        }
        return false;
    }

    /// <summary>Delete the mod. See <see cref="RunAll"/>.</summary>
    public static IReadOnlyList<string> Run(GameContext ctx, Mod mod) => RunAll(ctx, new[] { mod });

    /// <summary>
    /// Delete several mods (a variant family) as one decision. Each mod loses its live files from every
    /// location and mirror, any held (disabled) copy, and the install records that claimed them; for a
    /// Mod Engine 2 game, its folder and its config entry. Then that mod's <c>disabled-trees/&lt;Mod&gt;</c>
    /// folder goes too: a turned-off mod's held extras, or a live mod's leftovers.
    ///
    /// <para>Every mod is checked first, so a refused member stops the whole family before anything is
    /// deleted. The checks are <see cref="Refusal(GameContext, Mod)"/> and containment (<see cref="HeldDir"/>):
    /// the mod's holding folder (<see cref="HoldingName.Folder"/>) must be directly inside the holding root,
    /// which must not be a link. The folder is only touched when the root lists an entry by that real name,
    /// so an 8.3 alias never reaches it.</para>
    ///
    /// <para>Each mod's held folder goes right after that mod's own uninstall succeeds, so a failure there
    /// leaves it intact and the mod still listed, and a later member's failure leaves no orphan. It is deleted
    /// file by file and then folder by folder, deepest first, never recursively; a junction or symlink is
    /// removed as the link, and its target is never touched. Afterwards it is checked. A held folder that
    /// can't be fully deleted doesn't stop the run: once every mod is done, one
    /// <see cref="HeldFolderLeftException"/> names every folder left, with the first cause inside. Errors
    /// in the main uninstall surface as before.</para>
    /// </summary>
    /// <returns>The held folders that existed and were deleted.</returns>
    public static IReadOnlyList<string> RunAll(GameContext ctx, IReadOnlyList<Mod> mods)
    {
        // A key can come out empty (`_P.pak` under strip_underscore_p_suffix, a bare `.pak`). Refused here,
        // before any member is touched, so a family can't lose its earlier members first.
        if (mods.Any(m => string.IsNullOrWhiteSpace(m.Name))) throw new CoreInvalidOperationException("ModUninstall_NoName", []);
        var lane = ModListing.MechanismFor(ctx.Game, ctx);
        foreach (var m in mods)
            if (Refusal(lane, m) is { } why)
                throw why.Kind == UninstallBlock.GameFile
                    ? new BaseGameFileException(Scanner.BaseFileNameFor(m, ctx), remove: true)
                    : why.TextKey is not null
                        ? new CoreInvalidOperationException(why.TextKey, why.TextArgs ?? [])
                        : new InvalidOperationException(why.Message);
        // Containment before anything is deleted: a name that escapes stops the whole run here.
        var heldDirs = mods.Select(m => HeldDir(ctx, m.Name)).ToList();

        var deleted = new List<string>();
        var left = new List<(string Mod, string Path)>();
        Exception? firstFailure = null;
        for (var i = 0; i < mods.Count; i++)
        {
            var m = mods[i];
            if (lane == ListingMechanism.ModEngine2) ModEngine2Writer.RemoveMod(ctx.Game, m.Name);
            else Scanner.UninstallMod(m.Name, ctx);

            // This mod's held folder goes right after its own uninstall, so a later member that fails leaves
            // no orphan behind. A folder that can't be fully deleted is recorded and the run carries on: the
            // mod is already gone, and stopping would only leave more behind.
            if (heldDirs[i] is not { } dir) continue;
            try
            {
                if (!HeldPresent(ctx, m.Name)) continue;
                DeleteHeldFolder(dir);
                if (LinkSafeDelete.HoldsAnything(dir)) left.Add((m.Name, dir));
                else deleted.Add(dir);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                firstFailure ??= e;
                left.Add((m.Name, dir));
            }
        }
        if (left.Count > 0) throw new HeldFolderLeftException(left, deleted, firstFailure);
        return deleted;
    }

    /// <summary>Tests only: replaces the held-folder delete, so a test can prove the check afterwards
    /// catches a delete that did nothing. Thread-static, like the toggle's own test hooks.</summary>
    [ThreadStatic] internal static Action<string>? DeleteHeldForTests;

    private static void DeleteHeldFolder(string dir)
    {
        if (DeleteHeldForTests is { } hook) { hook(dir); return; }
        LinkSafeDelete.DeleteTree(dir);
    }

    /// <summary>
    /// The mod's holding folder: <see cref="HoldingName.Folder"/> under <see cref="TreeHolding.Root"/>, the
    /// folder turning it off would use. A name Windows would not keep as written (a trailing dot or space,
    /// <c>:</c> or a separator, <c>..</c>, a device name) has its own encoded folder, so <c>Foo.</c> never
    /// reaches <c>Foo</c>'s. Two other answers:
    /// <list type="bullet">
    /// <item><b>Throws</b> when the folder would resolve outside the root. The encoding makes that impossible
    /// (<c>..</c> is held in <c>~626~2e2e</c>); the guard stays because the delete behind it is recursive.
    /// Also throws when the root isn't strictly under the data folder, or is a link.</item>
    /// <item><b>Null</b> for a risky name too long to encode (turning it off refuses, so nothing is held), and
    /// when the folder still could not name one folder as written: unreachable by construction, kept so a
    /// future change to the encoding can't turn into a delete of the wrong folder.</item>
    /// </list>
    /// The path is built by joining and never by resolving, because <c>Path.GetFullPath</c> expands an
    /// existing folder's 8.3 alias. The folder itself may be a link: the delete removes it as one.
    /// </summary>
    internal static string? HeldDir(GameContext ctx, string modName)
    {
        var dataDir = Path.GetFullPath(ctx.DataDir);
        var root = Path.GetFullPath(TreeHolding.Root(ctx)).TrimEnd(Path.DirectorySeparatorChar);
        if (!FolderNames.StrictlyUnder(root, dataDir))
            throw new InvalidOperationException(
                $"626's holding folder {root} is not inside its data folder {dataDir}, so nothing in it was deleted."); // not-prose: a guard for a misconfigured holding root, which TreeHolding.Root never produces

        // Null for a risky name too long to encode.
        var folder = HoldingName.Folder(modName);
        if (folder is not null && FolderNames.Escapes(root, folder))
            throw new InvalidOperationException(
                $"626 won't uninstall \"{modName}\": that name leads outside 626's holding folder {root}. Nothing was changed."); // not-prose: unreachable by construction, HoldingName encodes ".." and separators

        // An older build's hold under the raw name (disabled-trees/Aux, which Windows 11 allows) when there is
        // no encoded one: read and deleted by its exact real name, like the toggle reads it.
        // Exactly, case included: another mod's raw "~626~466F6F2E" is not Foo.'s "~626~466f6f2e".
        var encodedPresent = folder is not null && FolderNames.HasEntryNamedExactly(root, folder);
        var dir = !encodedPresent && HoldingName.LegacyPath(root, modName) is { } legacy ? legacy
            : folder is not null && FolderNames.NamesOneFolder(folder)
              && !(folder != modName && HoldingName.Shadowed(root, folder, out _)) ? Path.Combine(root, folder)
            : null;
        if (dir is null) return null;

        if (Directory.Exists(root) && LinkSafeDelete.IsLink(new DirectoryInfo(root)))
            throw new CoreInvalidOperationException("ModUninstall_HoldingIsALink", [modName, root]);
        return dir;
    }

    /// <summary>
    /// True when the holding root has an entry whose real name is the mod's holding folder name
    /// (case-insensitive, as Windows is). Listed without a search pattern, so an 8.3 short name never matches:
    /// a mod literally named <c>OTHERL~1</c> does not reach <c>Other Long Name Mod</c>, though opening that
    /// path would.
    /// </summary>
    private static bool HeldPresent(GameContext ctx, string modName)
        => (HoldingName.Folder(modName) is { } folder
            && (folder == modName ? FolderNames.HasEntryNamed(TreeHolding.Root(ctx), folder)
                                  : FolderNames.HasEntryNamedExactly(TreeHolding.Root(ctx), folder)))
           || HoldingName.LegacyPath(TreeHolding.Root(ctx), modName) is not null;

}


/// <summary>
/// The mods were uninstalled, but some of what 626 was holding for them could not be deleted (a file in use,
/// a permission). Thrown once at the end of the run, naming every folder left; the first cause is the
/// <see cref="Exception.InnerException"/>.
/// </summary>
public sealed class HeldFolderLeftException : IOException, ICoreText
{
    private readonly long _count;
    private readonly string _mods;
    private readonly string _paths;

    public HeldFolderLeftException(IReadOnlyList<(string Mod, string Path)> left, IReadOnlyList<string> deleted, Exception? inner)
        : base(MessageFor(left), inner)
    {
        _count = left.Count;
        _mods = JoinAnd(left.Select(l => l.Mod));
        _paths = JoinAnd(left.Select(l => l.Path));
        Left = left.Select(l => l.Path).ToArray();
        Deleted = deleted.ToArray();
    }

    /// <summary>The held folders still there.</summary>
    public IReadOnlyList<string> Left { get; }

    /// <summary>The held folders that were deleted.</summary>
    public IReadOnlyList<string> Deleted { get; }

    /// <summary>The sentence's table key: <c>ModUninstall_Left</c> in the form English picks for the count.</summary>
    public string TextKey => $"ModUninstall_Left_{Plurals.Category(System.Globalization.CultureInfo.InvariantCulture, _count)}";   // not-prose: the table key, composed from the plural category

    /// <summary>The count, then the mods and the folders as one English list each, the way <see cref="CoreText.Plural"/> takes them.</summary>
    public IReadOnlyList<object?> TextArgs => [_count, _mods, _paths];

    public string EnglishMessage => CoreText.FormatInvariant(TextKey, [.. TextArgs]);

    public static string MessageFor(IReadOnlyList<(string Mod, string Path)> left)
        => CoreText.Plural("ModUninstall_Left", left.Count,
            JoinAnd(left.Select(l => l.Mod)), JoinAnd(left.Select(l => l.Path)));

    // The English joiner ("A, B and C") is left for L6: a list needs the language's own conjunction.
    private static string JoinAnd(IEnumerable<string> items)
    {
        var list = items.ToList();
        return list.Count <= 1 ? string.Concat(list) : string.Join(", ", list.Take(list.Count - 1)) + " and " + list[^1];
    }
}
