using ModManager.Core.Diagnostics;
using Xunit;

namespace ModManager.Tests.Diagnostics;

public class LayoutRulesTests
{
    private static TextMeasure Fits => new(false, false, 100, 20, 90, 20, 100, 20, 200, 200);

    [Fact] public void A_label_that_fits_has_no_finding() => Assert.Empty(LayoutRules.Classify(Fits));

    [Fact] public void A_trimmed_label_is_trimmed() =>
        Assert.Contains(LayoutRules.Classify(Fits with { IsTrimmed = true, CloneWidth = 140 }), f => f.Kind == LayoutKinds.Trimmed);

    [Fact] public void A_nowrap_label_wider_than_its_slot_is_cut() =>
        Assert.Equal((LayoutKinds.Cut, 140.0, 100.0), Assert.Single(LayoutRules.Classify(Fits with { CloneWidth = 140 })));

    [Fact] public void One_dip_of_rounding_is_not_a_cut() =>
        Assert.Empty(LayoutRules.Classify(Fits with { CloneWidth = 100.9 }));

    [Fact] public void Wrapped_text_taller_than_its_slot_overflows() =>
        Assert.Equal((LayoutKinds.Overflow, 60.0, 20.0), Assert.Single(LayoutRules.Classify(Fits with { Wraps = true, CloneWidth = 300, CloneHeightAtLiveWidth = 60 })));

    [Fact] public void Wrapped_text_that_fits_its_height_is_fine_however_wide_its_one_line_would_be() =>
        Assert.Empty(LayoutRules.Classify(Fits with { Wraps = true, CloneWidth = 300, CloneHeightAtLiveWidth = 20 }));

    [Fact] public void Text_past_its_clipping_parent_is_outside() =>
        Assert.Contains(LayoutRules.Classify(Fits with { Right = 250, ClipRight = 200 }), f => f.Kind == LayoutKinds.Outside);

    [Fact] public void No_clipping_parent_means_no_outside() =>
        Assert.Empty(LayoutRules.Classify(Fits with { Right = 5000, ClipRight = null, ClipBottom = null }));
}
