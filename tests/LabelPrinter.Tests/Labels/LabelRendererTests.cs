namespace LabelPrinter.Tests;

/// <summary>The bitmap sent to the printer: its size and that it is pure black and white.</summary>
public class LabelRendererTests
{
    private static LabelContent Content(string text = "Blåbærsyltetøy", bool border = false, bool invert = false,
        bool rotate = false) =>
        new(text, "Arial", Bold: true, FontSizePt: 14, AutoFit: true,
            StringAlignment.Center, StringAlignment.Center, PaddingMm: 1.5f, border, invert, rotate);

    [Theory]
    [InlineData(40f, 30f, 320, 240)]
    [InlineData(48f, 30f, 384, 240)]
    [InlineData(48f, 70f, 384, 559)]
    public void Size_in_dots_matches_203_dpi(float wMm, float hMm, int wDots, int hDots)
    {
        using var bmp = LabelRenderer.Render(wMm, hMm, Content());

        Assert.Equal(wDots, bmp.Width);
        Assert.Equal(hDots, bmp.Height);
    }

    [Fact]
    public void Only_pure_black_and_white_pixels()
    {
        using var bmp = LabelRenderer.Render(40, 30, Content(border: true));

        var colours = Pixels(bmp).Select(c => c.ToArgb()).Distinct().ToList();
        Assert.All(colours, c => Assert.True(c == Color.Black.ToArgb() || c == Color.White.ToArgb()));
        Assert.Contains(Color.Black.ToArgb(), colours);   // something was drawn
    }

    [Fact]
    public void Empty_text_without_border_is_blank()
    {
        using var bmp = LabelRenderer.Render(40, 30, Content(text: ""));

        Assert.All(Pixels(bmp), c => Assert.Equal(Color.White.ToArgb(), c.ToArgb()));
    }

    [Fact]
    public void Inverted_label_has_a_black_background()
    {
        using var bmp = LabelRenderer.Render(40, 30, Content(invert: true));

        Assert.Equal(Color.Black.ToArgb(), bmp.GetPixel(0, 0).ToArgb());
        Assert.Equal(Color.Black.ToArgb(), bmp.GetPixel(bmp.Width - 1, bmp.Height - 1).ToArgb());
    }

    [Fact]
    public void Rotated_label_keeps_the_label_size()
    {
        using var bmp = LabelRenderer.Render(40, 30, Content(rotate: true));

        Assert.Equal(320, bmp.Width);
        Assert.Equal(240, bmp.Height);
    }

    [Fact]
    public void Calibration_ruler_covers_the_whole_head()
    {
        using var bmp = LabelRenderer.RenderCalibration(LabelPrintService.HeadWidthMm, 30);

        Assert.Equal(384, bmp.Width);
        // the 0 mm tick at the far left and a tick near the far right edge are drawn
        Assert.Equal(Color.Black.ToArgb(), bmp.GetPixel(0, 2).ToArgb());
        Assert.Equal(Color.Black.ToArgb(), bmp.GetPixel(LabelRenderer.MmToDots(45), 2).ToArgb());
    }

    /// <summary>Number of black pixels on a rendered label.</summary>
    internal static int InkCount(Bitmap bmp) => Pixels(bmp).Count(p => p.R < 128);

    private static IEnumerable<Color> Pixels(Bitmap bmp)
    {
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
                yield return bmp.GetPixel(x, y);
    }
}
