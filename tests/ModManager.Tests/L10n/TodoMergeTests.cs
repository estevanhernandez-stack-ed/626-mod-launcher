using System.Text.Json;
using L10n;
using ModManager.Tests.Text;

namespace ModManager.Tests.L10n;

using Cat = global::L10n.Catalog;

public class TodoMergeTests
{
    private const string De = "de-DE";

    private static readonly (string Key, string En)[] App =
    [
        ("Settings_Backdrop", "Backdrop"), ("MainSearch.PlaceholderText", "Search"), ("MainSearch.Header", "Find"),
    ];
    private static readonly (string Key, string En)[] Core = [("Core_One", "One"), ("Mods_one", "{0} mod"), ("Mods_other", "{0} mods")];

    private static string Root() => L10nFixture.NewRoot(App, Core);
    private static void Clean(string r) => L10nFixture.Clean(r);

    [Fact]
    public void A_fresh_culture_lists_every_key_as_missing()
    {
        var root = Root();
        try
        {
            var items = Todo.For(root, De);
            Assert.Equal(App.Length + Core.Length, items.Count);
            Assert.All(items, i => Assert.Equal("missing", i.Status));
            var settings = items.Single(i => i.Key == "Settings_Backdrop");
            Assert.Equal(Cat.App, settings.Catalog);
            Assert.Equal("Backdrop", settings.English);
            Assert.Equal(Hash.Of("Backdrop"), settings.En);
        }
        finally { Clean(root); }
    }

    [Fact]
    public void An_edited_English_value_lists_as_stale()
    {
        var root = Root();
        try
        {
            L10nFixture.Complete(root, Cat.App, De, App.Select(r => (r.Key, r.En, "DE " + r.En)));
            L10nFixture.Complete(root, Cat.Core, De, Core.Select(r => (r.Key, r.En, "DE " + r.En)));
            Assert.Empty(Todo.For(root, De));

            // English moves on: the catalog still holds the hash of the old sentence.
            var path = Paths.English(root, Cat.App);
            File.WriteAllText(path, File.ReadAllText(path).Replace("<value>Backdrop</value>", "<value>Window backdrop</value>"));
            var items = Todo.For(root, De);
            var only = Assert.Single(items);
            Assert.Equal("Settings_Backdrop", only.Key);
            Assert.Equal("stale", only.Status);
            Assert.Equal("Window backdrop", only.English);
            Assert.Equal(Hash.Of("Window backdrop"), only.En);
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Surface_filters_by_prefix()
    {
        var root = Root();
        try
        {
            Assert.Equal(["Settings_Backdrop"], Todo.For(root, De, "Settings").Select(i => i.Key));
            Assert.Equal(["MainSearch.Header", "MainSearch.PlaceholderText"], Todo.For(root, De, "MainSearch").Select(i => i.Key).Order(StringComparer.Ordinal));
            Assert.Empty(Todo.For(root, De, "Nothing"));
        }
        finally { Clean(root); }
    }

    private static readonly (string Key, string En)[] Wide =
    [
        ("Settings_A", "A"), ("Settings_B", "B"), ("SettingsAgentToolSetUp.Content", "Set up"), ("Saves_X", "X"),
    ];

    [Fact]
    public void Surface_is_a_prefix_match_over_underscore_and_uid_keys()
    {
        var root = L10nFixture.NewRoot(Wide, Core);
        try
        {
            Assert.Equal(["SettingsAgentToolSetUp.Content", "Settings_A", "Settings_B"], Todo.For(root, De, "Settings").Select(i => i.Key).Order(StringComparer.Ordinal));
            Assert.Equal(["Settings_A", "Settings_B"], Todo.For(root, De, "Settings_").Select(i => i.Key).Order(StringComparer.Ordinal));
            Assert.Empty(Todo.For(root, De, "settings"));   // ordinal, so case counts
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Skip_and_max_cut_the_matches_in_ordinal_key_order()
    {
        var root = L10nFixture.NewRoot(Wide, Core);
        try
        {
            var all = Todo.Select(root, De, "Settings", 0, null);
            Assert.Null(all.Problem);
            Assert.Equal(["SettingsAgentToolSetUp.Content", "Settings_A", "Settings_B"], all.Items.Select(i => i.Key));
            Assert.Equal(["SettingsAgentToolSetUp.Content", "Settings_A"], Todo.Select(root, De, "Settings", 0, 2).Items.Select(i => i.Key));
            Assert.Equal(["Settings_B"], Todo.Select(root, De, "Settings", 2, 2).Items.Select(i => i.Key));
            Assert.Equal(["Settings_A"], Todo.Select(root, De, "Settings", 1, 1).Items.Select(i => i.Key));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void A_filter_that_selects_nothing_is_a_problem()
    {
        var root = L10nFixture.NewRoot(Wide, Core);
        try
        {
            Assert.Contains("Nope", Todo.Select(root, De, "Nope", 0, null).Problem);
            Assert.Contains("--skip 9", Todo.Select(root, De, "Settings", 9, null).Problem);
            Assert.Contains("--max", Todo.Select(root, De, "Settings", 0, 0).Problem);
            Assert.Null(Todo.Select(root, De, null, 0, null).Problem);
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Counts_group_by_the_surface_prefix_or_by_the_first_word()
    {
        var root = L10nFixture.NewRoot(Wide, Core);
        try
        {
            var items = Todo.For(root, De);
            Assert.Equal([("Saves", 1), ("Settings", 3)], Todo.Groups(items, null).Where(g => g.Group is "Saves" or "Settings").Select(g => (g.Group, g.Count)));
            Assert.Equal([("Settings_", 2)], Todo.Groups(Todo.For(root, De, "Settings_"), "Settings_").Select(g => (g.Group, g.Count)));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Merge_writes_filled_items_and_skips_empty_ones()
    {
        var root = Root();
        var stub = Path.Combine(root, "work.json");
        try
        {
            var items = Todo.For(root, De, "MainSearch");
            Todo.WriteStub(items, stub);
            var json = File.ReadAllText(stub).Replace("\"text\": \"\"", "\"text\": \"X\"");
            // Fill only the first item.
            var first = json.IndexOf("\"X\"", StringComparison.Ordinal);
            var second = json.IndexOf("\"X\"", first + 1, StringComparison.Ordinal);
            json = json[..second] + "\"\"" + json[(second + 3)..];
            File.WriteAllText(stub, json);

            var r = Merge.Into(root, De, stub);
            Assert.Empty(r.Refusals);
            Assert.Equal(1, r.Merged);
            var file = CatalogFile.Load(Paths.Json(root, De, Cat.App));
            var e = Assert.Single(file.Entries);
            Assert.Equal("X", e.Value.Text);
            Assert.Equal(Hash.Of(items[0].English), e.Value.En);
            Assert.False(File.Exists(Paths.Json(root, De, Cat.Core)));
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(Paths.Json(root, De, Cat.App))!, "*.tmp"));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Merge_refuses_an_item_whose_hash_no_longer_matches()
    {
        var root = Root();
        var stub = Path.Combine(root, "work.json");
        try
        {
            Todo.WriteStub(Todo.For(root, De, "Settings"), stub);
            File.WriteAllText(stub, File.ReadAllText(stub).Replace("\"text\": \"\"", "\"text\": \"Hintergrund\""));
            var path = Paths.English(root, Cat.App);
            File.WriteAllText(path, File.ReadAllText(path).Replace("<value>Backdrop</value>", "<value>Window backdrop</value>"));

            var r = Merge.Into(root, De, stub);
            Assert.Equal(0, r.Merged);
            var refusal = Assert.Single(r.Refusals);
            Assert.Contains("Settings_Backdrop", refusal);
            Assert.False(File.Exists(Paths.Json(root, De, Cat.App)));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Russian_stub_asks_for_one_few_and_many()
    {
        var root = Root();
        try
        {
            var items = Todo.For(root, "ru-RU", "Mods");
            Assert.Equal(["Mods_few", "Mods_many", "Mods_one"], items.Select(i => i.Key).Order(StringComparer.Ordinal));
            var few = items.Single(i => i.Key == "Mods_few");
            Assert.Equal("{0} mods", few.English);
            Assert.Equal(Hash.Of("{0} mods"), few.En);
            Assert.Equal(["one", "few", "many"], few.Forms!.Required);
            Assert.Equal("{0} mod", few.Forms.English["one"]);
            Assert.Equal("{0} mods", few.Forms.English["other"]);
            Assert.Equal(Hash.Of("{0} mod"), items.Single(i => i.Key == "Mods_one").En);
            Assert.DoesNotContain(items, i => i.Key == "Mods_other");

            var zh = Todo.For(root, "zh-CN", "Mods");
            Assert.Equal(["Mods_other"], zh.Select(i => i.Key));
        }
        finally { Clean(root); }
    }

    [Fact]
    public void The_work_file_round_trips_as_camelCase()
    {
        var root = Root();
        var stub = Path.Combine(root, "work.json");
        try
        {
            var items = Todo.For(root, "ru-RU", "Mods");
            Todo.WriteStub(items, stub);
            var raw = File.ReadAllText(stub);
            foreach (var k in new[] { "\"items\"", "\"catalog\"", "\"key\"", "\"english\"", "\"en\"", "\"context\"", "\"forms\"", "\"text\"" })
                Assert.Contains(k, raw);
            foreach (var k in new[] { "\"Items\"", "\"Catalog\"", "\"Key\"", "\"English\"", "\"En\"", "\"Context\"", "\"Forms\"", "\"Text\"" })
                Assert.DoesNotContain(k, raw);
            using var doc = JsonDocument.Parse(raw);
            var arr = doc.RootElement.GetProperty("items");
            Assert.Equal(items.Count, arr.GetArrayLength());
            Assert.Equal("", arr[0].GetProperty("text").GetString());
            Assert.Equal(items[0].Key, arr[0].GetProperty("key").GetString());
            Assert.Equal("Core", arr[0].GetProperty("catalog").GetString());
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Context_points_at_the_xaml_element_and_the_code_line()
    {
        var root = Root();
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "src", "ModManager.App"));
            File.WriteAllText(Path.Combine(root, "src", "ModManager.App", "MainWindow.xaml"),
                "<Page>\n  <TextBox x:Uid=\"MainSearch\" Text=\"\" />\n</Page>\n");
            File.WriteAllText(Path.Combine(root, "src", "ModManager.App", "Thing.cs"),
                "class T {\n  var a = Loc.Get(\"Settings_Backdrop\");\n}\n");
            var items = Todo.For(root, De);
            var ctx = items.Single(i => i.Key == "MainSearch.Header").Context;
            Assert.Single(ctx);
            Assert.Contains("MainWindow.xaml", ctx[0]);
            Assert.Contains("TextBox", ctx[0]);
            Assert.Contains("Header", ctx[0]);
            var code = items.Single(i => i.Key == "Settings_Backdrop").Context;
            Assert.Single(code);
            Assert.Contains("Thing.cs:2", code[0]);
            Assert.Empty(items.Single(i => i.Key == "Core_One").Context);
        }
        finally { Clean(root); }
    }

    [Fact]
    public void A_ru_few_and_many_item_carries_its_familys_context()
    {
        var root = Root();
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "src", "ModManager.Core"));
            File.WriteAllText(Path.Combine(root, "src", "ModManager.Core", "Thing.cs"),
                "class T {\n  var a = CoreText.Plural(\"Mods\", n);\n}\n");
            var items = Todo.For(root, "ru-RU");
            var one = items.Single(i => i.Key == "Mods_one").Context;
            Assert.NotEmpty(one);
            Assert.Equal(one, items.Single(i => i.Key == "Mods_few").Context);
            Assert.Equal(one, items.Single(i => i.Key == "Mods_many").Context);
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Merge_keeps_existing_entries()
    {
        var root = Root();
        var stub = Path.Combine(root, "work.json");
        try
        {
            L10nFixture.Complete(root, Cat.App, De, [("Settings_Backdrop", "Backdrop", "Hintergrund")]);
            Todo.WriteStub(Todo.For(root, De, "MainSearch").Where(i => i.Key == "MainSearch.Header").ToList(), stub);
            File.WriteAllText(stub, File.ReadAllText(stub).Replace("\"text\": \"\"", "\"text\": \"Suche\""));

            var r = Merge.Into(root, De, stub);
            Assert.Equal(1, r.Merged);
            var file = CatalogFile.Load(Paths.Json(root, De, Cat.App));
            Assert.Equal(2, file.Entries.Count);
            Assert.Equal("Hintergrund", file.Entries["Settings_Backdrop"].Text);
            Assert.Equal("Suche", file.Entries["MainSearch.Header"].Text);
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Editing_English_other_marks_every_ru_category_stale()
    {
        // The rule: ru _few and _many answer English's _other, so they go stale with it. _one answers English's _one and stays fresh.
        var root = Root();
        try
        {
            L10nFixture.Complete(root, Cat.Core, "ru-RU",
                [("Core_One", "One", "x"), ("Mods_one", "{0} mod", "a"), ("Mods_few", "{0} mods", "b"), ("Mods_many", "{0} mods", "c")]);
            Assert.Empty(Todo.For(root, "ru-RU", "Mods"));

            var path = Paths.English(root, Cat.Core);
            File.WriteAllText(path, File.ReadAllText(path).Replace("<value>{0} mods</value>", "<value>{0} many mods</value>"));
            var items = Todo.For(root, "ru-RU", "Mods");
            Assert.Equal(["Mods_few", "Mods_many"], items.Select(i => i.Key).Order(StringComparer.Ordinal));
            Assert.All(items, i => { Assert.Equal("stale", i.Status); Assert.Equal(Hash.Of("{0} many mods"), i.En); });
        }
        finally { Clean(root); }
    }

    [Fact]
    public void Context_returns_at_most_two_locations()
    {
        var root = Root();
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "src", "ModManager.App"));
            File.WriteAllText(Path.Combine(root, "src", "ModManager.App", "Uses.cs"),
                "var a = Loc.Get(\"Settings_Backdrop\");\nvar b = Loc.Get(\"Settings_Backdrop\");\nvar c = Loc.Get(\"Settings_Backdrop\");\n");
            var ctx = Todo.For(root, De, "Settings").Single().Context;
            Assert.Equal(2, ctx.Count);
        }
        finally { Clean(root); }
    }
}
