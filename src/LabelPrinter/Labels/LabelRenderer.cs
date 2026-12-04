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
    private const float BorderInsetMm = 0.5f, BorderWidthMm = 0.4f;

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
    /// </summary>
    public static Bitmap Render(float widthMm, float heightMm, LabelContent c, out string? codeProblem,
        float dpi = Dpi, bool forPrinter = true)
    {
        int MmToDots(float mm) => LabelRenderer.MmToDots(mm, dpi);
        int w = MmToDots(widthMm);
        int h = MmToDots(heightMm);

        // With Rotate90 we lay the text out on a canvas with width and height swapped, then rotate it.
        int cw = c.Rotate90 ? h : w;
        int ch = c.Rotate90 ? w : h;

        var canvas = new Bitmap(cw, ch, PixelFormat.Format32bppArgb);
        canvas.SetResolution(dpi, dpi);

        Color fg = c.Invert ? Color.White : Color.Black;
        Color bg = c.Invert ? Color.Black : Color.White;

        using (var g = Graphics.FromImage(canvas))
        {
            g.Clear(bg);
            g.PageUnit = GraphicsUnit.Pixel;
            // Draw anti-aliased, then threshold to pure black/white (see Threshold below).
            // That gives smoother letter shapes than GDI+'s own 1-bit text rendering.
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;

            int pad = MmToDots(c.PaddingMm);
            var area = new RectangleF(pad, pad, cw - 2 * pad, ch - 2 * pad);

            // The code is placed first, in printer dots, and the text gets what is left.
            var (matrix, problem) = BarcodeEncoder.Encode(c.CodeType, c.CodeData);
            if (matrix is not null)
            {
                int Dots(float mm) => LabelRenderer.MmToDots(mm);
                var canvasDots = c.Rotate90 ? new Size(Dots(heightMm), Dots(widthMm)) : new Size(Dots(widthMm), Dots(heightMm));
                // A border is a black line near the edge: only the white inside it counts as quiet zone.
                int quietCredit = c.Border ? Math.Max(0, Dots(c.PaddingMm) - Dots(BorderInsetMm + BorderWidthMm)) : Dots(c.PaddingMm);
                var layout = LayoutCode(matrix, c.CodeType, canvasDots, Dots(c.PaddingMm), !string.IsNullOrWhiteSpace(c.Text), quietCredit);
                if (layout is CodeLayout l)
                {
                    float k = dpi / Dpi; // printer dots to pixels at this resolution
                    DrawCode(g, matrix, l, k, fg);
                    area = new RectangleF(l.Text.X * k, l.Text.Y * k, l.Text.Width * k, l.Text.Height * k);
                }
                else
                {
                    problem = Strings.CodeDoesNotFit;
                }
            }
            codeProblem = problem;

            // The picture takes its part of what the code left, and the text the rest.
            if (c.Picture is not null && area.Width > 4 && area.Height > 4)
            {
                float k = dpi / Dpi;
                var areaDots = Rectangle.FromLTRB((int)MathF.Ceiling(area.Left / k), (int)MathF.Ceiling(area.Top / k),
                    (int)(area.Right / k), (int)(area.Bottom / k));
                var (pictureDots, textDots) = LayoutPicture(c.Picture.Size, areaDots, !string.IsNullOrWhiteSpace(c.Text));
                if (!pictureDots.IsEmpty)
                {
                    DrawPicture(g, c.Picture, pictureDots, k, c.Dither, c.Invert, smooth: !forPrinter && !c.Dither);
                    area = new RectangleF(textDots.X * k, textDots.Y * k, textDots.Width * k, textDots.Height * k);
                }
            }

            if (c.Border)
            {
                int bw = Math.Max(1, MmToDots(BorderWidthMm));
                int inset = MmToDots(BorderInsetMm);
                using var pen = new Pen(fg, bw) { Alignment = PenAlignment.Inset };
                g.DrawRectangle(pen, inset, inset, cw - 2 * inset, ch - 2 * inset);
            }

            if (!string.IsNullOrEmpty(c.Text) && area.Width > 4 && area.Height > 4)
            {
                using var fmt = new StringFormat
                {
                    Alignment = c.HAlign,
                    LineAlignment = c.VAlign,
                    Trimming = StringTrimming.None,
                };
                var style = c.Bold ? FontStyle.Bold : FontStyle.Regular;
                float sizePt = c.AutoFit ? FindFittingSize(g, c.Text, c.FontFamily, style, area, fmt) : c.FontSizePt;

                using var font = CreateFont(c.FontFamily, sizePt, style);
                using var brush = new SolidBrush(fg);
                g.DrawString(c.Text, font, brush, area, fmt);
            }
        }

        if (forPrinter)
            Threshold(canvas);

        if (c.Rotate90)
            canvas.RotateFlip(RotateFlipType.Rotate90FlipNone);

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
