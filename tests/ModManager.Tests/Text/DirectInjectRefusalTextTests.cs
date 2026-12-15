using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English a person reads from DirectInject's refusals, pinned in full before those sentences moved into the
/// table (L2 PR 2b, Task 4), then proved to read it. Each pin passed against the literals; none may change to pass.</summary>
public class DirectInjectRefusalTextTests : IDisposable
{
    private const string Reg = "regulation.bin";
    private const string RowName = "Modded regulation.bin";
    private const string AppId = "1245620";
    private static readonly byte[] Vanilla = { 1, 1, 2, 3, 5, 8 };
    private static readonly byte[] Modded = { 9, 9, 9, 9 };

    private readonly string _root = TestSupport.TempDir("mmb-di-text-");
    private string Play => Path.Combine(_root, "Game");
    private string Holding => Path.Combine(_root, "holding");

    private static readonly DirectInjectMod Foo = new("Foo", "tweak", "Foo.asi", new[] { "Foo.asi" });
    private static readonly DirectInjectMod FooDash = new("foo-", "tweak", "foo-.asi", new[] { "foo-.asi" });
    private static readonly DirectInjectMod Pair = new("Pair", "tweak", "a.asi", new[] { "a.asi", "b.asi" });

    public DirectInjectRefusalTextTests() => Directory.CreateDirectory(Play);
    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    private void Live(params string[] names) { foreach (var n in names) File.WriteAllText(Path.Combine(Play, n), n); }

    // ---------- Elden Ring fixture (the regulation.bin lane) ----------

    private string SteamApps => Path.Combine(_root, "lib", "steamapps");
    private string GameRoot => Path.Combine(SteamApps, "common", "ELDEN RING");
    private string ErPlay => Path.Combine(GameRoot, "Game");
    private string RegPath => Path.Combine(ErPlay, Reg);

    private void ErSetUp(string build = "100")
    {
        Directory.CreateDirectory(ErPlay);
        File.WriteAllBytes(RegPath, Vanilla);
        File.WriteAllText(Path.Combine(ErPlay, "eldenring.exe"), "game");
        SetBuild(build);
    }

    private void SetBuild(string build) => File.WriteAllText(Path.Combine(SteamApps, $"appmanifest_{AppId}.acf"),
        $"\"AppState\"\n{{\n\t\"appid\"\t\t\"{AppId}\"\n\t\"name\"\t\t\"ELDEN RING\"\n\t\"installdir\"\t\t\"ELDEN RING\"\n\t\"buildid\"\t\t\"{build}\"\n}}\n");

    private GameEntry Game() => new() { Id = "er-text", GameName = "ER", Engine = "fromsoft", GameRoot = GameRoot, DataDir = Path.Combine(_root, "data"), SteamAppId = AppId };

    private void InstallModded()
    {
        var staging = Path.Combine(_root, "drop");
        Directory.CreateDirectory(staging);
        File.WriteAllBytes(Path.Combine(staging, Reg), Modded);
        var plan = DirectInject.Plan(ErPlay, new[] { Path.Combine(staging, Reg) });
        DirectInject.Execute(ErPlay, DirectInject.ReplacedRoot(ErPlay), plan, new HashSet<string>(new[] { Reg }));
    }

    private string Batch() => Directory.GetDirectories(DirectInject.ReplacedRoot(ErPlay)).Single();

    // ---------- the put-back refusals ----------

    private const string NotHolding = "626 isn't holding \"Other\" with Foo.asi, so it left the game folder as it is. Nothing was moved.";
    private const string AlreadyBack = "Foo.asi is already back in the game folder. Nothing was moved.";
    private const string NoOriginal = "626 doesn't have an original of Foo.asi for the game version installed now. Nothing was moved. "
                                      + "Verify the game's files in Steam to get it back.";

    [Fact]
    public void Putting_back_a_file_for_a_mod_626_is_not_holding_says_so()
    {
        Live("Foo.asi");
        DirectInject.Disable(Play, Holding, Foo);
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => DirectInject.PutBackMissingOriginal(Play, Holding, "Other", "Foo.asi"));
        Assert.Equal(NotHolding, ex.Message);
    }

    [Fact]
    public void Putting_back_a_file_that_is_already_there_says_so()
    {
        Live("Foo.asi");
        DirectInject.Disable(Play, Holding, Foo);
        Live("Foo.asi");
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => DirectInject.PutBackMissingOriginal(Play, Holding, "Foo", "Foo.asi"));
        Assert.Equal(AlreadyBack, ex.Message);
    }

    [Fact]
    public void Putting_back_a_file_with_no_original_kept_points_at_Steam()
    {
        Live("Foo.asi");
        DirectInject.Disable(Play, Holding, Foo);
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => DirectInject.PutBackMissingOriginal(Play, Holding, "Foo", "Foo.asi"));
        Assert.Equal(NoOriginal, ex.Message);
    }

    // ---------- the collision refusals ----------

    private const string HoldingOther = "626 can't turn \"foo-\" off: 626 is already holding \"Foo\" in the same folder. Turn \"Foo\" on first. Nothing was moved.";
    private const string EarlierCopy = "Couldn't turn \"Foo\" off: an earlier copy of it is already turned off and held. "
                                       + "Nothing was moved. Turn that copy on, or remove one of the two, first.";
    private const string BelongsToOther = "626 can't turn \"foo-\" on: the files held under that name belong to \"Foo\". Nothing was moved.";
    private const string TakenOne = "Couldn't turn \"Foo\" back on: \"Foo.asi\" is already in the game folder, probably from a fresh install. "
                                    + "Nothing was moved. Turn that copy off or remove it, then try again.";
    private const string TakenTwo = "Couldn't turn \"Pair\" back on: \"a.asi\", \"b.asi\" are already in the game folder, probably from a fresh install. "
                                    + "Nothing was moved. Turn that copy off or remove it, then try again.";

    private void HoldFoo() { Live("Foo.asi", "foo-.asi"); DirectInject.Disable(Play, Holding, Foo); }

    [Fact]
    public void Turning_off_into_a_folder_another_mod_holds_names_the_holder()
    {
        HoldFoo();
        var e = Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Disable(Play, Holding, FooDash));
        Assert.Equal(HoldingOther, e.Message);
    }

    [Fact]
    public void Turning_off_over_an_earlier_held_copy_says_so()
    {
        HoldFoo();
        var e = Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Disable(Play, Holding, Foo));
        Assert.Equal(EarlierCopy, e.Message);
    }

    [Fact]
    public void Turning_on_under_another_names_slug_names_the_owner()
    {
        HoldFoo();
        var e = Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Enable(Play, Holding, "foo-"));
        Assert.Equal(BelongsToOther, e.Message);
    }

    [Fact]
    public void Turning_on_over_one_fresh_file_says_is_and_over_two_says_are()
    {
        Live("Foo.asi");
        DirectInject.Disable(Play, Holding, Foo);
        Live("Foo.asi");
        Assert.Equal(TakenOne, Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Enable(Play, Holding, "Foo")).Message);

        Live("a.asi", "b.asi");
        DirectInject.Disable(Play, Holding, Pair);
        Live("a.asi", "b.asi");
        Assert.Equal(TakenTwo, Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Enable(Play, Holding, "Pair")).Message);
    }

    // ---------- the regulation.bin refusals ----------

    [Fact]
    public void Turning_off_when_only_an_older_builds_original_is_kept_says_to_verify_in_Steam()
    {
        ErSetUp();
        InstallModded();
        SetBuild("101");
        File.WriteAllBytes(RegPath, new byte[] { 7, 7 });
        File.WriteAllBytes(RegPath, Modded);

        var ex = Assert.Throws<OlderBuildOriginalException>(() => ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false));

        Assert.Equal($"Couldn't turn \"{RowName}\" off: the game updated since 626 put {Reg} there, and the original 626 kept is from the "
                     + "older version, which won't start with this one. Nothing was moved. "
                     + "To get the game's current file, verify the game's files in Steam.", ex.Message);
        Assert.Equal(ex.Message, ErrorRemedy.Describe(ex));
    }

    [Fact]
    public void Turning_off_when_the_kept_original_cannot_be_read_says_why()
    {
        ErSetUp();
        InstallModded();
        var original = Path.Combine(Batch(), Reg);
        using var hold = new FileStream(original, FileMode.Open, FileAccess.Read, FileShare.None);

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false));

        Assert.NotNull(ex.InnerException);
        Assert.Equal($"Couldn't turn \"{RowName}\" off: the game's own {Reg}, kept at {original}, can't be read ({ex.InnerException!.Message}). Nothing was moved.", ex.Message);
    }

    [Fact]
    public void Turning_on_when_the_originals_batch_slot_is_taken_says_where()
    {
        ErSetUp();
        InstallModded();
        var batch = Batch();
        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false);
        Directory.CreateDirectory(batch);
        File.WriteAllText(Path.Combine(batch, Reg), "another copy");

        var e = Assert.Throws<HeldCopyCollisionException>(() => ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: true));

        Assert.Equal($"Couldn't turn \"{RowName}\" back on: the game's original \"{Reg}\" can't go back to where 626 keeps it, "
                     + $"because another copy is already there ({DirectInject.ReplacedRoot(ErPlay)}). Nothing was moved.", e.Message);
    }

    // ---------- they read the table, and log English ----------

    [Fact]
    public void The_put_back_refusals_read_the_table()
    {
        Live("Foo.asi");
        DirectInject.Disable(Play, Holding, Foo);
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var a = Assert.Throws<CoreInvalidOperationException>(() => DirectInject.PutBackMissingOriginal(Play, Holding, "Other", "Foo.asi"));
        Assert.Equal("[" + NotHolding + "]", a.Message);
        Assert.Equal(NotHolding, CoreTextLog.English(a));

        var c = Assert.Throws<CoreInvalidOperationException>(() => DirectInject.PutBackMissingOriginal(Play, Holding, "Foo", "Foo.asi"));
        Assert.Equal("[" + NoOriginal + "]", c.Message);
        Assert.Equal(NoOriginal, CoreTextLog.English(c));

        Live("Foo.asi");
        var b = Assert.Throws<CoreInvalidOperationException>(() => DirectInject.PutBackMissingOriginal(Play, Holding, "Foo", "Foo.asi"));
        Assert.Equal("[" + AlreadyBack + "]", b.Message);
        Assert.Equal(AlreadyBack, CoreTextLog.English(b));
    }

    [Fact]
    public void The_collision_refusals_read_the_table_and_keep_their_type()
    {
        HoldFoo();
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var holding = Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Disable(Play, Holding, FooDash));
        Assert.Equal("[" + HoldingOther + "]", holding.Message);
        Assert.Equal(HoldingOther, CoreTextLog.English(holding));

        var earlier = Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Disable(Play, Holding, Foo));
        Assert.Equal("[" + EarlierCopy + "]", earlier.Message);
        Assert.Equal(EarlierCopy, CoreTextLog.English(earlier));

        var owner = Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Enable(Play, Holding, "foo-"));
        Assert.Equal("[" + BelongsToOther + "]", owner.Message);
        Assert.Equal(BelongsToOther, CoreTextLog.English(owner));
        Assert.Equal(owner.Message, ErrorRemedy.Describe(owner));
    }

    [Fact]
    public void The_taken_refusal_reads_the_table_by_the_real_count_and_logs_English()
    {
        Live("Foo.asi", "a.asi", "b.asi");
        DirectInject.Disable(Play, Holding, Foo);
        DirectInject.Disable(Play, Holding, Pair);
        Live("Foo.asi", "a.asi", "b.asi");
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var one = Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Enable(Play, Holding, "Foo"));
        Assert.Equal("[" + TakenOne + "]", one.Message);
        Assert.Equal(TakenOne, CoreTextLog.English(one));
        Assert.Equal("DirectInject_TakenInGameFolder_one", one.TextKey);

        var two = Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Enable(Play, Holding, "Pair"));
        Assert.Equal("[" + TakenTwo.Replace("\"a.asi\", \"b.asi\"", PseudoText.Plain("\"a.asi\"", "\"b.asi\"")) + "]", two.Message);
        Assert.Equal(TakenTwo, CoreTextLog.English(two));
        Assert.Equal("DirectInject_TakenInGameFolder_other", two.TextKey);
    }

    // A table whose language has a distinct "few": proves the real count (not 1 or 2) reaches the plural rule.
    private sealed class FewTable : ITextTable
    {
        public bool HasCulture(System.Globalization.CultureInfo culture) => culture.TwoLetterISOLanguageName == "ru";
        public string? Get(string key, System.Globalization.CultureInfo culture)
            => key.StartsWith("DirectInject_TakenInGameFolder_") ? key.Split('_')[^1].ToUpperInvariant() + " {0}"
             : CoreText.DefaultTable.Get(key, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public void The_taken_refusal_passes_the_real_count_to_the_plural_rule()
    {
        var pack = new DirectInjectMod("Pack", "tweak", "a.asi", new[] { "a.asi", "b.asi", "c.asi" });
        Live("a.asi", "b.asi", "c.asi");
        DirectInject.Disable(Play, Holding, pack);
        Live("a.asi", "b.asi", "c.asi");
        using var _c = new UiCultureScope("ru-RU");
        using var _t = CoreText.UseTable(new FewTable());

        var e = Assert.Throws<HeldCopyCollisionException>(() => DirectInject.Enable(Play, Holding, "Pack"));

        Assert.Equal("FEW 3", e.Message);
        Assert.Equal(3L, e.TextArgs[0]);
    }

    [Fact]
    public void The_regulation_refusals_read_the_table_and_log_English()
    {
        ErSetUp();
        InstallModded();
        SetBuild("101");
        File.WriteAllBytes(RegPath, new byte[] { 7, 7 });
        File.WriteAllBytes(RegPath, Modded);
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var ex = Assert.Throws<OlderBuildOriginalException>(() => ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false));

        Assert.StartsWith("[Couldn't turn \"" + RowName + "\" off: the game updated since 626 put regulation.bin there", ex.Message);
        Assert.StartsWith("Couldn't turn \"" + RowName + "\" off: the game updated since 626 put regulation.bin there", CoreTextLog.English(ex));
        Assert.Equal("DirectInject_OlderBuildOriginal", ex.TextKey);
        Assert.IsAssignableFrom<InvalidOperationException>(ex);
        Assert.Equal(ex.Message, ErrorRemedy.Describe(ex));
        Assert.Equal("a composed one", CoreTextLog.English(new OlderBuildOriginalException("a composed one")));
    }

    [Fact]
    public void The_unreadable_original_reads_the_table_and_embeds_the_inner_message_in_English_on_disk()
    {
        ErSetUp();
        InstallModded();
        var original = Path.Combine(Batch(), Reg);
        using var hold = new FileStream(original, FileMode.Open, FileAccess.Read, FileShare.None);
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var ex = Assert.Throws<CoreInvalidOperationException>(() => ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false));

        Assert.StartsWith($"[Couldn't turn \"{RowName}\" off: the game's own {Reg}, kept at {original}, can't be read (", ex.Message);
        Assert.EndsWith("). Nothing was moved.]", ex.Message);
        Assert.StartsWith($"Couldn't turn \"{RowName}\" off: the game's own {Reg}, kept at {original}, can't be read (", CoreTextLog.English(ex));
    }

    [Fact]
    public void The_batch_slot_refusal_reads_the_table_and_logs_English()
    {
        ErSetUp();
        InstallModded();
        var batch = Batch();
        ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: false);
        Directory.CreateDirectory(batch);
        File.WriteAllText(Path.Combine(batch, Reg), "another copy");
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var e = Assert.Throws<HeldCopyCollisionException>(() => ModToggle.SetDirectInjectEnabled(Game(), RowName, enabled: true));

        Assert.StartsWith($"[Couldn't turn \"{RowName}\" back on: the game's original \"{Reg}\" can't go back", e.Message);
        Assert.StartsWith($"Couldn't turn \"{RowName}\" back on: the game's original \"{Reg}\" can't go back", CoreTextLog.English(e));
    }
}
