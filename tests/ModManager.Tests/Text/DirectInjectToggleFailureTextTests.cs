using System.Security.AccessControl;
using System.Security.Principal;
using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English a person reads when DirectInject's turn-off or turn-on fails partway, pinned in full before those
/// sentences moved into the table (L2 PR 2b, Task 5), then proved to read it. Each pin passed against the literals; none
/// may change to pass.
///
/// <para>A real failure drives each branch. The entry that cannot move is held open (FileShare.None). What cannot move
/// BACK is made unmovable by denying the destination folder the right to take a new file, so the rollback itself fails
/// and the entries are stranded. The deny rule is lifted in a finally so the fixture can be deleted.</para></summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public class DirectInjectToggleFailureTextTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-di-fail-");
    private string Play => Path.Combine(_root, "Game");
    private string Holding => Path.Combine(_root, "holding");
    private string Dir(string modName) => Path.Combine(Holding, EnginePresets.Slugify(modName));

    public DirectInjectToggleFailureTextTests() => Directory.CreateDirectory(Play);
    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    private static DirectInjectMod Pack(params string[] entries) => new("Pack", "tweak", entries[0], entries);

    private void Live(params string[] names) { foreach (var n in names) File.WriteAllText(Path.Combine(Play, n), n); }

    /// <summary>Deny the current user the right to put a new file in <paramref name="folder"/>, until disposed.</summary>
    private sealed class NoNewFiles : IDisposable
    {
        private readonly DirectoryInfo _dir;
        private readonly FileSystemAccessRule _rule;
        public NoNewFiles(string folder)
        {
            _dir = new DirectoryInfo(folder);
            _rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.CreateFiles,
                InheritanceFlags.None, PropagationFlags.None, AccessControlType.Deny);
            var sec = _dir.GetAccessControl();
            sec.AddAccessRule(_rule);
            _dir.SetAccessControl(sec);
        }
        public void Dispose()
        {
            var sec = _dir.GetAccessControl();
            sec.RemoveAccessRule(_rule);
            _dir.SetAccessControl(sec);
        }
    }

    private static IDisposable? Deny(bool on, string folder)
        => on ? new NoNewFiles(folder) : null; // windows-only test project in practice: the launcher targets Windows

    // ---------- turn off ----------

    private static string DisableHead(string inner) => $"Couldn't disable \"Pack\" ({inner}) — is the game running?";

    private InvalidOperationException DisableFails(int stranded)
    {
        var entries = Enumerable.Range(0, stranded).Select(i => $"m{i}.asi").Append("zlocked.asi").ToArray();
        Live(entries);
        using var hold = new FileStream(Path.Combine(Play, "zlocked.asi"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var _ = Deny(stranded > 0, Play);
        return Assert.ThrowsAny<InvalidOperationException>(() => DirectInject.Disable(Play, Holding, Pack(entries)));
    }

    [Fact]
    public void Disable_failure_with_nothing_stranded_says_nothing_was_left_moved()
    {
        var ex = DisableFails(0);

        Assert.Equal(DisableHead(ex.InnerException!.Message) + " Nothing was left moved.", ex.Message);
        Assert.IsType<IOException>(ex.InnerException);
    }

    [Fact]
    public void Disable_failure_with_one_stranded_names_it_in_the_singular()
    {
        var ex = DisableFails(1);

        Assert.Equal(DisableHead(ex.InnerException!.Message)
            + $" \"m0.asi\" could not be moved back, is held in {Dir("Pack")}, and shows as turned off.", ex.Message);
    }

    [Fact]
    public void Disable_failure_with_two_stranded_names_them_in_the_plural()
    {
        var ex = DisableFails(2);

        Assert.Equal(DisableHead(ex.InnerException!.Message)
            + $" \"m0.asi\", \"m1.asi\" could not be moved back, are held in {Dir("Pack")}, and show as turned off.", ex.Message);
    }

    // ---------- turn on ----------

    private static string EnableHead(string inner) => $"Couldn't turn \"Pack\" back on ({inner}) — is the game running?";

    private InvalidOperationException EnableFails(int stranded)
    {
        var entries = Enumerable.Range(0, stranded).Select(i => $"m{i}.asi").Append("zlocked.asi").ToArray();
        Live(entries);
        DirectInject.Disable(Play, Holding, Pack(entries));
        using var hold = new FileStream(Path.Combine(Dir("Pack"), "zlocked.asi"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var _ = Deny(stranded > 0, Dir("Pack"));
        return Assert.ThrowsAny<InvalidOperationException>(() => DirectInject.Enable(Play, Holding, "Pack"));
    }

    [Fact]
    public void Enable_failure_with_nothing_stranded_says_it_is_still_turned_off()
    {
        var ex = EnableFails(0);

        Assert.Equal(EnableHead(ex.InnerException!.Message) + " It is still turned off.", ex.Message);
        Assert.IsType<IOException>(ex.InnerException);
    }

    [Fact]
    public void Enable_failure_with_one_stranded_names_it_in_the_singular()
    {
        var ex = EnableFails(1);

        Assert.Equal(EnableHead(ex.InnerException!.Message)
            + " \"m0.asi\" could not be moved back to holding and is in the game folder.", ex.Message);
    }

    [Fact]
    public void Enable_failure_with_two_stranded_names_them_in_the_plural()
    {
        var ex = EnableFails(2);

        Assert.Equal(EnableHead(ex.InnerException!.Message)
            + " \"m0.asi\", \"m1.asi\" could not be moved back to holding and are in the game folder.", ex.Message);
    }

    // ---------- they read the table, and log English ----------

    [Theory]
    [InlineData(0, "DirectInject_DisableFailedClean")]
    [InlineData(1, "DirectInject_DisableFailedStranded")]
    [InlineData(2, "DirectInject_DisableFailedStranded")]
    public void Disable_failures_read_the_table_and_log_English(int stranded, string key)
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var ex = DisableFails(stranded);

        Assert.StartsWith("[Couldn't disable \"Pack\" (", ex.Message);
        Assert.StartsWith("Couldn't disable \"Pack\" (", CoreTextLog.English(ex));
        Assert.DoesNotContain("[", CoreTextLog.English(ex));
        Assert.Equal(key + (stranded switch { 0 => "", 1 => "_one", _ => "_other" }), Assert.IsAssignableFrom<ICoreText>(ex).TextKey);
        Assert.IsType<IOException>(ex.InnerException);
    }

    [Theory]
    [InlineData(0, "DirectInject_EnableFailedClean")]
    [InlineData(1, "DirectInject_EnableFailedStranded")]
    [InlineData(2, "DirectInject_EnableFailedStranded")]
    public void Enable_failures_read_the_table_and_log_English(int stranded, string key)
    {
        using var _c = new UiCultureScope("de-DE");
        using var _t = CoreText.UseTable(new PseudoTable());

        var ex = EnableFails(stranded);

        Assert.StartsWith("[Couldn't turn \"Pack\" back on (", ex.Message);
        Assert.StartsWith("Couldn't turn \"Pack\" back on (", CoreTextLog.English(ex));
        Assert.DoesNotContain("[", CoreTextLog.English(ex));
        Assert.Equal(key + (stranded switch { 0 => "", 1 => "_one", _ => "_other" }), Assert.IsAssignableFrom<ICoreText>(ex).TextKey);
    }

    // A table whose language has a distinct "few": proves the real count (not 1 or 2) reaches the plural rule.
    private sealed class FewTable : ITextTable
    {
        public bool HasCulture(System.Globalization.CultureInfo culture) => culture.TwoLetterISOLanguageName == "ru";
        public string? Get(string key, System.Globalization.CultureInfo culture)
            => key.Contains("FailedStranded_") ? key.Split('_')[^1].ToUpperInvariant() + " {0}"
             : CoreText.DefaultTable.Get(key, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public void The_disable_sentence_passes_the_real_count_to_the_plural_rule()
    {
        using var _c = new UiCultureScope("ru-RU");
        using var _t = CoreText.UseTable(new FewTable());

        Assert.Equal("FEW 3", DisableFails(3).Message);
    }

    [Fact]
    public void The_enable_sentence_passes_the_real_count_to_the_plural_rule()
    {
        using var _c = new UiCultureScope("ru-RU");
        using var _t = CoreText.UseTable(new FewTable());

        Assert.Equal("FEW 3", EnableFails(3).Message);
    }
}
