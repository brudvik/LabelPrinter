using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LabelPrinter;

/// <summary>
/// Changes to a label's picture itself, each giving new PNG bytes to store (so each is one undo step):
/// cutting it to a part, cutting away its empty margins, and taking away a light background, so a logo
/// photographed or scanned on off-white paper prints clean instead of as a haze of scattered dots.
/// </summary>
public static class PictureEdits
{
    /// <summary>How light a pixel must be (0–255) to count as background or margin.</summary>
    public const int LightLevel = 215;

    /// <summary>The part <paramref name="area"/> (pixels, kept inside the picture) of <paramref name="source"/>, as PNG bytes.</summary>
    public static byte[] Crop(Image source, Rectangle area)
    {
        area.Intersect(new Rectangle(Point.Empty, source.Size));
        if (area.Width < 1 || area.Height < 1) area = new Rectangle(Point.Empty, source.Size);
        using var part = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(part))
            g.DrawImage(source, new Rectangle(Point.Empty, area.Size), area, GraphicsUnit.Pixel);
        return Png(part);
    }

    /// <summary>
    /// The smallest part of the picture holding everything that is neither light nor transparent; the whole
    /// picture when it is all light.
    /// </summary>
    public static Rectangle Content(Image source)
    {
        var (pixels, w, h) = Read(source);
        int l = w, t = h, r = -1, b = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (!Light(pixels[y * w + x]))
                {
                    l = Math.Min(l, x); t = Math.Min(t, y); r = Math.Max(r, x); b = Math.Max(b, y);
                }
        return r < 0 ? new Rectangle(0, 0, w, h) : Rectangle.FromLTRB(l, t, r + 1, b + 1);
    }

    /// <summary>
    /// Makes the light background transparent: every light pixel that can be reached from the picture's
    /// edge through light pixels. Light parts enclosed by the motif (the inside of an O, the white of an eye)
    /// stay as they are.
    /// </summary>
    public static byte[] RemoveBackground(Image source)
    {
        var (pixels, w, h) = Read(source);
        var seen = new bool[w * h];
        var todo = new Stack<int>();
        void Try(int x, int y)
        {
            int i = y * w + x;
            if (!seen[i] && Light(pixels[i])) { seen[i] = true; todo.Push(i); }
        }
        for (int x = 0; x < w; x++) { Try(x, 0); Try(x, h - 1); }
        for (int y = 0; y < h; y++) { Try(0, y); Try(w - 1, y); }
        while (todo.Count > 0)
        {
            int i = todo.Pop(), x = i % w, y = i / w;
            pixels[i] = 0; // transparent
            if (x > 0) Try(x - 1, y);
            if (x < w - 1) Try(x + 1, y);
            if (y > 0) Try(x, y - 1);
            if (y < h - 1) Try(x, y + 1);
        }
        using var result = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var data = result.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < h; y++) Marshal.Copy(pixels, y * w, data.Scan0 + y * data.Stride, w);
        }
        finally { result.UnlockBits(data); }
        return Png(result);
    }

    /// <summary>Light, or mostly transparent (paper shows through it either way).</summary>
    private static bool Light(int argb)
    {
        var c = Color.FromArgb(argb);
        if (c.A < 128) return true;
        return 0.299f * c.R + 0.587f * c.G + 0.114f * c.B >= LightLevel;
    }

    private static (int[] Pixels, int Width, int Height) Read(Image source)
    {
        int w = source.Width, h = source.Height;
        using var copy = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(copy)) g.DrawImage(source, new Rectangle(0, 0, w, h));
        var pixels = new int[w * h];
        var data = copy.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < h; y++) Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * w, w);
        }
        finally { copy.UnlockBits(data); }
        return (pixels, w, h);
    }

    private static byte[] Png(Image image)
    {
        using var png = new MemoryStream();
        image.Save(png, ImageFormat.Png);
        return png.ToArray();
    }
}
