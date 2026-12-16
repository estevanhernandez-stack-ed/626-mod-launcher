using ModManager.Tests.Text;
using Xunit;

public class ArgumentCountFenceTests
{
    private static readonly Dictionary<string, string> App = new()
    {
        ["A_Two"] = "{0} and {1}",
        ["A_Count_one"] = "1 file",
        ["A_Count_other"] = "{0} files in {1}",
        ["A_Silent_one"] = "A copy of it.",
        ["A_Silent_other"] = "A copy of each.",
    };
    private static readonly Dictionary<string, string> Core = new()
    {
        ["C_One"] = "Found {0}.",
        ["C_Plain_one"] = "{0} thing {1}",
        ["C_Plain_other"] = "{0} things {1}",
    };

    private static List<string> Check(string src) =>
        ArgumentCountScanner.Problems(ArgumentCountScanner.Sites("x.cs", src), App, Core);

    [Fact] public void A_matching_format_passes() => Assert.Empty(Check("""var s = Loc.Format("A_Two", a, b);"""));
    [Fact] public void A_missing_argument_fails() => Assert.Single(Check("""var s = Loc.Format("A_Two", a);"""));
    [Fact] public void An_extra_argument_fails() => Assert.Single(Check("""var s = CoreText.Format("C_One", a, b);"""));
    [Fact] public void A_plural_counts_n_as_hole_zero() => Assert.Empty(Check("""var s = Loc.Plural("A_Count", n, where);"""));
    [Fact] public void A_plural_missing_its_second_argument_fails() => Assert.Single(Check("""var s = Loc.Plural("A_Count", n);"""));
    [Fact] public void A_plural_whose_forms_never_print_the_count_still_takes_it() =>
        Assert.Empty(Check("""var s = Loc.Plural("A_Silent", n);"""));
    [Fact] public void Commas_inside_strings_calls_and_lambdas_do_not_split() =>
        Assert.Empty(Check("""var s = Loc.Format("A_Two", F(x, y), $"{a}, {b}");"""));
    [Fact] public void A_forwarded_args_array_is_skipped_not_counted() =>
        Assert.Empty(Check("""string M(params object?[] args) => Loc.Format("A_Two", args);"""));
    [Fact] public void A_spread_is_skipped_not_counted() => Assert.Empty(Check("""var s = Loc.Format("A_Two", ..parts);"""));
    [Fact] public void A_keyed_exception_with_a_collection_counts_its_items() =>
        Assert.Single(Check("""throw new CoreUserException("C_One", [a, b]);"""));

    [Fact] public void Stored_text_and_finding_text_calls_are_counted()
    {
        Assert.Empty(Check("""var t = FindingText.Of("C_One", a);"""));
        Assert.Single(Check("""var t = FindingText.Of("C_One");"""));
        Assert.Single(Check("""var t = StoredText.Of("C_One", a, b);"""));
        Assert.Empty(Check("""var t = StoredText.PluralOf("C_Plain", n, a);"""));
        Assert.Single(Check("""var t = StoredText.PluralOf("C_Plain", n);"""));
    }
    [Fact] public void A_qualified_receiver_is_scanned()
    {
        Assert.Single(Check("""var s = Text.CoreText.Format("C_One");"""));
        Assert.Single(Check("""var s = ModManager.App.Loc.Plural("A_Count", n);"""));
    }
    [Fact] public void A_keyed_exception_plural_is_scanned()
    {
        Assert.Empty(Check("""throw CoreInvalidOperationException.Plural("C_Plain", n, [a], e);"""));
        Assert.Single(Check("""throw HeldCopyCollisionException.Plural("C_Plain", n, [a, b]);"""));
        Assert.Single(Check("""throw CoreInvalidOperationException.Plural("C_Plain", n, [a, b, c], e);"""));
    }

    [Fact]
    public void The_real_tree_has_no_mismatch()
    {
        var (sites, problems) = ArgumentCountScanner.RealTree();
        Assert.True(sites > 300, $"Only {sites} call sites were checked; the scanner is broken.");
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }
}
