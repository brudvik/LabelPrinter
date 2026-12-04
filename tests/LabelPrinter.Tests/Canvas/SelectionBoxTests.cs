namespace LabelPrinter.Tests;

/// <summary>Several elements as one: the box around them, sizing them all in step, and what a selection rectangle catches.</summary>
public class SelectionBoxTests
{
    private static LabelElement At(float x, float y, float w, float h, float rotation = 0) =>
        new ShapeElement().Placed(new RectangleF(x, y, w, h), rotation);

    private static void Near(float expected, float actual) => Assert.InRange(actual, expected - 0.01f, expected + 0.01f);

    [Fact]
    public void The_box_goes_round_every_element_as_drawn()
    {
        var box = SelectionBox.Around([At(2, 2, 4, 4), At(10, 5, 6, 2, rotation: 90)]);
        // The turned one is 2 wide and 6 high about its centre (13, 6): from y 3 to 9.
        Assert.Equal(RectangleF.FromLTRB(2, 2, 14, 9), box);
    }

    [Fact]
    public void Doubling_the_box_doubles_every_element_and_their_distances()
    {
        var from = new RectangleF(0, 0, 10, 10);
        var e = SelectionBox.Scale(At(5, 5, 2, 4), from, new RectangleF(0, 0, 20, 20));
        Near(10, (float)e.X); Near(10, (float)e.Y); Near(4, (float)e.Width); Near(8, (float)e.Height);
    }

    [Fact]
    public void A_quarter_turned_element_takes_the_other_scale_along_each_side()
    {
        var e = SelectionBox.Scale(At(0, 0, 4, 2, rotation: 90), new RectangleF(0, 0, 10, 10), new RectangleF(0, 0, 20, 10));
        Near(4, (float)e.Width); // its width lies upright: the box's height did not change
        Near(4, (float)e.Height);
        Assert.Equal(90m, e.Rotation);
    }

    [Fact]
    public void A_selection_rectangle_catches_what_it_touches_but_not_hidden_layers()
    {
        LabelElement[] elements = [At(1, 1, 2, 2), At(10, 10, 2, 2), At(5, 5, 2, 2) with { Hidden = true }];
        Assert.Equal([0], SelectionBox.Caught(elements, SelectionBox.Between(new PointF(8, 8), new PointF(0, 0))));
    }
}
