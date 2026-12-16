using System.Text.RegularExpressions;
using ModManager.Core;

namespace ModManager.Tests.Text;

/// <summary>The grouping is an id; its label is read from the table when shown (L8a). A label used as identity matched
/// nothing after a language change.</summary>
public class ModGroupingLabelsTests
{
    private static readonly string[] Keys = ["MainVm_GroupBySource", "MainVm_GroupByClass", "MainVm_GroupByCategory"];

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void The_grouping_ids_are_source_class_category_in_that_order()
        => Assert.Equal([ModGrouping.Source, ModGrouping.Class, ModGrouping.Category], Enum.GetValues<ModGrouping>());

    [Fact]
    public void Every_culture_names_the_three_groupings_apart()
    {
        foreach (var (culture, table) in Catalogs.AppCultures(RepoRoot()))
        {
            var labels = Keys.Select(k => table[k]).ToList();
            Assert.True(labels.Distinct(StringComparer.Ordinal).Count() == 3, $"{culture} names two groupings alike");
        }
    }

    [Fact]
    public void The_view_model_compares_the_id_never_the_label()
    {
        var vm = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "ViewModels", "MainViewModel.cs"));
        Assert.DoesNotMatch(new Regex(@"==\s*Loc\.Get\(""MainVm_GroupBy"), vm);
        foreach (var (id, key) in new[] { ("Source", Keys[0]), ("Class", Keys[1]), ("Category", Keys[2]) })
            Assert.Contains($"ModGrouping.{id} => Loc.Get(\"{key}\")", vm);
    }
}
