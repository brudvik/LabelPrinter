namespace LabelPrinter.Tests;

/// <summary>Pictures on labels: where they go, next to text and codes, and in the .label file.</summary>
public class PictureRenderingTests
{
    private static LabelContent Label(string text, Image? picture, bool invert = false, CodeType code = CodeType.None,
        string? data = null) =>
        new(text, "Arial", true, 14, true, StringAlignment.Center, StringAlignment.Center, 1.5f,
            Border: false, Invert: invert, Rotate90: false, CodeType: code, CodeData: data, Picture: picture);

    /// <summary>A solid black square: easy to find again on the label.</summary>
    private static Bitmap Square(int side = 100)
    {
        var b = new Bitmap(side, side);
        using var g = Graphics.FromImage(b);
        g.Clear(Color.Black);
        return b;
    }

    /// <summary>The share of black pixels in a column range of the label.</summary>
    private static double Ink(Bitmap label, int fromX, int toX)
    {
        int black = 0;
        for (int x = fromX; x < toX; x++)
            for (int y = 0; y < label.Height; y++)
                if (label.GetPixel(x, y).R < 128) black++;
        return (double)black / ((toX - fromX) * label.Height);
    }

    [Fact]
    public void A_picture_alone_fills_the_label_height_centred()
    {
        using var square = Square();
        using var label = LabelRenderer.Render(40, 30, Label("", square));

        // 30 mm label, 1.5 mm margins: a 27 mm square = 216 dots, centred across 320.
        int side = LabelRenderer.MmToDots(30) - 2 * LabelRenderer.MmToDots(1.5f);
        int left = (label.Width - side) / 2;
        Assert.Equal(Color.Black.ToArgb(), label.GetPixel(left + 2, label.Height / 2).ToArgb());
        Assert.Equal(Color.White.ToArgb(), label.GetPixel(left - 3, label.Height / 2).ToArgb());
        Assert.Equal(Color.White.ToArgb(), label.GetPixel(left + side + 3, label.Height / 2).ToArgb());
    }

    [Fact]
    public void With_text_the_picture_goes_left_and_the_text_right()
    {
        using var square = Square();
        using var label = LabelRenderer.Render(40, 30, Label("Hei", square));

        int third = label.Width / 3;
        Assert.True(Ink(label, 15, third) > 0.45, "the picture fills the left part (a square, so about half the height)");
        Assert.InRange(Ink(label, 2 * third, label.Width), 0.01, 0.5);   // text: some ink, not solid
    }

    [Fact]
    public void An_inverted_label_inverts_the_picture_too()
    {
        using var square = Square();
        using var label = LabelRenderer.Render(40, 30, Label("", square, invert: true));
        // Black background, so the black square shows as white paper.
        Assert.Equal(Color.White.ToArgb(), label.GetPixel(label.Width / 2, label.Height / 2).ToArgb());
        Assert.Equal(Color.Black.ToArgb(), label.GetPixel(4, 4).ToArgb());
    }

    [Fact]
    public void Picture_layout_keeps_proportions_and_leaves_the_rest_to_the_text()
    {
        var area = new Rectangle(10, 10, 300, 200);
        var (picture, text) = AutoLayout.LayoutPicture(new Size(100, 100), area, hasText: true);

        Assert.Equal(new Rectangle(10, 42, 135, 135), picture);   // 45 % of the width, centred in height
        Assert.True(text.Left > picture.Right && text.Right == area.Right);
    }

    [Fact]
    public void A_picture_and_a_QR_code_and_text_all_fit()
    {
        using var square = Square();
        using var label = LabelRenderer.Render(48, 70, Label("Hylle B12", square, code: CodeType.QrCode, data: "https://example.com"),
            out var problem);
        Assert.Null(problem);
        Assert.True(LabelRendererTests.InkCount(label) > 0);
    }

    [Fact]
    public void A_stored_picture_is_shrunk_and_kept_in_the_label_file()
    {
        string dir = Path.Combine(Path.GetTempPath(), "LabelPrinterTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string file = Path.Combine(dir, "big.png");
            using (var big = Square(3000)) big.Save(file);

            byte[] png = ImageDithering.ForLabel(file);
            using (var stored = Image.FromStream(new MemoryStream(png)))
                Assert.Equal(new Size(ImageDithering.StoredMaxPixels, ImageDithering.StoredMaxPixels), stored.Size);

            var doc = new LabelDocument().WithMain(new TextElement(), null,
                new PictureElement { Picture = Convert.ToBase64String(png), Dither = false });
            string labelFile = Path.Combine(dir, "logo.label");
            doc.Save(labelFile);
            Assert.Equal(doc, LabelDocument.Load(labelFile));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
