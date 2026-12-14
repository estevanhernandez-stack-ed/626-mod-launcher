using System.Globalization;
using ModManager.Core;
using ModManager.Core.Text;
using ModManager.Core.Transport;

namespace ModManager.Tests.Text;

/// <summary>The profile report's headline, per-game detail and the personal-data notice read the table. Under the pseudo
/// table each sentence comes back bracketed whole; the counted file phrase is its own bracketed key inside the bracketed
/// head, and the " " and "  ·  " joins stay in code, outside the brackets.</summary>
public class TransportReadsTheTableTests
{
    private const string Dot = "·";

    private static ProfileGame G(string id, int saves = 0, long saveBytes = 0, int data = 0)
        => new()
        {
            Game = new BundleGame(id, "1", id),
            SaveIncluded = saves > 0,
            SaveFileCount = saves,
            SaveBytes = saveBytes,
            DataFileCount = data,
        };

    private static ProfileReport Report(string createdUtc, string[] hereIds, params ProfileGame[] games)
        => ProfileInspector.Inspect(
            new ProfileArchiveManifest { CreatedUtc = createdUtc, Games = games },
            hereIds.ToDictionary(i => i, _ => (IReadOnlyCollection<string>)Array.Empty<string>()));

    private static ProfileGameReport Detail(ProfileGame game, bool here = true, params string[] missing)
        => new(game, here, missing.Select(m => new BundleMod(m, "1", null, true)).ToList());

    private static ProfileGame WithMods(ProfileGame g, int n)
        => g with { Mods = Enumerable.Range(0, n).Select(i => new BundleMod("m" + i, "1", null, true)).ToList() };

    private static string Headline(string createdUtc, string[] hereIds, params ProfileGame[] games)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        return Report(createdUtc, hereIds, games).Headline;
    }

    [Fact]
    public void No_games_reads_the_table_whole()
        => Assert.Equal("[This archive has no games in it.]", Headline("", []));

    [Fact]
    public void One_game_one_file_all_here_brackets_the_head_with_the_file_phrase_inside_and_the_tail_apart()
        => Assert.Equal("[1 game, [1 file] (512 B).] [You already have all of them.]",
            Headline("", ["a"], G("a", saves: 1, saveBytes: 512)));

    [Fact]
    public void Two_games_a_thousand_files_none_here()
        => Assert.Equal("[2 games, [1,000 files] (2 KB).] [None of them are set up on this machine yet.]",
            Headline("", [], G("a", saves: 600, saveBytes: 1024), G("b", saves: 400, saveBytes: 1024)));

    [Fact]
    public void A_backup_date_reads_the_made_head()
    {
        var made = ProfileReportText.WhenMade("2026-08-20T12:00:00.0000000Z");
        Assert.NotEmpty(made);
        Assert.Equal($"[1 game, [1 file] (512 B), backed up {made}.] [You already have all of them.]",
            Headline("2026-08-20T12:00:00.0000000Z", ["a"], G("a", saves: 1, saveBytes: 512)));
        Assert.Equal($"[2 games, [3 files] (1.5 KB), backed up {made}.] [1 of them is set up here;] [1 is waiting on the game.]",
            Headline("2026-08-20T12:00:00.0000000Z", ["a"], G("a", saves: 1, saveBytes: 512), G("b", saves: 2, saveBytes: 1024)));
    }

    [Theory]
    [InlineData(1, 1, "[2 games, [2 files] (1 KB).] [1 of them is set up here;] [1 is waiting on the game.]")]
    [InlineData(1, 2, "[3 games, [3 files] (1.5 KB).] [1 of them is set up here;] [2 are waiting on the game.]")]
    [InlineData(2, 1, "[3 games, [3 files] (1.5 KB).] [2 of them are set up here;] [1 is waiting on the game.]")]
    public void Mixed_here_and_waiting_reads_two_clause_keys_joined_in_code(int here, int waiting, string expected)
    {
        var games = Enumerable.Range(0, here + waiting).Select(i => G("g" + i, saves: 1, saveBytes: 512)).ToArray();
        var ids = games.Take(here).Select(g => g.Game.Id).ToArray();

        Assert.Equal(expected, Headline("", ids, games));
    }

    private static string DetailPseudo(ProfileGameReport g)
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        return ProfileReportText.DetailFor(g);
    }

    [Fact]
    public void Detail_saves_mods_and_settings_read_one_key_each_joined_in_code()
        => Assert.Equal($"[79 save files (2 KB)]  {Dot}  [2 mods]  {Dot}  [settings]",
            DetailPseudo(Detail(WithMods(G("a", saves: 79, saveBytes: 2048, data: 1), 2))));

    [Fact]
    public void Detail_one_save_file_and_one_mod_and_a_thousand_saves()
    {
        Assert.Equal($"[1 save files (512 B)]  {Dot}  [1 mod]", DetailPseudo(Detail(WithMods(G("a", saves: 1, saveBytes: 512), 1))));
        Assert.Equal("[1,000 save files (2 KB)]", DetailPseudo(Detail(G("a", saves: 1000, saveBytes: 2048))));
    }

    [Fact]
    public void Detail_nothing_and_not_set_up_here()
    {
        Assert.Equal("[nothing]", DetailPseudo(Detail(G("a"))));
        Assert.Equal($"[nothing]  {Dot}  [not set up here yet]", DetailPseudo(Detail(G("a"), here: false)));
    }

    [Fact]
    public void Detail_missing_mods_read_the_plural_family()
    {
        Assert.Equal($"[1 mod]  {Dot}  [1 mod not installed here]", DetailPseudo(Detail(WithMods(G("a"), 1), true, "m0")));
        Assert.Equal($"[2 mods]  {Dot}  [2 mods not installed here]", DetailPseudo(Detail(WithMods(G("a"), 2), true, "m0", "m1")));
    }

    [Fact]
    public void The_personal_data_notice_reads_the_table_whole()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(
            "[It also carries your Steam account id (steam_autocloud.vdf), which is how Steam tracks cloud saves. "
            + "That is fine for moving between your own machines - but it does identify you, so this is not a file to post publicly.]",
            PersonalDataScan.MessageFor([new BundleNotice("Saves/steam_autocloud.vdf", "steam-account-id")]));
    }
}
