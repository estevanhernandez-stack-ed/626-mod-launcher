using System.Security.Cryptography;
using L10n;

namespace ModManager.Tests.L10n;

public class CatalogFileTests
{
    [Fact]
    public void It_round_trips_as_camelCase_and_keeps_non_Latin_text_readable()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var f = new CatalogFile(1, "ru-RU", new(StringComparer.Ordinal)
                { ["Settings_Backdrop"] = new("Фон", Hash.Of("Backdrop"), null) });
            f.Save(path);
            var json = File.ReadAllText(path);
            Assert.Contains("\"schemaVersion\"", json);
            Assert.Contains("\"entries\"", json);
            Assert.DoesNotContain("\"SchemaVersion\"", json);
            Assert.Contains("Фон", json);
            var back = CatalogFile.Load(path);
            Assert.Equal("Фон", back.Entries["Settings_Backdrop"].Text);
            Assert.Equal("ru-RU", back.Culture);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Hash_is_stable_and_prefixed() =>
        Assert.Equal("sha256:" + Convert.ToHexStringLower(SHA256.HashData("Backdrop"u8)), Hash.Of("Backdrop"));
}
