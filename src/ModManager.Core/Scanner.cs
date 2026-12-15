using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ModManager.Core.Manifest;
using ModManager.Core.Plugins;
using ModManager.Core.Text;
using ModManager.Plugins.Abstractions;

namespace ModManager.Core;

/// <summary>
/// Filesystem core: game-context resolution, mod scanning, reversible enable/disable,
/// profiles, MP/SP classification, and mod intake. No UI — pure System.IO, runs headless.
/// The public surface is async to match the shell; the IO itself is synchronous inside.
/// Mirrors scanner.js.
/// </summary>
public static class Scanner
{
    // Reads tolerate either casing; writes stay camelCase for Electron-app interop on shared files.
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    // The archive seam: one reader for all mod-archive reading (zip/7z/rar/tar via SharpCompress).
    // Static so the existing static intake methods keep their shape. Replaces raw ZipFile.OpenRead.
    private static readonly IArchiveReader Archive = new SharpCompressArchiveReader();

    // ---------- data dir + context (pure) ----------

    /// <summary>Where a game's launcher data lives (disabled mods, profiles, classification, metadata).</summary>
    public static string DataDirForGame(GameEntry game)
    {
        if (!string.IsNullOrEmpty(game.DataDir)) return game.DataDir;
        var gameRoot = string.IsNullOrEmpty(game.GameRoot) ? "." : game.GameRoot;
        var id = string.IsNullOrEmpty(game.Id) ? "game" : game.Id;
        var steam = Regex.Match(gameRoot, @"^(.*?)[\\/]steamapps[\\/]", RegexOptions.IgnoreCase);
        if (steam.Success) return Path.Combine(steam.Groups[1].Value, "_626mods", id);
        return Path.Combine(Path.GetDirectoryName(gameRoot) ?? ".", "_626mods", id);
    }

    /// <summary>
    /// Where a stored <see cref="ModLocation"/> path (or mirror) lands, given an already-resolved game
    /// root. The ONE place that rule is written down: <see cref="GameContext"/> builds every
    /// <c>ModLocationCtx.Abs</c> with it, and any caller that needs to match a stored location back to
    /// a context one must resolve through the same function or the two can silently disagree — which
    /// is how a location whose name the context substituted stopped reading as declared.
    /// </summary>
    public static string LocationAbs(string gameRoot, string path)
        => Path.IsPathRooted(path) ? path : Path.Combine(gameRoot, path);

    /// <summary>
    /// The registration's mod locations as the scan reads them: the stored list, with the primary
    /// ("mods") location's path corrected from the manifest when the stored one is still the engine
    /// preset's default. Read-only; the stored entry is never rewritten. <see cref="ModFolderSeed"/>
    /// reads this too, so the folder it creates is the folder the scan reads.
    /// </summary>
    internal static IReadOnlyList<ModLocation> RefreshedModLocations(
        GameEntry game, GameManifestEntry? manifestEntry, EnginePreset? preset)
    {
        // The same correction, applied to the field that decides whether the scan looks anywhere at
        // all. Only the PRIMARY location is refreshed: the manifest states one modPath, and it is the
        // one EnginePresets.BuildGameEntry writes as the "mods" location. Extra locations a user or
        // an engine added (mods2, ue4ss-mods) are untouched - the manifest has nothing to say about
        // them and guessing would delete real configuration. Pinning modLocations opts out entirely.
        var userSetLocations = game.UserSet?.Contains(GameEntry.UserSetModLocations, StringComparer.OrdinalIgnoreCase) == true;
        IReadOnlyList<ModLocation> modLocations = game.ModLocations;
        if (preset is not null && !userSetLocations && !string.IsNullOrWhiteSpace(manifestEntry?.ModPath))
        {
            var primary = modLocations.FirstOrDefault(l => string.Equals(l.Name, "mods", StringComparison.OrdinalIgnoreCase));
            if (primary is not null)
            {
                // The manifest writes forward slashes; registrations on disk carry the platform's.
                // LocationAbs is a Path.Combine, which leaves inner separators alone, so an unadjusted
                // manifest path yields a mixed spelling like <root>\game\archive/pc/mod. Windows opens
                // that happily, which is exactly why it would go unnoticed - but GameShape decides
                // insideDeclared by comparing path strings, so a mixed declared path makes the launcher
                // report drift against its own folder. Normalise once, here, at the point of adoption.
                var curated = manifestEntry!.ModPath?.Replace('/', Path.DirectorySeparatorChar);
                var effective = RegistrationRefresh.ModPath(primary.Path, preset.ModPath, curated, userSetLocations);
                if (!string.Equals(effective, primary.Path, StringComparison.Ordinal))
                {
                    modLocations = modLocations
                        // `with`, not a new ModLocation: the record also carries Form and Managed, and
                        // Managed is the flag that says another tool owns this folder. Rebuilding by
                        // hand and forgetting it would hand 626 write access to Vortex's files - the
                        // one thing the ownership law exists to prevent - for the sake of a path edit.
                        .Select(l => ReferenceEquals(l, primary) ? l with { Path = effective ?? l.Path } : l)
                        .ToList();
                }
            }
        }
        return modLocations;
    }

    /// <param name="effectiveSaveDir">The save folder the context should use when it differs from the
    /// stored one (<see cref="SaveDirRefresh"/>). The stored entry is never changed: <c>Game</c> stays
    /// exactly what is on disk, so nothing that writes the registry back can persist the override.</param>
    /// <param name="extraModTrees">Supplies the extra trees directly, for tests that have no feed; null
    /// reads them from the game's manifest entry.</param>
    public static GameContext GameContext(GameEntry? game, string? effectiveSaveDir = null, IReadOnlyList<string>? extraModTrees = null)
    {
        game ??= new GameEntry();
        var gameRoot = Path.GetFullPath(string.IsNullOrEmpty(game.GameRoot) ? "." : game.GameRoot);
        var dataDir = DataDirForGame(game);
        // Let a corrected definition reach a game the user already added. The registration froze its
        // engine preset's values the day it was created; the manifest has kept learning since, and
        // without this nothing ever re-applies a correction — the exact failure that showed 194
        // .archive mods on disk as zero mods, because the entry still said "pak". Read-only: the
        // stored entry is never rewritten, so what the user chose stays visible and editable.
        // See RegistrationRefresh for why the untouched-preset-default test is the safe rule.
        // Joined through store identity, not the raw id: a second store copy is "<id>-2" (A30).
        var manifestEntry = ManifestIdLookup.EntryFor(game);
        var preset = game.Engine is not null && EnginePresets.Presets.TryGetValue(game.Engine, out var ep)
            ? ep : null;
        // A marked field is a choice the user stated outright; it outranks the untouched-default
        // inference below it. Null UserSet means "not recorded" — the pre-marker path, unchanged.
        var userSetExts = game.UserSet?.Contains(GameEntry.UserSetFileExtensions, StringComparer.OrdinalIgnoreCase) == true;
        var userSetGrouping = game.UserSet?.Contains(GameEntry.UserSetGroupingRule, StringComparer.OrdinalIgnoreCase) == true;
        var declaredExts = preset is null
            ? game.FileExtensions
            : RegistrationRefresh.Extensions(game.FileExtensions, preset.FileExtensions, manifestEntry?.FileExtensions, userSetExts);
        var groupingRule = preset is null
            ? game.GroupingRule
            : RegistrationRefresh.Grouping(game.GroupingRule, preset.GroupingRule, manifestEntry?.GroupingRule, userSetGrouping);

        var modLocations = RefreshedModLocations(game, manifestEntry, preset);

        // ONE spelling of "the extensions this game scans with", because there is more than one
        // reader. A registration written by hand carries extensions the way a person types them —
        // ".smpcmod", ".suit" — and interpolating that raw into a regex yields "\.(.smpcmod)$",
        // where the inner dot is a WILDCARD: it demands a dot, then any character, then "smpcmod",
        // so the real file Foo.smpcmod never matches and every mod for that game is invisible. Same
        // silent, total failure as a wrong extension list, from a leading dot the user had no reason
        // to leave off. A list of nothing but dots is the same as no list at all, so it drops out.
        //
        // The regex is NOT the only consumer: the discovery sweep compares this against a filename's
        // extension, and DiscoverySweep.Extension yields lowercase and dot-less. Normalising here —
        // once, into the value BOTH read — is what stops the two from drifting apart on an input one
        // of them happened to handle. A dotted registration used to scan perfectly and sweep blind.
        var scanExts = declaredExts
            .Select(e => e.ToLowerInvariant().TrimStart('.'))
            .Where(e => e.Length > 0)
            .ToList();
        // Declaring nothing means "pak" to EVERY reader, not just the regex. A registration with no
        // extensions — the GameEntry default, so any hand-written or quick-added entry that omits the
        // field — is a pak game as far as FileRe, ModKeyFor and the listing lane are concerned. Intake
        // reads the same value so it cannot become the one reader that disagrees; a mod the launcher
        // lists must be a mod the launcher accepts.
        var exts = scanExts.Count > 0 ? scanExts : new List<string> { "pak" };
        // Escaping is the REGEX's alone, applied here at the point of use. An extension is data, not
        // pattern, so a "+" or "(" must never reach the engine as syntax — but the escaped spelling is
        // wrong for everyone else: Intake.ClassifyDrop compares c.Exts to a filename's extension by
        // literal equality, and a stored "mod\+pak" matches no file on earth. Escape for the regex,
        // keep the extensions themselves in the context. (A7.)
        var fileRe = new Regex(@"\.(" + string.Join("|", exts.Select(Regex.Escape)) + ")$", RegexOptions.IgnoreCase);
        // Decima games are loose-root: mods land as loose files in the game root, listed + toggled by
        // LooseRootListing (catalog + by-nature), not the pak-file scanner. The engine decides the form
        // so any decima game gets it however it was registered; an explicit loc.Form still wins.
        var defaultForm = game.Engine == "decima" ? "loose-root"
            : groupingRule == "by_folder" ? "folders"
            : "files";
        var locations = modLocations.Select((loc, idx) => new ModLocationCtx(
            string.IsNullOrEmpty(loc.Name) ? "loc" + idx : loc.Name,
            string.IsNullOrEmpty(loc.Label) ? (string.IsNullOrEmpty(loc.Name) ? "Location " + idx : loc.Name) : loc.Label,
            LocationAbs(gameRoot, loc.Path),
            loc.Mirrors.Select(m => LocationAbs(gameRoot, m)).ToList(),
            idx == 0)
        {
            Form = string.IsNullOrEmpty(loc.Form) ? defaultForm : loc.Form,
            Managed = loc.Managed,
            // RefreshedModLocations keeps the stored list's count and order and only rewrites a
            // Path, so index idx IS the stored entry. Carrying both spellings here is what lets a
            // reader tell "the registration's own location, corrected" from "added by the launcher"
            // without re-deriving the correction (B1: matching on the corrected path missed it).
            StoredPath = idx < game.ModLocations.Count ? game.ModLocations[idx].Path : null,
            DeclaredPath = loc.Path,
        }).ToList();

        // When the launcher owns a UE4SS install, its ue4ss\Mods folder is a real, launcher-managed
        // surface even though it isn't one of the game's configured modLocations — append it so Lua mods
        // there (installed + UE4SS's built-ins) get a row + toggle via the existing folders-form path.
        var installedFrameworks = Frameworks.FrameworkRegistry.List(dataDir);
        if (Ue4ssAutoLocation.ShouldAppend(installedFrameworks, locations.Select(l => l.Abs).ToList()))
            locations.Add(Ue4ssAutoLocation.For(installedFrameworks)!);
        return new GameContext
        {
            Game = game,
            GameRoot = gameRoot,
            DataDir = dataDir,
            DisabledRoot = Path.Combine(dataDir, "disabled"),
            ProfilesDir = Path.Combine(dataDir, "profiles"),
            SavesDir = Path.Combine(dataDir, "saves"),
            ClassificationPath = Path.Combine(dataDir, "classification.json"),
            MetadataPath = Path.Combine(dataDir, "metadata.json"),
            LoadOrderPath = Path.Combine(dataDir, "loadorder.json"),
            SaveDir = !string.IsNullOrEmpty(effectiveSaveDir) ? effectiveSaveDir
                : string.IsNullOrEmpty(game.SaveDir) ? null : game.SaveDir,
            DeclaredExts = scanExts,
            Exts = exts,
            FileRe = fileRe,
            Locations = locations,
            TakenOver = TakenOverStore.Load(dataDir),
            GroupingRule = string.IsNullOrEmpty(groupingRule) ? "filename_no_ext" : groupingRule,
            ScanSubfolders = string.IsNullOrEmpty(game.ScanSubfolders) ? "warn" : game.ScanSubfolders,
            HasGame = !string.IsNullOrEmpty(game.Id),
            ExtraModTrees = extraModTrees ?? manifestEntry?.ExtraModTrees,
        };
    }

    public static ModLocationCtx LocByName(string? name, GameContext c)
        => c.Locations.FirstOrDefault(l => l.Name == name) ?? c.Locations[0];

    // ---------- config cockpit ----------

    /// <summary>
    /// Write edited config back to a mod's config file: first copy the current file to a timestamped
    /// backup under our data dir (NEVER into the mod folder), then atomically replace the file.
    /// Editing a config VALUE is allowed even in a tool-owned folder (user-data); callers warn the user.
    /// </summary>
    public static Task WriteModConfigAsync(string configPath, string content, GameContext c)
    {
        if (File.Exists(configPath))
        {
            var backupDir = Path.Combine(c.DataDir, "config-backups",
                Path.GetFileName(Path.GetDirectoryName(configPath)) ?? "mod");
            Directory.CreateDirectory(backupDir);
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            File.Copy(configPath, Path.Combine(backupDir, $"{Path.GetFileName(configPath)}.{stamp}.bak"), overwrite: true);
        }
        var tmp = configPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmp, content);
            File.Move(tmp, configPath, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* best-effort cleanup */ }
            throw;
        }
        return Task.CompletedTask;
    }

    // ---------- migration ----------

    public static Task<bool> MigrateDataDirAsync(GameContext c) => Task.FromResult(MigrateDataDir(c));

    private static bool MigrateDataDir(GameContext c)
    {
        var legacy = Path.Combine(c.GameRoot, "_mod_launcher_data");
        if (legacy == c.DataDir) return false;
        if (!Directory.Exists(legacy)) return false;
        if (Directory.Exists(c.DataDir)) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(c.DataDir)!);
        MoveAny(legacy, c.DataDir);
        return true;
    }

    // ---------- scanning ----------

    private static string ModKey(string filename, GameContext c)
    {
        return GroupKey(c.FileRe.Replace(filename, ""), c);
    }

    /// <summary>The grouping half of <see cref="ModKey"/>: a name already stripped of its extension -> its
    /// mod key. Shared with <see cref="StandaloneSidecars.KeyFor"/> so both name a mod the same way.</summary>
    internal static string GroupKey(string baseName, GameContext c)
    {
        baseName = LoadOrderApply.StripPrefix(baseName); // ignore a launcher load-order prefix (NNNN__)
        return c.GroupingRule switch
        {
            "strip_underscore_p_suffix" => Regex.Replace(baseName, "_[Pp]$", ""),
            "filename_first_segment" => baseName.Split('-', '_')[0],
            _ => baseName,
        };
    }

    /// <summary>Public seam onto <see cref="ModKey"/>: the exact filename -> mod-key formula the
    /// md5 identify paths use (<see cref="Md5IdentifyAsync"/>, <see cref="ZipModKeys"/> via
    /// <c>Variant.ParseVariant(ModKey(name, c)).Base</c>). App-side callers that need to write
    /// metadata for a bare filename the regular scan will also see (e.g. the discovery-adoption
    /// path) must key off this, not a hand-rolled extension strip — otherwise the written entry
    /// lands under a key the row builder never looks up.</summary>
    public static string ModKeyFor(string filename, GameContext c) => Variant.ParseVariant(ModKey(filename, c)).Base;

    private static IReadOnlyList<string> SafeReadFiles(string dir)
    {
        try { return Directory.GetFiles(dir).Select(Path.GetFileName).Where(n => n is not null).Select(n => n!).ToList(); }
        catch { return Array.Empty<string>(); }
    }

    private static IReadOnlyList<string> SafeReadDirs(string dir)
    {
        try { return Directory.GetDirectories(dir).Select(Path.GetFileName).Where(n => n is not null).Select(n => n!).ToList(); }
        catch { return Array.Empty<string>(); }
    }

    private static IReadOnlyList<string> ListPakFiles(string dir, GameContext c)
        => SafeReadFiles(dir).Where(n => c.FileRe.IsMatch(n)).ToList();

    /// <summary>
    /// Files that belong to <paramref name="modFile"/> rather than standing on their own: the whole
    /// mod filename, then a dot, then more (<c>Foo.archive</c> owns <c>Foo.archive.xl</c>).
    ///
    /// <para>These wear an extension the game's config never lists, so they are invisible to
    /// <see cref="ListPakFiles"/> — and invisible is the bug. <c>Mod.Files</c> is what disable moves
    /// to holding, what uninstall deletes, and what load-order renames; a sidecar left out of it gets
    /// stranded pointing at a file that moved, left behind as debris after an uninstall, and desynced
    /// from its archive the moment a load-order prefix lands. ArchiveXL resolves a <c>.xl</c> BY its
    /// archive's name, so the pairing has to survive all three.</para>
    ///
    /// <para>The match requires the full filename followed by a dot, never a bare prefix — otherwise
    /// <c>Cool.archive</c> would adopt <c>CoolExtra.archive</c>, quietly swallowing a different mod
    /// into this one's toggle.</para>
    /// </summary>
    internal static IEnumerable<string> SidecarsFor(
        string modFile, IReadOnlyList<string> allFiles, PluginArchives.Ownership? ownership = null)
        => allFiles.Where(n => n.Length > modFile.Length
                               && n[modFile.Length] == '.'
                               && n.StartsWith(modFile, StringComparison.OrdinalIgnoreCase))
                   // A Fallout 4 / Starfield plugin also owns the .ba2 archives named for it (PluginArchives).
                   // The scan passes the folder's ownership, built once and counting plugins in holding; a caller
                   // without one gets it built here, and only for a plugin, so a pak game pays nothing.
                   .Concat(BaseGameFiles.IsPlugin(modFile)
                       ? (ownership ?? PluginArchives.Ownership.Build(allFiles)).OwnedBy(modFile)
                       : Array.Empty<string>());

    // Pak files in a dir as (name, sizeBytes) — used by the paks-root branch to classify base vs mod.
    // Separate from ListPakFiles (name-only, relied on by other callers) so neither changes the other.
    private static IReadOnlyList<(string Name, long Size)> ListPakFilesWithSize(string dir, GameContext c)
    {
        var outList = new List<(string, long)>();
        try
        {
            foreach (var full in Directory.GetFiles(dir))
            {
                var name = Path.GetFileName(full);
                if (name is null || !c.FileRe.IsMatch(name)) continue;
                long size;
                // A stat failure biases to 0 — i.e. "treat as a mod" (show, don't hide). Safe on a scan:
                // nothing is moved here, and the disable guard re-checks before any file op.
                try { size = new FileInfo(full).Length; }
                catch { size = 0; }
                outList.Add((name, size));
            }
        }
        catch { /* unreadable dir -> empty, same as SafeReadFiles */ }
        return outList;
    }

    private static IReadOnlyList<string> ListSubfolders(string dir)
        => SafeReadDirs(dir).Where(n => !n.StartsWith('.') && !n.StartsWith('_')).ToList();

    public static Task<IReadOnlyList<Mod>> BuildModListAsync(GameContext c) => Task.FromResult(BuildModList(c));

    /// <summary>How 626 relates to one folder of a location, and why.</summary>
    private readonly record struct FolderPosture(OwnershipResolution Ownership, OwnerTool? Owner, bool IsUe4ss, Posture Posture)
    {
        /// <summary>Another tool's folder: read it, never rename, move or reorder in it.</summary>
        public bool HandsOff => Posture == Posture.Coexist;
    }

    /// <summary>
    /// The ONE ownership rule for a folder: runtime ownership against the taken-over set, then
    /// <see cref="Coordination.PostureFor"/> with the location's declared <c>Managed</c> as the fallback.
    /// The scan, load-order apply and the load-order undo plan all ask this, so undo can never touch a
    /// folder apply treated as another tool's, and never refuse one apply renamed in.
    /// </summary>
    private static FolderPosture PostureOf(ModLocationCtx loc, string dir, GameContext c)
    {
        // Runtime ownership decides the posture; the profile's Managed value is only a fallback.
        // A UE4SS folder with a manifest is a loader-driven location: it can Conduct when unowned.
        var ownership = ToolOwnership.Resolve(Path.GetFullPath(dir), c.TakenOver);
        var owner = ownership.State == OwnershipState.Owned ? ownership.Owner : null;
        var isUe4ss = loc.Form == "folders" && Ue4ssManifest.IsUe4ssFolder(dir);
        var isBepInEx = loc.Form != "folders" && string.Equals(c.Game.Engine, "bepinex", StringComparison.OrdinalIgnoreCase);
        var posture = Coordination.PostureFor(
            owner, loc.Managed,
            loaderCanConduct: isUe4ss || isBepInEx,
            reDeployed: ownership.State == OwnershipState.ReDeployed);
        return new FolderPosture(ownership, owner, isUe4ss, posture);
    }

    // The name a status line gives the tool holding a folder, or "" when nothing names it: the sentence that
    // reads "another tool" has its own whole key, so no noun phrase is spliced in.
    internal static string OwnerLabel(OwnerTool? owner, string? declared)
        => owner switch { OwnerTool.Vortex => "Vortex", OwnerTool.Mo2 => "MO2", _ => declared ?? "" };

    public static Task<IReadOnlyList<Plugins.MissingMaster>> FindMissingMastersAsync(GameContext c) => Task.FromResult(FindMissingMasters(c));

    private static IReadOnlyList<Plugins.MissingMaster> FindMissingMasters(GameContext c)
    {
        var sync = Plugins.PluginsTxtSync.For(c);
        if (sync is null || !File.Exists(sync.Path)) return Array.Empty<Plugins.MissingMaster>();
        var txt = Plugins.PluginsTxtFile.Read(sync.Path);
        var light = Plugins.BethesdaPluginsPath.LightFlag(sync.Game);
        var inData = Directory.Exists(sync.DataAbs)
            ? new HashSet<string>(Directory.GetFiles(sync.DataAbs).Select(Path.GetFileName).OfType<string>(), StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cc = BaseGameFiles.ReadCreationClub(c.GameRoot);
        var active = txt.ActiveInOrder.Where(inData.Contains)
            .Select(p => new Plugins.PluginFacts(p, Plugins.PluginHeader.Read(Path.Combine(sync.DataAbs, p), light))).ToList();
        var offRows = BuildModList(c).Where(m => !m.Enabled)
            .SelectMany(m => m.Files.Select(f => (File: f, Row: m.Name)))
            .GroupBy(x => x.File, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Row, StringComparer.OrdinalIgnoreCase);
        // Live in Data (so on, to 626) but listed without its *: the game switched it off, which it does when a master
        // is missing. Still checked, so the chip doesn't vanish the moment the game acts on it.
        var switchedOff = inData.Where(f => BaseGameFiles.IsPlugin(f) && txt.IsListed(f) && !txt.IsActive(f))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .Select(p => new Plugins.PluginFacts(p, Plugins.PluginHeader.Read(Path.Combine(sync.DataAbs, p), light))).ToList();
        return Plugins.PluginOrderRules.FindMissing(active,
            isImplicit: m => BaseGameFiles.IsBethesdaBaseMaster(m) || (cc.Contains(m) && inData.Contains(m)),
            offRowFor: m => offRows.GetValueOrDefault(m),
            switchedOff: switchedOff);
    }

    private static IReadOnlyList<Mod> BuildModList(GameContext c)
    {
        ScanCostProbe.CountModList();
        var outMap = new Dictionary<string, Mod>();
        // Names currently in holding. A standalone file whose row name is held is NOT listed: the live row
        // would take the name, the held row would be skipped below, and the held copy would become
        // unreachable (can't turn off, and an uninstall of the visible row would delete the hidden folder).
        var heldNames = new HashSet<string>(
            HoldingName.Listed(SafeReadDirs(c.DisabledRoot)).Select(h => h.Name), StringComparer.OrdinalIgnoreCase);
        // The holding folders' contents, read at most once per scan and only when something asks.
        var disabled = new Lazy<IReadOnlyList<DisabledEntry>>(() => ListDisabled(c));
        // Each location is scanned according to its form: "folders" = one folder per mod (UE4SS Lua
        // mods); "files" = pak files grouped by filename. A managed location (Vortex) tags its mods.
        foreach (var loc in c.Locations)
        {
            var folder = PostureOf(loc, loc.Abs, c);
            var owner = folder.Owner;
            var isUe4ss = folder.IsUe4ss;
            var isBepInEx = loc.Form != "folders" && string.Equals(c.Game.Engine, "bepinex", StringComparison.OrdinalIgnoreCase);
            var readOnly = folder.HandsOff;
            var managedLabel = owner?.ToString().ToLowerInvariant()
                ?? (readOnly ? loc.Managed : null);

            if (loc.Form == "folders")
            {
                foreach (var f in ListSubfolders(loc.Abs))
                {
                    if (outMap.ContainsKey(f)) continue;
                    // Reading the manifest is non-mutating, so we surface true state even in an
                    // owned folder. Loader-drive (writing) is granted only where Conductor (unowned).
                    var enabled = isUe4ss ? Ue4ssManifest.IsEnabled(loc.Abs, f) : true;
                    outMap[f] = new Mod
                    {
                        Name = f, Location = loc.Name, Enabled = enabled, Files = new List<string> { f },
                        OnServer = false, IsFolder = true, Managed = managedLabel, ReadOnly = readOnly,
                        Loader = isUe4ss ? "ue4ss" : null,
                        Builtin = isUe4ss && Ue4ssBuiltins.IsBuiltin(f),
                    };
                }
            }
            else if (isBepInEx)
            {
                foreach (var (name, file, enabled) in BepInExPlugins.Scan(loc.Abs))
                {
                    if (outMap.ContainsKey(name)) continue;
                    outMap[name] = new Mod
                    {
                        Name = name, Location = loc.Name, Enabled = enabled, IsFolder = false,
                        Files = new List<string> { file }, OnServer = false,
                        Managed = managedLabel, ReadOnly = readOnly, Loader = "bepinex",
                    };
                }
            }
            else
            {
                // paks-root (loader-less UE games like Witchfire): mods live in Content/Paks alongside
                // the base game, so filter base-game paks out by classifier. Other pak forms ("files")
                // list every pak (no base game is mixed into a dedicated mod folder).
                var pakFiles = loc.Form == "paks-root"
                    ? ListPakFilesWithSize(loc.Abs, c)
                        .Where(p => !PakClassifier.IsBaseGamePak(p.Name, p.Size))
                        .Select(p => p.Name)
                    : ListPakFiles(loc.Abs, c);

                // Read the directory ONCE for sidecar matching — a sidecar wears an extension the
                // game's config never lists, so it can't come from ListPakFiles.
                var allInDir = SafeReadFiles(loc.Abs);
                // Plugins in holding contest archive ownership (PluginArchives): an older build held a plugin
                // alone and left its archive live, and a shorter live plugin must not take that archive.
                // Read only when a .ba2 is in the folder, so every other game pays nothing.
                // Settled once for the folder: every question after is a lookup.
                var ownership = allInDir.Any(PluginArchives.IsArchive)
                    ? PluginArchives.Ownership.Build(allInDir,
                        disabled.Value.Where(d => d.Location == loc.Name).SelectMany(d => d.Files).Where(BaseGameFiles.IsPlugin).ToList())
                    : PluginArchives.Ownership.None;
                foreach (var f in pakFiles)
                {
                    var k = ModKey(f, c);
                    if (!outMap.TryGetValue(k, out var mod))
                    {
                        mod = new Mod
                        {
                            Name = k, Location = loc.Name, Enabled = true, IsFolder = false,
                            Managed = managedLabel, ReadOnly = readOnly,
                        };
                        outMap[k] = mod;
                    }
                    mod.Files.Add(f);
                    // Distinct: two plugins of one stem (Foo.esp + Foo.esm) both own Foo - Main.ba2.
                    foreach (var sidecar in SidecarsFor(f, allInDir, ownership)) if (!mod.Files.Contains(sidecar)) mod.Files.Add(sidecar);
                }
                // A sidecar-type file no mod file claims (a plain .xl, an .archive.xl with no .archive) is
                // a mod in its own right: unclaimed, it would never be listed and so never toggled.
                foreach (var f in StandaloneSidecars.Find(allInDir, allInDir.Where(n => c.FileRe.IsMatch(n)).ToList(), c, ownership))
                {
                    var k = StandaloneSidecars.KeyFor(f, c, ownership);
                    if (heldNames.Contains(k) && !outMap.ContainsKey(k)) continue;
                    if (!outMap.TryGetValue(k, out var mod))
                    {
                        mod = new Mod
                        {
                            Name = k, Location = loc.Name, Enabled = true, IsFolder = false,
                            Managed = managedLabel, ReadOnly = readOnly,
                        };
                        outMap[k] = mod;
                    }
                    mod.Files.Add(f);
                }
            }
        }
        // OnServer (multiplayer mirror presence) is only meaningful for pak-file locations.
        foreach (var m in outMap.Values)
        {
            if (m.IsFolder || m.Loader is not null) continue;
            var loc = LocByName(m.Location, c);
            if (loc is null || loc.Mirrors.Count == 0) { m.OnServer = true; continue; }
            var mirrorFiles = new HashSet<string>();
            foreach (var mp in loc.Mirrors) foreach (var f in ListPakFiles(mp, c)) mirrorFiles.Add(f);
            m.OnServer = m.Files.Any(mirrorFiles.Contains);
        }
        // The vortex-stash heuristic only applies to file locations — in a folder-form location the
        // subfolders ARE the mods, so matching them against mod names would flag every mod as itself.
        if (c.ScanSubfolders == "warn")
        {
            foreach (var loc in c.Locations)
            {
                if (loc.Form == "folders") continue;
                foreach (var sub in ListSubfolders(loc.Abs))
                {
                    var norm = Regex.Replace(Regex.Replace(sub, "^AAA-", ""), @"\s+", "").ToLowerInvariant();
                    foreach (var m in outMap.Values)
                    {
                        var needle = Regex.Replace(m.Name, "[_-]", "").ToLowerInvariant();
                        needle = needle.Length > 6 ? needle[..6] : needle;
                        if (needle.Length > 0 && norm.Contains(needle)) { m.HasVortexFolder = true; break; }
                    }
                }
            }
        }
        var heldDirs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var d in disabled.Value)
        {
            if (outMap.ContainsKey(d.Name)) continue;
            outMap[d.Name] = new Mod
            {
                Name = d.Name, Location = d.Location, Enabled = false, Files = d.Files.ToList(),
                IsFolder = d.IsFolder, Managed = c.Locations.FirstOrDefault(l => l.Name == d.Location)?.Managed,
            };
            heldDirs[d.Name] = d.Dir;
        }
        MarkBaseRows(c, outMap.Values, heldDirs);
        return outMap.Values.OrderBy(m => m.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Set <see cref="Mod.IsBase"/> on every row with a file that is the game's own, live rows and held rows
    /// alike: a base file an older build moved to holding still lists as the game's, so it can come back on
    /// and can never be turned off again. One <see cref="BaseGameFiles.Judge"/> per listing, so the game's
    /// Creation Club lists are read at most once per scan. Sizes are read only in an Unreal paks folder.
    /// </summary>
    private static void MarkBaseRows(GameContext c, IEnumerable<Mod> rows, IReadOnlyDictionary<string, string> heldDirs)
    {
        if (c.Locations.Count == 0) return;
        var judge = new BaseGameFiles.Judge(c);
        foreach (var m in rows)
        {
            if (m.IsFolder || m.Loader is not null) continue;
            var loc = c.Locations.FirstOrDefault(l => l.Name == m.Location);
            if (loc is null || !judge.Applies(loc)) continue;
            var dir = heldDirs.TryGetValue(m.Name, out var held) ? held : loc.Abs;
            m.IsBase = judge.BaseFileOfRow(loc, m.Files, f => SizeOf(dir, f)) is not null;
        }
    }

    // A file's size by its real name, or 0 when it can't be read (judged by name alone then).
    private static long SizeOf(string dir, string file)
    {
        try { var fi = new FileInfo(FolderNames.ExactPath(dir, file)); return fi.Exists ? fi.Length : 0; }
        catch { return 0; }
    }

    /// <summary>The first of the row's files that is the game's own, for the refusal sentence; null when none
    /// is (a stale or hand-built row). Sizes are read from the location and every mirror, the largest winning,
    /// because an uninstall reaches all of them.</summary>
    private static string? BaseFileOf(Mod m, GameContext? c, ModLocationCtx loc)
    {
        if (m.IsFolder) return null;
        var judge = c is null ? new BaseGameFiles.Judge(null, null) : new BaseGameFiles.Judge(c);
        if (!judge.Applies(loc)) return null;
        return judge.BaseFileOfRow(loc, m.Files,
            f => new[] { loc.Abs }.Concat(loc.Mirrors ?? Array.Empty<string>()).Max(root => SizeOf(root, f)));
    }

    private sealed record DisabledEntry(string Name, string Location, Dictionary<string, bool> HadOnServer, List<string> Files, bool IsFolder, string Dir);

    private sealed class DisabledMeta
    {
        public string? Location { get; set; }
        public Dictionary<string, bool> HadOnServer { get; set; } = new();
        public string? DisabledAt { get; set; }
        public bool IsFolder { get; set; }
        /// <summary>Skyrim SE / Fallout 4 / Starfield: the Plugins.txt line each plugin sat below when turned off.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<PluginAnchor>? Anchors { get; set; }
    }

    private static IReadOnlyList<DisabledEntry> ListDisabled(GameContext c)
    {
        var result = new List<DisabledEntry>();
        // One entry per mod, the encoded hold winning over an older build's raw-named one (HoldingName.Listed).
        foreach (var (folder, name) in HoldingName.Listed(SafeReadDirs(c.DisabledRoot)))
        {
            // The folder is the mod's name, or its HoldingName encoding when Windows would not keep that name
            // as written. Any other folder (an older build's disabled/Aux, a hand-made ~626~ name) is listed by
            // its raw name, and turning it on reaches it through HoldingName.LegacyPath.
            // By its real name: a folder only a \\?\-aware tool could make (Foo.) is read as itself.
            var dir = FolderNames.ExactPath(c.DisabledRoot, folder);
            var location = c.Locations.Count > 0 ? c.Locations[0].Name : "";
            var hadOnServer = new Dictionary<string, bool>();
            var isFolder = false;
            try
            {
                var meta = JsonSerializer.Deserialize<DisabledMeta>(File.ReadAllText(Path.Combine(dir, "meta.json")), Json);
                if (meta is not null) { location = meta.Location ?? location; hadOnServer = meta.HadOnServer ?? hadOnServer; isFolder = meta.IsFolder; }
            }
            catch { /* keep defaults */ }
            var files = SafeReadFiles(dir).Where(n => n != "meta.json").ToList();
            result.Add(new DisabledEntry(name, location, hadOnServer, files, isFolder, dir));
        }
        return result;
    }

    // ---------- move helpers ----------

    private static void MoveAny(string src, string dest) => SafeMove.Move(src, dest);

    /// <summary>Copies a folder tree by each entry's REAL name. A name ending in a dot or space (an archive can
    /// carry one) goes through <see cref="FolderNames.ExactPath"/>, because a plain join would have Windows open
    /// <c>notes</c> for <c>notes.</c> and the copy would fail, or land under the wrong name.</summary>
    private static void CopyDir(string src, string dest)
    {
        Directory.CreateDirectory(dest);
        foreach (var f in Directory.GetFiles(src))
        {
            var name = Path.GetFileName(f);
            File.Copy(FolderNames.ExactPath(src, name), FolderNames.ExactPath(dest, name));
        }
        foreach (var d in Directory.GetDirectories(src))
        {
            var name = Path.GetFileName(d);
            CopyDir(FolderNames.ExactPath(src, name), FolderNames.ExactPath(dest, name));
        }
    }

    private static void DeleteDir(string dir)
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }

    // ---------- enable / disable ----------

    /// <summary>
    /// Toggle a row that <see cref="BuildModList"/> does not produce — one appended by
    /// <see cref="ModListing.Resolve"/>, such as an inferred library folder.
    ///
    /// <para>Exists because <see cref="DisableMod"/> resolves its target by looking the NAME up in
    /// BuildModList, which has never heard of an appended row: the lookup returns null and the
    /// disable silently does nothing. A switch that flips in the UI and moves no file is the exact
    /// failure this repo keeps finding, so an appended row hands over the object instead of a name.
    /// Enabling needs no such help — it restores from the holding folder by name.</para>
    ///
    /// <para>Every guard still applies: DisableEntry refuses a ReadOnly row, honours loader-manifest
    /// mods, and rolls back a partial move.</para>
    /// </summary>
    public static Task SetAppendedRowEnabledAsync(Mod row, bool enabled, GameContext c)
        => SetAppendedRowEnabledAsync(row, enabled, c, scope: null);

    /// <summary><see cref="SetAppendedRowEnabledAsync(Mod, bool, GameContext)"/> inside a bulk operation,
    /// reusing what its <see cref="BulkScope"/> already read. Null is the single-row toggle.</summary>
    internal static Task SetAppendedRowEnabledAsync(Mod row, bool enabled, GameContext c, BulkScope? scope)
    {
        if (enabled) EnableMod(row.Name, c, scope);
        else DisableEntry(row, c, scope, refuseBase: scope is null);
        return Task.CompletedTask;
    }

    public static Task DisableModAsync(string name, GameContext c) { DisableMod(name, c); return Task.CompletedTask; }
    public static Task EnableModAsync(string name, GameContext c) { EnableMod(name, c); return Task.CompletedTask; }
    public static Task<EnableOutcome> EnableModWithOutcomeAsync(string name, GameContext c)
        => Task.FromResult(EnableMod(name, c));

    /// <summary>
    /// Explicit per-row toggle entry point. For UE4SS loader mods this flips the manifest
    /// (no content move) even when the folder is tool-owned — mirroring the config edit-with-warning
    /// exception. For non-loader mods it falls through to the normal gated path.
    /// IMPORTANT: bulk ops (SetAllMods, ApplyMode, LoadProfile) MUST NOT call this — they go
    /// through DisableEntry/EnableMod which keep their ReadOnly guard, so owned mods are skipped.
    /// </summary>
    public static Task SetLoaderModEnabledAsync(string name, bool enabled, GameContext c)
        => SetLoaderModEnabledWithOutcomeAsync(name, enabled, c);

    /// <summary>
    /// <see cref="SetLoaderModEnabledAsync"/>, also handing back the <see cref="EnableOutcome"/> when the
    /// call went through <see cref="EnableMod"/> (a non-loader mod turned on), so the row toggle can say why
    /// a turn-on was skipped. Null for a loader manifest flip or a turn-off, which report no outcome.
    /// </summary>
    internal static Task<EnableOutcome?> SetLoaderModEnabledWithOutcomeAsync(string name, bool enabled, GameContext c)
        => SetLoaderModEnabledWithOutcomeAsync(name, enabled, c, scope: null);

    /// <summary><see cref="SetLoaderModEnabledWithOutcomeAsync(string, bool, GameContext)"/> inside a bulk
    /// operation: the row is found in the operation's one listing (<see cref="BulkScope.Find"/>) instead of a
    /// fresh one per lookup. Null is the single-row toggle, which lists fresh exactly as before.</summary>
    internal static Task<EnableOutcome?> SetLoaderModEnabledWithOutcomeAsync(string name, bool enabled, GameContext c, BulkScope? scope)
    {
        var m = scope is null ? BuildModList(c).FirstOrDefault(x => x.Name == name) : scope.Find(name);
        if (m?.Loader == "ue4ss")
        {
            // Manifest flip only — never a content move. Allowed regardless of ReadOnly.
            try { Ue4ssManifest.SetEnabled(LocByName(m.Location, c).Abs, name, enabled); }
            catch (Exception e) { throw enabled ? new CoreInvalidOperationException("Scanner_EnableFailed", [name, CoreTextArg.MessageOf(e)], e) : new CoreInvalidOperationException("Scanner_DisableFailed", [name, CoreTextArg.MessageOf(e)], e); }
            return Task.FromResult<EnableOutcome?>(null);
        }
        if (m?.Loader == "bepinex")
        {
            try { BepInExPlugins.SetEnabled(LocByName(m.Location, c).Abs, name, enabled); }
            catch (Exception e) { throw enabled ? new CoreInvalidOperationException("Scanner_EnableFailed", [name, CoreTextArg.MessageOf(e)], e) : new CoreInvalidOperationException("Scanner_DisableFailed", [name, CoreTextArg.MessageOf(e)], e); }
            return Task.FromResult<EnableOutcome?>(null);
        }
        // Non-loader mod: fall back to the normal gated path (ReadOnly guard applies).
        if (enabled) return Task.FromResult<EnableOutcome?>(EnableMod(name, c, scope));
        var m2 = scope is null ? BuildModList(c).FirstOrDefault(x => x.Name == name) : scope.Find(name);
        // Single-row toggles never carry a scope (BulkScope), so no scope is the explicit turn-off that refuses
        // a game file in words; inside a bulk operation it is skipped silently.
        if (m2 is not null) DisableEntry(m2, c, scope, refuseBase: scope is null);
        return Task.FromResult<EnableOutcome?>(null);
    }

    /// <summary>
    /// Permanently delete a mod — the one destructive op, gated by an explicit caller (the UI
    /// confirms). Removes live files from every location + mirror AND any disabled holding
    /// folder. Idempotent: unknown names are a no-op. Locked-file errors surface (game running).
    /// </summary>
    public static Task UninstallModAsync(string name, GameContext c) { UninstallMod(name, c); return Task.CompletedTask; }
    public static Task SetAllModsAsync(bool enabled, GameContext c) { SetAllMods(enabled, c); return Task.CompletedTask; }
    public static Task ApplyModeAsync(string mode, GameContext c) { ApplyMode(mode, c); return Task.CompletedTask; }

    private static void DisableMod(string name, GameContext c)
    {
        var m = BuildModList(c).FirstOrDefault(x => x.Name == name);
        if (m is null || !m.Enabled) return;
        DisableEntry(m, c);
    }

    internal static void UninstallMod(string name, GameContext c)
    {
        // A name that leads outside disabled/ is refused before anything is deleted: the turned-off-copy
        // delete below joins the name onto that root, and for ".." that join is the whole data folder.
        // An empty key used to join onto disabled/ as disabled/ itself: every turned-off mod, deleted.
        if (string.IsNullOrWhiteSpace(name)) throw new CoreInvalidOperationException("ModUninstall_NoName", []);
        // The guard is on the folder the name is held in (HoldingName), which never leaves the root by
        // construction: ".." is held in its own encoded folder. Kept as the last word before a recursive delete.
        // Null for a risky name too long to encode: it has no holding folder, so nothing held is deleted.
        var heldFolder = HoldingName.Folder(name);
        if (heldFolder is not null && FolderNames.Escapes(c.DisabledRoot, heldFolder))
            throw new InvalidOperationException(
                $"626 won't uninstall \"{name}\": that name leads outside 626's folder for turned-off mods. Nothing was changed."); // not-prose: unreachable by construction, the last word before a recursive delete

        var m = BuildModList(c).FirstOrDefault(x => x.Name == name);
        if (m is not null)
        {
            // Owned mods (Vortex/MO2-managed) must never be deleted by this launcher.
            // Uninstall is a single, explicit, destructive op — throw so the caller can surface
            // a clear message rather than silently succeeding or producing a false toast.
            if (m.ReadOnly)
                throw new CoreInvalidOperationException("Scanner_UninstallManagedElsewhere", [name]);

            var loc = LocByName(m.Location, c);
            // The game's own files are never deleted, live or held. Refused in words: uninstall is a single,
            // explicit act, never a bulk one.
            if (m.IsBase) throw new BaseGameFileException(BaseFileNameFor(m, c), remove: true);
            // Same reversibility backstop as the disable move path, for a row the scan did not mark (a stale
            // Mod, a classification that changed under it).
            GuardNoBaseFileMove(m, loc, c, remove: true);
            // The scan's own entries, by their real names: an odd name (trailing dot or space) is deleted
            // exactly, never the lookalike entry Windows would normalise its path onto.
            foreach (var f in m.Files)
            {
                DeleteEntryExactly(loc.Abs, f);
                foreach (var mp in loc.Mirrors) DeleteEntryExactly(mp, f);
            }

            // Forget the install records that claimed those files. The write site is careful never to
            // record a claim on a file that is not on disk, for the reason it states there: the claim
            // is what an uninstall acts on, and a claim on a missing file is how a cleanup deletes the
            // wrong thing later. Deleting the files without forgetting the claim breaks that invariant
            // from the other end (A26).
            //
            // AFTER the deletes, deliberately. If a delete throws, the record survives and still
            // describes what is on disk — the launcher never ends up believing it owns nothing while
            // the files are still there.
            foreach (var f in m.Files)
                foreach (var manifest in ModInstallRegistry.ClaimsOn(c.DataDir, f))
                    ModInstallRegistry.Remove(c.DataDir, manifest.InstallId);
        }
        // The turned-off copy is in the mod's holding folder (HoldingName: the name itself, or its encoding
        // when Windows would not keep the name as written, so Foo. is never held in, or deleted from, Foo's).
        // Only when disabled/ lists an entry by that real name, so an 8.3 alias never reaches the long name.
        // By its exact real name, case included: "~626~466F6F2E" (another mod's raw folder) is not Foo.'s.
        // Stricter than turn-on, which opens an ordinary name without case: a delete errs toward leaving a
        // case-variant folder behind, a restore toward finding it.
        if (heldFolder is not null && FolderNames.HasEntryNamedExactly(c.DisabledRoot, heldFolder))
            DeletePath(Path.Combine(c.DisabledRoot, heldFolder));
        // A folder whose real name ends in a dot or space can only have been made by a \\?\-aware tool, never
        // by 626, which encodes such a name. It still lists under that name, so it still goes with the mod,
        // through its exact path: the real Foo. goes and its lookalike Foo never does. A name with a separator
        // or ':' can't match a listed entry at all.
        // The same goes for an older build's hold under a raw name that now encodes (Windows 11 allows
        // disabled/Aux): HoldingName.LegacyPath, by its exact real name.
        if (HoldingName.LegacyPath(c.DisabledRoot, name) is { } legacy)
            DeletePath(legacy);
    }

    /// <summary>Delete one entry the scan enumerated under <paramref name="baseDir"/>, by its real relative
    /// name (see <see cref="FolderNames.ExactPath"/>).</summary>
    internal static void DeleteEntryExactly(string baseDir, string relative) => DeletePath(FolderNames.ExactPath(baseDir, relative));

    private static void DeletePath(string p)
    {
        if (Directory.Exists(p)) Directory.Delete(p, recursive: true);
        else if (File.Exists(p)) File.Delete(p);
    }

    // Reversibility backstop: refuse to MOVE or delete a file that is the game's own (BaseGameFiles), even
    // when the row was not marked IsBase (a stale or hand-built Mod). Applies where the game's files and mods
    // share a folder: a Bethesda Data folder, and an Unreal Content/Paks (paks-root, or files-form pointed at
    // it). A dedicated mod folder (~mods) never mixes the two, so the guard is a no-op there. internal for
    // direct testing.
    internal static void GuardNoBasePakMove(Mod m, ModLocationCtx loc) => GuardNoBaseFileMove(m, loc, null, remove: false);

    /// <summary>Throws <see cref="BaseGameFileException"/> naming the first of the row's files that is the
    /// game's own. <paramref name="c"/> null judges Unreal paks folders alone.</summary>
    internal static void GuardNoBaseFileMove(Mod m, ModLocationCtx loc, GameContext? c, bool remove)
    {
        if (BaseFileOf(m, c, loc) is { } file) throw new BaseGameFileException(file, remove);
    }

    // The single explicit turn-off of an IsBase row refuses in words; a bulk caller skips it silently.
    // A direct-inject or loose-root game may declare no mod location at all (its rows live in the play folder), so
    // there is no location to judge by and the row's first file is the name (regulation.bin).
    internal static string BaseFileNameFor(Mod m, GameContext c)
        => (c.Locations.Count == 0 ? null : BaseFileOf(m, c, LocByName(m.Location, c)))
           ?? (m.Files.Count > 0 ? Path.GetFileName(m.Files[0]) : m.Name);

    private static void DisableEntry(Mod m, GameContext c, BulkScope? scope = null, bool refuseBase = false)
    {
        // Owned mods are read-only — another tool manages their files. Skip, not error: this
        // is called from bulk loops (SetAllMods, ApplyMode, LoadProfile) where owned = expected.
        if (m.ReadOnly) return;
        // The game's own files are never moved. A bulk caller skips the row silently, like a ReadOnly one;
        // a single explicit turn-off (refuseBase) says why in words.
        if (m.IsBase)
        {
            if (refuseBase) throw new BaseGameFileException(BaseFileNameFor(m, c), remove: false);
            return;
        }
        // Loader-driven mods (e.g. UE4SS Conductor): flip the manifest, no file moves.
        if (m.Loader == "ue4ss")
        {
            try { Ue4ssManifest.SetEnabled(LocByName(m.Location, c).Abs, m.Name, enabled: false); }
            catch (Exception e) { throw new CoreInvalidOperationException("Scanner_DisableFailed", [m.Name, CoreTextArg.MessageOf(e)], e); }
            return;
        }
        if (m.Loader == "bepinex")
        {
            try { BepInExPlugins.SetEnabled(LocByName(m.Location, c).Abs, m.Name, enable: false); }
            catch (Exception e) { throw new CoreInvalidOperationException("Scanner_DisableFailed", [m.Name, CoreTextArg.MessageOf(e)], e); }
            return;
        }
        var loc = LocByName(m.Location, c);
        GuardNoBaseFileMove(m, loc, c, remove: false);
        // HoldingName: "Foo." and "Foo " get folders of their own instead of the "Foo" Windows would normalise
        // them onto, and CON its own instead of the console device.
        // A risky name too long to encode has no holding folder: refused here, before anything moves.
        var destFolder = HoldingName.Folder(m.Name)
            ?? throw new CoreInvalidOperationException("HoldingName_TooLong", [m.Name]);
        var dest = Path.Combine(c.DisabledRoot, destFolder);
        var files = m.IsFolder ? new List<string> { m.Files[0] } : m.Files;

        // Refuse, moving nothing, when an earlier turned-off copy of this mod is already held. The
        // listing shows only the live copy when both exist, so the user cannot see the held one. This
        // used to collide mid-move and the rollback ran a recursive delete over the holding folder,
        // destroying that copy; a folder mod that did not collide was silently merged into it instead.
        //
        // A folder Windows would open for this mod's encoded name but whose real name differs is ANOTHER mod's
        // (an older build's raw "~626~466F6F2E" where Foo.'s "~626~466f6f2e" would go): never written into.
        // Checked in both holding roots, for a risky name only: two ordinary names differing in case have
        // always shared a folder, and that is unchanged.
        if (destFolder != m.Name)
            foreach (var root in new[] { c.DisabledRoot, TreeHolding.Root(c) })
                if (HoldingName.Shadowed(root, destFolder, out var other))
                    throw new HeldCopyCollisionException("Scanner_HoldingFolderShadowed",
                        [m.Name, Path.Combine(root, other!), HoldingName.ModName(other!)]);

        // An older build's hold under the raw name (disabled/Aux) is such a copy too, and the refusal names it.
        // A legacy hold with only its record protects nothing, exactly like a lone record in the encoded folder
        // (HoldsFiles ignores meta.json): the turn-off goes ahead into the encoded folder, the old record is left
        // where it is, and the listing and turn-on both prefer the encoded hold.
        if (HoldingName.LegacyPath(c.DisabledRoot, m.Name) is { } legacyHeld
            && HoldingFolder.HoldsFiles(legacyHeld, "meta.json"))
            throw new HeldCopyCollisionException("Scanner_LegacyCopyHeld", [m.Name, legacyHeld]);
        if (HoldingFolder.HoldsFiles(dest, "meta.json")
            || files.Any(f => File.Exists(Path.Combine(dest, f)) || Directory.Exists(Path.Combine(dest, f))))
            throw new HeldCopyCollisionException("Scanner_EarlierCopyHeld", [m.Name, dest]);

        // B4 stage two: the mod's same-named entries in the game's extra trees (Cyberpunk's r6/scripts,
        // red4ext/plugins, ...) go to disabled-trees/<Mod> in the same operation. Decided and checked
        // BEFORE anything moves, so a refusal leaves both the game and the holding areas as they were.
        var extras = ExtraTreeMovesFor(m, c, scope);
        var treesDir = TreeHolding.ModDir(c, m.Name);
        if (c.ExtraModTrees is { Count: > 0 })
        {
            // Same rule as the main holding folder: an earlier turned-off copy is the user's files, and a
            // move onto it would either fail halfway through or merge two copies into one. A folder that
            // cannot be read is not known to be empty, so it refuses too.
            bool collides;
            try
            {
                collides = TreeHolding.HoldsFiles(c, m.Name)
                    || extras.Any(x =>
                    {
                        var to = TreeHolding.PathFor(c, m.Name, x.Tree, x.EntryName);
                        return File.Exists(to) || Directory.Exists(to);
                    });
            }
            catch { collides = true; }
            if (collides)
                throw new HeldCopyCollisionException("Scanner_EarlierTreeCopyHeld", [m.Name, treesDir]);
        }

        // Plugins.txt (Skyrim SE / Fallout 4 / Starfield): guard, record each plugin's anchor and remove its
        // line BEFORE any file moves. A refusal here leaves the game exactly as it was.
        var pluginSync = PluginsTxtSync.For(c) is { } ps && ps.Governs(loc) ? ps : null;
        IReadOnlyList<string> pluginFiles = pluginSync is null ? Array.Empty<string>() : PluginsTxtSync.PluginsOf(files);
        if (pluginFiles.Count == 0) pluginSync = null;
        List<PluginAnchor>? anchors = null;
        byte[]? pluginsBefore = null;
        if (pluginSync is not null)
        {
            pluginSync.GuardTurnOff(c.Game);
            (anchors, pluginsBefore) = pluginSync.Deactivate(pluginFiles);
        }

        var destExisted = Directory.Exists(dest);
        try { Directory.CreateDirectory(dest); }
        catch
        {
            // Plugins.txt is already rewritten and no file has moved: put it back so a failure changes nothing.
            if (pluginSync is not null)
                try { pluginSync.RestoreBytes(pluginsBefore); } catch { /* the original error is the one to surface */ }
            throw;
        }

        // Phase 1: move every primary file into the holding folder, then each extra-tree entry into
        // disabled-trees, in ONE ordered list. Any failure rolls back everything already moved, in
        // reverse (so extras first), so the mod is never left half-disabled across its trees, then
        // surfaces it.
        var moved = new List<(string From, string To, string Label, bool Extra)>();
        try
        {
            foreach (var f in files)
            {
                MoveAny(Path.Combine(loc.Abs, f), Path.Combine(dest, f));
                moved.Add((Path.Combine(loc.Abs, f), Path.Combine(dest, f), f, false));
            }
            foreach (var x in extras)
            {
                var to = TreeHolding.PathFor(c, m.Name, x.Tree, x.EntryName);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                MoveAny(x.AbsPath, to);
                moved.Add((x.AbsPath, to, x.Tree + "/" + x.EntryName, true));
            }
        }
        catch (Exception e)
        {
            // Extras come back first. If one cannot, the rollback STOPS there and the main files stay held:
            // moving them back would list the mod as on while part of it sits in disabled-trees, where no
            // toggle looks for a live mod. Held with a record, it lists as off, and turning it on restores
            // the main files and every held extra together.
            var stillHeld = new List<(string From, string To, string Label, bool Extra)>();
            string? stuckExtra = null;
            for (var i = moved.Count - 1; i >= 0; i--)
            {
                if (stuckExtra is not null) { stillHeld.Add(moved[i]); continue; }
                try
                {
                    BeforeRollbackMoveForTests?.Invoke(moved[i].To);
                    MoveAny(moved[i].To, moved[i].From);
                }
                catch
                {
                    stillHeld.Add(moved[i]);
                    if (moved[i].Extra) stuckExtra = moved[i].Label;
                }
            }
            var stranded = stillHeld.Where(s => !s.Extra).Select(s => s.Label).Reverse().ToList();
            var strandedExtras = stillHeld.Where(s => s.Extra).Select(s => s.Label).Reverse().ToList();

            // Every file went back: put Plugins.txt back too. Anything still held stays off, so its lines stay out.
            if (pluginSync is not null && stranded.Count == 0 && stuckExtra is null)
                try { pluginSync.RestoreBytes(pluginsBefore); } catch { /* the message below still stands */ }

            // With every extra back, the folders this attempt made under disabled-trees go, and only once
            // no file is left under them: never a recursive delete over something that could be the
            // user's. A held extra keeps its folders.
            if (strandedExtras.Count == 0) TreeHolding.RemoveIfEmpty(c, m.Name);

            if (stranded.Count > 0)
            {
                // What could not go back stays held WITH a record, so it lists as turned off and can be
                // turned on from the app. Without one, EnableMod skips it ("no readable disabled
                // metadata") and the listing never shows it. Mirrors are untouched at this point, so
                // nothing needs recreating on enable.
                try
                {
                    AtomicJson.WriteJsonAtomic(Path.Combine(dest, "meta.json"), new DisabledMeta
                    {
                        Location = m.Location, IsFolder = m.IsFolder, DisabledAt = DateTime.UtcNow.ToString("o"),
                        HadOnServer = stranded.ToDictionary(f => f, _ => false),
                        Anchors = anchors,
                    });
                }
                catch { /* the message below still names them */ }
            }
            // Only a folder this call created, and only once no file is left in it. Never a recursive
            // delete over something that could be the user's.
            else if (!destExisted) HoldingFolder.RemoveIfNoFiles(dest);
            // One whole sentence per branch, so the key the exception carries holds all of it. Each list of names stays
            // joined in code. Two lists can differ in number inside one sentence, so a sentence that holds both picks its
            // family by the extras' form and lets the stranded count choose within it.
            static object Quoted(List<string> items) => CoreTextArg.ListOf(items.Select(f => $"\"{f}\""), ListKind.Plain);
            var extrasName = Quoted(strandedExtras);
            var msg = CoreTextArg.MessageOf(e);
            throw stuckExtra is null
                ? (stranded.Count == 0
                    ? new CoreInvalidOperationException("Scanner_DisableFailed", [m.Name, msg], e)
                    : CoreInvalidOperationException.Plural("Scanner_DisableFailedStranded", stranded.Count, [m.Name, msg, Quoted(stranded), dest], e))
                : stranded.Count == 0
                    ? CoreInvalidOperationException.Plural("Scanner_DisableFailedStuckExtra", strandedExtras.Count, [m.Name, msg, stuckExtra, extrasName, treesDir], e)
                    : strandedExtras.Count == 1
                        ? CoreInvalidOperationException.Plural("Scanner_DisableFailedStuckBothOneExtra", stranded.Count, [m.Name, msg, stuckExtra, Quoted(stranded), dest, extrasName, treesDir], e)
                        : CoreInvalidOperationException.Plural("Scanner_DisableFailedStuckBothManyExtras", stranded.Count, [m.Name, msg, stuckExtra, Quoted(stranded), dest, extrasName, treesDir], e);
        }

        // Phase 2: primary files are safely held. Snapshot-first — write meta.json BEFORE clearing any
        // mirror, with hadOnServer provisionally true for every file. A crash mid-clear then errs toward
        // "had a mirror" (which enable safely recreates) rather than losing the record entirely. Rewrite
        // with confirmed values once the clear completes. Mirrors IniEditService.SaveWithBackup ordering.
        var metaPath = Path.Combine(dest, "meta.json");
        var disabledAt = DateTime.UtcNow.ToString("o");
        var hadOnServer = files.ToDictionary(f => f, _ => true);
        void WriteMeta() => AtomicJson.WriteJsonAtomic(metaPath,
            new DisabledMeta { Location = m.Location, HadOnServer = hadOnServer, DisabledAt = disabledAt, IsFolder = m.IsFolder, Anchors = anchors });

        WriteMeta();   // provisional record exists before any mirror is touched

        foreach (var f in files)
        {
            var hadAny = false;
            foreach (var mp in loc.Mirrors)
            {
                var sPath = Path.Combine(mp, f);
                if (Directory.Exists(sPath)) { hadAny = true; DeleteDir(sPath); }
                else if (File.Exists(sPath)) { hadAny = true; File.Delete(sPath); }
            }
            hadOnServer[f] = hadAny;
        }

        WriteMeta();   // confirmed record
    }

    /// <summary>
    /// Tests only: called with the held path of each item <see cref="DisableEntry"/>'s rollback is about to
    /// move back, so a test can make one fail. Thread-static because the toggle runs synchronously on the
    /// calling thread, which keeps a test's hook out of every other test running in parallel.
    /// </summary>
    [ThreadStatic] internal static Action<string>? BeforeRollbackMoveForTests;

    /// <summary>
    /// Tests only: the enable side's twin of <see cref="BeforeRollbackMoveForTests"/>, called with the live
    /// path of each restored extra-tree entry <see cref="EnableMod"/>'s rollback is about to move back to
    /// holding. Thread-static for the same reason.
    /// </summary>
    [ThreadStatic] internal static Action<string>? BeforeEnableRollbackMoveForTests;

    /// <summary>
    /// Tests only: called with the mod's <c>disabled-trees</c> folder as <see cref="EnableMod"/> starts pruning
    /// it after the holding teardown, so a test can make that best-effort step fail. Thread-static for the
    /// same reason.
    /// </summary>
    [ThreadStatic] internal static Action<string>? BeforeEnablePruneForTests;

    /// <summary>
    /// The extra-tree entries that move with <paramref name="m"/> (B4 stage two): the row's own text rule,
    /// <see cref="ExtraTreeRows.MovesFor"/>, so a library, proxy-loader or loader-driven row moves nothing, as
    /// its row says; then <see cref="ModTrees.MovableFor"/>: one claimant, nothing protected inside, tree not
    /// owned by another tool. A game that declares no extra trees pays nothing, not even the mod-list read.
    /// </summary>
    private static IReadOnlyList<ModTreeEntry> ExtraTreeMovesFor(Mod m, GameContext c, BulkScope? scope)
    {
        if (c.ExtraModTrees is not { Count: > 0 }) return Array.Empty<ModTreeEntry>();
        // The toggle is already on the scanner's lane, so it never asks which lane this is. A bulk operation
        // hands over the selection it made once; a single toggle makes a fresh one.
        return (scope?.Rows ?? ExtraTreeRowsWithNames(c)).MovesFor(m).Movable;
    }

    /// <summary>
    /// What one bulk operation (enable-all, disable-all, a loadout mode, a profile load) reads once and every
    /// toggle in it reuses: the mod list, the lookup of a row by name, and the extra-tree selection with its
    /// claimant names and library inference. Without it each toggle re-read all three, so a bulk operation on
    /// a game with extra trees cost one full listing and one read of every tree per mod. Both are read on
    /// first use, so a game with no extra trees still never reads a tree, and a lane that is not the
    /// scanner's never lists anything through here.
    ///
    /// <para><b>Why one read serves the whole operation.</b> It is read before the operation's first write
    /// (ApplyMode reads it up front; elsewhere the first toggle reads it before it moves anything), and what
    /// it reads is not changed by the other toggles in the same operation, with the one deliberate exception
    /// in the second point:</para>
    /// <list type="bullet">
    /// <item>A movable extra-tree entry is unique to its mod: <see cref="ModTrees.MovableFor"/> moves an entry
    /// only when its key equals the mod's and no other row's name reduces to that key (the single-claimant
    /// rule). So no other mod's toggle can move, or restore, an entry this mod's selection names: turning
    /// another mod off takes only entries keyed to THAT mod, and turning one on restores only what its own
    /// turn-off held, keyed the same way. The entries the selection lists for this mod are still exactly
    /// where it read them when this mod's turn comes.</item>
    /// <item>The claimant names are the ones the rows showed when the operation began, and that is deliberate.
    /// Nearly always they could not change anyway: a turned-off row keeps its name (a mod lists from its
    /// holding folder under the same name, one turned on lists from its files under it again, a library turned
    /// off lists as a held mod of the same name). The one way a name can appear mid-operation is a turned-off
    /// mod whose row name differs from its files' stem leaving a stem-paired folder orphaned: under
    /// <c>strip_underscore_p_suffix</c>, <c>Bar_P.pak</c> lists as row <c>Bar</c> and pairs <c>Bar_P/</c>;
    /// once Bar is off, library inference emits <c>Bar_P</c>, whose key contests a mod <c>BarP</c>. A fresh
    /// read per mod held BarP's entries back only when Bar happened to go first, so the outcome depended on
    /// name order. The start-of-operation set is what the rows said before anything moved, gives the same
    /// answer in any order, and stays reversible: what moves is held under BarP and comes back with it.
    /// <c>BulkToggleTreeGameCostTests</c> pins this case.</item>
    /// <item>Ownership and the protected-folder rule are not snapshotted: <see cref="ExtraTreeRows.Select"/>
    /// still asks about ownership per call, and the protected rule is about paths, not contents.</item>
    /// <item>A row's own facts that the toggles read by name (read-only, loader, location, files) come from
    /// its location and its own files, which no other mod's toggle changes. Each mod is toggled once per
    /// operation. This is the same snapshot <c>SetAllMods</c> and <c>ApplyMode</c> already handed every
    /// turn-off as its row.</item>
    /// </list>
    /// <para>Single-row toggles never use a scope; they build fresh, as before.</para>
    /// </summary>
    internal sealed class BulkScope
    {
        private readonly GameContext _c;
        private IReadOnlyList<Mod>? _listing;
        private Dictionary<string, Mod>? _byName;
        private ExtraTreeRows? _rows;

        /// <param name="listing">The operation's own <c>BuildModList</c> result when it already has one, so it
        /// is not read twice. Must be an unmodified <c>BuildModList</c> result.</param>
        internal BulkScope(GameContext c, IReadOnlyList<Mod>? listing = null)
        {
            _c = c;
            _listing = listing;
        }

        private IReadOnlyList<Mod> Listing => _listing ??= BuildModList(_c);

        /// <summary>The row <c>BuildModList(c).FirstOrDefault(x =&gt; x.Name == name)</c> would find.</summary>
        internal Mod? Find(string name)
        {
            if (_byName is null)
            {
                _byName = new Dictionary<string, Mod>(StringComparer.Ordinal);
                foreach (var m in Listing) _byName.TryAdd(m.Name, m);
            }
            return _byName.TryGetValue(name, out var row) ? row : null;
        }

        /// <summary>The extra-tree selection, built once from the same listing.</summary>
        internal ExtraTreeRows Rows => _rows ??= ExtraTreeRowsWithNames(_c, Listing);
    }

    private static ExtraTreeRows ExtraTreeRowsWithNames(GameContext c) => ExtraTreeRowsWithNames(c, BuildModList(c));

    // Every row's name is a possible claimant, the rows the listing APPENDS (libraries, proxy loaders)
    // included: BuildModList has never heard of them, and without them a library and a mod whose names
    // reduce to one key would hand the library's entry to the mod.
    private static ExtraTreeRows ExtraTreeRowsWithNames(GameContext c, IReadOnlyList<Mod> listed)
    {
        var names = listed.Select(r => r.Name).Concat(ModListing.AppendedRowNames(c, listed))
            .Distinct(StringComparer.Ordinal).ToList();
        return new(c, ModTrees.Build(c.GameRoot, c.ExtraModTrees, c.Locations.Select(l => l.Abs)),
            names, laneMovesExtras: true);
    }

    /// <summary>
    /// The extra-tree picture for every row of a game (B4 stage two), built once: the declared trees read
    /// once, the mod list's names read once. The row text and the toggle ask the same object, so a row
    /// says exactly what turning it off would move. A game that declares no extra trees gets
    /// <see cref="ExtraTreeRows.None"/> and pays nothing, not even the mod-list read. A game whose lane is
    /// not the scanner's never moves extras, so it reads its trees for the row's line but skips the
    /// mod list.
    /// </summary>
    public static ExtraTreeRows ExtraTreeRowsFor(GameContext c)
    {
        if (c.ExtraModTrees is not { Count: > 0 }) return ExtraTreeRows.None;
        if (ModListing.MechanismFor(c.Game, c) != ListingMechanism.Scanner)
            return new ExtraTreeRows(c,
                ModTrees.Build(c.GameRoot, c.ExtraModTrees, c.Locations.Select(l => l.Abs)),
                Array.Empty<string>(), laneMovesExtras: false);
        return ExtraTreeRowsWithNames(c);
    }

    /// <summary>
    /// The folder still holding files for <paramref name="modName"/> in <c>disabled-trees</c>, or null
    /// when nothing is held. After a turn-on this is the leftover <see cref="EnableOutcome.Reason"/> warns
    /// about: files under a tree the game no longer declares, which no toggle will find. A folder that
    /// cannot be read is reported as <c>Readable == false</c>: 626 could not look, which is not the same as
    /// files being there.
    /// </summary>
    public static TreeLeftover? ExtraTreeLeftover(GameContext c, string modName)
    {
        if (string.IsNullOrEmpty(modName)) return null;
        // Named without reading the disk; CanHold lists disabled-trees for a risky name, so it sits inside the
        // try and a failed read reports the folder as unreadable rather than throwing out of the turn-on.
        var dir = TreeHolding.NominalDir(c, modName);
        try
        {
            if (!TreeHolding.CanHold(c, modName)) return null;
            dir = TreeHolding.ModDir(c, modName);
            return TreeHolding.HoldsFiles(c, modName) ? new TreeLeftover(dir, Readable: true) : null;
        }
        catch { return new TreeLeftover(dir, Readable: false); }
    }

    /// <summary>Result of an enable attempt — lets bulk / Safe-Clear callers see WHY a mod didn't
    /// re-enable instead of getting a silent no-op.
    /// <para><c>Enabled == true</c> with a non-null <c>Reason</c> is a WARNING, not a failure: the mod is on,
    /// and the reason says files remain held in <c>disabled-trees/&lt;Mod&gt;</c> under a tree the game no
    /// longer declares. A failure is <c>Enabled == false</c> (skipped) or a thrown exception.</para></summary>
    public sealed record EnableOutcome(string Name, bool Enabled, bool Skipped, string? Reason);

    private static EnableOutcome EnableMod(string name, GameContext c, BulkScope? scope = null)
    {
        // Loader-driven mods (e.g. UE4SS Conductor) are never moved to the disabled holding folder;
        // their enable state lives in the manifest. Key on m.Loader for symmetry with DisableEntry.
        // In a bulk operation the row comes from its one listing (BulkScope says why that is the same row).
        var live = scope is null ? BuildModList(c).FirstOrDefault(x => x.Name == name) : scope.Find(name);
        // Owned mods are content read-only; their manifest is flipped only via the explicit per-row
        // path (SetLoaderModEnabledAsync), never through a bulk/profile-reachable EnableMod call.
        // Mirrors DisableEntry, which guards ReadOnly first.
        if (live is { ReadOnly: true })
            return new EnableOutcome(name, false, true, CoreText.Get("Scanner_EnableManagedElsewhere"));
        if (live?.Loader == "ue4ss")
        {
            try { Ue4ssManifest.SetEnabled(LocByName(live.Location, c).Abs, name, enabled: true); }
            catch (Exception e) { throw new CoreInvalidOperationException("Scanner_EnableFailed", [name, CoreTextArg.MessageOf(e)], e); }
            return new EnableOutcome(name, true, false, null);
        }
        if (live?.Loader == "bepinex")
        {
            try { BepInExPlugins.SetEnabled(LocByName(live.Location, c).Abs, name, enable: true); }
            catch (Exception e) { throw new CoreInvalidOperationException("Scanner_EnableFailed", [name, CoreTextArg.MessageOf(e)], e); }
            return new EnableOutcome(name, true, false, null);
        }

        // A name with no holding folder (risky and too long to encode) can never have been turned off.
        // Where it is held: its HoldingName folder, or, when that has no record, an older build's hold under
        // the raw name (Windows 11 let a plain CreateDirectory make disabled/Aux). Read and torn down by its
        // exact real name. A name with no folder of either kind was never turned off.
        var srcFolder = HoldingName.Folder(name);
        // An ordinary name opens its folder the way Windows does, without case: a turn-off of MyMod into a
        // stale disabled/mymod lands there, and the turn-on must find it the same way. An ENCODED folder counts
        // only by its exact name, case included: Windows would open another mod's raw "~626~466F6F2E" for
        // Foo.'s "~626~466f6f2e". Same split as ModUninstall.HeldPresent.
        var src = srcFolder is null
                  || (srcFolder != name && !FolderNames.HasEntryNamedExactly(c.DisabledRoot, srcFolder)) ? null
            : Path.Combine(c.DisabledRoot, srcFolder);
        if ((src is null || !File.Exists(Path.Combine(src, "meta.json")))
            && HoldingName.LegacyPath(c.DisabledRoot, name) is { } legacySrc)
            src = legacySrc;
        if (src is null) return new EnableOutcome(name, false, true, CoreText.Get("Scanner_EnableNoMeta"));
        DisabledMeta? meta;
        try { meta = JsonSerializer.Deserialize<DisabledMeta>(File.ReadAllText(Path.Combine(src, "meta.json")), Json); }
        catch { return new EnableOutcome(name, false, true, CoreText.Get("Scanner_EnableNoMeta")); }
        if (meta is null) return new EnableOutcome(name, false, true, CoreText.Get("Scanner_EnableEmptyMeta"));
        var loc = LocByName(meta.Location, c);
        // If the target location is currently owned by another tool, leave it alone — the
        // meta.json records where this mod came from; restoring into an owned folder would
        // corrupt the external tool's deployment manifest.
        if (ToolOwnership.Resolve(Path.GetFullPath(loc.Abs), c.TakenOver).State == OwnershipState.Owned)
            return new EnableOutcome(name, false, true, CoreText.Get("Scanner_EnableTargetOwned"));

        var heldNames = Directory.GetFileSystemEntries(src).Select(Path.GetFileName).OfType<string>()
            .Where(n => n != "meta.json").ToList();
        var pluginSync = PluginsTxtSync.For(c) is { } ps && ps.Governs(loc) ? ps : null;
        IReadOnlyList<string> pluginFiles = pluginSync is null ? Array.Empty<string>() : PluginsTxtSync.PluginsOf(heldNames);
        if (pluginFiles.Count == 0) pluginSync = null;
        // A refusal (an unlistable name, no list yet, the game running) throws with its sentence, before anything moves.
        pluginSync?.GuardWritable(c.Game, pluginFiles);

        // B4 stage two: what turning off put in disabled-trees/<Mod> comes back in the same operation. Only
        // what is HELD is restored; an entry Task 3's rollback already put back is live and not listed here.
        // Every destination is checked before anything is written, so a collision changes nothing anywhere.
        // A mod turned off before stage two has no such folder, Held is empty, and this is the old path.
        var heldExtras = TreeHolding.Held(c, name, c.ExtraModTrees);
        string LiveFor(TreeHolding.HeldEntry x)
            => Path.Combine(c.GameRoot, Path.Combine(x.Tree.Split('/')), x.EntryName);
        // A tree another tool took over while the mod was off is skipped like the main lane's owned target,
        // and for the same reason: moving a held entry in would corrupt that tool's deployment. ReDeployed
        // counts as owned here exactly as it does when turning off. Checked before any write, so the whole
        // mod stays off and held rather than coming back with one tree missing.
        foreach (var tree in heldExtras.Select(x => x.Tree).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var treeDir = Path.GetFullPath(Path.Combine(c.GameRoot, Path.Combine(tree.Split('/'))));
            if (ToolOwnership.Resolve(treeDir, c.TakenOver).State is OwnershipState.Owned or OwnershipState.ReDeployed)
                return new EnableOutcome(name, false, true, CoreText.Get("Scanner_EnableTargetOwned"));
        }
        foreach (var x in heldExtras)
        {
            // A FILE where a tree folder belongs (a stray "r6/tweaks" file) would only fail once the restore
            // tried to recreate the folder, after the main copy was in. Refuse it here instead.
            var segments = x.Tree.Split('/');
            for (var i = 1; i <= segments.Length; i++)
            {
                var segPath = Path.Combine(c.GameRoot, Path.Combine(segments[..i]));
                if (File.Exists(segPath))
                    throw new CoreInvalidOperationException("Scanner_EnableTreeFileInTheWay",
                        [name, string.Join('/', segments[..i]), segPath]);
            }
            var dst = LiveFor(x);
            if (Directory.Exists(dst) || File.Exists(dst))
                throw new CoreInvalidOperationException("Scanner_EnableTreeEntryExists", [name, x.Tree, x.EntryName, dst]);
        }

        var hadOnServer = meta.HadOnServer ?? new Dictionary<string, bool>();
        Directory.CreateDirectory(loc.Abs);
        foreach (var mp in loc.Mirrors) Directory.CreateDirectory(mp);

        // Copy every entry to live + the right mirrors. Pre-check each destination and throw a conflict
        // BEFORE writing (a collision is a real conflict, and it means we must never delete that path on
        // rollback). Track each destination in `created` BEFORE the write so a mid-copy failure (disk full,
        // nested error) rolls back the partial copy too — the pre-check guarantees we only ever created it.
        var created = new List<string>();
        var restored = new List<(string Held, string Live, string Label)>();
        var madeTreeDirs = new List<string>();
        try
        {
            foreach (var listed in Directory.GetFileSystemEntries(src))
            {
                var entryName = Path.GetFileName(listed);
                if (entryName == "meta.json") continue;
                var entry = FolderNames.ExactPath(src, entryName);   // the real name, never its lookalike
                var isDir = Directory.Exists(entry);

                // Live destination always; mirrors per the original hadOnServer rule:
                //   directory entry -> mirror only if hadOnServer[entry] == true
                //   file entry      -> mirror UNLESS hadOnServer[entry] == false
                var dests = new List<string> { FolderNames.ExactPath(loc.Abs, entryName) };
                bool toMirrors = isDir
                    ? (hadOnServer.TryGetValue(entryName, out var vd) && vd)
                    : !(hadOnServer.TryGetValue(entryName, out var vf) && vf == false);
                if (toMirrors)
                    foreach (var mp in loc.Mirrors) dests.Add(FolderNames.ExactPath(mp, entryName));

                foreach (var dst in dests)
                {
                    if (Directory.Exists(dst) || File.Exists(dst))
                        throw new CoreIOException("Scanner_EnableEntryExists", [entryName, dst]);
                    created.Add(dst);                                 // track BEFORE the write
                    if (isDir) CopyDir(entry, dst); else File.Copy(entry, dst);
                }
            }

            // Main files are live; now each held extra moves back. A move, not a copy like the main lane:
            // these trees can be large, and the holding copy has no reason to outlive the restore. A tree
            // folder the user removed while the mod was off is recreated, and remembered so a failure can
            // take it away again.
            foreach (var x in heldExtras)
            {
                var dst = LiveFor(x);
                var parent = Path.GetDirectoryName(dst)!;
                var topMissing = TopMissingAncestor(parent);
                Directory.CreateDirectory(parent);
                if (topMissing is not null) madeTreeDirs.Add(topMissing);
                MoveAny(x.AbsPath, dst);
                restored.Add((x.AbsPath, dst, x.Tree + "/" + x.EntryName));
            }

            // Last step inside the try: a Plugins.txt failure rolls every copied file back like any other.
            pluginSync?.Activate(pluginFiles, meta.Anchors);
        }
        catch (Exception e)
        {
            // Extras go back to holding first, newest first, so the holding folder ends as it began. One that
            // cannot go back stays live and is named: the mod then lists as off with that entry in the game,
            // which is the partial state turning it on already handles (only what is held is restored).
            var stuck = new List<string>();
            for (var i = restored.Count - 1; i >= 0; i--)
            {
                try
                {
                    BeforeEnableRollbackMoveForTests?.Invoke(restored[i].Live);
                    Directory.CreateDirectory(Path.GetDirectoryName(restored[i].Held)!);
                    MoveAny(restored[i].Live, restored[i].Held);
                }
                catch { stuck.Insert(0, restored[i].Label); }
            }
            // Tree folders this run recreated go only once nothing is in them: never a recursive delete
            // over something that could be the user's.
            for (var i = madeTreeDirs.Count - 1; i >= 0; i--) HoldingFolder.RemoveIfNoFiles(madeTreeDirs[i]);

            // Roll back only paths we created this run; the holding folder is left untouched.
            foreach (var p in created)
            {
                try { if (Directory.Exists(p)) Directory.Delete(p, recursive: true); else if (File.Exists(p)) File.Delete(p); }
                catch { /* best effort */ }
            }
            var msg = CoreTextArg.MessageOf(e);
            throw stuck.Count == 0
                ? new CoreInvalidOperationException("Scanner_EnableFailed", [name, msg], e)
                : CoreInvalidOperationException.Plural("Scanner_EnableFailedStuck", stuck.Count,
                    [name, msg, CoreTextArg.ListOf(stuck.Select(s => $"\"{s}\""), ListKind.Plain)], e);
        }

        // All live/mirror copies succeeded — now tear down the holding folder.
        foreach (var listed in Directory.GetFileSystemEntries(src))
        {
            var entryName = Path.GetFileName(listed);
            if (entryName == "meta.json") continue;
            try { DeleteEntryExactly(src, entryName); } catch { /* best effort */ }
        }
        try { File.Delete(Path.Combine(src, "meta.json")); } catch { /* best effort */ }
        try { Directory.Delete(src); } catch { /* may be non-empty on partial */ }

        // Every held extra has moved out, so this removes the folders they left; a file never goes. The tree
        // folders are pruned one by one first, so a leftover elsewhere in the mod's folder (below) does not
        // keep the restored trees' empty shells around as well.
        //
        // Best effort, like the teardown above it, and for a sharper reason: by now the mod is live and its
        // meta.json is gone. An exception here would report a mod that is on as a failed turn-on, with no
        // record left to turn it on again from. An empty folder left behind is harmless.
        try
        {
            BeforeEnablePruneForTests?.Invoke(TreeHolding.ModDir(c, name));
            var treesRoot = Path.GetFullPath(TreeHolding.ModDir(c, name));
            foreach (var x in heldExtras)
                for (var d = Path.GetDirectoryName(Path.GetFullPath(x.AbsPath));
                     d is not null && d.Length > treesRoot.Length
                         && d.StartsWith(treesRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                     d = Path.GetDirectoryName(d))
                    HoldingFolder.RemoveIfNoFiles(d);
            TreeHolding.RemoveIfEmpty(c, name);
        }
        catch { /* best effort */ }

        // Files still under disabled-trees/<Mod> sit under a tree the manifest no longer declares, where Held
        // does not look. The mod is on, but saying nothing would leave them stranded where no toggle finds
        // them, and the next turn-off would refuse on them with no visible reason. A folder that cannot be
        // read is not known to be empty, so it warns too.
        bool leftover;
        try { leftover = TreeHolding.HoldsFiles(c, name); } catch { leftover = true; }
        if (leftover)
            return new EnableOutcome(name, true, false, CoreText.Format("Scanner_EnableFilesRemain", TreeHolding.ModDir(c, name)));
        return new EnableOutcome(name, true, false, null);
    }

    /// <summary>The highest folder on the way to <paramref name="dir"/> that does not exist yet, or null when
    /// <paramref name="dir"/> is already there. Creating <paramref name="dir"/> creates this one and below.</summary>
    private static string? TopMissingAncestor(string dir)
    {
        string? top = null;
        for (var d = dir; !string.IsNullOrEmpty(d) && !Directory.Exists(d); d = Path.GetDirectoryName(d)) top = d;
        return top;
    }

    private static void SetAllMods(bool enabled, GameContext c)
    {
        var listed = BuildModList(c);
        // One scope for the whole operation, seeded with the listing the loop walks: no second read.
        var scope = new BulkScope(c, listed);
        // Turn-off walks the listing forward and records each plugin's anchor against the file as it is at that
        // moment; turning back on in the SAME order would seat neighbours in each other's place (W, A, B comes
        // back as W, B, A). Last off, first on: the file is rebuilt in the order it was taken apart.
        foreach (var m in enabled ? listed.Reverse() : listed)
        {
            if (m.ReadOnly) continue; // never mutate a folder another tool owns
            if (m.Enabled == enabled) continue;
            if (!enabled && m.IsBase) continue; // the game's own files are never turned off
            if (enabled) EnableMod(m.Name, c, scope); else DisableEntry(m, c, scope);
        }
    }

    private static void ApplyMode(string mode, GameContext c)
    {
        // Not seeded with ListWithClass's rows: those carry Class and metadata, and the claimant names and
        // library inference have always been computed from a plain BuildModList. The scope reads its own.
        var scope = new BulkScope(c);
        // Read before anything moves: the loop can turn mods on and off in one pass, and the selection is the
        // picture from before the first of them. A game with no extra trees reads nothing here.
        if (c.ExtraModTrees is { Count: > 0 }) _ = scope.Rows;
        foreach (var m in ListWithClass(c))
        {
            if (m.ReadOnly) continue; // never mutate a folder another tool owns
            var want = Classification.ModeFilter(mode, m.Class ?? "both");
            if (m.Enabled && !want && m.IsBase) continue; // the game's own files are never turned off
            if (m.Enabled && !want) DisableEntry(m, c, scope);
            else if (!m.Enabled && want) EnableMod(m.Name, c, scope);
        }
    }

    // ---------- classification + metadata storage ----------

    // A damaged file is set aside and a locked one is held, never read as empty and saved over (#458).
    public static Dictionary<string, string> LoadClassification(GameContext c)
        => Persistence.DamagedFiles.Read(c.ClassificationPath,
            t => JsonSerializer.Deserialize<Dictionary<string, string>>(t, Json), () => new Dictionary<string, string>());

    public static void SaveClassification(GameContext c, IReadOnlyDictionary<string, string> map)
    {
        Persistence.DamagedFiles.EnsureWritable(c.ClassificationPath);
        Directory.CreateDirectory(c.DataDir);
        AtomicJson.WriteJsonAtomic(c.ClassificationPath, map);
    }

    public static Dictionary<string, ModMeta> LoadMetadata(GameContext c)
        => Persistence.DamagedFiles.Read(c.MetadataPath,
            t => JsonSerializer.Deserialize<Dictionary<string, ModMeta>>(t, Json), () => new Dictionary<string, ModMeta>());

    public static void SaveMetadata(GameContext c, IReadOnlyDictionary<string, ModMeta> meta)
    {
        Persistence.DamagedFiles.EnsureWritable(c.MetadataPath);
        Directory.CreateDirectory(c.DataDir);
        AtomicJson.WriteJsonAtomic(c.MetadataPath, meta);
    }

    public static Task<IReadOnlyList<Mod>> ListWithClassAsync(GameContext c) => Task.FromResult(ListWithClass(c));

    private static IReadOnlyList<Mod> ListWithClass(GameContext c)
    {
        var mods = BuildModList(c);
        var map = ClassifyInMemory(c, mods);
        try { SaveClassification(c, map); } catch { /* best effort */ }
        return Metadata.MergeMetadata(mods, LoadMetadata(c));
    }

    // Read-only: seed classification + set Class/Base/Variant in memory. No disk writes. Returns the seeded map.
    private static Dictionary<string, string> ClassifyInMemory(GameContext c, IReadOnlyList<Mod> mods)
    {
        var map = Classification.Seed(LoadClassification(c), mods.Select(m => (m.Name, m.OnServer)));
        foreach (var m in mods)
        {
            m.Class = map.TryGetValue(m.Name, out var cl) ? cl : "both";
            var v = Variant.ParseVariant(m.Name);
            m.Base = v.Base;
            m.Variant = v.Tag;
        }
        return map;
    }

    /// <summary>Read-only sibling of <see cref="ListWithClass"/>: scan + in-memory classify (Class/Base/Variant),
    /// no SaveClassification, no metadata merge. The shared mod-listing resolver uses this for the scanner world.</summary>
    public static IReadOnlyList<Mod> ListClassified(GameContext c)
    {
        var mods = BuildModList(c);
        ClassifyInMemory(c, mods);
        return mods;
    }

    /// <summary>Persist the auto-seeded classification exactly as <see cref="ListWithClass"/> does. Used by the
    /// App after the read-only resolver in scanner-world so per-reload persistence is byte-identical.</summary>
    public static void PersistClassification(GameContext c, IReadOnlyList<Mod> mods)
    {
        try { SaveClassification(c, Classification.Seed(LoadClassification(c), mods.Select(m => (m.Name, m.OnServer)))); }
        catch { /* best effort */ }
    }

    // ---------- load order ----------

    public static Task<IReadOnlyList<string>> GetLoadOrderAsync(GameContext c) => Task.FromResult(GetLoadOrder(c));
    /// <summary>Apply an order. Returns what <see cref="LoadOrderSupport.For"/> said: when that is
    /// <see cref="LoadOrderMechanism.NotSupported"/> nothing was renamed and nothing was saved, and its
    /// <see cref="LoadOrderSupport.Reason"/> is the sentence to show.</summary>
    public static Task<LoadOrderApplyResult> ApplyLoadOrderAsync(GameContext c, IReadOnlyList<string> orderedKeys) => Task.FromResult(ApplyLoadOrder(c, orderedKeys));

    /// <summary>Undo 626's load-order renames on this game. See <see cref="PlanUndoLoadOrder"/>.</summary>
    public static Task<LoadOrderUndoResult> ResetLoadOrderAsync(GameContext c) => Task.FromResult(ResetLoadOrder(c));

    private static IReadOnlyList<string> LoadSavedOrder(GameContext c)
    {
        try { return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(c.LoadOrderPath), Json) ?? new List<string>(); }
        catch { return new List<string>(); }
    }

    private static void SaveLoadOrder(GameContext c, IReadOnlyList<string> keys)
    {
        Directory.CreateDirectory(c.DataDir);
        AtomicJson.WriteJsonAtomic(c.LoadOrderPath, keys);
    }

    public sealed record PluginOrderRow(string Key, Plugins.PluginGroup Group, IReadOnlyList<Plugins.PluginFacts> Plugins);

    public static Task<IReadOnlyList<PluginOrderRow>> GetPluginLoadOrderAsync(GameContext c) => Task.FromResult(GetPluginLoadOrder(c));

    private static IReadOnlyList<PluginOrderRow> GetPluginLoadOrder(GameContext c)
    {
        var sync = Plugins.PluginsTxtSync.For(c) ?? throw new CoreInvalidOperationException("LoadOrder_BethesdaReason", []);
        var txt = Plugins.PluginsTxtFile.Read(sync.Path);
        var light = Plugins.BethesdaPluginsPath.LightFlag(sync.Game);
        var pos = txt.ActiveInOrder.Select((n, i) => (n, i))
            .GroupBy(x => x.n, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().i, StringComparer.OrdinalIgnoreCase);
        return PluginRows(c, sync)
            .Select(r =>
            {
                var facts = r.Files.Select(f => new Plugins.PluginFacts(f, Plugins.PluginHeader.Read(Path.Combine(sync.DataAbs, f), light))).ToList();
                var group = facts.Any(f => Plugins.PluginOrderRules.GroupOf(f.Name, f.Header) == Plugins.PluginGroup.Masters)
                    ? Plugins.PluginGroup.Masters : Plugins.PluginGroup.Plugins;
                var first = r.Files.Select(f => pos.TryGetValue(f, out var i) ? i : int.MaxValue).Min();
                return (Row: new PluginOrderRow(r.Name, group, facts), First: first);
            })
            .OrderBy(x => x.Row.Group).ThenBy(x => x.First).ThenBy(x => x.Row.Key, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Row).ToList();
    }

    /// <summary>The rows the load-order list is made of: enabled, not the game's own, not another tool's, in
    /// the folder Plugins.txt governs, with at least one top-level plugin file.</summary>
    private static IEnumerable<(string Name, IReadOnlyList<string> Files)> PluginRows(GameContext c, Plugins.PluginsTxtSync sync)
        => BuildModList(c)
            .Where(m => m.Enabled && !m.IsBase && !m.ReadOnly && sync.Governs(LocByName(m.Location, c)))
            .Select(m => (m.Name, Files: Plugins.PluginsTxtSync.PluginsOf(m.Files)))
            .Where(r => r.Files.Count > 0);

    /// <summary>Every plugin file of the rows <see cref="GetPluginLoadOrder"/> lists, in row order. A restore
    /// point uses it to activate what was turned on after the capture.</summary>
    internal static IReadOnlyList<string> EnabledPluginFiles(GameContext c, Plugins.PluginsTxtSync sync)
        => PluginRows(c, sync).SelectMany(r => r.Files).ToList();

    private static LoadOrderApplyResult ApplyPluginsTxtOrder(GameContext c, LoadOrderSupport support, IReadOnlyList<string> orderedKeys)
    {
        LoadOrderApplyResult Refused(string why) => new(support, 0, Array.Empty<(string, string)>(), Saved: false, Refusal: why);
        var sync = Plugins.PluginsTxtSync.For(c)!;
        Dictionary<string, PluginOrderRow> rows;
        try { rows = GetPluginLoadOrder(c).GroupBy(r => r.Key).ToDictionary(g => g.Key, g => g.First()); }
        catch (Plugins.PluginsTxtException e) { return Refused(e.Message); }
        var ordered = orderedKeys.Distinct().Where(rows.ContainsKey).Select(k => rows[k]).ToList();

        // Rows first: a regular-plugin row above a master row is the move the two groups refuse.
        var lastMaster = ordered.FindLastIndex(r => r.Group == Plugins.PluginGroup.Masters);
        var firstPlugin = ordered.FindIndex(r => r.Group == Plugins.PluginGroup.Plugins);
        if (firstPlugin >= 0 && firstPlugin < lastMaster)
            return Refused(Plugins.PluginOrderRules.GroupRefusal(ordered[firstPlugin].Key, ordered[lastMaster].Key));

        // Then files: a row holding a master and a plugin puts each in its own group, row order kept.
        var flat = ordered.SelectMany(r => r.Plugins).Where(f => Plugins.PluginOrderRules.GroupOf(f.Name, f.Header) == Plugins.PluginGroup.Masters)
            .Concat(ordered.SelectMany(r => r.Plugins).Where(f => Plugins.PluginOrderRules.GroupOf(f.Name, f.Header) == Plugins.PluginGroup.Plugins))
            .ToList();
        if (Plugins.PluginOrderRules.Validate(flat) is { } why) return Refused(why);

        try { sync.GuardWritable(c.Game, flat.Select(f => f.Name)); }
        catch (Plugins.PluginsTxtException e) { return Refused(e.Message); }
        Plugins.PluginsTxtFile.Edit(sync.Path, sync.SnapshotDir, t => t.Reorder(flat.Select(f => f.Name).ToList()));
        return new LoadOrderApplyResult(support, ordered.Count, Array.Empty<(string, string)>(), Saved: true);
    }

    /// <summary>The saved order reconciled with the currently-enabled mods (new append, missing drop).</summary>
    private static IReadOnlyList<string> GetLoadOrder(GameContext c)
    {
        if (LoadOrderSupport.For(c).Mechanism == LoadOrderMechanism.PluginsTxt)
            return GetPluginLoadOrder(c).Select(r => r.Key).ToList();
        // The game's own files have no place in it: ApplyLoadOrder never renames them, so offering them as
        // movable would be a promise it can't keep.
        var enabled = BuildModList(c).Where(m => m.Enabled && !m.IsBase).Select(m => m.Name);
        return LoadOrder.Reconcile(LoadSavedOrder(c), enabled);
    }

    /// <summary>
    /// Enforce load order for Unreal pak mods by prefixing each enabled mod's files with a
    /// zero-padded index. Purely additive (reversible via <see cref="ResetLoadOrder"/>); modKey
    /// ignores the prefix so identity/disable are unaffected. Persists the order.
    /// </summary>
    private static LoadOrderApplyResult ApplyLoadOrder(GameContext c, IReadOnlyList<string> orderedKeys)
    {
        // Defence in depth: the App asks the same rule before load-order mode opens. A Bethesda plugin
        // renamed is a plugin the game can no longer find, so refusal here renames nothing and saves nothing.
        var support = LoadOrderSupport.For(c);
        if (!support.Supported) return new LoadOrderApplyResult(support, 0, Array.Empty<(string, string)>(), Saved: false);
        if (support.Mechanism == LoadOrderMechanism.PluginsTxt) return ApplyPluginsTxtOrder(c, support, orderedKeys);
        var leftAlone = new List<(string Mod, string Why)>();
        var placed = 0;

        // The game's own files are never renamed: a prefixed Skyrim.esm is a missing Skyrim.esm to the game.
        var byKey = BuildModList(c).Where(m => m.Enabled && !m.ReadOnly && m.Loader is null && !m.IsBase).GroupBy(m => m.Name).ToDictionary(g => g.Key, g => g.First());
        var index = 0;
        foreach (var key in orderedKeys)
        {
            if (!byKey.TryGetValue(key, out var m)) continue;
            var loc = LocByName(m.Location, c);
            // A mirror another tool owns is never renamed in, and renaming the primary without it would
            // leave the two under different names (the Windrose desync). So a mod an owned mirror HOLDS
            // keeps its names; one the owned mirror has no copy of has nothing to desync. Same rule undo uses.
            if (OwnedMirrorHolding(loc, m.Files, c) is { } tool)
            {
                leftAlone.Add((key, LoadOrderUndoItem.MirrorManagedClause(tool)));
                index++;
                continue;
            }
            // Rename the primary and every server-build mirror identically, all or nothing, so SP and MP
            // keep the same filename even when one copy can't be renamed (a server holding it open).
            var dirs = new[] { loc.Abs }.Concat(loc.Mirrors).ToList();
            var moves = m.Files
                .Select(f => (From: f, To: LoadOrderApply.WithOrder(f, index)))
                .Where(x => x.To != x.From)
                .SelectMany(x => dirs.Where(d => File.Exists(Path.Combine(d, x.From))).Select(d => (Dir: d, x.From, x.To)))
                .ToList();
            if (MoveAllOrNone(moves) is { } why) leftAlone.Add((key, why));
            else placed++;
            index++;
        }
        // UE4SS folder locations don't use pak prefixes — persist their relative order into the
        // loader manifest instead (only the mods that live in that folder, in the requested order).
        // Skip owned folders (Vortex/MO2): reordering an owned manifest is the same hands-off class
        // as the bulk/profile disable guard (ReadOnly). Bulk load-order is not the sanctioned per-row
        // warned path, so owned folder manifests stay untouched.
        foreach (var loc in c.Locations.Where(l => l.Form == "folders" && Ue4ssManifest.IsUe4ssFolder(l.Abs)))
        {
            if (PostureOf(loc, loc.Abs, c).HandsOff) continue;
            var locNames = new HashSet<string>(ListSubfolders(loc.Abs), StringComparer.OrdinalIgnoreCase);
            var orderedForLoc = orderedKeys.Where(locNames.Contains).ToList();
            if (orderedForLoc.Count == 0) continue;
            Ue4ssManifest.SetOrder(loc.Abs, orderedForLoc);
            placed += orderedForLoc.Count;
        }

        // Nothing placed and something refused: no order exists on disk, so none is recorded, and the
        // status says why instead of "Load order applied".
        if (placed == 0 && leftAlone.Count > 0) return new LoadOrderApplyResult(support, 0, leftAlone, Saved: false);
        SaveLoadOrder(c, orderedKeys);
        return new LoadOrderApplyResult(support, placed, leftAlone, Saved: true);
    }

    /// <summary>The tool owning a mirror of <paramref name="loc"/> that holds any of <paramref name="files"/>,
    /// or null. The one rule apply and undo share for "this mod's copies can't move in step".</summary>
    private static string? OwnedMirrorHolding(ModLocationCtx loc, IEnumerable<string> files, GameContext c)
    {
        var names = files.ToList();
        foreach (var mp in loc.Mirrors)
        {
            if (!names.Any(f => File.Exists(Path.Combine(mp, f)))) continue;
            var folder = PostureOf(loc, mp, c);
            if (folder.HandsOff) return OwnerLabel(folder.Owner, loc.Managed);
        }
        return null;
    }

    /// <summary>The clause a failed rename returns: what failed, and, when the rollback could not move every earlier
    /// rename back, which files are left under their new names.</summary>
    internal static string RenameFailedClause(string from, Exception e, IReadOnlyList<string> stranded)
    {
        var msg = CoreTextArg.MessageOf(e, trimPeriod: true);
        return stranded.Count == 0
            ? CoreText.Format("LoadOrder_RenameFailed", from, msg)
            : CoreText.Format("LoadOrder_RenameFailedStranded", from, msg, CoreText.List(stranded, ListKind.Plain));
    }

    /// <summary>
    /// Rename every (dir, from, to) or none of them. Refuses up front when any destination exists (never
    /// clobbers). If a move fails partway — a server holding its copy open — the moves already made are
    /// moved back, so a mod's primary, mirrors and sidecars never end up under different names. Returns
    /// null on success, else why nothing changed.
    /// </summary>
    private static string? MoveAllOrNone(IReadOnlyList<(string Dir, string From, string To)> moves)
    {
        foreach (var m in moves)
            if (File.Exists(Path.Combine(m.Dir, m.To))) return CoreText.Format("LoadOrder_AlreadyExists", m.To);
        var done = new List<(string Dir, string From, string To)>();
        foreach (var m in moves)
        {
            try
            {
                File.Move(Path.Combine(m.Dir, m.From), Path.Combine(m.Dir, m.To), overwrite: false);
                done.Add(m);
            }
            catch (Exception e)
            {
                var stranded = new List<string>();
                for (var i = done.Count - 1; i >= 0; i--)
                {
                    var d = done[i];
                    try { File.Move(Path.Combine(d.Dir, d.To), Path.Combine(d.Dir, d.From), overwrite: false); }
                    catch { stranded.Add(Path.Combine(d.Dir, d.To)); }
                }
                return RenameFailedClause(m.From, e, stranded);
            }
        }
        return null;
    }

    /// <summary>
    /// What undoing 626's load order would do, before anything moves: every file in the game's locations
    /// (primary + mirrors) that carries a prefix <see cref="LoadOrderApply.Prefix"/> could have written,
    /// with the name it goes back to. Folders another tool owns are skipped — renaming inside them would
    /// corrupt that tool's own records. A name whose original already exists is a collision: both files
    /// are left exactly as they are, never overwritten.
    ///
    /// <para>Only 626's own pattern (<see cref="LoadOrderApply.HasOwnPrefix"/>), so an author's
    /// <c>10__thing.pak</c> is not touched. Sidecars ride with their file (<c>0010__Foo.archive.xl</c>),
    /// because apply renamed them with it.</para>
    /// </summary>
    public static LoadOrderUndoPlan PlanUndoLoadOrder(GameContext c)
    {
        var items = new List<LoadOrderUndoItem>();
        foreach (var loc in c.Locations)
        {
            // Never rename files inside a folder another tool owns — even if a prefix exists there (written
            // externally), renaming it would corrupt the tool's manifest. Same rule apply used (PostureOf),
            // so a declared-managed folder is skipped and a taken-over one is undone.
            if (PostureOf(loc, loc.Abs, c).HandsOff) continue;
            var dirs = new[] { loc.Abs }.Concat(loc.Mirrors).ToList();

            // Files by name -> the folders holding them, and by name -> the mod group they belong to. A group
            // is one mod: its files (ModKey, so Cool_P.pak/.ucas/.utoc together) plus their sidecars.
            var holdersOf = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var groupOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (var dir in dirs)
            {
                foreach (var (f, group) in PrefixedFilesIn(dir, c))
                {
                    if (!holdersOf.TryGetValue(f, out var holders))
                    {
                        holdersOf[f] = holders = new List<string>();
                        groupOf[f] = group;
                        order.Add(f);
                    }
                    holders.Add(dir);
                }
            }

            foreach (var group in order.GroupBy(f => groupOf[f], StringComparer.OrdinalIgnoreCase))
            {
                var files = group.ToList();
                // ANY taken original name blocks the whole group, in every copy: renaming a sidecar back while
                // its archive stays prefixed re-pairs it with whatever now holds the archive's name.
                var taken = files
                    .Select(f => LoadOrderApply.StripOwnPrefix(f))
                    .FirstOrDefault(to => files.Any(f => holdersOf[f].Any(d => File.Exists(Path.Combine(d, to)))));
                var heldBy = taken is null ? OwnedMirrorHolding(loc, files, c) : null;
                foreach (var f in files)
                    items.Add(new LoadOrderUndoItem(loc.Name, f, LoadOrderApply.StripOwnPrefix(f), holdersOf[f],
                        Collision: taken is not null, MirrorHeldBy: heldBy, Group: group.Key, Taken: taken));
            }
        }
        return new LoadOrderUndoPlan(items);
    }

    // Mod files carrying 626's prefix, each with its mod group, plus the sidecars of those files in their
    // file's group.
    private static IEnumerable<(string File, string Group)> PrefixedFilesIn(string dir, GameContext c)
    {
        var prefixed = SafeReadFiles(dir).Where(LoadOrderApply.HasOwnPrefix).ToList();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in prefixed.Where(n => c.FileRe.IsMatch(n)))
        {
            var group = ModKey(mod, c);
            if (seen.Add(mod)) yield return (mod, group);
            foreach (var side in SidecarsFor(mod, prefixed))
                if (seen.Add(side)) yield return (side, group);
        }
        // Standalone sidecar-type files (a plain .xl) ride the load order too, so undo has to find them.
        foreach (var alone in StandaloneSidecars.Find(prefixed, prefixed.Where(n => c.FileRe.IsMatch(n)).ToList(), c))
            if (seen.Add(alone)) yield return (alone, StandaloneSidecars.KeyFor(alone, c));
    }

    /// <summary>Undo 626's load-order renames (<see cref="PlanUndoLoadOrder"/>) one mod group at a time,
    /// all or nothing per group (<see cref="MoveAllOrNone"/>), then forget the saved order — but only when
    /// every planned rename happened. A group left alone or a failure leaves <c>loadorder.json</c> in place,
    /// because the order is not fully undone. Prefixes only: the UE4SS <c>mods.txt</c> order apply wrote
    /// stays as the user last chose it, which is valid and loads.</summary>
    private static LoadOrderUndoResult ResetLoadOrder(GameContext c)
    {
        var plan = PlanUndoLoadOrder(c);
        var renamed = 0;
        var leftAlone = new List<LoadOrderUndoItem>();
        var failures = new List<(string File, string Error)>();
        foreach (var group in plan.Items.GroupBy(i => (i.Location, i.Group)))
        {
            var items = group.ToList();
            if (items.Any(i => i.Blocked)) { leftAlone.AddRange(items); continue; }
            var moves = items.SelectMany(i => i.Dirs.Select(d => (Dir: d, i.From, i.To))).ToList();
            if (MoveAllOrNone(moves) is { } why) failures.AddRange(items.Select(i => (i.From, why)));
            else renamed += items.Count;
        }
        var cleared = false;
        if (leftAlone.Count == 0 && failures.Count == 0)
        {
            // 626's own record of the order, not a mod file: the order it describes no longer exists.
            try { if (File.Exists(c.LoadOrderPath)) File.Delete(c.LoadOrderPath); cleared = true; } catch { /* kept; harmless */ }
        }
        return new LoadOrderUndoResult(renamed, leftAlone, failures, cleared);
    }

    /// <summary>Rename <paramref name="from"/> to <paramref name="to"/> within <paramref name="dir"/>,
    /// only when the source exists and the destination is free — idempotent, never clobbers.</summary>
    private static bool MoveIfFree(string dir, string from, string to)
    {
        var src = Path.Combine(dir, from);
        var dst = Path.Combine(dir, to);
        if (!File.Exists(src) || File.Exists(dst)) return false;
        File.Move(src, dst, overwrite: false);
        return true;
    }

    // ---------- profiles ----------

    private sealed record ProfileMod(string Name, bool Enabled);
    private sealed class ProfileData
    {
        public string? SavedAt { get; set; }
        public string? Game { get; set; }
        public List<ProfileMod> Mods { get; set; } = new();
    }

    public static Task<IReadOnlyList<string>> ListProfilesAsync(GameContext c) => Task.FromResult(ListProfiles(c));
    public static Task SaveProfileAsync(string name, GameContext c) { SaveProfile(name, c); return Task.CompletedTask; }
    /// <summary>Apply a saved profile: every change <see cref="ProfilePlan"/> lists, through
    /// <see cref="ApplyProfilePlanAsync"/>. Throws, after trying every change, if any failed. Gates
    /// (ban risk) are the caller's — and a caller that gates should plan, gate, then apply THAT plan, so
    /// what was asked about is what runs.</summary>
    public static async Task LoadProfileAsync(string name, GameContext c)
    {
        var failed = await ApplyProfilePlanAsync(ProfilePlan(name, c), c);
        if (failed.Count > 0)
            throw CoreIOException.Plural("Scanner_ProfileApplyFailed", failed.Count,
                [CoreTextArg.ListOf(failed.Select(f => $"{f.Mod.Name}: {f.Error}"), ListKind.Clauses)]);
    }

    /// <summary>
    /// Apply a profile plan the caller already holds, each change through the ONE toggle router
    /// (<see cref="ModToggle"/>), in the plan's order. This used to move every mod through the folder
    /// lane, so on a direct-inject or Mod Engine 2 game a profile load changed nothing and said nothing
    /// — the failure #347 fixed for the agent's toggle. One change failing does not strand the rest:
    /// every change is tried, and the ones that threw come back so the caller can say which.
    /// </summary>
    public static async Task<IReadOnlyList<(Mod Mod, bool Enable, string Error)>> ApplyProfilePlanAsync(
        IReadOnlyList<(Mod Mod, bool Enable)> plan, GameContext c)
    {
        var failed = new List<(Mod, bool, string)>();
        // One scope for the whole plan, so the scanner's lane lists once rather than once or twice per change.
        // Read on first use: a plan on another lane never touches it. ModToggle still picks every lane.
        var scope = new BulkScope(c);
        foreach (var (mod, enable) in plan)
        {
            try { await ModToggle.SetEnabledAsync(c, mod, enable, scope); }
            catch (Exception e) { failed.Add((mod, enable, e.Message)); }
        }
        return failed;
    }
    public static Task DeleteProfileAsync(string name, GameContext c) { DeleteProfile(name, c); return Task.CompletedTask; }

    private static IReadOnlyList<string> ListProfiles(GameContext c)
        => SafeReadFiles(c.ProfilesDir).Where(n => n.EndsWith(".json", StringComparison.Ordinal)).Select(n => n[..^".json".Length]).ToList();

    private static void SaveProfile(string name, GameContext c)
    {
        var safe = Profile.SafeProfileName(name);
        Directory.CreateDirectory(c.ProfilesDir);
        // The same listing a load reads (every lane), so a profile records the rows the user sees.
        var snapshot = ModListing.Resolve(c.Game).Select(m => new ProfileMod(m.Name, m.Enabled)).ToList();
        AtomicJson.WriteJsonAtomic(Path.Combine(c.ProfilesDir, safe + ".json"),
            new ProfileData { SavedAt = DateTime.UtcNow.ToString("o"), Game = c.Game.GameName, Mods = snapshot });
    }

    /// <summary>
    /// What loading <paramref name="name"/> would change, without changing it: each mod whose state the
    /// profile names differently from now, disables first (turning something off can only make room).
    /// Read from <see cref="ModListing.Resolve"/>, the listing the app and the agent both show, so the
    /// plan covers every lane. A mod another tool manages is left alone, as it always was; a mod the
    /// profile does not mention is left as it is. A loader (a proxy DLL, a framework row) is never in
    /// the plan: a profile names mods, and turning the thing they ride on off is a choice the row toggle
    /// makes WITH its warning, not one a loadout makes silently. A caller that must gate enabling (the
    /// ban-risk ask) can see from the plan whether anything would turn ON before it asks.
    /// </summary>
    public static IReadOnlyList<(Mod Mod, bool Enable)> ProfilePlan(string name, GameContext c)
    {
        var safe = Profile.SafeProfileName(name);
        var data = JsonSerializer.Deserialize<ProfileData>(File.ReadAllText(Path.Combine(c.ProfilesDir, safe + ".json")), Json);
        // A hand-edited file can say "mods": null, or hold an entry with no name; neither may throw the
        // whole load away.
        if (data?.Mods is not { } mods) return Array.Empty<(Mod, bool)>();

        // First entry wins on a duplicated name (a hand edit) rather than throwing the whole load away.
        var desired = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var m in mods)
            if (m is not null && !string.IsNullOrEmpty(m.Name)) desired.TryAdd(m.Name, m.Enabled);

        var changes = new List<(Mod Mod, bool Enable)>();
        foreach (var m in ModListing.Resolve(c.Game))
        {
            if (m.ReadOnly) continue; // never mutate a folder another tool owns (matches SetAllMods/ApplyMode)
            if (m.IsLoader || m.Location == ProxyLoaderRows.LocationTag) continue; // loaders keep their warning
            if (!desired.TryGetValue(m.Name, out var want) || m.Enabled == want) continue;
            if (m.IsBase && !want) continue; // the game's own files are never turned off; turning one ON is fine
            changes.Add((m, want));
        }
        return changes.OrderBy(x => x.Enable).ToList();   // false (disable) sorts first
    }

    private static void DeleteProfile(string name, GameContext c)
    {
        var safe = Profile.SafeProfileName(name);
        try { File.Delete(Path.Combine(c.ProfilesDir, safe + ".json")); } catch { /* best effort */ }
    }

    // ---------- intake ----------

    public static Task<IntakeResult> AddModsAsync(IEnumerable<string> paths, GameContext c) => Task.FromResult(AddMods(paths, c));

    /// <summary>The captured readme for a mod (cached at intake), or null. A derived cache under
    /// <c>dataDir\readmes\&lt;modKey&gt;.(md|txt)</c> — md preferred over txt.</summary>
    public static string? ReadmePathFor(string modKey, GameContext c)
    {
        if (!IsSafeKey(modKey)) return null;
        var dir = Path.Combine(c.DataDir, "readmes");
        foreach (var ext in new[] { ".md", ".txt" })
        {
            var p = Path.Combine(dir, modKey + ext);
            if (File.Exists(p)) return p;
        }
        return null;
    }

    // A modKey is filename-derived, but guard against separators / illegal chars so a crafted name
    // can never write the cache outside the readmes folder.
    private static bool IsSafeKey(string? key)
        => !string.IsNullOrWhiteSpace(key) && key!.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    /// <summary>Best-effort: cache each given zip's best readme under every mod key that zip
    /// contributes, so the viewer can surface it. Derived cache (re-captured on re-intake) — it
    /// never throws into the intake flow; a readme is never worth failing an install over.</summary>
    private static void CaptureReadmes(IEnumerable<string> zipPaths, GameContext c)
    {
        foreach (var zipPath in zipPaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (!Intake.ArchiveExtensions.Any(a => zipPath.EndsWith(a, StringComparison.OrdinalIgnoreCase)) || !File.Exists(zipPath)) continue;
                using var zip = Archive.Open(zipPath);
                var names = zip.EntryNames;
                var pick = ReadmeCapture.PickReadme(names);
                if (pick is null) continue;
                var keys = names
                    .Where(n => Intake.ClassifyDrop(n, c.Exts) == "mod")
                    .Select(n => ModKey(Path.GetFileName(n), c))
                    .Where(IsSafeKey).Distinct().ToList();
                if (keys.Count == 0) continue;

                var ext = Path.GetExtension(pick).ToLowerInvariant();
                var dir = Path.Combine(c.DataDir, "readmes");
                Directory.CreateDirectory(dir);
                string? firstPath = null;
                foreach (var key in keys)
                {
                    var stem = Path.Combine(dir, key);
                    // A re-capture may switch ext (md<->txt); drop the stale sibling so resolution is unambiguous.
                    foreach (var other in new[] { ".md", ".txt" })
                        if (other != ext && File.Exists(stem + other)) { try { File.Delete(stem + other); } catch { /* best effort */ } }
                    var dest = stem + ext;
                    if (firstPath is null) { zip.Extract(pick, dest, overwrite: true); firstPath = dest; }
                    else File.Copy(firstPath, dest, overwrite: true);
                }
            }
            catch { /* derived cache — never break intake over a readme */ }
        }
    }

    private static bool PlaceFile(string srcAbs, string fileName, GameContext c)
    {
        var primary = c.Locations.FirstOrDefault() ?? throw new CoreInvalidOperationException("Scanner_NoModLocation", []);
        var dest = Path.Combine(primary.Abs, fileName);
        if (File.Exists(dest)) return false;
        Directory.CreateDirectory(primary.Abs);
        File.Copy(srcAbs, dest);
        foreach (var mp in primary.Mirrors)
        {
            Directory.CreateDirectory(mp);
            var mdest = Path.Combine(mp, fileName);
            if (!File.Exists(mdest)) File.Copy(srcAbs, mdest);
        }
        return true;
    }

    private static IEnumerable<string> WalkFiles(string dir)
    {
        foreach (var f in Directory.GetFiles(dir)) yield return f;
        foreach (var d in Directory.GetDirectories(dir))
            foreach (var f in WalkFiles(d)) yield return f;
    }

    private static IEnumerable<string> ExpandPaths(IEnumerable<string> paths, GameContext c)
    {
        var outList = new List<string>();
        foreach (var p in paths ?? Enumerable.Empty<string>())
        {
            if (Directory.Exists(p))
            {
                // Declared files and their companions (Intake.CarriedFiles), plus any archive inside, for the zip branch.
                var walked = WalkFiles(p).ToList();
                var carried = Intake.CarriedFiles(walked, c);
                foreach (var f in walked) if (carried.Contains(f) || Intake.ClassifyDrop(f, c.Exts) == "zip") outList.Add(f);
            }
            else outList.Add(p); // a file (or a missing path) passes through so its reason is reported
        }
        return outList;
    }

    private static IntakeResult AddMods(IEnumerable<string> paths, GameContext c)
    {
        var pathList = (paths ?? Enumerable.Empty<string>()).ToList();
        var result = new IntakeResult();

        // Guard: if the primary location is managed by another tool (Vortex/MO2), writing into
        // it would corrupt that tool's deployment manifest. Skip every dropped item with a clear
        // reason — do NOT write a single file into the owned folder.
        var primaryLoc = c.Locations.FirstOrDefault();
        if (primaryLoc is not null && ToolOwnership.Resolve(Path.GetFullPath(primaryLoc.Abs), c.TakenOver).State == OwnershipState.Owned)
        {
            foreach (var p in ExpandPaths(pathList, c))
                result.Skipped.Add(new SkippedItem(Path.GetFileName(p), SkipReasons.ManagedByAnotherTool));
            return result;
        }

        var expanded = ExpandPaths(pathList, c).ToList();
        var looseCarried = Intake.CarriedFiles(expanded, c);
        foreach (var p in expanded)
        {
            var kind = Intake.ClassifyDrop(p, c.Exts);
            if (kind == "skip" && looseCarried.Contains(p)) kind = "mod";
            try
            {
                if (kind == "mod")
                {
                    var name = Path.GetFileName(p);
                    if (PlaceFile(p, name, c)) result.Added.Add(name);
                    else result.Skipped.Add(new SkippedItem(name, SkipReasons.AlreadyInstalled));
                }
                else if (kind == "zip")
                {
                    using var zip = Archive.Open(p);
                    var carriedEntries = Intake.CarriedFiles(zip.EntryNames, c);
                    foreach (var entryName in zip.EntryNames) // file entries only (dirs excluded by the seam)
                    {
                        if (!carriedEntries.Contains(entryName)) continue;
                        var name = Path.GetFileName(entryName); // basename neutralizes zip-slip traversal
                        Directory.CreateDirectory(c.DataDir);
                        var tmp = Path.Combine(c.DataDir, "_tmp_" + name);
                        zip.Extract(entryName, tmp, overwrite: true);
                        try
                        {
                            if (PlaceFile(tmp, name, c)) result.Added.Add(name);
                            else result.Skipped.Add(new SkippedItem(name, SkipReasons.AlreadyInstalled));
                        }
                        finally { try { File.Delete(tmp); } catch { /* best effort */ } }
                    }
                }
                else result.Skipped.Add(new SkippedItem(Path.GetFileName(p), SkipReasons.NotAModFile));
            }
            catch (Exception e) { result.Skipped.Add(new SkippedItem(Path.GetFileName(p), e.Message)); }
        }
        CaptureReadmes(pathList, c);
        return result;
    }

    /// <summary>The absolute destination a placed file would take (primary mod location), and its rel key.</summary>
    private static (string Abs, string Rel) DestFor(string fileName, GameContext c)
        => (DestForRel(fileName, c), fileName);

    /// <summary>Absolute destination for a path already relative to the primary mod location. Separate
    /// from <see cref="DestFor"/> because that one's Rel is the filename by definition; this takes a
    /// relative path that may carry directories, which is what a preserved archive tree produces.</summary>
    private static string DestForRel(string relPath, GameContext c)
    {
        var primary = c.Locations.FirstOrDefault() ?? throw new CoreInvalidOperationException("Scanner_NoModLocation", []);
        var root = Path.GetFullPath(primary.Abs);
        var dest = Path.GetFullPath(Path.Combine(root, relPath));

        // Belt and braces on the zip-slip refusal in IntakeNesting: resolve the combined path and
        // require it to stay under the mod folder. IntakeNesting rejects traversal segments already,
        // but this is the LAST point before a destination becomes a real file, and it holds for any
        // future caller that hands us a relative path from somewhere else. A containment check at the
        // write boundary costs one GetFullPath and cannot be forgotten the way a caller-side rule can.
        var rootWithSep = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        if (!dest.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Refusing to place a file outside the mod folder: '{relPath}'."); // not-prose: belt-and-braces guard behind IntakeNesting's traversal check, never reached

        return dest;
    }

    /// <summary>Classify a drop into add / collision / unsafe without writing anything.</summary>
    public static IntakePlan PlanIntake(IEnumerable<string> paths, GameContext c)
    {
        var add = new List<IntakeItem>();
        var collisions = new List<IntakeCollision>();
        var unsafeItems = new List<SkippedItem>();

        // Guard: if the primary location is owned by another tool (Vortex/MO2), mark every
        // incoming item as unsafe so the plan carries nothing to copy and the UI shows skips.
        var primaryLoc = c.Locations.FirstOrDefault();
        if (primaryLoc is not null && ToolOwnership.Resolve(Path.GetFullPath(primaryLoc.Abs), c.TakenOver).State == OwnershipState.Owned)
        {
            foreach (var p in ExpandPaths(paths, c))
                unsafeItems.Add(new SkippedItem(Path.GetFileName(p), SkipReasons.ManagedByAnotherTool));
            return new IntakePlan(add, collisions, unsafeItems);
        }

        // Loose-root (decima) games: the primary location IS the game root, and recognition is by
        // mod nature (LooseModScan + the DirectInject catalog), not file extension. Route the drop
        // through the DirectInject root-placement machinery behind the recognition gate — an
        // unrecognized drop is refused for the root, never silently placed among game files.
        if (primaryLoc is not null && primaryLoc.Form == "loose-root")
            return LooseMods.LooseRootIntake.Plan(Path.GetFullPath(primaryLoc.Abs), paths);

        var expanded = ExpandPaths(paths, c).ToList();
        var looseCarried = Intake.CarriedFiles(expanded, c);
        foreach (var p in expanded)
        {
            var kind = Intake.ClassifyDrop(p, c.Exts);
            if (kind == "skip" && looseCarried.Contains(p)) kind = "mod";   // a companion the scanner lists (.ba2, .xl)
            if (kind == "skip") { unsafeItems.Add(new SkippedItem(Path.GetFileName(p), SkipReasons.NotAModFile)); continue; }
            if (kind == "mod")
            {
                var name = Path.GetFileName(p);
                var (abs, rel) = DestFor(name, c);
                if (File.Exists(abs)) collisions.Add(new IntakeCollision(name, rel, abs, p));
                else add.Add(new IntakeItem(name, rel, p));
            }
            else if (kind == "zip")
            {
                // Where the mod folder sits relative to the game root - the segment an archive states
                // internally. Derived rather than declared: the ctx carries the absolute location and
                // the game root, and their difference is the anchor. Null-safe: no primary location
                // means DestFor throws below anyway.
                var anchor = primaryLoc is null
                    ? null
                    : Path.GetRelativePath(Path.GetFullPath(c.GameRoot), Path.GetFullPath(primaryLoc.Abs));

                using var zip = Archive.Open(p);

                // SMAPI mods are FOLDERS holding a manifest.json, so the extension test cannot see them
                // and the empty->["pak"] substitution made a stray .pak inside the archive land flat in
                // Mods/ (A9). Recognise the shape and place the folder that holds the marker.
                //
                // Engine AND marker, never the marker alone: a pak mod that happens to ship a
                // manifest.json is not a SMAPI mod, and claiming it would be the same over-reach the
                // discovery sweep refuses when it declines to call a file a mod for sitting in a folder.
                if (c.Game.Engine == "smapi" && SmapiIntake.LooksLikeSmapi(zip.EntryNames))
                {
                    var placed = SmapiIntake.Plan(zip.EntryNames, Path.GetFileNameWithoutExtension(p));
                    foreach (var (entryName, rel) in placed)
                    {
                        var abs = DestForRel(rel, c);
                        var incoming = $"{p}!{entryName}";
                        var name = Path.GetFileName(rel);
                        if (File.Exists(abs)) collisions.Add(new IntakeCollision(name, rel, abs, incoming));
                        else if (!add.Any(a => a.RelPath == rel)) add.Add(new IntakeItem(name, rel, incoming));
                    }
                    continue;
                }

                // Declared entries and their companions, by the scanner's rules: a Fallout 4 plugin's .ba2 archives, a
                // Cyberpunk .xl (Intake.CarriedFiles). Placement below is unchanged, so each lands where its mod does.
                var carriedEntries = Intake.CarriedFiles(zip.EntryNames, c);
                foreach (var entryName in zip.EntryNames) // file entries only (dirs excluded by the seam)
                {
                    if (!carriedEntries.Contains(entryName)) continue;
                    // Keep the tree the archive declares. A script mod ships its full path inside
                    // (reframework/autorun/...); placing by filename alone dropped 33 CatLib files loose
                    // into the mod folder where none of them resolve, and made two mods' utility/Statics.lua
                    // collide on one name. An archive that states nothing falls back to the filename, which
                    // is what every pak game does and must keep doing.
                    var rel = IntakeNesting.RelativeUnderAnchor(entryName, anchor) ?? Path.GetFileName(entryName);
                    var name = Path.GetFileName(entryName);
                    var abs = DestForRel(rel, c);
                    var incoming = $"{p}!{entryName}";
                    if (File.Exists(abs)) collisions.Add(new IntakeCollision(name, rel, abs, incoming));
                    else if (!add.Any(a => a.RelPath == rel)) add.Add(new IntakeItem(name, rel, incoming));
                }
            }
        }
        return new IntakePlan(add, collisions, unsafeItems);
    }

    /// <summary>Copy a planned source — a loose file path, or "zipPath!entryName" — to dest (overwrite allowed).</summary>
    private static void CopyPlanned(string incoming, string destAbs)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destAbs)!);
        var bang = incoming.IndexOf('!');
        if (bang < 0) { File.Copy(incoming, destAbs, overwrite: true); return; }
        using var zip = Archive.Open(incoming[..bang]);
        zip.Extract(incoming[(bang + 1)..], destAbs, overwrite: true);
    }

    /// <summary>Execute a plan: install new files, back-up-then-replace chosen collisions, skip the rest.</summary>
    public static IntakeResult ExecuteIntake(IntakePlan plan, ISet<string> replaceRelPaths, GameContext c)
    {
        var result = new IntakeResult();
        foreach (var u in plan.Unsafe) result.Skipped.Add(u);

        var primary = c.Locations.FirstOrDefault() ?? throw new CoreInvalidOperationException("Scanner_NoModLocation", []);

        // Defensive guard: if the primary is owned, write nothing. PlanIntake already routes all
        // items into plan.Unsafe, so this only fires when ExecuteIntake is called directly with a
        // hand-constructed plan that bypasses PlanIntake.
        if (ToolOwnership.Resolve(Path.GetFullPath(primary.Abs), c.TakenOver).State == OwnershipState.Owned)
        {
            foreach (var item in plan.ToAdd)
                result.Skipped.Add(new SkippedItem(item.Name, SkipReasons.ManagedByAnotherTool));
            foreach (var col in plan.Collisions)
                result.Skipped.Add(new SkippedItem(col.Name, SkipReasons.ManagedByAnotherTool));
            return result;
        }

        // Loose-root (decima) games execute through the DirectInject machinery the plan came from —
        // same no-clobber + back-up-then-replace contract; replaced originals land under the game's
        // data dir like every other intake backup. (It re-adds plan.Unsafe to its own result.)
        if (primary.Form == "loose-root")
        {
            var looseResult = DirectInject.Execute(Path.GetFullPath(primary.Abs), Path.Combine(c.DataDir, "replaced"), plan, replaceRelPaths);
            // Record what this placed, exactly as the folder path below does. This branch used to
            // return straight past the manifest write at the end of the method, so every loose-root
            // and direct-inject install went unrecorded — and a mod 626 had placed itself thirty
            // seconds earlier read as "Detected:", the inference, because nothing had claimed it
            // (A25). The claim is built from the RESULT, not the plan, so a file that was skipped is
            // never claimed: a manifest that names a file which is not on disk is what an uninstall
            // would act on.
            RecordInstalls(c, plan, looseResult, primary.Name);
            return looseResult;
        }

        // Plugins.txt (Skyrim SE / Fallout 4 / Starfield): a plugin with no line never loads, so an install that
        // places one has to write its line, and it takes turn-on's guards BEFORE any file lands. A refusal skips
        // the whole install: half a mod (its archives without its plugin) is worse than none.
        var pluginSync = PluginsTxtSync.For(c) is { } ps && ps.Governs(primary) ? ps : null;
        var incomingPlugins = pluginSync is null ? (IReadOnlyList<string>)Array.Empty<string>()
            : PluginsTxtSync.PluginsOf(plan.ToAdd.Select(i => i.RelPath)
                .Concat(plan.Collisions.Where(x => replaceRelPaths.Contains(x.RelPath)).Select(x => x.RelPath)));
        if (pluginSync is not null && incomingPlugins.Count > 0)
        {
            try { pluginSync.GuardWritable(c.Game, incomingPlugins); }
            catch (PluginsTxtException e)
            {
                foreach (var item in plan.ToAdd) result.Skipped.Add(new SkippedItem(item.Name, e.Message));
                foreach (var col in plan.Collisions) result.Skipped.Add(new SkippedItem(col.Name, e.Message));
                return result;
            }
        }

        Directory.CreateDirectory(primary.Abs);
        string? batch = null;
        string Batch() => batch ??= ReplacedStore.NewBatch(Path.Combine(c.DataDir, "replaced"));

        // Which archive placed which file. Recorded as we copy so the manifest describes what actually
        // landed rather than what was planned - a file that failed to copy must not be claimed.
        var placed = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in plan.ToAdd)
        {
            try
            {
                CopyPlanned(item.IncomingSource, Path.Combine(primary.Abs, item.RelPath));
                result.Added.Add(item.RelPath);
                Claim(placed, item.IncomingSource, item.RelPath);
            }
            catch (Exception e) { result.Skipped.Add(new SkippedItem(item.Name, e.Message)); }
        }
        var manifest = new List<ReplacedStore.ReplacedEntry>();
        foreach (var col in plan.Collisions)
        {
            if (!replaceRelPaths.Contains(col.RelPath)) { result.Skipped.Add(new SkippedItem(col.Name, SkipReasons.KeptExisting)); continue; }
            string? backupPath = null;
            try
            {
                backupPath = ReplacedStore.Backup(col.ExistingPath, col.RelPath, Batch());
                CopyPlanned(col.IncomingSource, col.ExistingPath);
                // Only where provenance reads it (a file the game also ships, regulation.bin): a pak can be gigabytes.
                string? placedSha = null;
                if (BaseGameFiles.IsDirectInjectGameFileName(col.RelPath))
                    try { placedSha = RestorePoints.FileTally.Sha256(col.ExistingPath); } catch { /* no hash: path-only provenance, as before */ }
                manifest.Add(new ReplacedStore.ReplacedEntry(col.ExistingPath, col.RelPath, DateTime.UtcNow) { PlacedSha256 = placedSha });
                result.Updated.Add(col.RelPath);
                // A replaced file is one we wrote, so the install claims it - and the original is in
                // the ReplacedStore backup, so the claim stays reversible.
                Claim(placed, col.IncomingSource, col.RelPath);
            }
            catch (Exception e)
            {
                // roll back the partial move so the original is never left missing
                try { if (backupPath != null && File.Exists(backupPath) && !File.Exists(col.ExistingPath)) File.Move(backupPath, col.ExistingPath); }
                catch { /* best effort */ }
                result.Skipped.Add(new SkippedItem(col.Name, e.Message));
            }
        }
        if (batch != null && manifest.Count > 0) ReplacedStore.WriteManifest(batch, manifest);

        // Only plugins that actually landed get a line: a line for a file that isn't there is a missing master
        // waiting to happen.
        if (pluginSync is not null && incomingPlugins.Count > 0)
        {
            var landed = result.Added.Concat(result.Updated).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var toList = incomingPlugins.Where(landed.Contains).ToList();
            if (toList.Count > 0)
                try { pluginSync.ActivateUnlisted(toList); }
                catch (Exception e)
                {
                    foreach (var p in toList)
                        result.Skipped.Add(new SkippedItem(p, $"Installed, but 626 couldn't turn it on in Plugins.txt: {ModManager.Core.Text.CoreTextLog.English(e)}")); // not-prose: agent-facing skip reason
                }
        }

        // Capture readmes from every source zip the plan touched (added or collided) — keyed by the
        // mod keys those zips contribute, independent of which files were actually replaced.
        var zipSources = plan.ToAdd.Select(a => a.IncomingSource)
            .Concat(plan.Collisions.Select(col => col.IncomingSource))
            .Select(s => { var b = s.IndexOf('!'); return b < 0 ? null : s[..b]; })
            .Where(z => z is not null).Select(z => z!);
        CaptureReadmes(zipSources, c);

        // Record what each archive actually placed. Written LAST, after every copy has either
        // succeeded or been skipped, so a manifest never claims a file that is not on disk - the
        // claim is what an uninstall would act on, and a claim on a missing file is how a cleanup
        // deletes the wrong thing later.
        foreach (var (archive, files) in placed)
        {
            if (files.Count == 0) continue;
            ModInstallRegistry.Save(c.DataDir, new ModInstallManifest(
                InstallId: ModInstallRegistry.IdFor(archive),
                SourceArchive: Path.GetFileName(archive),
                Location: primary.Name,
                Files: files,
                InstalledUtc: DateTime.UtcNow,
                LocationPath: ModInstallRegistry.LocationPathFor(c.GameRoot, primary.Abs)));
        }
        return result;
    }

    /// <summary>Attribute one placed file to the archive it came from. An incoming source is either
    /// "zipPath!entry" or a loose file path; both reduce to the thing the user dropped.</summary>
    /// <summary>Write one install manifest per source archive, naming only files the result says
    /// actually landed. Shared by the branches that place files through <see cref="DirectInject"/> —
    /// the folder path builds its claim map as it copies, which it can because it does the copying.</summary>
    private static void RecordInstalls(GameContext c, IntakePlan plan, IntakeResult result, string locationName)
    {
        var landed = result.Added.Concat(result.Updated).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (landed.Count == 0) return;

        var placed = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in plan.ToAdd)
            if (landed.Contains(item.RelPath)) Claim(placed, item.IncomingSource, item.RelPath);
        // A replaced file is one we wrote, so the install claims it — the original is recoverable
        // through the replaced-store batch, which is a separate record with a separate job.
        foreach (var col in plan.Collisions)
            if (landed.Contains(col.RelPath)) Claim(placed, col.IncomingSource, col.RelPath);

        foreach (var (archive, files) in placed)
        {
            if (files.Count == 0) continue;
            ModInstallRegistry.Save(c.DataDir, new ModInstallManifest(
                InstallId: ModInstallRegistry.IdFor(archive),
                SourceArchive: Path.GetFileName(archive),
                Location: locationName,
                Files: files,
                InstalledUtc: DateTime.UtcNow,
                LocationPath: c.Locations.FirstOrDefault(l => l.Name == locationName) is { } recLoc
                    ? ModInstallRegistry.LocationPathFor(c.GameRoot, recLoc.Abs) : null));
        }
    }

    private static void Claim(Dictionary<string, List<string>> placed, string incomingSource, string relPath)
    {
        var bang = incomingSource.IndexOf('!');
        var archive = bang < 0 ? incomingSource : incomingSource[..bang];
        if (!placed.TryGetValue(archive, out var files)) placed[archive] = files = new List<string>();
        if (!files.Contains(relPath, StringComparer.OrdinalIgnoreCase)) files.Add(relPath);
    }

    // ---------- metadata refresh (network client injected) ----------

    /// <summary>Field-level metadata merge: <paramref name="curated"/> wins per field,
    /// <paramref name="cf"/> fills the gaps. Public so App-side identify paths (loose-root
    /// name-search apply) can merge an approved hit over the row's existing entry the same way the
    /// md5/CF identify paths do — <c>MergeMeta(existing, hit)</c>, hit wins, existing enrichment
    /// (InstalledUtc, description, image, downloads…) survives — instead of replacing the entry.</summary>
    public static ModMeta MergeMeta(ModMeta cf, ModMeta? curated)
    {
        // Manual entries lock the row. Auto-identify (Nexus md5 / CF fingerprint / name search) never
        // overrides what the user pasted via "Match to a mod…". Covers both parameter directions —
        // Scanner.cs has call sites with existing on either side.
        if (curated?.IsManual == true) return curated;
        if (cf.IsManual) return cf;

        if (curated is null) return cf;
        return new ModMeta
        {
            Title = curated.Title ?? cf.Title,
            Description = curated.Description ?? cf.Description,
            Author = curated.Author ?? cf.Author,
            AuthorUrl = curated.AuthorUrl ?? cf.AuthorUrl,
            Url = curated.Url ?? cf.Url,
            Source = curated.Source ?? cf.Source,
            Donate = curated.Donate ?? cf.Donate,
            Image = curated.Image ?? cf.Image,
            Downloads = curated.Downloads ?? cf.Downloads,
            CurseforgeId = curated.CurseforgeId ?? cf.CurseforgeId,
            Category = curated.Category ?? cf.Category,
            InstalledUtc = curated.InstalledUtc ?? cf.InstalledUtc,
            SourceConfidence = curated.SourceConfidence ?? cf.SourceConfidence,
            EndorsementCount = curated.EndorsementCount ?? cf.EndorsementCount,
            Version = curated.Version ?? cf.Version,
            Available = curated.Available ?? cf.Available,
            ContainsAdultContent = curated.ContainsAdultContent ?? cf.ContainsAdultContent,
            NexusModId = curated.NexusModId ?? cf.NexusModId,
            NexusFileId = curated.NexusFileId ?? cf.NexusFileId,
            NexusLatestVersion = curated.NexusLatestVersion ?? cf.NexusLatestVersion,
            Endorsed = curated.Endorsed ?? cf.Endorsed,
            NexusUpdateAvailable = curated.NexusUpdateAvailable ?? cf.NexusUpdateAvailable,
        };
    }

    /// <summary>
    /// Search-by-name metadata refresh: clean each mod name into a query, search the game's
    /// CurseForge catalog, take a confident name match, merge into metadata.json (curated
    /// wins, CurseForge fills the gaps). The client is injected so this stays headless.
    /// </summary>
    public static async Task<RefreshResult> RefreshMetadataByNameAsync(GameContext c, ICurseForgeClient client, RefreshOptions? opts = null)
    {
        int? gameId = opts?.GameId ?? c.Game.CurseforgeGameId
            ?? (!string.IsNullOrEmpty(c.Game.GameName) ? await client.ResolveGameIdAsync(c.Game.GameName) : null);
        if (gameId is null) return new RefreshResult(0, 0, null);

        var mods = ListWithClass(c);
        var meta = LoadMetadata(c);
        var seen = new HashSet<string>();
        int matched = 0, total = 0;
        foreach (var m in mods)
        {
            var key = string.IsNullOrEmpty(m.Base) ? m.Name : m.Base;
            if (!seen.Add(key)) continue;
            total++;
            var query = NameMatch.CleanModName(key);
            IReadOnlyList<CfMod> hits;
            try { hits = await client.SearchAsync(gameId.Value, query); } catch { continue; }
            var best = NameMatch.PickBestMatch(query, hits, h => h.Name);
            if (best is null) continue;
            matched++;
            meta[key] = MergeMeta(CurseForgeRequests.MapMod(best), meta.GetValueOrDefault(key));
        }
        SaveMetadata(c, meta);
        return new RefreshResult(matched, total, gameId);
    }

    /// <summary>
    /// Exact identification of just-dropped files by CurseForge fingerprint: hash each file,
    /// ask CurseForge which mod it is, merge that metadata (curated wins). No fuzzy matching.
    /// </summary>
    public static async Task<IdentifyResult> FingerprintIdentifyAsync(GameContext c, ICurseForgeClient client, IEnumerable<string> fileNames)
    {
        var primary = c.Locations.FirstOrDefault();
        var names = fileNames?.ToList();
        if (primary is null || names is null || names.Count == 0) return new IdentifyResult(0);

        var fpToKey = new Dictionary<long, string>();
        var fps = new List<long>();
        foreach (var name in names)
        {
            byte[] buf;
            try { buf = File.ReadAllBytes(Path.Combine(primary.Abs, name)); } catch { continue; }
            long fp = Fingerprint.CurseForgeFingerprint(buf);
            fpToKey[fp] = Variant.ParseVariant(ModKey(name, c)).Base;
            fps.Add(fp);
        }
        if (fps.Count == 0) return new IdentifyResult(0);

        var matches = await client.GetFingerprintMatchesAsync(fps);
        var modIds = matches.Where(m => m.ModId is not null).Select(m => m.ModId!.Value).Distinct().ToList();
        if (modIds.Count == 0) return new IdentifyResult(0);

        var byId = new Dictionary<int, ModMeta>();
        foreach (var e in await client.GetModsAsync(modIds)) if (e.CurseforgeId is not null) byId[e.CurseforgeId.Value] = e;

        var meta = LoadMetadata(c);
        var matchedKeys = new HashSet<string>();
        foreach (var m in matches)
        {
            if (m.Fingerprint is null || !fpToKey.TryGetValue(m.Fingerprint.Value, out var key)) continue;
            if (m.ModId is null || !byId.TryGetValue(m.ModId.Value, out var e)) continue;
            meta[key] = MergeMeta(e, meta.GetValueOrDefault(key));
            matchedKeys.Add(key);
        }
        SaveMetadata(c, meta);
        return new IdentifyResult(matchedKeys.Count);
    }

    /// <summary>
    /// Exact identification of just-dropped files by Nexus md5: hash each file, ask Nexus which
    /// mod it is by md5_search, merge that metadata (curated/CF wins, Nexus fills the gaps). The
    /// md5 twin of <see cref="FingerprintIdentifyAsync"/>. No fuzzy matching. Best-effort per file.
    /// </summary>
    public static async Task<IdentifyResult> Md5IdentifyAsync(GameContext c, IModSource? source, IEnumerable<string> fileNames)
    {
        if (source is null) return new IdentifyResult(0); // no mod-source plugin loaded (STORE / zero-plugins)
        var domain = NexusDomains.Effective(c.Game);
        if (string.IsNullOrWhiteSpace(domain)) return new IdentifyResult(0); // no Nexus key for this game

        var primary = c.Locations.FirstOrDefault();
        var names = fileNames?.ToList();
        if (primary is null || names is null || names.Count == 0) return new IdentifyResult(0);

        var meta = LoadMetadata(c);
        var matchedKeys = new HashSet<string>();
        foreach (var name in names)
        {
            try
            {
                var md5 = Md5Hash.OfFile(Path.Combine(primary.Abs, name));
                var key = Variant.ParseVariant(ModKey(name, c)).Base;
                var hit = await source.IdentifyByHashAsync(domain, md5);
                if (hit is not null)
                {
                    meta[key] = MergeMeta(SourceMetadataMapper.FromIdentify(hit), meta.GetValueOrDefault(key));
                    matchedKeys.Add(key);
                }
            }
            catch { /* one bad file doesn't abort the batch */ }
        }
        SaveMetadata(c, meta);
        return new IdentifyResult(matchedKeys.Count);
    }

    /// <summary>
    /// Identify just-dropped Nexus mods by the md5 of the **dropped archive** — Nexus indexes the
    /// published archive's hash, NOT the extracted file, so this is the correct intake path (an
    /// extracted .pak's md5 never matches). For each dropped .zip: hash it, ask Nexus, and apply the
    /// match to every mod key the zip contributes. Best-effort; needs a Nexus domain on the game.
    /// </summary>
    public static async Task<IdentifyResult> Md5IdentifyArchivesAsync(GameContext c, IModSource? source, IEnumerable<string> droppedPaths)
    {
        if (source is null) return new IdentifyResult(0); // no mod-source plugin loaded (STORE / zero-plugins)
        var domain = NexusDomains.Effective(c.Game);
        if (string.IsNullOrWhiteSpace(domain)) return new IdentifyResult(0);

        var meta = LoadMetadata(c);
        var matchedKeys = new HashSet<string>();
        foreach (var path in (droppedPaths ?? Enumerable.Empty<string>())
                     .Where(p => Intake.ArchiveExtensions.Any(a => p.EndsWith(a, StringComparison.OrdinalIgnoreCase))))
        {
            try
            {
                if (!File.Exists(path)) continue;
                var hit = await source.IdentifyByHashAsync(domain, Md5Hash.OfFile(path)); // hash the ARCHIVE
                if (hit is null) continue;
                var nexusMeta = SourceMetadataMapper.FromIdentify(hit);

                // Get the mod keys this archive INSTALLS. Extension-based engines (pak/dll/jar) name mods
                // after their files, so ZipModKeys (filter by c.Exts + strip variants) is right. Catalog-based
                // engines (fromsoft direct-inject — no extensions declared at all) name mods from
                // DirectInject.Catalog, so fall back to the signature matcher against the archive's entries.
                // Branch on c.DeclaredExts: c.Exts is always non-empty (GameContext normalizes empty→["pak"])
                // so it can never answer this, and c.Game.FileExtensions is the RAW stored value — a manifest
                // correction that gave this game extensions would reach c.FileRe but not this branch.
                IReadOnlyList<string> keys;
                if (c.DeclaredExts.Count > 0)
                {
                    keys = ZipModKeys(path, c);
                }
                else
                {
                    using var zipForKeys = Archive.Open(path);
                    keys = DirectInject.MatchSignaturesInZip(zipForKeys.EntryNames);
                }

                foreach (var key in keys)
                {
                    // A Nexus archive-md5 match is exact provenance (this file IS the Nexus upload),
                    // so it is AUTHORITATIVE: Nexus identity (title/author/url/image) wins over any
                    // existing CurseForge match; CF only fills the fields Nexus lacks (downloads,
                    // source-code link). This is what makes backfill override a CF-won collision.
                    // Manual matches (ModMeta.IsManual) still lock the row — MergeMeta short-circuits.
                    meta[key] = MergeMeta(meta.GetValueOrDefault(key) ?? new ModMeta(), nexusMeta);
                    matchedKeys.Add(key);
                }
            }
            catch { /* a miss / outage / unreadable zip never breaks intake */ }
        }
        if (matchedKeys.Count > 0) SaveMetadata(c, meta);
        return new IdentifyResult(matchedKeys.Count);
    }

    /// <summary>
    /// Identify already-installed Vortex-deployed mods by the Nexus modId recorded in Vortex's
    /// deployment manifest, fetching metadata from Nexus by id (no archive needed). Merges Nexus as
    /// authoritative provenance (same as the archive-md5 path); curated/CF fills what Nexus lacks.
    /// </summary>
    public static async Task<IdentifyResult> IdentifyVortexNexusAsync(GameContext c, IModSource? source)
    {
        if (source is null) return new IdentifyResult(0); // no mod-source plugin loaded (STORE / zero-plugins)
        var domain = NexusDomains.Effective(c.Game);
        if (string.IsNullOrEmpty(domain)) return new IdentifyResult(0);

        var meta = LoadMetadata(c);
        var matched = 0;
        foreach (var loc in c.Locations)
        {
            foreach (var r in VortexManifest.Read(loc.Abs))
            {
                if (r.NexusModId is not int id) continue;
                SourceModMetadata? dto;
                try { dto = await source.FetchMetadataAsync(new SourceModRef("nexus", domain!, id, "")); } catch { continue; }
                if (dto is null) continue;
                var hit = SourceMetadataMapper.Apply(new ModMeta { NexusModId = id }, dto);
                var key = Variant.ParseVariant(r.Folder).Base;
                meta[key] = MergeMeta(meta.GetValueOrDefault(key) ?? new ModMeta(), hit); // Nexus wins, existing fills
                matched++;
            }
        }
        if (matched > 0) SaveMetadata(c, meta);
        return new IdentifyResult(matched);
    }

    /// <summary>Resolve a CurseForge mod-page slug to a ModMeta. Uses the existing Search endpoint
    /// with the slug as the query; since CfMod carries no Slug field, takes the top result (CF search
    /// with the slug literal as the query is the best available resolution). Returns null on no-match / error.</summary>
    public static async Task<ModMeta?> LookupCurseForgeSlugAsync(ICurseForgeClient client, int gameId, string modSlug)
    {
        try
        {
            var hits = await client.SearchAsync(gameId, modSlug);
            var best = hits?.FirstOrDefault();
            return best is null ? null : CurseForgeRequests.MapMod(best);
        }
        catch { return null; }
    }

    /// <summary>Write a single entry into the per-game metadata.json, leaving everything else
    /// untouched. Used by the manual-match flow. (LoadMetadata + SaveMetadata are already atomic.)</summary>
    public static void WriteOneMeta(GameContext c, string modKey, ModMeta meta)
    {
        var existing = LoadMetadata(c);
        var next = new Dictionary<string, ModMeta>(existing, StringComparer.OrdinalIgnoreCase) { [modKey] = meta };
        SaveMetadata(c, next);
    }

    /// <summary>Write a batch of entries into the per-game metadata.json in one atomic pass,
    /// leaving untouched keys intact. Used by the Nexus by-mod-id sweep / auto-check to persist a
    /// run of refreshed metas at once. (LoadMetadata + SaveMetadata are already atomic + camelCase.)</summary>
    public static void WriteManyMeta(GameContext c, IEnumerable<(string ModKey, ModMeta Meta)> entries)
    {
        var next = new Dictionary<string, ModMeta>(LoadMetadata(c), StringComparer.OrdinalIgnoreCase);
        foreach (var (key, meta) in entries)
            next[key] = meta;
        SaveMetadata(c, next);
    }

    /// <summary>Public seam onto the archive -> mod-keys derivation <see cref="Md5IdentifyArchivesAsync"/>
    /// uses internally: the mod keys an archive's CONTENTS would install under — extension-based via
    /// <see cref="ZipModKeys"/>, catalog-based (fromsoft direct-inject) via
    /// <see cref="DirectInject.MatchSignaturesInZip"/> — never the archive's own filename. A real Nexus
    /// download is named like <c>FasterShips-42-1-0-1699999.zip</c>; keying metadata off that string
    /// would land under a key the installed file's row never reads. Read-only (opens the archive,
    /// never writes) and empty (not thrown) on any failure or when the contents don't map to a known
    /// mod key. Callers that want the full identify+key+merge+save behavior in one call should use
    /// <see cref="Md5IdentifyArchivesAsync"/> instead — this exists for callers (the discovery-adoption
    /// review path) that must defer the write until after user approval.</summary>
    public static IReadOnlyList<string> ArchiveModKeysFor(string zipPath, GameContext c)
    {
        try
        {
            // c.DeclaredExts, not the raw registry entry — same reason as Md5IdentifyArchivesAsync above.
            if (c.DeclaredExts.Count > 0) return ZipModKeys(zipPath, c);
            using var zip = Archive.Open(zipPath);
            return DirectInject.MatchSignaturesInZip(zip.EntryNames);
        }
        catch { return Array.Empty<string>(); }
    }

    // The distinct mod keys an archive contributes (its mod-classified entries -> base keys).
    private static IReadOnlyList<string> ZipModKeys(string zipPath, GameContext c)
    {
        using var zip = Archive.Open(zipPath);
        return zip.EntryNames // file entries only (dirs excluded by the seam)
            .Where(n => Intake.ClassifyDrop(n, c.Exts) == "mod")
            .Select(n => Variant.ParseVariant(ModKey(Path.GetFileName(n), c)).Base)
            .Distinct()
            .ToList();
    }
}
