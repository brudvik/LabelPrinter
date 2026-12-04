using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LabelPrinter;

/// <summary>
/// Turns a picture (a logo, a photo) into what the print head can make: black or white dots.
/// <para>
/// Two ways: <b>dithering</b> spreads each pixel's rounding error to its neighbours (Floyd–Steinberg),
/// so grey becomes a pattern of dots and photos keep their shading; a <b>threshold</b> makes every pixel
/// darker than mid-grey black, which keeps the edges of logos and line art crisp.
/// </para>
/// </summary>
public static class ImageDithering
{
    /// <summary>
    /// Scales <paramref name="source"/> to fit within <paramref name="maxSize"/> printer dots (keeping its
    /// proportions; small pictures are enlarged too) and converts it to pure black and white.
    /// Transparent parts become white. The result is exactly the fitted size.
    /// </summary>
    public static Bitmap ToDots(Image source, Size maxSize, bool dither, float brightness = 0)
    {
        var size = FitSize(source.Size, maxSize);
        var grey = ToGrey(source, size);
        if (brightness != 0)
        {
            var curve = BrightnessCurve(brightness);
            for (int i = 0; i < grey.Length; i++) grey[i] = curve[(int)Math.Clamp(grey[i], 0, 255)];
        }
        if (dither) FloydSteinberg(grey, size.Width, size.Height);
        else Threshold(grey);
        return ToBitmap(grey, size);
    }

    /// <summary>
    /// What each brightness 0–255 becomes at <paramref name="brightness"/> (−100 … 100): a curve that keeps
    /// black black and white white (so paper and transparent parts never turn into ink) and lifts or lowers
    /// everything between; for a logo it moves where grey tips over to black.
    /// </summary>
    public static float[] BrightnessCurve(float brightness)
    {
        float gamma = MathF.Pow(2, -Math.Clamp(brightness, -100, 100) / 50f);
        return [.. Enumerable.Range(0, 256).Select(v => 255 * MathF.Pow(v / 255f, gamma))];
    }

    /// <summary>A copy of <paramref name="source"/> with its colours put through <see cref="BrightnessCurve"/>, transparency kept.</summary>
    public static Bitmap Brightened(Image source, float brightness)
    {
        var curve = BrightnessCurve(brightness);
        var copy = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(copy)) g.DrawImage(source, new Rectangle(Point.Empty, source.Size));
        var data = copy.LockBits(new Rectangle(Point.Empty, copy.Size), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[data.Stride * copy.Height];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            for (int i = 0; i < bytes.Length; i += 4)
                for (int ch = 0; ch < 3; ch++) bytes[i + ch] = (byte)MathF.Round(curve[bytes[i + ch]]);
            Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        }
        finally { copy.UnlockBits(data); }
        return copy;
    }

    /// <summary>
    /// The largest a stored picture needs to be, in pixels on its longer side: more than the print head
    /// (384 dots) can use across, and enough along a long label.
    /// </summary>
    public const int StoredMaxPixels = 1000;

    /// <summary>
    /// Reads a picture file (PNG, JPEG, BMP, GIF...) and returns it as PNG bytes for storing in a label,
    /// shrunk to at most <see cref="StoredMaxPixels"/> on its longer side. Transparency is kept.
    /// Throws <see cref="ArgumentException"/> or <see cref="IOException"/> if the file is not a picture or cannot be read.
    /// </summary>
    public static byte[] ForLabel(string path)
    {
        using var source = Image.FromFile(path);
        return ForLabel(source);
    }

    /// <summary>A picture (from a file or the clipboard) as PNG bytes for storing in a label; see <see cref="ForLabel(string)"/>.</summary>
    public static byte[] ForLabel(Image source)
    {
        var size = source.Width > StoredMaxPixels || source.Height > StoredMaxPixels
            ? FitSize(source.Size, new Size(StoredMaxPixels, StoredMaxPixels))
            : source.Size;
        using var copy = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(copy))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(source, new Rectangle(Point.Empty, size));
        }
        using var png = new MemoryStream();
        copy.Save(png, ImageFormat.Png);
        return png.ToArray();
    }

    /// <summary>
    /// Whether a picture looks like a photo (many shades) rather than a logo or drawing (few colours): a photo
    /// is printed with dot patterns for its shading, a logo with crisp edges.
    /// </summary>
    public static bool LooksLikePhoto(Image image)
    {
        using var bmp = new Bitmap(image, FitSize(image.Size, new Size(64, 64)));
        var colours = new HashSet<int>();
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
                if (colours.Add(bmp.GetPixel(x, y).ToArgb() & 0xF0F0F0) && colours.Count > 160) return true;
        return false;
    }

    /// <summary>The largest size with the picture's proportions that fits within <paramref name="max"/> (at least 1×1).</summary>
    public static Size FitSize(Size picture, Size max)
    {
        if (picture.Width <= 0 || picture.Height <= 0 || max.Width <= 0 || max.Height <= 0)
            return new Size(1, 1);
        double scale = Math.Min((double)max.Width / picture.Width, (double)max.Height / picture.Height);
        return new Size(Math.Max(1, (int)(picture.Width * scale)), Math.Max(1, (int)(picture.Height * scale)));
    }

    /// <summary>
    /// The picture scaled to <paramref name="size"/> on a white background, as brightness 0 (black)
    /// to 255 (white) per pixel, row by row. Uses high-quality scaling, so shrinking averages detail
    /// instead of dropping it.
    /// </summary>
    private static float[] ToGrey(Image source, Size size)
    {
        using var scaled = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(scaled))
        {
            g.Clear(Color.White);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.SmoothingMode = SmoothingMode.HighQuality;
            // Clamp the edges so the bicubic filter does not pull in a grey border from outside the picture.
            using var wrap = new ImageAttributes();
            wrap.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(source, new Rectangle(Point.Empty, size), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, wrap);
        }

        var data = scaled.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[data.Stride * size.Height];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            var grey = new float[size.Width * size.Height];
            for (int y = 0; y < size.Height; y++)
                for (int x = 0; x < size.Width; x++)
                {
                    int i = y * data.Stride + x * 4; // B, G, R, A (already composited on white)
                    // Perceived brightness (ITU-R BT.601): green counts most, blue least.
                    grey[y * size.Width + x] = 0.114f * bytes[i] + 0.587f * bytes[i + 1] + 0.299f * bytes[i + 2];
                }
            return grey;
        }
        finally
        {
            scaled.UnlockBits(data);
        }
    }

    /// <summary>
    /// Floyd–Steinberg error diffusion: each pixel is rounded to black or white, and what was lost is passed on
    /// to the pixels not yet visited (7/16 right, 3/16 down-left, 5/16 down, 1/16 down-right).
    /// Rows alternate direction ("serpentine"), which avoids the diagonal worms of a one-way scan.
    /// </summary>
    internal static void FloydSteinberg(float[] grey, int width, int height)
    {
        for (int y = 0; y < height; y++)
        {
            bool leftToRight = y % 2 == 0;
            int dir = leftToRight ? 1 : -1;
            for (int n = 0; n < width; n++)
            {
                int x = leftToRight ? n : width - 1 - n;
                int i = y * width + x;
                float old = grey[i];
                float now = old < 128 ? 0 : 255;
                grey[i] = now;
                float error = old - now;

                void Spread(int dx, int dy, float share)
                {
                    int nx = x + dx * dir, ny = y + dy;
                    if (nx >= 0 && nx < width && ny < height) grey[ny * width + nx] += error * share;
                }
                Spread(1, 0, 7 / 16f);
                Spread(-1, 1, 3 / 16f);
                Spread(0, 1, 5 / 16f);
                Spread(1, 1, 1 / 16f);
            }
        }
    }

    /// <summary>Darker than mid-grey becomes black, the rest white.</summary>
    internal static void Threshold(float[] grey)
    {
        for (int i = 0; i < grey.Length; i++)
            grey[i] = grey[i] < 128 ? 0 : 255;
    }

    /// <summary>A black-and-white bitmap from brightness values that are already 0 or 255.</summary>
    private static Bitmap ToBitmap(float[] grey, Size size)
    {
        var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[data.Stride * size.Height];
            for (int y = 0; y < size.Height; y++)
                for (int x = 0; x < size.Width; x++)
                {
                    byte v = grey[y * size.Width + x] < 128 ? (byte)0 : (byte)255;
                    int i = y * data.Stride + x * 4;
                    bytes[i] = bytes[i + 1] = bytes[i + 2] = v;
                    bytes[i + 3] = 255;
                }
            Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
        return bmp;
    }
}
