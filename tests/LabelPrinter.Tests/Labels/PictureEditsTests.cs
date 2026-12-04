namespace LabelPrinter.Tests;

/// <summary>Cropping, trimming and taking away a light background, and how brightness moves the greys.</summary>
public class PictureEditsTests
{
    /// <summary>A 40×30 off-white picture with a black ring (light inside) at 10..30 × 5..25.</summary>
    private static Bitmap Ring()
    {
        var bmp = new Bitmap(40, 30);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(235, 235, 228)); // paper, photographed
        g.FillRectangle(Brushes.Black, 10, 5, 20, 20);
        g.FillRectangle(Brushes.White, 14, 9, 12, 12);
        return bmp;
    }

    private static Bitmap Decode(byte[] png) => new(new MemoryStream(png));

    [Fact]
    public void Content_is_the_part_that_is_neither_light_nor_transparent()
    {
        using var ring = Ring();
        Assert.Equal(new Rectangle(10, 5, 20, 20), PictureEdits.Content(ring));
    }

    [Fact]
    public void Crop_keeps_the_part_asked_for()
    {
        using var ring = Ring();
        using var part = Decode(PictureEdits.Crop(ring, new Rectangle(10, 5, 20, 20)));
        Assert.Equal(new Size(20, 20), part.Size);
        Assert.Equal(Color.Black.ToArgb(), part.GetPixel(0, 0).ToArgb());
    }

    [Fact]
    public void The_background_goes_but_what_the_motif_encloses_stays()
    {
        using var ring = Ring();
        using var clean = Decode(PictureEdits.RemoveBackground(ring));
        Assert.Equal(0, clean.GetPixel(2, 2).A);                       // background: transparent
        Assert.Equal(255, clean.GetPixel(20, 15).A);                    // inside the ring: kept
        Assert.Equal(Color.Black.ToArgb(), clean.GetPixel(11, 6).ToArgb()); // the ring itself
    }

    [Fact]
    public void Brightness_keeps_black_and_white_and_moves_the_greys()
    {
        var lighter = ImageDithering.BrightnessCurve(50);
        var darker = ImageDithering.BrightnessCurve(-50);
        Assert.Equal(0, lighter[0], 3);
        Assert.Equal(255, darker[255], 3);
        Assert.True(lighter[100] > 140 && darker[100] < 60, $"{lighter[100]}, {darker[100]}");
    }

    [Fact]
    public void A_darker_grey_logo_prints_where_it_did_not()
    {
        using var grey = new Bitmap(20, 20);
        using (var g = Graphics.FromImage(grey)) g.Clear(Color.FromArgb(150, 150, 150));
        using var plain = ImageDithering.ToDots(grey, new Size(20, 20), dither: false);
        using var dark = ImageDithering.ToDots(grey, new Size(20, 20), dither: false, brightness: -60);
        Assert.Equal(Color.White.ToArgb(), plain.GetPixel(10, 10).ToArgb());
        Assert.Equal(Color.Black.ToArgb(), dark.GetPixel(10, 10).ToArgb());
    }
}
