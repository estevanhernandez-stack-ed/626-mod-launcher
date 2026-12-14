using System.Text.RegularExpressions;
using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>
/// Pure engine presets + registry-entry assembly for the Add Game wizard. A preset seeds
/// mod-folder layout / extensions / grouping per engine; the wizard lets the user tweak
/// before saving. Mirrors engine-presets.js.
/// </summary>
public static partial class EnginePresets
{
    /// <summary>Rebuilt on each read so the two keyed labels resolve in the language current at the read.</summary>
    public static IReadOnlyDictionary<string, EnginePreset> Presets => Build();

    private static Dictionary<string, EnginePreset> Build() => new()
    {
        ["ue-pak"] = new(
            "Unreal Engine 4/5 (.pak)", // not-prose: engine product name, selected by key
            new[] { "pak", "ucas", "utoc" }, "strip_underscore_p_suffix", "Content/Paks/~mods"),
        ["bethesda"] = new(
            "Bethesda (Creation Engine)", // not-prose: engine product name, selected by key
            new[] { "esp", "esl", "esm", "bsa" }, "filename_no_ext", "Data"),
        ["minecraft"] = new(
            "Minecraft (Forge/Fabric)", // not-prose: engine product name, selected by key
            new[] { "jar" }, "filename_no_ext", "mods"),
        ["bepinex"] = new(
            "BepInEx (Unity)", // not-prose: engine product name, selected by key
            new[] { "dll" }, "filename_no_ext", "BepInEx/plugins"),
        ["smapi"] = new(
            "SMAPI (Stardew Valley)", // not-prose: engine product name, selected by key
            Array.Empty<string>(), "by_folder", "Mods"),
        ["source"] = new(
            "Source / Source 2", // not-prose: engine product name, selected by key
            new[] { "vpk" }, "filename_no_ext", "addons"),
        ["melonloader"] = new(
            "MelonLoader (Unity)", // not-prose: engine product name, selected by key
            new[] { "dll" }, "filename_no_ext", "Mods"),
        ["fromsoft"] = new(
            "FromSoftware (Mod Engine 2)", // not-prose: engine product name, selected by key
            Array.Empty<string>(), "by_folder", "mod"),
        ["decima"] = new(
            CoreText.Get("EnginePresets_Label_Decima"),
            Array.Empty<string>(), "filename_no_ext", "."),
        ["custom"] = new(
            CoreText.Get("EnginePresets_Label_Custom"),
            new[] { "pak" }, "filename_no_ext", "mods"),
        ["frostbite"] = new(
            "Frostbite (EA)", // not-prose: engine product name, selected by key
            Array.Empty<string>(), "filename_no_ext", ""),
    };

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonAlnumRe();

    [GeneratedRegex(@"^-+|-+$")]
    private static partial Regex EdgeDashRe();

    public static string Slugify(string? name)
    {
        var s = EdgeDashRe().Replace(NonAlnumRe().Replace((name ?? "").ToLowerInvariant(), "-"), "");
        return s.Length > 0 ? s : "game"; // not-prose: persisted to games.json, never localized
    }

    /// <summary>Ensure the id is unique against existing ids (append -2, -3, ...).</summary>
    public static string UniqueId(string baseId, IEnumerable<string>? existingIds)
    {
        var set = new HashSet<string>(existingIds ?? Enumerable.Empty<string>());
        if (!set.Contains(baseId)) return baseId;
        var n = 2;
        while (set.Contains(baseId + "-" + n)) n++;
        return baseId + "-" + n;
    }

    public static GameEntry BuildGameEntry(GameInput input, IEnumerable<string>? existingIds)
    {
        var preset = (input.Engine is not null && Presets.TryGetValue(input.Engine, out var p)) ? p : Presets["custom"];
        var id = UniqueId(Slugify(input.Id ?? input.Name), existingIds);
        var name = string.IsNullOrEmpty(input.Name) ? "Game" : input.Name; // not-prose: persisted to games.json, never localized
        var engine = string.IsNullOrEmpty(input.Engine) ? "custom" : input.Engine;

        // Auto-detect the ue-pak mod layout (loader ~mods vs loader-less paks-root) when the user didn't
        // set an explicit ModPath and we have a gameRoot to inspect. Falls back to the static preset path.
        ModLocation modLocation;
        if (string.IsNullOrEmpty(input.ModPath)
            && string.Equals(engine, "ue-pak", StringComparison.OrdinalIgnoreCase)
            && DetectUePakModLocation(input.GameRoot ?? "") is { } detected)
        {
            modLocation = detected;
        }
        else
        {
            modLocation = new ModLocation("mods", "mods", input.ModPath ?? preset.ModPath);
        }

        var entry = new GameEntry
        {
            Id = id,
            GameName = name,
            Engine = engine,
            WindowTitle = input.WindowTitle ?? (name + " Mod Launcher"), // not-prose: persisted to games.json, never localized
            GameRoot = input.GameRoot ?? "",
            FileExtensions = input.FileExtensions ?? preset.FileExtensions,
            GroupingRule = input.GroupingRule ?? preset.GroupingRule,
            ModLocations = string.IsNullOrEmpty(input.ModPath) && string.IsNullOrEmpty(preset.ModPath)
                ? Array.Empty<ModLocation>() : new[] { modLocation },
        };
        // A Game Pass / Microsoft Store folder launches through the Xbox app. A Steam id the curated picker carried in
        // names the same game on another store: kept, it made Steam this copy's only way to play (Neb, 2026-12-10).
        var msStore = Stores.MicrosoftStoreInstall.Read(input.GameRoot);
        if (msStore is not null)
        {
            entry.StoreSource = Stores.MicrosoftStoreInstall.StoreSource;
            if (msStore.LaunchUri is { } xbox) entry.LaunchUrl = xbox;
        }
        else if (!string.IsNullOrEmpty(input.SteamAppId))
        {
            entry.SteamAppId = input.SteamAppId;
            entry.LaunchUrl = "steam://rungameid/" + input.SteamAppId;
        }
        if (!string.IsNullOrEmpty(input.EaContentId)) entry.EaContentId = input.EaContentId;
        // The entry the add named, kept through the -2 rename above. Only an explicit id counts: a name
        // that slugifies to a manifest id ("doom" for Doom Eternal) is a guess, not a choice.
        // A store id on the same add that names another game, or that the entry claims differently, makes
        // the pick a contradiction, and a contradicted record would be read fail-closed forever.
        var named = string.IsNullOrEmpty(input.Id) ? null : ManifestIdLookup.EntryById(input.Id);
        if (named is not null && !ManifestIdLookup.ContradictsAdd(named, input.SteamAppId, input.EaContentId))
            entry.ManifestId = named.Id;
        else
            named = null;
        if (!string.IsNullOrEmpty(input.LaunchUrl) && (msStore is null || !input.LaunchUrl.StartsWith("steam://", StringComparison.OrdinalIgnoreCase)))
            entry.LaunchUrl = input.LaunchUrl;
        if (!string.IsNullOrEmpty(input.DataDir)) entry.DataDir = input.DataDir;
        if (!string.IsNullOrEmpty(input.LaunchExe)) entry.LaunchExe = input.LaunchExe;
        if (!string.IsNullOrEmpty(input.RequiredLauncher)) entry.RequiredLauncher = input.RequiredLauncher;
        if (input.CurseforgeGameId is not null) entry.CurseforgeGameId = input.CurseforgeGameId;
        if (!string.IsNullOrEmpty(input.SaveModPath)) entry.SaveModPath = input.SaveModPath;
        if (input.SaveModForbidden is { Count: > 0 }) entry.SaveModForbidden = input.SaveModForbidden;
        // Explicit domain (AI profile / manual) wins; otherwise resolve from the Steam app id so
        // Steam-auto-added + quick-pick games still get a Nexus domain for md5 metadata identify.
        // A store-less pick (GOG, hand-added) has no Steam id to resolve by, but the entry it was added as
        // states its domain.
        entry.NexusGameDomain = !string.IsNullOrEmpty(input.NexusGameDomain)
            ? input.NexusGameDomain
            : NexusDomains.ByAppId(input.SteamAppId) ?? (string.IsNullOrWhiteSpace(named?.NexusDomain) ? null : named!.NexusDomain);
        return entry;
    }

    // ue-pak add-time detection: find <Project>/Content/Paks under gameRoot and decide the mod layout.
    // Loader present (a ~mods or LogicMods subfolder exists) -> keep the ~mods convention (Form null).
    // Loader-less (no such subfolder) -> manage Content/Paks directly with the base-game-filtering
    // paks-root form. Returns null when no <Project>/Content/Paks is found on disk (caller falls back
    // to the static preset path).
    private static ModLocation? DetectUePakModLocation(string gameRoot)
    {
        if (string.IsNullOrEmpty(gameRoot)) return null;

        // Delegate discovery + the false-positive guard to the shared resolver so this seeder, the
        // engine-decision gate (EngineScan), and the runtime resolver (ModLocator) agree by construction.
        var withPaks = UeProjectScan.Enumerate(gameRoot)
                                    .Where(c => Directory.Exists(Path.Combine(gameRoot, c.RelativeProjectPath, "Content", "Paks")))
                                    .ToList();
        var pick = UeProjectScan.Pick(withPaks);
        if (pick.Kind != UeProjectPickKind.One || pick.Chosen is not { } chosen) return null;

        var rel = chosen.RelativeProjectPath;
        var paks = Path.Combine(gameRoot, rel, "Content", "Paks");
        var loaderPresent = Directory.Exists(Path.Combine(paks, "~mods"))
                            || Directory.Exists(Path.Combine(paks, "LogicMods"));
        return ModLocations.UePakModLocation(rel, loaderPresent);
    }
}
