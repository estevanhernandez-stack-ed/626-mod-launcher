using ModManager.Core;

namespace ModManager.Tests;

// 0.28.2 packaged smoke: Elden Ring's own regulation.bin rendered as "Modded Regulation.Bin". The row is the
// catalog's "Modded regulation.bin" signature marked IsBase, and MergeMetadata title-cased the catalog name.
public class GameFileRowTitleTests
{
    private static Mod DirectInject(string name, bool isBase, params string[] files) => new()
    {
        Name = name, Base = name, Location = "direct-inject", IsBase = isBase, Files = files.ToList(),
    };

    [Fact]
    public void The_games_own_file_is_named_by_its_file_not_the_mod_signature()
    {
        var row = Metadata.MergeMetadata(new[] { DirectInject("Modded regulation.bin", isBase: true, "regulation.bin") }, null).Single();
        Assert.Equal("regulation.bin", row.DisplayName);
    }

    [Fact]
    public void A_mod_title_in_metadata_never_renames_the_games_own_file()
    {
        var meta = new Dictionary<string, ModMeta> { ["Modded regulation.bin"] = new() { Title = "Some Overhaul" } };
        var row = Metadata.MergeMetadata(new[] { DirectInject("Modded regulation.bin", isBase: true, "regulation.bin") }, meta).Single();
        Assert.Equal("regulation.bin", row.DisplayName);
    }

    [Fact]
    public void A_direct_inject_catalog_name_is_shown_as_written()
    {
        var rows = Metadata.MergeMetadata(new[]
        {
            DirectInject("Modded regulation.bin", isBase: false, "regulation.bin"),
            DirectInject("ERSS2 Frame Gen", isBase: false, "erss-fg.dll"),
        }, null);
        Assert.Equal(new[] { "Modded regulation.bin", "ERSS2 Frame Gen" }, rows.Select(r => r.DisplayName));
    }

    [Fact]
    public void A_curated_title_still_wins_on_a_direct_inject_mod()
    {
        var meta = new Dictionary<string, ModMeta> { ["ERSS2 Frame Gen"] = new() { Title = "ERSS2 FG" } };
        var row = Metadata.MergeMetadata(new[] { DirectInject("ERSS2 Frame Gen", isBase: false, "erss-fg.dll") }, meta).Single();
        Assert.Equal("ERSS2 FG", row.DisplayName);
    }

    [Fact]
    public void Scanner_rows_are_still_prettified()
    {
        var row = Metadata.MergeMetadata(new[] { new Mod { Name = "MoreStamina", Base = "MoreStamina" } }, null).Single();
        Assert.Equal("More Stamina", row.DisplayName);
    }
}
