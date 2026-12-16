using System.IO;
using ModManager.App.Services;

namespace ModManager.App.NexusValidate.Tests;

public class AppSettingsLanguageTests
{
    [Fact]
    public void Language_round_trips_as_camelCase_and_null_means_follow_windows()
    {
        // A temp file, never the real %APPDATA% app-settings.json.
        var dir = Path.Combine(Path.GetTempPath(), "l8a-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "app-settings.json");
        try
        {
            File.WriteAllText(path, """{ "closeToTray": true }""");
            using (var svc = new AppSettingsService(path))
            {
                Assert.Null(svc.Language);
                svc.SetLanguage("de-DE");
            }
            // WriteKey writes compact JSON: no space after the colon.
            var json = File.ReadAllText(path);
            Assert.Contains("\"language\"", json);
            Assert.DoesNotContain("\"Language\"", json);
            Assert.Contains("\"closeToTray\":true", json);

            using (var svc = new AppSettingsService(path))
            {
                Assert.Equal("de-DE", svc.Language);
                svc.SetLanguage(null);
            }
            Assert.Contains("\"language\":null", File.ReadAllText(path));
            using (var svc = new AppSettingsService(path)) Assert.Null(svc.Language);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
