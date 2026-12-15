using System.Globalization;
using ModManager.Core.Text;
using L10nCatalog = L10n.Catalog;
using L10nFile = L10n.CatalogFile;
using L10nPaths = L10n.Paths;

namespace ModManager.Tests.Text;

// L6d: under ru-RU, Core reads its sentences from the Russian table, and a plural picks the Russian form
// (one / few / many) by the Russian rule, not English's one / other.
public class RussianReadsTheTableTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static readonly Lazy<L10nFile> Core =
        new(() => L10nFile.Load(L10nPaths.Json(RepoRoot(), "ru-RU", L10nCatalog.Core)));

    [Theory]
    [InlineData("SafeClear_CloseGame")]
    [InlineData("RestorePoint_AlreadyExists")]
    [InlineData("Remainder_BaseFileRow")]
    [InlineData("Sheet_StillInPlace_Heading")]
    [InlineData("StateStrip_BackupAction")]
    [InlineData("Scanner_DisableFailed")]
    [InlineData("LoadOrder_AlreadyExists")]
    [InlineData("Engine_ChecksumAfterCopyBack")]
    [InlineData("PatchDay_BringBack")]
    [InlineData("LibraryCheck_LaunchStale")]
    [InlineData("DirectInject_AlreadyBack")]
    [InlineData("Identify_DoneAdopted")]
    [InlineData("KnownGood_GameUpdated")]
    public void A_core_key_reads_Russian(string key)
    {
        using var _ = new UiCultureScope("ru-RU");
        var russian = Core.Value.Entries[key].Text;
        Assert.Equal(russian, CoreText.Get(key));
        Assert.NotEqual(CoreText.Get(key), Invariant(() => CoreText.Get(key)));
    }

    [Theory]
    [InlineData(1, "one")]
    [InlineData(2, "few")]
    [InlineData(5, "many")]
    [InlineData(11, "many")]
    [InlineData(21, "one")]
    [InlineData(22, "few")]
    public void A_plural_key_reads_the_Russian_form(long n, string expected)
    {
        using var _ = new UiCultureScope("ru-RU");
        var category = Plurals.Category(CultureInfo.GetCultureInfo("ru-RU"), n);
        Assert.Equal(expected, category);
        var form = Core.Value.Entries["CoreText_ProbeCount_" + category].Text;
        Assert.Equal(string.Format(CultureInfo.CurrentCulture, form, n), CoreText.Plural("CoreText_ProbeCount", n, n));
    }

    private static string Invariant(Func<string> read)
    {
        using var _ = new UiCultureScope("");
        return read();
    }
}
