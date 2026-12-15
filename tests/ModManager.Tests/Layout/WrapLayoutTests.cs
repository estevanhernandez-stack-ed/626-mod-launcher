using ModManager.Core.Layout;
using Xunit;

namespace ModManager.Tests.Layout;

public class WrapLayoutTests
{
    [Fact]
    public void Items_that_fit_stay_on_one_line_like_a_horizontal_stack()
    {
        var r = WrapLayout.Arrange([(50, 20), (60, 24)], 200, 6, 4);
        Assert.Equal([new WrapPlace(0, 0, 50, 24), new WrapPlace(56, 0, 60, 24)], r.Places);
        Assert.Equal(116, r.Width);
        Assert.Equal(24, r.Height);
    }

    [Fact]
    public void An_item_that_would_cross_the_edge_starts_the_next_line()
    {
        var r = WrapLayout.Arrange([(80, 20), (80, 20), (80, 30)], 200, 6, 4);
        Assert.Equal(new WrapPlace(0, 0, 80, 20), r.Places[0]);
        Assert.Equal(new WrapPlace(86, 0, 80, 20), r.Places[1]);
        Assert.Equal(new WrapPlace(0, 24, 80, 30), r.Places[2]);
        Assert.Equal(166, r.Width);
        Assert.Equal(54, r.Height);
    }

    [Fact]
    public void Right_alignment_ends_every_line_at_the_right_edge()
    {
        var r = WrapLayout.Arrange([(80, 20), (80, 20), (80, 30)], 200, 6, 4, WrapAlign.Right);
        Assert.Equal(new WrapPlace(34, 0, 80, 20), r.Places[0]);
        Assert.Equal(new WrapPlace(120, 0, 80, 20), r.Places[1]);
        Assert.Equal(new WrapPlace(120, 24, 80, 30), r.Places[2]);
        Assert.Equal(166, r.Width);
    }

    [Fact]
    public void Right_alignment_with_unbounded_width_aligns_to_the_widest_line()
    {
        var r = WrapLayout.Arrange([(50, 20), (60, 20)], double.PositiveInfinity, 6, 4, WrapAlign.Right);
        Assert.Equal(0, r.Places[0].X);
        Assert.Equal(56, r.Places[1].X);
    }

    [Fact]
    public void Right_alignment_never_pushes_an_item_wider_than_the_space_off_the_left_edge()
    {
        var r = WrapLayout.Arrange([(300, 20)], 200, 6, 4, WrapAlign.Right);
        Assert.Equal(0, r.Places[0].X);
    }

    [Fact]
    public void An_item_that_ends_exactly_at_the_edge_stays_on_its_line()
    {
        var r = WrapLayout.Arrange([(97, 20), (97, 20)], 200, 6, 4);
        Assert.Equal(0, r.Places[1].Y);
    }

    [Fact]
    public void An_item_that_ends_a_rounding_hair_past_the_edge_stays_on_its_line()
    {
        var r = WrapLayout.Arrange([(97, 20), (97 + 1e-9, 20)], 200, 6, 4);
        Assert.Equal(0, r.Places[1].Y);
        Assert.Equal(20, r.Height);
    }

    [Fact]
    public void A_leading_collapsed_item_adds_no_spacing()
    {
        var r = WrapLayout.Arrange([(0, 0), (50, 20)], 200, 6, 4);
        Assert.Equal(new WrapPlace(0, 0, 50, 20), r.Places[1]);
        Assert.Equal(50, r.Width);
    }

    [Fact]
    public void A_trailing_collapsed_item_after_a_wrap_sits_on_the_last_line()
    {
        var r = WrapLayout.Arrange([(150, 20), (150, 30), (0, 0)], 200, 6, 4);
        Assert.Equal(24, r.Places[2].Y);
        Assert.Equal(30, r.Places[2].Height);
        Assert.Equal(54, r.Height);
    }

    [Fact]
    public void All_items_collapsed_measure_as_nothing()
    {
        var r = WrapLayout.Arrange([(0, 0), (0, 0)], 200, 6, 4);
        Assert.Equal(0, r.Width);
        Assert.Equal(0, r.Height);
        Assert.All(r.Places, p => Assert.Equal(new WrapPlace(0, 0, 0, 0), p));
    }

    [Fact]
    public void An_item_wider_than_the_space_takes_a_line_of_its_own()
    {
        var r = WrapLayout.Arrange([(40, 20), (300, 20), (40, 20)], 200, 6, 4);
        Assert.Equal(new WrapPlace(0, 24, 300, 20), r.Places[1]);
        Assert.Equal(new WrapPlace(0, 48, 40, 20), r.Places[2]);
    }

    [Fact]
    public void A_collapsed_item_takes_no_room_and_no_spacing()
    {
        var r = WrapLayout.Arrange([(50, 20), (0, 0), (50, 20)], 200, 6, 4);
        Assert.Equal(new WrapPlace(56, 0, 50, 20), r.Places[2]);
        Assert.Equal(106, r.Width);
    }

    [Fact]
    public void Unbounded_width_never_wraps()
    {
        var r = WrapLayout.Arrange([(500, 20), (500, 20)], double.PositiveInfinity, 6, 4);
        Assert.Equal(0, r.Places[1].Y);
        Assert.Equal(1006, r.Width);
    }

    [Fact]
    public void No_items_measure_as_nothing()
    {
        var r = WrapLayout.Arrange([], 200, 6, 4);
        Assert.Empty(r.Places);
        Assert.Equal(0, r.Width);
        Assert.Equal(0, r.Height);
    }
}
