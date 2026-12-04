using System.Text.Json;

namespace LabelPrinter.Tests;

/// <summary>
/// The triangle, diamond, star and arrow, and the pattern fills: drawn inside their boxes, a pattern
/// lighter than a whole fill, an outline clicked only along its edge, and the pattern saved by name.
/// </summary>
public class PolygonShapeTests
{
    private static LabelScene Scene(params SceneItem[] items) => new(40, 30, Invert: false, Border: false, items);

    private static int Dots(float mm) => LabelRenderer.MmToDots(mm);

    private static bool Black(Bitmap bmp, float xMm, float yMm) => bmp.GetPixel(Dots(xMm), Dots(yMm)).GetBrightness() < 0.5f;

    /// <summary>The share of black dots inside <paramref name="mm"/>.</summary>
    private static double Ink(Bitmap bmp, RectangleF mm)
    {
        int black = 0, all = 0;
        for (int y = Dots(mm.Top); y < Dots(mm.Bottom); y++)
            for (int x = Dots(mm.Left); x < Dots(mm.Right); x++, all++)
                if (bmp.GetPixel(x, y).GetBrightness() < 0.5f) black++;
        return (double)black / all;
    }

    [Theory]
    [InlineData(ShapeKind.Triangle)]
    [InlineData(ShapeKind.Diamond)]
    [InlineData(ShapeKind.Star)]
    [InlineData(ShapeKind.Arrow)]
    public void Every_corner_lies_in_the_box_and_the_shape_fills_it(ShapeKind kind)
    {
        var box = new RectangleF(5, 4, 30, 20);
        var points = ShapeOutline.Points(kind, box);
        Assert.All(points, p => Assert.True(box.Contains(p) || p.X == box.Right || p.Y == box.Bottom, $"{p}"));
        Assert.Equal(box.Left, points.Min(p => p.X), 3);
        Assert.Equal(box.Right, points.Max(p => p.X), 3);
        Assert.Equal(box.Top, points.Min(p => p.Y), 3);
        Assert.Equal(box.Bottom, points.Max(p => p.Y), 3);
    }

    [Fact]
    public void A_filled_triangle_is_black_in_its_middle_and_white_in_its_top_corners()
    {
        using var bmp = LabelRenderer.Render(Scene(new SceneShape(new RectangleF(5, 5, 30, 20), 0, ShapeKind.Triangle, 0.5f, true)), out _);
        Assert.True(Black(bmp, 20, 18));
        Assert.False(Black(bmp, 6, 6));
        Assert.False(Black(bmp, 34, 6));
    }

    [Fact]
    public void An_outlined_star_is_empty_in_its_middle()
    {
        using var bmp = LabelRenderer.Render(Scene(new SceneShape(new RectangleF(5, 2, 26, 26), 0, ShapeKind.Star, 0.5f, false)), out _);
        Assert.False(Black(bmp, 18, 16));
        Assert.True(Ink(bmp, new RectangleF(5, 2, 26, 26)) > 0.01);
    }

    [Theory]
    [InlineData(FillPattern.Stripes)]
    [InlineData(FillPattern.Grid)]
    [InlineData(FillPattern.Dots)]
    [InlineData(FillPattern.Grey)]
    public void A_pattern_prints_lighter_than_a_whole_fill_but_not_empty(FillPattern pattern)
    {
        var box = new RectangleF(5, 5, 30, 20);
        var inside = new RectangleF(10, 9, 20, 12); // clear of the outline drawn round a pattern
        using var bmp = LabelRenderer.Render(Scene(new SceneShape(box, 0, ShapeKind.Rectangle, 0.5f, true, Pattern: pattern)), out _);
        double ink = Ink(bmp, inside);
        Assert.InRange(ink, 0.1, 0.75);
        Assert.True(Black(bmp, 5.2f, 15)); // the outline round it
    }

    [Fact]
    public void An_outlined_triangle_is_clicked_along_its_edge_not_in_its_middle()
    {
        var triangle = new ShapeElement { Shape = ShapeKind.Triangle }.Placed(new RectangleF(10, 5, 20, 20), 0);
        Assert.True(ElementHit.Touches(triangle, new PointF(20, 24.8f), 0.5f));  // the base
        Assert.False(ElementHit.Touches(triangle, new PointF(20, 17), 0.5f));    // inside
        Assert.True(ElementHit.Touches(triangle, new PointF(20, 17), 0.5f, outlineOnly: false));
    }

    [Fact]
    public void The_pattern_is_saved_by_name_and_left_out_when_whole()
    {
        var options = new JsonSerializerOptions { TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver() };
        string dotted = JsonSerializer.Serialize(new ShapeElement { Shape = ShapeKind.Star, Filled = true, Pattern = FillPattern.Dots }, options);
        Assert.Contains("\"Dots\"", dotted);
        Assert.Equal(FillPattern.Dots, JsonSerializer.Deserialize<ShapeElement>(dotted, options)!.Pattern);
        Assert.DoesNotContain("Pattern", JsonSerializer.Serialize(new ShapeElement { Filled = true }, options));
    }
}
