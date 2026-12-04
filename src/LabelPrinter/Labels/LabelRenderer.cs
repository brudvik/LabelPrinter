using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace LabelPrinter;

/// <summary>Renders a label to a 1:1 bitmap at the printer's native resolution (203 dpi).</summary>
public static partial class LabelRenderer
{
    public const float Dpi = 203f;

    public static int MmToDots(float mm, float dpi = Dpi) => (int)Math.Round(mm / 25.4f * dpi);

    /// <summary>The border line: this far in from the label edge, and this thick.</summary>
    internal const float BorderInsetMm = 0.5f, BorderWidthMm = 0.4f;

    /// <summary>Smallest module the printer makes reliably: 2 dots = 0.25 mm.</summary>
    internal const int MinModuleDots = 2;

    /// <summary>
    /// For the printer (default): pure black/white at 203 dpi.
    /// For a smooth on-screen preview: pass a higher dpi and forPrinter: false (keeps the grey edges).
    /// </summary>
    public static Bitmap Render(float widthMm, float heightMm, LabelContent c, float dpi = Dpi, bool forPrinter = true) =>
        Render(widthMm, heightMm, c, out _, dpi, forPrinter);

    /// <summary>
    /// As <see cref="Render(float, float, LabelContent, float, bool)"/>, and tells why a code could not be
    /// drawn (invalid data, or too large for the label); null when it was drawn or there is none.
    /// The label is laid out by <see cref="AutoLayout"/>, as the app has always done it.
    /// </summary>
    public static Bitmap Render(float widthMm, float heightMm, LabelContent c, out string? codeProblem,
        float dpi = Dpi, bool forPrinter = true)
    {
        var scene = AutoLayout.Arrange(c, widthMm, heightMm, out var layoutProblem);
        var bitmap = Render(scene, out var drawProblem, dpi, forPrinter);
        codeProblem = layoutProblem ?? drawProblem;
        return bitmap;
    }

    /// <summary>
    /// Draws a label: each item in its box, turned about the box's centre, in order. For the printer
    /// (default) pure black and white at 203 dpi; with forPrinter: false and a higher dpi, smooth for the screen.
    /// </summary>
    /// <param name="codeProblem">Why a code could not be drawn (invalid, or too small for its box), or null.</param>
    public static Bitmap Render(LabelScene scene, out string? codeProblem, float dpi = Dpi, bool forPrinter = true)
    {
        int w = MmToDots(scene.WidthMm, dpi);
        int h = MmToDots(scene.HeightMm, dpi);
        var canvas = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        canvas.SetResolution(dpi, dpi);
        Color fg = scene.Invert ? Color.White : Color.Black;
        Color bg = scene.Invert ? Color.Black : Color.White;
        codeProblem = null;

        using (var g = Graphics.FromImage(canvas))
        {
            g.Clear(bg);
            g.PageUnit = GraphicsUnit.Pixel;
            // Draw anti-aliased, then threshold to pure black/white (see Threshold below).
            // That gives smoother letter shapes than GDI+'s own 1-bit text rendering.
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;

            if (scene.Border)
            {
                int bw = Math.Max(1, MmToDots(BorderWidthMm, dpi));
                int inset = MmToDots(BorderInsetMm, dpi);
                using var pen = new Pen(fg, bw) { Alignment = PenAlignment.Inset };
                g.DrawRectangle(pen, inset, inset, w - 2 * inset, h - 2 * inset);
            }

            foreach (var item in scene.Items)
            {
                var problem = DrawItem(g, item, dpi, fg, scene.Invert, forPrinter);
                codeProblem ??= problem;
            }
        }

        if (forPrinter)
            Threshold(canvas);
        return canvas;
    }

    /// <summary>
    /// A millimetre ruler across the whole print head (48 mm), at the top and the bottom of the label.
    /// Reading the numbers at the label's edges shows where the roll sits.
    /// </summary>
    public static Bitmap RenderCalibration(float headWidthMm, float heightMm)
    {
        int w = MmToDots(headWidthMm);
        int h = MmToDots(heightMm);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        bmp.SetResolution(Dpi, Dpi);

        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.White);
            g.PageUnit = GraphicsUnit.Pixel;
            g.SmoothingMode = SmoothingMode.None;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;

            using var numFont = new Font("Arial", 6.5f, FontStyle.Bold, GraphicsUnit.Point);
            using var midFont = new Font("Arial", 8f, FontStyle.Bold, GraphicsUnit.Point);
            using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

            int mmCount = (int)Math.Floor(headWidthMm);
            for (int mm = 0; mm <= mmCount; mm++)
            {
                int x = Math.Min(w - 2, (int)Math.Round(mm / 25.4f * Dpi));
                bool five = mm % 5 == 0;
                int len = five ? MmToDots(4f) : MmToDots(2f);
                int thick = five ? 2 : 1;
                g.FillRectangle(Brushes.Black, x, 0, thick, len);          // top ruler
                g.FillRectangle(Brushes.Black, x, h - len, thick, len);    // bottom ruler

                if (five)
                {
                    string s = mm.ToString();
                    g.DrawString(s, numFont, Brushes.Black, new RectangleF(x - 20, MmToDots(4.2f), 40, MmToDots(3f)), center);
                    g.DrawString(s, numFont, Brushes.Black, new RectangleF(x - 20, h - MmToDots(7.2f), 40, MmToDots(3f)), center);
                }
            }

            // Centre mark and a short instruction.
            int cx = w / 2;
            g.FillRectangle(Brushes.Black, cx - 1, MmToDots(8f), 3, MmToDots(3f));
            g.FillRectangle(Brushes.Black, cx - 1, h - MmToDots(11f), 3, MmToDots(3f));
            g.DrawString(Strings.CalLabelText, midFont, Brushes.Black, new RectangleF(0, 0, w, h), center);
        }

        Threshold(bmp);
        return bmp;
    }

    /// <summary>Turns every pixel pure black or pure white: the print head has no grey.</summary>
    private static void Threshold(Bitmap bmp)
    {
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            int bytes = Math.Abs(data.Stride) * bmp.Height;
            var buf = new byte[bytes];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, buf, 0, bytes);
            for (int i = 0; i < bytes; i += 4)
            {
                // B, G, R, A
                int lum = (buf[i] * 114 + buf[i + 1] * 587 + buf[i + 2] * 299) / 1000;
                byte v = lum < 128 ? (byte)0 : (byte)255;
                buf[i] = buf[i + 1] = buf[i + 2] = v;
                buf[i + 3] = 255;
            }
            System.Runtime.InteropServices.Marshal.Copy(buf, 0, data.Scan0, bytes);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    /// <summary>
    /// The size in points a text is drawn at in its box: its own size, or as large as fits (an empty text:
    /// as large as one line would be). Used to type on the label at the size the text will have.
    /// </summary>
    public static float TextSizePt(SceneText t)
    {
        if (!t.AutoFit) return t.FontSizePt;
        float dotsPerMm = Dpi / 25.4f;
        var area = new RectangleF(0, 0, t.BoundsMm.Width * dotsPerMm, t.BoundsMm.Height * dotsPerMm);
        using var bmp = new Bitmap(1, 1);
        bmp.SetResolution(Dpi, Dpi);
        using var g = Graphics.FromImage(bmp);
        g.PageUnit = GraphicsUnit.Pixel;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        using var fmt = new StringFormat { Alignment = t.HAlign, LineAlignment = t.VAlign, Trimming = StringTrimming.None };
        string text = string.IsNullOrEmpty(t.Text) ? "Ag" : t.Text;
        return FindFittingSize(g, text, t.FontFamily, t.Bold ? FontStyle.Bold : FontStyle.Regular, area, fmt);
    }

    /// <summary>Largest font size (in points) at which the text fits inside the area.</summary>
    private static float FindFittingSize(Graphics g, string text, string family, FontStyle style,
        RectangleF area, StringFormat fmt)
    {
        float lo = 4f, hi = 400f;
        for (int i = 0; i < 20; i++)
        {
            float mid = (lo + hi) / 2f;
            using var font = CreateFont(family, mid, style);
            // Measure without wrapping, so a long line shrinks instead of breaking mid-word.
            var size = g.MeasureString(text, font, new SizeF(float.MaxValue, float.MaxValue), fmt);
            if (size.Width <= area.Width && size.Height <= area.Height) lo = mid; else hi = mid;
        }
        return lo;
    }

    private static Font CreateFont(string family, float sizePt, FontStyle style)
    {
        try { return new Font(family, sizePt, style, GraphicsUnit.Point); }
        catch (ArgumentException) { return new Font(FontFamily.GenericSansSerif, sizePt, style, GraphicsUnit.Point); }
    }
}
