using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English a person reads from ErrorRemedy, AntiCheat, HoldingName and SafeMove, pinned in full before
/// those sentences moved into the table. Each of these passed against the literals; none may change to pass.</summary>
public class RefusalEnglishPinsTests
{
    private const string InUse = "a file is in use — close the game (and any mod tools), then try again.";
    private const string DiskFull = "the disk is full — free some space, then try again.";
    private const string Denied = "Windows denied permission to a file. If the game folder needs elevation, run the launcher as administrator once, or check the folder isn't read-only.";
    private const string Missing = "a file the launcher expected is missing — the game or another tool may have moved it. Hit Refresh to re-scan.";
    private const string Suffix = "If it keeps happening, try again after a Refresh.";
    private const string Action = "Couldn't toggle Faster Ships";

    private static IOException Sharing() => new("locked", unchecked((int)0x80070020));
    private static IOException Lock() => new("locked", unchecked((int)0x80070021));
    private static IOException Full() => new("full", unchecked((int)0x80070070));
    private static IOException HandleFull() => new("full", unchecked((int)0x80070027));

    [Fact]
    public void A_file_in_use_reads_the_same_with_and_without_an_action()
    {
        Assert.Equal(InUse, ErrorRemedy.Describe(Sharing()));
        Assert.Equal(InUse, ErrorRemedy.Describe(Lock()));
        Assert.Equal($"{Action} — {InUse}", ErrorRemedy.Describe(Sharing(), Action));
        Assert.Equal(InUse, ErrorRemedy.Describe(new IOException("The process cannot access the file because it is being used by another process.")));
    }

    [Fact]
    public void A_full_disk_reads_the_same_with_and_without_an_action()
    {
        Assert.Equal(DiskFull, ErrorRemedy.Describe(Full()));
        Assert.Equal(DiskFull, ErrorRemedy.Describe(HandleFull()));
        Assert.Equal($"{Action} — {DiskFull}", ErrorRemedy.Describe(Full(), Action));
        Assert.Equal(DiskFull, ErrorRemedy.Describe(new IOException("There is not enough space on the disk.")));
    }

    [Fact]
    public void A_denied_file_reads_the_same_with_and_without_an_action()
    {
        Assert.Equal(Denied, ErrorRemedy.Describe(new UnauthorizedAccessException("denied")));
        Assert.Equal($"{Action} — {Denied}", ErrorRemedy.Describe(new UnauthorizedAccessException("denied"), Action));
    }

    [Fact]
    public void A_missing_file_reads_the_same_with_and_without_an_action()
    {
        Assert.Equal(Missing, ErrorRemedy.Describe(new FileNotFoundException("nope")));
        Assert.Equal(Missing, ErrorRemedy.Describe(new DirectoryNotFoundException("nope")));
        Assert.Equal($"{Action} — {Missing}", ErrorRemedy.Describe(new FileNotFoundException("nope"), Action));
    }

    [Theory]
    [InlineData("Something odd", "Something odd")]
    [InlineData("Something odd.", "Something odd.")]
    [InlineData("Something odd!", "Something odd!")]
    [InlineData("Something odd?", "Something odd?")]
    [InlineData("Something odd.  ", "Something odd.  ")]
    public void An_unrecognised_failure_keeps_its_message_as_it_is_and_adds_the_next_step(string message, string sentence)
    {
        var e = new InvalidOperationException(message);
        Assert.Equal($"{sentence} {Suffix}", ErrorRemedy.Describe(e));
        Assert.Equal($"{Action} — {sentence} {Suffix}", ErrorRemedy.Describe(e, Action));
    }

    [Fact]
    public void A_blank_action_is_no_action()
    {
        Assert.Equal(DiskFull, ErrorRemedy.Describe(Full(), ""));
        Assert.Equal(DiskFull, ErrorRemedy.Describe(Full(), "   "));
        Assert.Equal(DiskFull, ErrorRemedy.Describe(Full(), null));
    }

    [Fact]
    public void A_keyed_exception_through_the_generic_branch_reads_as_a_plain_one_with_the_same_message()
    {
        var keyed = new CoreUserException("CoreText_ProbeError", ["x"]);
        var plain = new InvalidOperationException("Couldn't probe x.");
        var typed = new CoreInvalidOperationException("CoreText_ProbeError", ["x"]);

        Assert.Equal($"Couldn't probe x. {Suffix}", ErrorRemedy.Describe(keyed));
        Assert.Equal(ErrorRemedy.Describe(plain), ErrorRemedy.Describe(keyed));
        Assert.Equal(ErrorRemedy.Describe(plain), ErrorRemedy.Describe(typed));
        Assert.Equal($"{Action} — Couldn't probe x. {Suffix}", ErrorRemedy.Describe(keyed, Action));
        Assert.Equal($"{Action} — Couldn't probe x. {Suffix}", ErrorRemedy.Describe(typed, Action));
    }

    [Fact]
    public void A_whole_sentence_exception_passes_through_untouched()
    {
        var e = new BaseGameFileException("eldenring.exe", remove: false);
        Assert.Equal(e.Message, ErrorRemedy.Describe(e));
        Assert.Equal($"{Action} — {e.Message}", ErrorRemedy.Describe(e, Action));
    }

    [Fact]
    public void The_anti_cheat_refusals_read_the_same()
    {
        var dir = TestSupport.TempDir("refusal-ac-");
        File.WriteAllText(Path.Combine(dir, "real.exe"), "GAME");

        var noBoot = Assert.ThrowsAny<InvalidOperationException>(() => AntiCheat.Disable(dir, "boot.exe", "real.exe"));
        Assert.Equal("Couldn't find boot.exe.", noBoot.Message);

        File.WriteAllText(Path.Combine(dir, "boot.exe"), "EAC");
        var noReal = Assert.ThrowsAny<InvalidOperationException>(() => AntiCheat.Disable(dir, "boot.exe", "gone.exe"));
        Assert.Equal("Couldn't find gone.exe.", noReal.Message);
        Assert.Equal("EAC", File.ReadAllText(Path.Combine(dir, "boot.exe")));
    }

    [WindowsFact]
    public void A_failed_anti_cheat_swap_says_so_and_keeps_the_cause()
    {
        var dir = TestSupport.TempDir("refusal-ac-");
        File.WriteAllText(Path.Combine(dir, "boot.exe"), "EAC");
        File.WriteAllText(Path.Combine(dir, "real.exe"), "GAME");

        using (new FileStream(Path.Combine(dir, "real.exe"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var ex = Assert.ThrowsAny<InvalidOperationException>(() => AntiCheat.Disable(dir, "boot.exe", "real.exe"));
            var cause = Assert.IsAssignableFrom<IOException>(ex.InnerException);
            Assert.Equal($"Couldn't disable anti-cheat ({cause.Message}) — is the game running?", ex.Message);
        }
        Assert.Equal("EAC", File.ReadAllText(Path.Combine(dir, "boot.exe")));
    }

    [Fact]
    public void A_name_too_long_to_hold_reads_the_same()
        => Assert.Equal(
            "626 can't turn \"Foo.\" off: its name is too long to hold safely. Rename the file and try again. Nothing was moved.",
            HoldingName.TooLongMessage("Foo."));

    private static string MakeTree(string root)
    {
        var src = Path.Combine(root, "src");
        Directory.CreateDirectory(Path.Combine(src, "inner"));
        File.WriteAllBytes(Path.Combine(src, "a-first.bin"), [1, 2, 3]);
        File.WriteAllText(Path.Combine(src, "inner", "mid.txt"), "MID");
        File.WriteAllBytes(Path.Combine(src, "z-last.bin"), [9, 8, 7]);
        return src;
    }

    [Fact]
    public void A_move_onto_something_that_exists_reads_the_same()
    {
        var root = TestSupport.TempDir("refusal-sm-");
        var src = MakeTree(root);
        var dest = Path.Combine(root, "dest");
        Directory.CreateDirectory(dest);

        var ex = Assert.ThrowsAny<IOException>(() => SafeMove.MoveByCopy(src, dest));
        Assert.Equal($"Couldn't move \"{src}\": \"{dest}\" already exists. Nothing was copied.", ex.Message);
    }

    [Fact]
    public void A_file_that_changed_after_its_copy_reads_the_same()
    {
        var root = TestSupport.TempDir("refusal-sm-");
        var src = Path.Combine(root, "a.log");
        File.WriteAllText(src, "LINE1");
        var dest = Path.Combine(root, "held", "a.log");

        SafeMove.FallbackStepForTests = (step, path) => { if (step == "delete" && path == src) File.AppendAllText(src, "+2"); };
        try
        {
            var ex = Assert.ThrowsAny<IOException>(() => SafeMove.MoveByCopy(src, dest));
            Assert.Equal($"\"{src}\" changed after it was copied, so it was not deleted. Nothing was moved.", ex.Message);
        }
        finally { SafeMove.FallbackStepForTests = null; }
    }

    [Fact]
    public void A_folder_file_that_changed_after_its_copy_reads_the_same()
    {
        var root = TestSupport.TempDir("refusal-sm-");
        var src = MakeTree(root);
        var dest = Path.Combine(root, "dest");
        var mid = Path.Combine(src, "inner", "mid.txt");

        SafeMove.FallbackStepForTests = (step, path) => { if (step == "delete" && path == mid) File.AppendAllText(mid, "+2"); };
        try
        {
            var ex = Assert.ThrowsAny<IOException>(() => SafeMove.MoveByCopy(src, dest));
            Assert.Equal($"\"{mid}\" changed after it was copied, so it was not deleted. Nothing was moved.", ex.Message);
        }
        finally { SafeMove.FallbackStepForTests = null; }
    }

    [Fact]
    public void A_move_that_cannot_be_put_back_reads_the_same_and_keeps_the_cause()
    {
        var root = TestSupport.TempDir("refusal-sm-");
        var src = MakeTree(root);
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
            Assert.Equal($"Moving \"{src}\" failed partway and it could not be put back, so the original is incomplete. "
                + $"The full copy is kept at \"{dest}\".", ex.Message);
            Assert.IsAssignableFrom<IOException>(ex.InnerException);
        }
        finally { SafeMove.FallbackStepForTests = null; }
    }

    [WindowsFact]
    public void A_folder_holding_a_link_reads_the_same()
    {
        var root = TestSupport.TempDir("refusal-sm-");
        var src = MakeTree(root);
        var target = Path.Combine(root, "elsewhere");
        Directory.CreateDirectory(target);
        var link = Path.Combine(src, "inner", "link");
        var psi = new System.Diagnostics.ProcessStartInfo("cmd", $"/c mklink /J \"{link}\" \"{target}\"")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using (var p = System.Diagnostics.Process.Start(psi)!) { p.StandardError.ReadToEnd(); p.WaitForExit(); }
        Assert.True(Directory.Exists(link));
        var dest = Path.Combine(root, "dest");

        try
        {
            var ex = Assert.ThrowsAny<IOException>(() => SafeMove.MoveByCopy(src, dest));
            Assert.Equal($"Couldn't move \"{src}\": it contains a link (\"{link}\"), and 626 won't copy a link across "
                + "drives. Nothing was changed.", ex.Message);
        }
        finally { if (Directory.Exists(link)) Directory.Delete(link); }
    }
}
