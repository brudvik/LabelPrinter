namespace LabelPrinter.Tests;

/// <summary>
/// Lines, frames and ellipses drawn in their boxes, and things lying over each other: the paper of a
/// picture lets what lies under it show, in the print and in the smooth preview alike.
/// </summary>
public class ShapeRenderingTests
{
    private static LabelScene Scene(params SceneItem[] items) => new(40, 30, Invert: false, Border: false, items);

    private static int Dots(float mm) => LabelRenderer.MmToDots(mm);

    private static bool Black(Bitmap bmp, float xMm, float yMm) => bmp.GetPixel(Dots(xMm), Dots(yMm)).GetBrightness() < 0.5f;

    [Fact]
    public void A_line_runs_across_the_middle_of_its_box()
    {
        using var bmp = LabelRenderer.Render(Scene(new SceneShape(new RectangleF(5, 10, 30, 4), 0, ShapeKind.Line, 1, false)), out _);
        Assert.True(Black(bmp, 6, 12));
        Assert.True(Black(bmp, 34, 12));
        Assert.False(Black(bmp, 20, 10.3f));
        Assert.False(Black(bmp, 3, 12));
    }

    [Fact]
    public void A_frame_lies_inside_its_box_and_is_empty_unless_filled()
    {
        var box = new RectangleF(5, 5, 30, 20);
        using var frame = LabelRenderer.Render(Scene(new SceneShape(box, 0, ShapeKind.Rectangle, 1, false)), out _);
        Assert.True(Black(frame, 5.3f, 15));
        Assert.True(Black(frame, 34.7f, 15));
        Assert.False(Black(frame, 20, 15));
        Assert.False(Black(frame, 4.5f, 15));
        using var filled = LabelRenderer.Render(Scene(new SceneShape(box, 0, ShapeKind.Rectangle, 1, true)), out _);
        Assert.True(Black(filled, 20, 15));
    }

    [Fact]
    public void A_dashed_line_has_gaps_and_an_arrowhead_is_wider_than_the_line()
    {
        var box = new RectangleF(5, 10, 30, 4);
        using var dashed = LabelRenderer.Render(Scene(new SceneShape(box, 0, ShapeKind.Line, 1, false, Dash: LineDash.Dashed)), out _);
        int black = 0, white = 0;
        for (float x = 6; x < 30; x += 0.25f) if (Black(dashed, x, 12)) black++; else white++;
        Assert.True(black > 0 && white > 0, $"{black} black, {white} white");
        using var arrow = LabelRenderer.Render(Scene(new SceneShape(box, 0, ShapeKind.Line, 0.5f, false, EndArrow: true)), out _);
        Assert.True(Black(arrow, 33.5f, 11.6f)); // the head, above the thin line
        Assert.False(Black(arrow, 20, 11.6f));
    }

    [Fact]
    public void A_rounded_frame_leaves_its_corners_empty_but_keeps_its_sides()
    {
        var box = new RectangleF(5, 5, 30, 20);
        using var frame = LabelRenderer.Render(Scene(new SceneShape(box, 0, ShapeKind.Rectangle, 1, false, Rounded: true)), out _);
        Assert.False(Black(frame, 5.2f, 5.2f)); // the corner is cut off
        Assert.True(Black(frame, 5.4f, 15));
        Assert.True(Black(frame, 20, 5.4f));
        Assert.False(Black(frame, 20, 15));
        using var filled = LabelRenderer.Render(Scene(new SceneShape(box, 0, ShapeKind.Rectangle, 1, true, Rounded: true)), out _);
        Assert.True(Black(filled, 20, 15));
        Assert.False(Black(filled, 5.2f, 5.2f));
    }

    [Fact]
    public void An_ellipse_leaves_its_boxs_corners_empty()
    {
        using var bmp = LabelRenderer.Render(Scene(new SceneShape(new RectangleF(5, 5, 30, 20), 0, ShapeKind.Ellipse, 1, false)), out _);
        Assert.True(Black(bmp, 5.4f, 15));
        Assert.False(Black(bmp, 6, 6));
        Assert.False(Black(bmp, 20, 15));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void A_pictures_paper_lets_what_lies_under_it_show(bool forPrinter, bool dither)
    {
        // A white picture with a black square in its middle, over a filled frame.
        using var picture = new Bitmap(40, 40);
        using (var g = Graphics.FromImage(picture))
        {
            g.Clear(Color.White);
            g.FillRectangle(Brushes.Black, 15, 15, 10, 10);
        }
        var scene = Scene(
            new SceneShape(new RectangleF(0, 0, 20, 30), 0, ShapeKind.Rectangle, 1, Filled: true),
            new ScenePicture(new RectangleF(10, 5, 20, 20), 0, picture, dither));
        using var bmp = LabelRenderer.Render(scene, out _, forPrinter: forPrinter);
        Assert.True(Black(bmp, 12, 7), "the frame under the picture's paper");
        Assert.False(Black(bmp, 27, 7), "the picture's paper over the label");
        Assert.True(Black(bmp, 20, 15), "the picture's own black");
    }
}
