namespace LabelPrinter.Tests;

/// <summary>Pictures to printer dots: sizes, grey tones, transparency.</summary>
public class ImageDitheringTests
{
    private static Bitmap Filled(int w, int h, Color c)
    {
        var b = new Bitmap(w, h);
        using var g = Graphics.FromImage(b);
        g.Clear(c);
        return b;
    }

    private static double BlackShare(Bitmap b, Rectangle? area = null)
    {
        var r = area ?? new Rectangle(0, 0, b.Width, b.Height);
        int black = 0;
        for (int y = r.Top; y < r.Bottom; y++)
            for (int x = r.Left; x < r.Right; x++)
            {
                var p = b.GetPixel(x, y);
                Assert.True(p.R is 0 or 255 && p.R == p.G && p.G == p.B, $"pixel {x},{y} is not pure black or white");
                if (p.R == 0) black++;
            }
        return (double)black / (r.Width * r.Height);
    }

    [Theory]
    [InlineData(400, 200, 100, 100, 100, 50)]   // wide picture: limited by width
    [InlineData(200, 400, 100, 100, 50, 100)]   // tall picture: limited by height
    [InlineData(10, 10, 100, 80, 80, 80)]       // small pictures are enlarged
    public void Fits_inside_keeping_proportions(int pw, int ph, int mw, int mh, int ew, int eh) =>
        Assert.Equal(new Size(ew, eh), ImageDithering.FitSize(new Size(pw, ph), new Size(mw, mh)));

    [Theory]
    [InlineData(64, 0.75)]    // dark grey: about three dots in four black
    [InlineData(128, 0.5)]    // mid grey: about half
    [InlineData(192, 0.25)]
    public void Dithering_turns_grey_into_the_same_share_of_black_dots(int greyLevel, double expected)
    {
        using var grey = Filled(100, 100, Color.FromArgb(greyLevel, greyLevel, greyLevel));
        using var dots = ImageDithering.ToDots(grey, new Size(100, 100), dither: true);
        Assert.InRange(BlackShare(dots), expected - 0.05, expected + 0.05);
    }

    [Theory]
    [InlineData(100, 1.0)]    // darker than mid-grey: all black
    [InlineData(160, 0.0)]    // lighter: all white
    public void Threshold_keeps_flat_areas_solid(int greyLevel, double expected)
    {
        using var grey = Filled(50, 50, Color.FromArgb(greyLevel, greyLevel, greyLevel));
        using var dots = ImageDithering.ToDots(grey, new Size(50, 50), dither: false);
        Assert.Equal(expected, BlackShare(dots));
    }

    [Fact]
    public void Transparent_parts_become_white_paper()
    {
        using var logo = new Bitmap(40, 40); // starts fully transparent
        using (var g = Graphics.FromImage(logo)) g.FillRectangle(Brushes.Black, 10, 10, 20, 20);

        using var dots = ImageDithering.ToDots(logo, new Size(40, 40), dither: true);

        Assert.Equal(0.0, BlackShare(dots, new Rectangle(0, 0, 40, 8)));        // transparent border: white
        Assert.Equal(1.0, BlackShare(dots, new Rectangle(12, 12, 16, 16)));     // the black square stays black
    }

    [Fact]
    public void A_gradient_gets_darker_from_left_to_right()
    {
        using var ramp = new Bitmap(256, 40);
        for (int x = 0; x < 256; x++)
            for (int y = 0; y < 40; y++)
                ramp.SetPixel(x, y, Color.FromArgb(255 - x, 255 - x, 255 - x));

        using var dots = ImageDithering.ToDots(ramp, new Size(256, 40), dither: true);

        double left = BlackShare(dots, new Rectangle(0, 0, 64, 40));
        double middle = BlackShare(dots, new Rectangle(96, 0, 64, 40));
        double right = BlackShare(dots, new Rectangle(192, 0, 64, 40));
        Assert.True(left < middle && middle < right, $"{left:0.00} < {middle:0.00} < {right:0.00}");
    }
}
