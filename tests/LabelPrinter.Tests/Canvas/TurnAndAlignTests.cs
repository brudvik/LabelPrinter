namespace LabelPrinter.Tests;

/// <summary>Turning with the handle, and lining up and spacing elements.</summary>
public class TurnAndAlignTests
{
    private static void Near(float expected, float actual) => Assert.InRange(actual, expected - 0.01f, expected + 0.01f);

    [Fact]
    public void Angles_go_clockwise_from_up()
    {
        var c = new PointF(10, 10);
        Near(0, ElementTurn.AngleOf(c, new PointF(10, 0)));
        Near(90, ElementTurn.AngleOf(c, new PointF(20, 10)));
        Near(180, ElementTurn.AngleOf(c, new PointF(10, 20)));
        Near(270, ElementTurn.AngleOf(c, new PointF(0, 10)));
    }

    [Fact]
    public void A_turn_near_a_quarter_is_caught_by_it_and_Shift_steps_by_15()
    {
        Near(90, ElementTurn.Turned(0, 0, 88));
        Near(80, ElementTurn.Turned(0, 0, 80));
        Near(0, ElementTurn.Turned(10, 20, 8)); // −2° from straight: caught
        Near(45, ElementTurn.Turned(0, 0, 50, step: 15));
        Near(350, ElementTurn.Turned(0, 90, 80));
    }

    [Fact]
    public void Turning_round_a_point_swings_the_centre_and_turns_the_element()
    {
        var e = new ShapeElement().Placed(new RectangleF(8, -1, 4, 2), 0); // centre (10, 0)
        var turned = ElementTurn.TurnAbout(e, new PointF(0, 0), 90);
        var c = ElementFrame.Centre(turned.Bounds);
        Near(0, c.X); Near(10, c.Y);
        Assert.Equal(90m, turned.Rotation);
        Near(4, (float)turned.Width); // its own size does not change
    }

    [Fact]
    public void Aligning_left_moves_each_box_to_the_reference_side()
    {
        var moves = Alignment.Align([new RectangleF(5, 0, 2, 2), new RectangleF(1, 4, 6, 2)], new RectangleF(1, 0, 10, 10), AlignTo.Left);
        Assert.Equal([new SizeF(-4, 0), SizeF.Empty], moves);
        var middle = Alignment.Align([new RectangleF(0, 0, 2, 2)], new RectangleF(0, 0, 10, 10), AlignTo.Middle);
        Assert.Equal(new SizeF(0, 4), middle[0]);
    }

    [Fact]
    public void Spacing_evenly_keeps_the_ends_and_makes_the_gaps_equal()
    {
        RectangleF[] boxes = [new(0, 0, 2, 1), new(20, 0, 2, 1), new(4, 0, 4, 1)];
        var moves = Alignment.Distribute(boxes, horizontal: true);
        // Span 0..22, lengths 8: two gaps of 7. The middle one goes to 9.
        Assert.Equal([SizeF.Empty, SizeF.Empty, new SizeF(5, 0)], moves);
        Assert.All(Alignment.Distribute(boxes[..2], horizontal: true), m => Assert.Equal(SizeF.Empty, m));
    }

    [Fact]
    public void Lining_up_never_moves_a_box_off_the_label()
    {
        var label = new RectangleF(0, 0, 40, 30);
        var kept = Alignment.KeepOn([new RectangleF(5, 5, 10, 10)], [new SizeF(0, -8)], label);
        Assert.Equal(new SizeF(0, -5), kept[0]); // stops at the top edge
        var big = Alignment.KeepOn([new RectangleF(0, 0, 50, 10)], [new SizeF(-3, 0)], label);
        Assert.Equal(new SizeF(-3, 0), big[0]); // wider than the label: left as asked
    }
}
