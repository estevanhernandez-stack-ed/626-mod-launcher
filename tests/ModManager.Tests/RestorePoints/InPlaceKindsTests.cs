using ModManager.Core;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;

namespace ModManager.Tests.RestorePoints;

public class InPlaceKindsTests
{
    [Fact]
    public void An_old_note_runs_the_English_matchers()
    {
        Assert.True(InPlaceKinds.LeavesItOn(new InPlaceNote("a", RestorePointEngine.ReplacedGameFileNote)));
        Assert.True(InPlaceKinds.LeavesItOn(new InPlaceNote("a", RestorePointEngine.BasePakRowNote)));
        Assert.True(InPlaceKinds.LeavesItOn(new InPlaceNote("a", RestorePointEngine.BaseFileRowNote)));
        Assert.True(InPlaceKinds.LeavesItOn(new InPlaceNote("a", "x" + RestorePointEngine.UnprovenGameFileSuffix)));
        Assert.True(InPlaceKinds.LeavesItOn(new InPlaceNote("a", RestorePointEngine.CantTellRowPrefix + "x")));
        Assert.False(InPlaceKinds.LeavesItOn(new InPlaceNote("a", RestorePointEngine.LeftAlonePrefix + "x")));
    }

    [Fact]
    public void An_old_note_reads_its_left_alone_sentence_from_the_English()
    {
        var text = InPlaceKinds.LeftAloneWhy(new InPlaceNote("a", RestorePointEngine.LeftAlonePrefix + "in another tool's folder"), out var why);
        Assert.Null(text);
        Assert.Equal("in another tool's folder", why);
        InPlaceKinds.LeftAloneWhy(new InPlaceNote("a", RestorePointEngine.ReplacedGameFileNote), out var none);
        Assert.Null(none);
    }

    [Fact]
    public void A_note_with_a_key_this_build_does_not_know_is_read_by_its_English_like_an_old_note()
    {
        var n = new InPlaceNote("a", RestorePointEngine.ReplacedGameFileNote, StoredText.Of("No_Such_Key"));
        Assert.True(InPlaceKinds.LeavesItOn(n));
        Assert.Equal(InPlaceKind.ReplacedGameFile, InPlaceKinds.KindOf(n));
        var left = new InPlaceNote("a", RestorePointEngine.LeftAlonePrefix + "why", StoredText.Of("No_Such_Key"));
        Assert.Equal(InPlaceKind.LeftAlone, InPlaceKinds.KindOf(left));
        Assert.Null(InPlaceKinds.LeftAloneWhy(left, out var why));
        Assert.Equal("why", why);
    }

    [Fact]
    public void A_note_with_a_key_this_build_knows_but_does_not_classify_is_neither()
    {
        var n = new InPlaceNote("a", RestorePointEngine.ReplacedGameFileNote, StoredText.Of("Remainder_LinkNotSwept"));
        Assert.False(InPlaceKinds.LeavesItOn(n));
        Assert.Equal(InPlaceKind.Other, InPlaceKinds.KindOf(n));
        Assert.Null(InPlaceKinds.LeftAloneWhy(n, out var why));
        Assert.Null(why);
    }

    [Theory]
    [InlineData("Remainder_ReplacedGameFile", "ReplacedGameFile")]
    [InlineData("Remainder_BasePakRow", "BasePakRow")]
    [InlineData("Remainder_BaseFileRow", "BaseFileRow")]
    [InlineData("Remainder_UnprovenGameFile", "UnprovenGameFile")]
    [InlineData("Remainder_CantTellRow", "CantTellRow")]
    [InlineData("Remainder_CantTellRowLink", "CantTellRow")]
    [InlineData("Remainder_LeftAlone_ManagedBy", "LeftAlone")]
    [InlineData("Remainder_LeftAlone_DriveNoFolder", "LeftAlone")]
    [InlineData("Remainder_LeftAlone_SystemFolder_Documents", "LeftAlone")]
    [InlineData("Remainder_CantTellFolder", "Other")]
    [InlineData("Remainder_ManagedBy", "Other")]
    public void A_key_decides_the_kind_whatever_the_reason_says(string key, string kindName)
    {
        // A reason that would read as something else by its English: the key wins.
        var kind = Enum.Parse<InPlaceKind>(kindName);
        var n = new InPlaceNote("a", "something unrelated", StoredText.Of(key));
        Assert.Equal(kind, InPlaceKinds.KindOf(n));
        Assert.Equal(kind is not (InPlaceKind.Other or InPlaceKind.LeftAlone), InPlaceKinds.LeavesItOn(n));
    }

    [Fact]
    public void An_old_note_gets_the_same_kinds_by_its_English()
    {
        Assert.Equal(InPlaceKind.ReplacedGameFile, InPlaceKinds.KindOf(new InPlaceNote("a", RestorePointEngine.ReplacedGameFileNote)));
        Assert.Equal(InPlaceKind.BasePakRow, InPlaceKinds.KindOf(new InPlaceNote("a", RestorePointEngine.BasePakRowNote)));
        Assert.Equal(InPlaceKind.BaseFileRow, InPlaceKinds.KindOf(new InPlaceNote("a", RestorePointEngine.BaseFileRowNote)));
        Assert.Equal(InPlaceKind.UnprovenGameFile, InPlaceKinds.KindOf(new InPlaceNote("a", "x" + RestorePointEngine.UnprovenGameFileSuffix)));
        Assert.Equal(InPlaceKind.CantTellRow, InPlaceKinds.KindOf(new InPlaceNote("a", RestorePointEngine.CantTellRowPrefix + "x")));
        Assert.Equal(InPlaceKind.LeftAlone, InPlaceKinds.KindOf(new InPlaceNote("a", RestorePointEngine.LeftAlonePrefix + "x")));
        Assert.Equal(InPlaceKind.Other, InPlaceKinds.KindOf(new InPlaceNote("a", "anything else")));
    }

    [Fact]
    public void A_left_alone_note_with_a_key_hands_back_its_text_and_the_English_after_the_prefix()
    {
        var t = StoredText.Of("Remainder_LeftAlone_ManagedBy", "vortex");
        var n = new InPlaceNote("a", RestorePointEngine.LeftAlonePrefix + t.English(), t);
        Assert.Same(t, InPlaceKinds.LeftAloneWhy(n, out var why));
        Assert.Equal("managed by vortex — 626 didn't touch it", why);
    }

    [Fact]
    public void The_sheet_line_carries_the_text_of_the_left_alone_why_to_whoever_prints_it()
    {
        var t = StoredText.Of("Remainder_LeftAlone_ManagedBy", "vortex");
        var ga = new GameArchive("g", "G", @"D:\G", "vanilla",
            Array.Empty<LaunchTarget>(), null, Array.Empty<FrameworkArchive>(), Array.Empty<LoaderModState>(),
            Array.Empty<OwnedModNote>(), Array.Empty<MovedFile>(),
            new[] { new ArchivedMod("m", true, null, null, null) }, null,
            TurnedOffByClear: Array.Empty<ClearedMod>(),
            LeftInPlace: new[] { new InPlaceNote("m", RestorePointEngine.LeftAlonePrefix + t.English(), t) });

        var line = OffBoardingHydrator.Hydrate(ga, "rp").Mods.Single();

        Assert.Equal("managed by vortex — 626 didn't touch it", line.StateNote);
        Assert.Same(t, line.StateNoteText);
    }
}
