namespace LabelPrinter.Tests;

/// <summary>
/// Drawing a label from items in boxes: text, codes and pictures where their boxes say, turned freely
/// (codes only by quarters, so they scan), on top of each other in order, pictures keeping their proportions.
/// </summary>
public class SceneRenderingTests
{
    private static LabelScene Scene(params SceneItem[] items) => new(40, 30, Invert: false, Border: false, items);

    private static SceneText Text(RectangleF box, float rotation = 0) =>
        new(box, rotation, "HHHH", "Arial", Bold: true, FontSizePt: 14, AutoFit: true, StringAlignment.Center, StringAlignment.Center);

    /// <summary>The smallest rectangle around every black dot.</summary>
    private static Rectangle Ink(Bitmap bmp)
    {
        int l = int.MaxValue, t = int.MaxValue, r = -1, b = -1;
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
                if (bmp.GetPixel(x, y).R < 128) { l = Math.Min(l, x); t = Math.Min(t, y); r = Math.Max(r, x); b = Math.Max(b, y); }
        return r < 0 ? Rectangle.Empty : Rectangle.FromLTRB(l, t, r + 1, b + 1);
    }

    private static int Dots(float mm) => LabelRenderer.MmToDots(mm);

    [Fact]
    public void Text_stays_in_its_box()
    {
        using var bmp = LabelRenderer.Render(Scene(Text(new RectangleF(20, 15, 18, 13))), out _);
        var ink = Ink(bmp);
        Assert.True(ink.Left >= Dots(20) - 1 && ink.Top >= Dots(15) - 1, $"ink at {ink}");
        Assert.True(ink.Right <= Dots(38) + 1 && ink.Bottom <= Dots(28) + 1, $"ink at {ink}");
    }

    [Fact]
    public void A_quarter_turn_swaps_the_texts_width_and_height()
    {
        var box = new RectangleF(5, 10, 30, 10);
        using var flat = LabelRenderer.Render(Scene(Text(box)), out _);
        using var turned = LabelRenderer.Render(Scene(Text(box, 90)), out _);
        Rectangle a = Ink(flat), b = Ink(turned);
        Assert.True(a.Width > a.Height && b.Height > b.Width, $"flat {a}, turned {b}");
        Assert.InRange(b.Height, a.Width * 0.95, a.Width * 1.05); // letters rasterise a little differently turned
        // Turned about the box's centre (20, 15 mm): the flat ink's centre, turned a quarter clockwise about it.
        // (Text sits a little above the middle of its box, so "above" becomes "right of" when turned.)
        float fx = a.X + a.Width / 2f - Dots(20), fy = a.Y + a.Height / 2f - Dots(15);
        Assert.InRange(b.X + b.Width / 2f, Dots(20) - fy - 3, Dots(20) - fy + 3);
        Assert.InRange(b.Y + b.Height / 2f, Dots(15) + fx - 3, Dots(15) + fx + 3);
    }

    [Fact]
    public void Text_can_be_turned_to_any_angle()
    {
        var box = new RectangleF(5, 10, 30, 10);
        using var flat = LabelRenderer.Render(Scene(Text(box)), out _);
        using var tilted = LabelRenderer.Render(Scene(Text(box, 30)), out _);
        Rectangle a = Ink(flat), b = Ink(tilted);
        Assert.True(b.Height > a.Height + 20, $"flat {a}, tilted {b}"); // a slanted line is taller than a flat one
    }

    [Theory]
    [InlineData(30f, 0f)]
    [InlineData(80f, 90f)]
    [InlineData(-100f, 270f)]
    public void A_code_turns_only_by_whole_quarters(float asked, float drawnAs)
    {
        var box = new RectangleF(10, 5, 20, 20);
        using var drawn = LabelRenderer.Render(Scene(new SceneCode(box, asked, CodeType.QrCode, "ABC")), out var problem);
        using var expected = LabelRenderer.Render(Scene(new SceneCode(box, drawnAs, CodeType.QrCode, "ABC")), out _);
        Assert.Null(problem);
        for (int y = 0; y < drawn.Height; y++)
            for (int x = 0; x < drawn.Width; x++)
                Assert.Equal(expected.GetPixel(x, y).ToArgb(), drawn.GetPixel(x, y).ToArgb());
    }

    [Fact]
    public void A_code_turned_a_quarter_keeps_its_size_on_whole_dots()
    {
        var box = new RectangleF(10, 5, 20, 20);
        using var flat = LabelRenderer.Render(Scene(new SceneCode(box, 0, CodeType.QrCode, "ABC")), out _);
        using var turned = LabelRenderer.Render(Scene(new SceneCode(box, 90, CodeType.QrCode, "ABC")), out _);
        Assert.Equal(Ink(flat).Size, Ink(turned).Size);
    }

    [Fact]
    public void A_code_too_small_for_its_box_says_so()
    {
        using var bmp = LabelRenderer.Render(Scene(new SceneCode(new RectangleF(1, 1, 3, 3), 0, CodeType.QrCode, "https://example.com/long")), out var problem);
        Assert.Equal(Strings.CodeDoesNotFit, problem);
        Assert.Equal(Rectangle.Empty, Ink(bmp));
    }

    [Fact]
    public void A_picture_keeps_its_proportions_centred_in_a_wide_box()
    {
        using var square = new Bitmap(50, 50);
        using (var g = Graphics.FromImage(square)) g.Clear(Color.Black);
        using var bmp = LabelRenderer.Render(Scene(new ScenePicture(new RectangleF(0, 10, 40, 10), 0, square, Dither: false)), out _);
        var ink = Ink(bmp);
        Assert.InRange(ink.Width, ink.Height - 1, ink.Height + 1);
        Assert.InRange(ink.X + ink.Width / 2, Dots(20) - 2, Dots(20) + 2);
    }

    /// <summary>
    /// On a label ink only adds: white is paper, so a white picture laid over a black one hides nothing
    /// (a motif over a frame keeps the frame, as on a printed sheet).
    /// </summary>
    [Fact]
    public void A_later_white_picture_hides_nothing()
    {
        using var black = new Bitmap(10, 10);
        using (var g = Graphics.FromImage(black)) g.Clear(Color.Black);
        using var white = new Bitmap(10, 10);
        using (var g = Graphics.FromImage(white)) g.Clear(Color.White);
        var box = new RectangleF(10, 10, 10, 10);
        using var bmp = LabelRenderer.Render(Scene(new ScenePicture(box, 0, black, false), new ScenePicture(box, 0, white, false)), out _);
        Assert.Equal(new Rectangle(Dots(10), Dots(10), Dots(20) - Dots(10), Dots(20) - Dots(10)), Ink(bmp));
    }
}
