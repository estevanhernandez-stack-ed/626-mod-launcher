using ModManager.Core;

namespace ModManager.Tests;

public class FrameworkApplicabilityTests
{
    private static Mod Pak(string? loader = null) => new() { Name = "X", Loader = loader, IsFolder = false };
    private static Mod LuaFolder() => new() { Name = "X", Loader = "ue4ss", IsFolder = true };

    [Fact]
    public void Lua_mod_needs_ue4ss_regardless_of_location()
        => Assert.True(FrameworkApplicability.ModNeedsUe4ss(LuaFolder(), "R5/Content/Paks/~mods"));

    [Fact]
    public void LogicMods_pak_needs_ue4ss()
        => Assert.True(FrameworkApplicability.ModNeedsUe4ss(Pak(), "R5/Content/Paks/LogicMods"));

    [Fact]
    public void Plain_content_pak_in_mods_does_not_need_ue4ss()
        => Assert.False(FrameworkApplicability.ModNeedsUe4ss(Pak(), "R5/Content/Paks/~mods"));

    [Fact]
    public void Plain_content_pak_in_paks_root_does_not_need_ue4ss()
        => Assert.False(FrameworkApplicability.ModNeedsUe4ss(Pak(), "Witchfire/Content/Paks"));

    [Fact]
    public void LogicMods_match_is_case_and_separator_insensitive()
    {
        Assert.True(FrameworkApplicability.ModNeedsUe4ss(Pak(), @"R5\Content\Paks\logicmods"));
        Assert.True(FrameworkApplicability.ModNeedsUe4ss(Pak(), "R5/Content/Paks/LogicMods/"));
    }

    [Fact]
    public void Null_or_empty_location_with_plain_pak_does_not_need_ue4ss()
    {
        Assert.False(FrameworkApplicability.ModNeedsUe4ss(Pak(), ""));
        Assert.False(FrameworkApplicability.ModNeedsUe4ss(Pak(), null!));
    }
}

// 0.28.2 packaged smoke: Elden Ring's strip read "Missing: Mod Engine 2" on a direct-inject setup where no row needs
// it, while the status line said ME2 isn't needed. The strip now names only what a row actually needs.
public class StripMissingFrameworkTests
{
    private static FrameworkDep Dep(string name, string engine = "fromsoft")
        => new(engine, name, new[] { "x.dll" }, "https://example.invalid", "");

    private static Mod Folder() => new() { Name = "F", IsFolder = true };
    private static Mod Loose() => new() { Name = "L", IsFolder = false };
    private static Mod GameFile() => new() { Name = "Modded regulation.bin", IsFolder = false, IsBase = true };

    [Fact]
    public void A_fromsoft_folder_mod_needs_mod_engine_2_and_a_loose_one_needs_the_dll_loader()
    {
        Assert.Equal("Mod Engine 2", FrameworkApplicability.FromSoftRowNeeds(Folder()));
        Assert.Equal("Elden Mod Loader", FrameworkApplicability.FromSoftRowNeeds(Loose()));
    }

    [Fact]
    public void The_games_own_file_needs_no_framework()
        => Assert.Null(FrameworkApplicability.FromSoftRowNeeds(GameFile()));

    [Fact]
    public void On_fromsoft_the_strip_drops_a_framework_no_row_needs()
    {
        var missing = new[] { Dep("Mod Engine 2"), Dep("Elden Mod Loader") };
        var shown = FrameworkApplicability.ForStrip("fromsoft", missing, neededByRows: new[] { "Elden Mod Loader" });
        Assert.Equal(new[] { "Elden Mod Loader" }, shown.Select(d => d.Name));
    }

    [Fact]
    public void On_fromsoft_with_only_loose_mods_and_the_loader_present_the_strip_is_empty()
        => Assert.Empty(FrameworkApplicability.ForStrip("fromsoft", new[] { Dep("Mod Engine 2") }, neededByRows: Array.Empty<string>()));

    [Fact]
    public void Ue4ss_shows_on_the_strip_only_when_a_row_needs_it()
    {
        var missing = new[] { Dep("UE4SS", "ue-pak") };
        Assert.Empty(FrameworkApplicability.ForStrip("ue-pak", missing, neededByRows: Array.Empty<string>()));
        Assert.Single(FrameworkApplicability.ForStrip("ue-pak", missing, neededByRows: new[] { "UE4SS" }));
    }

    [Fact]
    public void A_framework_with_no_per_row_rule_stays_on_the_strip()
    {
        var missing = new[] { Dep("SMAPI", "smapi") };
        Assert.Single(FrameworkApplicability.ForStrip("smapi", missing, neededByRows: Array.Empty<string>()));
    }
}
