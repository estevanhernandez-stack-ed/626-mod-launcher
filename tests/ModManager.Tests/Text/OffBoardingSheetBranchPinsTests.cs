using ModManager.Core.RestorePoints;

namespace ModManager.Tests.Text;

/// <summary>The sheet branches the 12-fixture golden does not reach, pinned in today's English before L2 PR 3a moves
/// them into the table: the TurnedOffCount fallback (the data-folder path when no lane count is set, which
/// Hydrate never produces), the singular and plural of every counted sentence, and the full assembled English of the
/// sentences the code built from pieces. A red here is a conversion bug.</summary>
public class OffBoardingSheetBranchPinsTests
{
    private static OffBoardingReport Report(int saveBackups = 0, int turnedOff = 0, int inData = 0, int proxies = 0,
        int inConfig = 0, int copied = 0, string? held = null, int moved = 0, string name = "Pin Game")
        => new(name, @"D:\rp", Array.Empty<string>(), Array.Empty<string>(), Array.Empty<OffBoardingModLine>(),
            Array.Empty<OffBoardingOwnedMod>(), SaveBackupCount: saveBackups, TurnedOffCount: turnedOff,
            HeldInDataDir: held, InDataFolder: inData, Proxies: proxies, InConfig: inConfig,
            CopiedToRestorePoint: copied, RemainderMoved: moved);

    private static string Lines(OffBoardingReport r) => OffBoardingSheet.Render(r).Replace("\r\n", "\n");

    /// <summary>From the heading to the blank line that ends the section.</summary>
    private static string Section(string sheet, string heading)
    {
        var start = sheet.IndexOf(heading + "\n", StringComparison.Ordinal);
        Assert.True(start >= 0, heading);
        var end = sheet.IndexOf("\n\n", start, StringComparison.Ordinal);
        return sheet[start..end];
    }

    [Fact]
    public void The_title_is_underlined_to_its_own_length()
    {
        var head = Lines(Report(name: "Pin Game")).Split('\n');
        Assert.Equal("How to launch Pin Game after resetting 626 Mod Launcher", head[0]);
        Assert.Equal(new string('=', head[0].Length), head[1]);
        Assert.Equal(55, head[1].Length);
        Assert.Equal("Your mods are preserved. The full setup is saved in your restore point:", head[2]);
        Assert.Equal(@"  D:\rp", head[3]);
    }

    [Fact]
    public void The_turned_off_count_fallback_holds_every_mod_in_the_data_folder()
    {
        // No lane counts: all of them count as held in the data folder, and nothing is copied.
        Assert.Equal(
            "MODS TURNED OFF\n"
            + "  626 turned off 2 mods.\n"
            + "  2 held in its data folder:\n"
            + @"    D:\626\data\pin" + "\n"
            + "  Keep that folder until you restore: it is where they are.\n"
            + "  Restoring this setup turns exactly those 2 back on.",
            Section(Lines(Report(turnedOff: 2, held: @"D:\626\data\pin")), "MODS TURNED OFF"));

        Assert.Equal(
            "MODS TURNED OFF\n"
            + "  626 turned off 1 mod.\n"
            + "  1 held in its data folder:\n"
            + "  A copy of it is saved in your restore point too, so restoring works from that folder or, if it's gone, from the restore point.\n"
            + "  Restoring this setup turns exactly that 1 back on.",
            Section(Lines(Report(turnedOff: 1, copied: 5)), "MODS TURNED OFF"));
    }

    [Fact]
    public void The_copy_sentence_has_four_branches()
    {
        var all = Section(Lines(Report(turnedOff: 3, inData: 3, copied: 3)), "MODS TURNED OFF");
        Assert.Contains("\n  A copy of each of them is saved in your restore point too, so restoring works from that folder or, if it's gone, from the restore point.\n", all + "\n");
        var some = Section(Lines(Report(turnedOff: 3, inData: 3, copied: 1)), "MODS TURNED OFF");
        Assert.Contains("\n  A copy of 1 of them is saved in your restore point. Keep that folder until you restore: it is the only copy of the other 2.\n", some + "\n");
        var none = Section(Lines(Report(turnedOff: 3, inData: 3)), "MODS TURNED OFF");
        Assert.Contains("\n  Keep that folder until you restore: it is where they are.\n", none + "\n");
        var one = Section(Lines(Report(turnedOff: 1, inData: 1, copied: 1)), "MODS TURNED OFF");
        Assert.Contains("\n  A copy of it is saved in your restore point too, so restoring works from that folder or, if it's gone, from the restore point.\n", one + "\n");
    }

    [Fact]
    public void The_lane_lines_say_singular_and_plural()
    {
        var one = Section(Lines(Report(turnedOff: 2, inData: 0, proxies: 1, inConfig: 1)), "MODS TURNED OFF");
        Assert.Contains("\n  1 loader DLL stepped aside into the game's _626\\vanilla-proxy folder.\n", one + "\n");
        Assert.Contains("\n  1 switched off in Mod Engine 2's config.\n", one + "\n");
        Assert.Contains("\n  Restoring this setup turns exactly those 2 back on.", one);
        var many = Section(Lines(Report(turnedOff: 2, proxies: 2)), "MODS TURNED OFF");
        Assert.Contains("\n  2 loader DLLs stepped aside into the game's _626\\vanilla-proxy folder.\n", many + "\n");
    }

    [Fact]
    public void Save_backups_keep_the_wording_they_have_today_even_where_it_reads_wrong()
    {
        // "are" for a single backup is an existing grammar slip. The English stays byte-identical; the copy is not fixed here.
        Assert.Contains("\n  Plus 1 save backup the launcher made are preserved in your restore point.\n", Lines(Report(saveBackups: 1)));
        Assert.Contains("\n  Plus 2 save backups the launcher made are preserved in your restore point.\n", Lines(Report(saveBackups: 2)));
        Assert.DoesNotContain("Plus 0", Lines(Report()));
    }

    [Fact]
    public void The_moved_files_sentence_is_one_sentence_in_two_numbers()
    {
        Assert.Equal(
            "ALSO MOVED TO YOUR RESTORE POINT\n"
            + "  1 other file in the game's mod folders (loose scripts, plugins, sidecars no mod row claims) was moved into your restore point. Restoring puts it back.",
            Section(Lines(Report(moved: 1)), "ALSO MOVED TO YOUR RESTORE POINT"));
        Assert.Equal(
            "ALSO MOVED TO YOUR RESTORE POINT\n"
            + "  4 other files in the game's mod folders (loose scripts, plugins, sidecars no mod row claims) were moved into your restore point. Restoring puts them back.",
            Section(Lines(Report(moved: 4)), "ALSO MOVED TO YOUR RESTORE POINT"));
    }

    [Fact]
    public void The_framework_and_mod_lines_assemble_to_their_full_English()
    {
        var r = Report() with
        {
            Frameworks = ["Elden Mod Loader (by TechieW)", "UE4SS (by Okaetsu)"],
            Mods =
            [
                new("A", "https://x/a", "fingerprint", "2026-03-04"), new("B", "https://x/b", "nameSearch", null),
                new("C", null, null, null), new("D", "https://x/d", "md5", null, StateNote: "a note"),
            ],
            OwnedMods = [new("Tool A", "Vortex"), new("Tool B", "vortex")],
        };
        Assert.Equal(
            "WHAT'S STILL INSTALLED\n"
            + "  Frameworks:  Elden Mod Loader (by TechieW), UE4SS (by Okaetsu)\n"
            + "  Mods (4):\n"
            + "    A — source: https://x/a   (installed 2026-03-04)\n"
            + "    B — likely source: https://x/b\n"
            + "    C — source not recorded — sideloaded; you'll need to find it again\n"
            + "    D — source: https://x/d — a note\n"
            + "  Managed by Vortex (2): Tool A, Tool B — clean these up in Vortex.",
            Section(Lines(r), "WHAT'S STILL INSTALLED"));
        Assert.Contains("  Frameworks:  (none)\n", Lines(Report()));
        Assert.Contains("\nTO RESTORE THIS SETUP\n  Open 626 Mod Launcher and choose \"Restore a previous setup\", or\n  Settings -> Restore points.\n",
            Lines(Report()));
    }

    [Fact]
    public void The_kept_and_split_headings_and_group_counts_read_as_they_do_today()
    {
        var mods = new OffBoardingModLine[]
        {
            new("T", "https://x/t", "md5", null, State: OffBoardingModState.TurnedOff),
            new("S", "https://x/s", "md5", null, State: OffBoardingModState.StillActive),
            new("L", "https://x/l", "md5", null, State: OffBoardingModState.LeftAlone, StateNote: "kept"),
            new("O", "https://x/o", "md5", null, State: OffBoardingModState.AlreadyOff),
            new("N", "https://x/n", "md5", null),
        };
        var split = Lines(Report() with { Mods = mods, KeptTurnedOff = true });
        foreach (var h in new[] { "YOUR MODS", "  Turned off by 626 (restoring turns these back on) (1):",
                     "  Still active (626 left these on) (1):", "  Left alone (626 didn't touch these) (1):",
                     "  Already off before the reset (1):", "  Other mods (1):", "    L — source: https://x/l — kept" })
            Assert.Contains("\n" + h + "\n", "\n" + split);
        var kept = Lines(Report() with { Mods = [mods[4]], KeptTurnedOff = true });
        Assert.Contains("\nYOUR MODS (KEPT, TURNED OFF)\n", kept);
        Assert.Contains("\n  Mods (1), with where to find each again:\n", kept);
    }

    [Fact]
    public void A_skip_and_a_still_in_place_note_print_name_and_reason()
    {
        var r = Report() with
        {
            TurnedOffCount = 0,
            TurnOffSkips = [new ClearSkip("Stuck", "Locked.")],
            StillInPlace = [new InPlaceNote(@"mods\x", "why not")],
        };
        var sheet = Lines(r);
        Assert.Contains("MODS TURNED OFF\n  Stuck is still active: 626 couldn't turn it off. Locked.\n", sheet);
        Assert.Contains("STILL IN PLACE\n  mods\\x — why not\n", sheet);
    }
}
