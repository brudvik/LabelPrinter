namespace LabelPrinter.Tests;

/// <summary>
/// The sums behind working on the label: what a click touches (handles before the body, turned boxes),
/// moving and sizing (in the element's own frame, the opposite side staying put), and lining up.
/// </summary>
public class CanvasGeometryTests
{
    private static readonly RectangleF Box = new(10, 10, 20, 10);

    private static void Near(float expected, float actual) => Assert.InRange(actual, expected - 0.01f, expected + 0.01f);

    private static void Near(RectangleF expected, RectangleF actual)
    {
        Near(expected.X, actual.X); Near(expected.Y, actual.Y); Near(expected.Width, actual.Width); Near(expected.Height, actual.Height);
    }

    [Theory]
    [InlineData(20f, 15f, Handle.Body)]
    [InlineData(10f, 10f, Handle.NW)]
    [InlineData(30.3f, 15.2f, Handle.E)]
    [InlineData(5f, 15f, Handle.None)]
    public void A_click_touches_a_handle_the_body_or_nothing(float x, float y, Handle expected)
    {
        Assert.Equal(expected, ElementFrame.HitTest(Box, 0, new PointF(x, y), reach: 1));
    }

    [Fact]
    public void A_turned_box_is_touched_where_it_is_drawn()
    {
        // Turned a quarter about its centre (20, 15): 10 wide, 20 high, from x 15 to 25 and y 5 to 25.
        Assert.Equal(Handle.Body, ElementFrame.HitTest(Box, 90, new PointF(20, 6), reach: 0.5f));
        Assert.Equal(Handle.None, ElementFrame.HitTest(Box, 90, new PointF(12, 15), reach: 0.5f));
        var top = ElementFrame.HandleAt(Box, 90, Handle.N); // the box's top side now faces right
        Near(25, top.X); Near(15, top.Y);
        Near(new RectangleF(15, 5, 10, 20), ElementFrame.AxisBounds(Box, 90));
    }

    [Fact]
    public void Sizing_by_a_corner_keeps_the_opposite_corner()
    {
        var r = ElementDrag.Resize(Box, 0, Handle.SE, new PointF(30, 20), new PointF(35, 22), keepAspect: false);
        Near(new RectangleF(10, 10, 25, 12), r);
        var l = ElementDrag.Resize(Box, 0, Handle.NW, new PointF(10, 10), new PointF(12, 8), keepAspect: false);
        Near(new RectangleF(12, 8, 18, 12), l);
    }

    [Fact]
    public void Sizing_by_a_side_moves_that_side_only()
    {
        var r = ElementDrag.Resize(Box, 0, Handle.E, new PointF(30, 15), new PointF(33, 40), keepAspect: false);
        Near(new RectangleF(10, 10, 23, 10), r);
    }

    [Fact]
    public void A_corner_can_keep_the_proportions()
    {
        var r = ElementDrag.Resize(Box, 0, Handle.SE, new PointF(30, 20), new PointF(50, 21), keepAspect: true);
        Near(2f, r.Width / r.Height); // proportions 2:1 kept
        Near(10, r.X); Near(10, r.Y);
    }

    [Fact]
    public void A_turned_box_grows_along_its_own_side_and_its_far_side_stays()
    {
        // Turned a quarter: its right side (E) faces down. Dragging that handle down 4 mm makes it 4 mm longer.
        var far = ElementFrame.HandleAt(Box, 90, Handle.W);
        var from = ElementFrame.HandleAt(Box, 90, Handle.E);
        var r = ElementDrag.Resize(Box, 90, Handle.E, from, new PointF(from.X, from.Y + 4), keepAspect: false);
        Near(24, r.Width); Near(10, r.Height);
        var farAfter = ElementFrame.HandleAt(r, 90, Handle.W);
        Near(far.X, farAfter.X); Near(far.Y, farAfter.Y);
    }

    [Fact]
    public void Never_smaller_than_the_least_size()
    {
        var r = ElementDrag.Resize(Box, 0, Handle.E, new PointF(30, 15), new PointF(0, 15), keepAspect: false);
        Near(ElementDrag.MinSizeMm, r.Width);
        Near(10, r.X);
    }

    [Fact]
    public void A_moved_box_lines_up_with_the_label_middle_and_shows_a_guide()
    {
        var targets = SnapTargets.For(new SizeF(40, 30), 1.5f, []);
        // Box centre at 20 + 0.3 → snaps back to the label's middle (20).
        var (delta, guides) = Snapping.Move(Box, new SizeF(0.3f, 7f), targets, reach: 0.5f, grid: 0);
        Near(0, delta.Width);
        Assert.Contains(new Guide(true, 20), guides);
    }

    [Fact]
    public void A_moved_box_lines_up_with_another_elements_edge()
    {
        var targets = SnapTargets.For(new SizeF(40, 30), 1.5f, [new RectangleF(3, 22, 5, 5)]);
        var (delta, guides) = Snapping.Move(Box, new SizeF(0, 2.2f), targets, reach: 0.5f, grid: 0);
        Near(2f, delta.Height); // its bottom (20 + 2) meets the other's top (22)
        Assert.Contains(new Guide(false, 22), guides);
    }

    [Fact]
    public void Without_anything_near_it_rests_on_the_grid_or_where_it_was_left()
    {
        var targets = SnapTargets.For(new SizeF(40, 30), 1.5f, []);
        var (free, _) = Snapping.Move(new RectangleF(5, 5, 7, 7), new SizeF(0.37f, 0.37f), targets, reach: 0.1f, grid: 0);
        Near(0.37f, free.Width);
        var (gridded, guides) = Snapping.Move(new RectangleF(5, 5, 7, 7), new SizeF(0.37f, 0.37f), targets, reach: 0.1f, grid: 1);
        Near(0f, gridded.Width); // left 5.37 → 5
        Assert.Empty(guides);
    }

    [Fact]
    public void Sizing_snaps_the_moving_side_only()
    {
        var targets = SnapTargets.For(new SizeF(40, 30), 1.5f, []);
        var (box, guides) = Snapping.Resize(RectangleF.FromLTRB(10, 10, 38.3f, 20), Handle.E, targets, reach: 0.5f, grid: 0);
        Near(38.5f, box.Right); // the margin line at 40 − 1.5
        Near(10, box.Left);
        Assert.Contains(new Guide(true, 38.5f), guides);
    }

    [Theory]
    [InlineData(Handle.N, 0f, 0f)]
    [InlineData(Handle.E, 0f, 90f)]
    [InlineData(Handle.N, 90f, 90f)]
    [InlineData(Handle.SE, 0f, 135f)]
    public void Handles_point_where_they_face(Handle h, float rotation, float expected)
    {
        Near(expected, ElementFrame.Direction(h, rotation));
    }
}
