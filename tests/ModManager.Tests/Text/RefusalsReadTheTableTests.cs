using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table each refusal comes back wrapped: proof it reads CoreStrings, not a literal. The
/// log line, by contrast, is the unwrapped English.</summary>
public class RefusalsReadTheTableTests
{
    [Fact]
    public void Every_fixed_remedy_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal("[a file is in use — close the game (and any mod tools), then try again.]",
            ErrorRemedy.Describe(new IOException("x", unchecked((int)0x80070020))));
        Assert.Equal("[the disk is full — free some space, then try again.]",
            ErrorRemedy.Describe(new IOException("x", unchecked((int)0x80070070))));
        Assert.StartsWith("[Windows denied permission", ErrorRemedy.Describe(new UnauthorizedAccessException("x")));
        Assert.StartsWith("[a file the launcher expected is missing", ErrorRemedy.Describe(new FileNotFoundException("x")));
    }

    [Fact]
    public void The_action_join_and_the_generic_suffix_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");

        Assert.Equal("[Couldn't toggle X — [the disk is full — free some space, then try again.]]",
            ErrorRemedy.Describe(new IOException("x", unchecked((int)0x80070070)), "Couldn't toggle X"));
        Assert.Equal("[Odd. [If it keeps happening, try again after a Refresh.]]",
            ErrorRemedy.Describe(new InvalidOperationException("Odd")));
        // A keyed exception reads as its own message in the UI language, then the same suffix. (The wrapper's ]
        // is not sentence punctuation, so Sentence adds its period after it: an artifact of the pseudo table only.)
        foreach (var keyed in new Exception[]
                 { new CoreUserException("CoreText_ProbeError", ["x"]), new CoreInvalidOperationException("CoreText_ProbeError", ["x"]) })
        {
            var text = ErrorRemedy.Describe(keyed);
            Assert.StartsWith("[[Couldn't probe x.]", text);
            Assert.EndsWith(" [If it keeps happening, try again after a Refresh.]]", text);
        }
    }

    [Fact]
    public void The_anti_cheat_refusals_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var dir = TestSupport.TempDir("refusal-table-");
        File.WriteAllText(Path.Combine(dir, "real.exe"), "GAME");

        var ex = Assert.ThrowsAny<InvalidOperationException>(() => AntiCheat.Disable(dir, "boot.exe", "real.exe"));
        Assert.Equal("[Couldn't find boot.exe.]", ex.Message);
        Assert.Equal("Couldn't find boot.exe.", CoreTextLog.English(ex));   // the log stays English
    }

    [WindowsFact]
    public void The_failed_anti_cheat_swap_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var dir = TestSupport.TempDir("refusal-table-");
        File.WriteAllText(Path.Combine(dir, "boot.exe"), "EAC");
        File.WriteAllText(Path.Combine(dir, "real.exe"), "GAME");

        using var lockedOpen = new FileStream(Path.Combine(dir, "real.exe"), FileMode.Open, FileAccess.Read, FileShare.None);
        var ex = Assert.ThrowsAny<InvalidOperationException>(() => AntiCheat.Disable(dir, "boot.exe", "real.exe"));
        Assert.StartsWith("[Couldn't disable anti-cheat (", ex.Message);
        Assert.EndsWith(") — is the game running?]", ex.Message);
    }

    [Fact]
    public void The_holding_name_refusal_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(
            "[626 can't turn \"Foo.\" off: its name is too long to hold safely. Rename the file and try again. Nothing was moved.]",
            HoldingName.TooLongMessage("Foo."));
    }

    [Fact]
    public void The_safe_move_refusals_read_the_table_and_keep_their_io_type()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var root = TestSupport.TempDir("refusal-table-");
        var src = Path.Combine(root, "a.log");
        File.WriteAllText(src, "LINE1");
        var dest = Path.Combine(root, "held", "a.log");

        SafeMove.FallbackStepForTests = (step, path) => { if (step == "delete" && path == src) File.AppendAllText(src, "+2"); };
        try
        {
            var ex = Assert.ThrowsAny<IOException>(() => SafeMove.MoveByCopy(src, dest));
            Assert.Equal($"[\"{src}\" changed after it was copied, so it was not deleted. Nothing was moved.]", ex.Message);
            Assert.Equal($"\"{src}\" changed after it was copied, so it was not deleted. Nothing was moved.", CoreTextLog.English(ex));
        }
        finally { SafeMove.FallbackStepForTests = null; }

        var taken = Path.Combine(root, "taken");
        Directory.CreateDirectory(taken);
        var exists = Assert.ThrowsAny<IOException>(() => SafeMove.MoveByCopy(src, taken));
        Assert.Equal($"[Couldn't move \"{src}\": \"{taken}\" already exists. Nothing was copied.]", exists.Message);
    }

    [Fact]
    public void A_move_that_cannot_be_put_back_reads_the_table_keeps_its_cause_and_its_hresult_path()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var root = TestSupport.TempDir("refusal-table-");
        var src = Path.Combine(root, "src");
        Directory.CreateDirectory(Path.Combine(src, "inner"));
        File.WriteAllBytes(Path.Combine(src, "a-first.bin"), [1]);
        File.WriteAllText(Path.Combine(src, "inner", "mid.txt"), "MID");
        File.WriteAllBytes(Path.Combine(src, "z-last.bin"), [9]);
        var dest = Path.Combine(root, "dest");
        var mid = Path.Combine(src, "inner", "mid.txt");
        var last = Path.Combine(src, "z-last.bin");

        SafeMove.FallbackStepForTests = (step, path) =>
        {
            if (step == "delete" && path == mid) File.AppendAllText(mid, "+2");
            if (step == "restore") File.AppendAllText(last, "X");
        };
        try
        {
            var ex = Assert.ThrowsAny<IOException>(() => SafeMove.MoveByCopy(src, dest));
            Assert.Equal($"[Moving \"{src}\" failed partway and it could not be put back, so the original is incomplete. "
                + $"The full copy is kept at \"{dest}\".]", ex.Message);
            Assert.IsAssignableFrom<IOException>(ex.InnerException);
        }
        finally { SafeMove.FallbackStepForTests = null; }
    }

    [Fact]
    public void A_sharing_violation_still_surfaces_as_the_original_through_the_dispatch_rethrow()
    {
        var root = TestSupport.TempDir("refusal-table-");
        var src = Path.Combine(root, "src");
        Directory.CreateDirectory(src);
        File.WriteAllBytes(Path.Combine(src, "a.bin"), [1]);
        var dest = Path.Combine(root, "dest");
        var shared = new IOException("locked", SafeMove.HrSharingViolation);

        SafeMove.FallbackStepForTests = (step, path) => { if (step == "delete") throw shared; };
        try
        {
            var ex = Assert.ThrowsAny<IOException>(() => SafeMove.MoveByCopy(src, dest));
            Assert.Same(shared, ex);
            Assert.Equal(SafeMove.HrSharingViolation, ex.HResult);
        }
        finally { SafeMove.FallbackStepForTests = null; }
    }
}
