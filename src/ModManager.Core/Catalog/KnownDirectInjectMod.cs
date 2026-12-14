namespace ModManager.Core.Catalog;

/// <summary>
/// A direct-inject mod the launcher knows about. Phase 1 of the unified mod/tool/framework
/// catalog — the <see cref="Kind"/> field is "directInjectMod" today; later phases will fold
/// Tools ("tool") and Frameworks ("framework") into the same schema.
///
/// Replaces the old private <c>DirectInject.Signature</c> record. Detection field names rename
/// one-to-one (<c>Files</c> -> <see cref="InstallSignatureFiles"/>, etc.). New fields:
/// <see cref="ConfigPaths"/> drives the pencil icon (catalog-known INI/TOML paths);
/// <see cref="ForbiddenOverridePaths"/> + <see cref="InstallRoot"/> support user-configurable
/// install/config locations with safety gating later (Phase 1b).
///
/// Pure data — detection logic stays in <see cref="DirectInject"/>; config resolution lives in
/// <see cref="DirectInjectModConfigResolver"/>.
/// </summary>
public sealed record KnownDirectInjectMod(
    string Kind,
    string ModId,
    string DisplayName,
    string ChipKind,
    string Author,
    string Engine,
    string? SteamAppId,
    string? GetUrl,
    IReadOnlyList<string> InstallSignatureFiles,
    IReadOnlyList<string> InstallSignatureDirs,
    IReadOnlyList<string> InstallSignatureContains,
    string InstallRoot,
    IReadOnlyList<string> ConfigPaths,
    IReadOnlyList<string> ForbiddenOverridePaths,
    bool SelfProvidesProxy = false,
    // Top-level files the mod owns once it is recognized, but that never recognize it: a generic name like
    // d3d12.dll would otherwise label any proxy of that name as this mod. The row moves them with the rest.
    IReadOnlyList<string>? CompanionFiles = null)
{
    /// <summary>
    /// Day-one catalog. Migrated from <c>DirectInject.Signature</c> array; same detection
    /// behavior. New: <see cref="ConfigPaths"/> for the pencil icon (Seamless Co-op's
    /// seamlesscoopsettings.ini is the load-bearing entry).
    /// </summary>
    public static IReadOnlyList<KnownDirectInjectMod> Catalog { get; } = new[]
    {
        Mk(modId: "reshade", display: "ReShade", chip: "graphics", author: "crosire",
           files: new[] { "reshadepreset.ini", "reshade.ini" },
           dirs: new[] { "reshade-shaders" },
           configs: new[] { "reshade.ini", "reshadepreset.ini" },
           selfProvidesProxy: true), // ships its own dxgi/d3d proxy — no separate loader needed

        Mk(modId: "seamless-coop", display: "Seamless Co-op", chip: "co-op", author: "Yui",   // not-prose: catalog name, matched by value and persisted as the row's name (DisabledMeta.Name)
           getUrl: "https://www.nexusmods.com/eldenring/mods/510",
           files: new[] { "ersc.dll", "ersc_settings.ini", "launch_elden_ring_seamlesscoop.exe" },
           dirs: new[] { "seamlesscoop" },
           selfProvidesProxy: true, // ships ersc.dll — chain-loads itself, no separate loader needed
           // Seamless ships under three install layouts across the project's history:
           //   - Current rewrite:  <playFolder>/SeamlessCoop/seamlesscoopsettings.ini
           //   - LukeYui middle:   <playFolder>/SeamlessCoop/ersc_settings.ini  (subfolder, OLD name)
           //   - LukeYui original: <playFolder>/ersc_settings.ini               (loose at game root)
           // Resolver checks all three, returns whichever exists on disk.
           configs: new[]
           {
               "SeamlessCoop/seamlesscoopsettings.ini",
               "SeamlessCoop/ersc_settings.ini",
               "ersc_settings.ini",
           }),

        Mk(modId: "erss2-frame-gen", display: "ERSS2 Frame Gen", chip: "upscaler", author: "(unknown)",   // not-prose: catalog name, matched by value and persisted as the row's name (DisabledMeta.Name)
           files: new[] { "erss-fg.dll", "erss-fg.toml", "erss2loader.log" },
           dirs: new[] { "erss2" },
           configs: new[] { "erss-fg.toml" },
           // Its loader: a d3d12.dll proxy that loads ERSS2Loa.dll / ERSS-FG.dll (seen on a real install,
           // 2026-11-07). Companion only; ReShade can also install as d3d12.dll.
           companions: new[] { "d3d12.dll" }),

        Mk(modId: "ultrawide-fix", display: "Ultrawide / Widescreen Fix", chip: "display",   // not-prose: catalog name, matched by value and persisted as the row's name (DisabledMeta.Name)
           author: "(community)",
           contains: new[] { "ultrawide", "widescreen" }),

        Mk(modId: "modded-regulation", display: "Modded regulation.bin", chip: "gameplay",   // not-prose: catalog name, matched by value and persisted as the row's name (DisabledMeta.Name)
           author: "(varies)",
           files: new[] { "regulation.bin" }),

        Mk(modId: "dll-mod-loader", display: "DLL mod loader", chip: "dll", author: "(community)",   // not-prose: catalog name, matched by value and persisted as the row's name (DisabledMeta.Name)
           files: new[] { "dinput8.dll" }),
    };

    private static KnownDirectInjectMod Mk(
        string modId, string display, string chip, string author,
        string? getUrl = null,
        string[]? files = null, string[]? dirs = null, string[]? contains = null,
        string[]? configs = null, bool selfProvidesProxy = false, string[]? companions = null)
        => new(
            Kind: "directInjectMod",
            ModId: modId,
            DisplayName: display,
            ChipKind: chip,
            Author: author,
            Engine: "fromsoft",
            SteamAppId: null,
            GetUrl: getUrl,
            InstallSignatureFiles: files ?? Array.Empty<string>(),
            InstallSignatureDirs: dirs ?? Array.Empty<string>(),
            InstallSignatureContains: contains ?? Array.Empty<string>(),
            InstallRoot: "PlayFolder",
            ConfigPaths: configs ?? Array.Empty<string>(),
            ForbiddenOverridePaths: Array.Empty<string>(),
            SelfProvidesProxy: selfProvidesProxy,
            CompanionFiles: companions ?? Array.Empty<string>());
}
