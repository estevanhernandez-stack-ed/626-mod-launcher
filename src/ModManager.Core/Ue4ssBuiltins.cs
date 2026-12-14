using ModManager.Core.Text;

namespace ModManager.Core;

/// <summary>Curated info for a UE4SS framework mod that ships with the loader (not a downloaded mod).</summary>
public sealed record Ue4ssBuiltin(string Title, string Description, string DocsUrl);

/// <summary>
/// Bundled catalog of the mods that ship inside UE4SS itself (its default Mods folder). These have
/// no CurseForge/Nexus page, so we describe them from the UE4SS docs rather than leave them bare.
/// Keyed by folder name, case-insensitive. Pure data — no IO.
/// </summary>
public static class Ue4ssBuiltins
{
    private const string Docs = "https://docs.ue4ss.com";

    private static readonly Dictionary<string, (string Title, Func<string> Description, string DocsUrl)> Catalog = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BPModLoaderMod"] = new("Blueprint Mod Loader",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_BpModLoader"), Docs),
        ["BPML_GenericFunctions"] = new("BP ModLoader Generic Functions",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_BpmlGenericFunctions"), Docs),
        ["ConsoleEnablerMod"] = new("Console Enabler",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_ConsoleEnabler"), Docs),
        ["ConsoleCommandsMod"] = new("Console Commands",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_ConsoleCommands"), Docs),
        ["CheatManagerEnablerMod"] = new("Cheat Manager Enabler",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_CheatManagerEnabler"), Docs),
        ["LineTraceMod"] = new("Line Trace",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_LineTrace"), Docs),
        ["SplitScreenMod"] = new("Split Screen",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_SplitScreen"), Docs),
        ["Keybinds"] = new("Keybinds",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_Keybinds"), Docs),
        ["ActorDumperMod"] = new("Actor Dumper",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_ActorDumper"), Docs),
        ["jsbLuaProfilerMod"] = new("Lua Profiler",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_LuaProfiler"), Docs),
        ["shared"] = new("Shared (UE4SS internal)",  // not-prose: catalog title, a UE4SS product name
            () => CoreText.Get("Ue4ss_Desc_Shared"), Docs),
    };

    public static bool IsBuiltin(string name) => !string.IsNullOrEmpty(name) && Catalog.ContainsKey(name);

    public static Ue4ssBuiltin? Lookup(string name)
        => !string.IsNullOrEmpty(name) && Catalog.TryGetValue(name, out var b)
            ? new Ue4ssBuiltin(b.Title, b.Description(), b.DocsUrl)
            : null;
}
