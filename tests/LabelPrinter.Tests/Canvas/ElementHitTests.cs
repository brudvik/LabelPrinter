namespace LabelPrinter.Tests;

/// <summary>
/// What a click takes when elements lie over each other: a frame laid over everything is taken only by
/// its outline, so the things inside it can still be chosen; an empty frame still by its inside.
/// </summary>
public class ElementHitTests
{
    private static readonly LabelElement Text = new TextElement { Text = "Hi" }.Placed(new RectangleF(10, 10, 20, 10), 0);
    private static readonly LabelElement Frame = new ShapeElement { Shape = ShapeKind.Rectangle }.Placed(new RectangleF(2, 2, 36, 26), 0);
    private static readonly LabelElement Ring = new ShapeElement { Shape = ShapeKind.Ellipse }.Placed(new RectangleF(2, 2, 36, 26), 0);

    [Fact]
    public void A_frame_on_top_lets_the_text_inside_be_chosen()
    {
        LabelElement[] elements = [Text, Frame];
        Assert.Equal(0, ElementHit.Topmost(elements, new PointF(20, 15), 0.5f));
        Assert.Equal(1, ElementHit.Topmost(elements, new PointF(2.3f, 15), 0.5f));
    }

    [Fact]
    public void An_empty_part_of_a_frame_still_takes_the_frame()
    {
        LabelElement[] elements = [Text, Frame];
        Assert.Equal(1, ElementHit.Topmost(elements, new PointF(6, 25), 0.5f));
        Assert.Equal(-1, ElementHit.Topmost(elements, new PointF(39, 29), 0.5f));
    }

    [Fact]
    public void An_ellipse_is_touched_along_its_curve_and_a_filled_one_all_over()
    {
        Assert.True(ElementHit.Touches(Ring, new PointF(20, 2.2f), 0.5f));
        Assert.False(ElementHit.Touches(Ring, new PointF(20, 15), 0.5f));
        var filled = ((ShapeElement)Frame) with { Filled = true };
        Assert.True(ElementHit.Touches(filled, new PointF(20, 15), 0.5f));
    }
}
