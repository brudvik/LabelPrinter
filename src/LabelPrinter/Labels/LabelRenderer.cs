using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace LabelPrinter;

/// <summary>What to put on a label.</summary>
/// <param name="Text">The label text; may have several lines.</param>
/// <param name="FontSizePt">Ignored when <paramref name="AutoFit"/> is true.</param>
/// <param name="AutoFit">Use the largest font size at which the text fits.</param>
/// <param name="PaddingMm">White margin inside the label edge; also counts towards a code's quiet zone.</param>
/// <param name="Invert">White on black. Codes are inverted too; most phones read an inverted QR code,
/// but many barcode scanners do not read inverted barcodes.</param>
/// <param name="Rotate90">Lay everything out across the label's length, turned a quarter.</param>
/// <param name="CodeType">A QR code or barcode to add, or <see cref="CodeType.None"/>.</param>
/// <param name="CodeData">What the code holds, e.g. a web address or a product number.</param>
/// <param name="Picture">A logo or photo to add, or null. Shown in black and white; the caller keeps it.</param>
/// <param name="Dither">How the picture becomes black and white: dot patterns for shading (photos),
/// or a plain threshold for crisp edges (logos); see <see cref="ImageDithering"/>.</param>
public sealed record LabelContent(
    string Text,
    string FontFamily,
    bool Bold,
    float FontSizePt,
    bool AutoFit,
    StringAlignment HAlign,
    StringAlignment VAlign,
    float PaddingMm,
    bool Border,
    bool Invert,
    bool Rotate90,
    CodeType CodeType = CodeType.None,
    string? CodeData = null,
    Image? Picture = null,
    bool Dither = true);

/// <summary>
/// Where a code and the text go on a label, in printer dots (203 dpi) on the unrotated canvas.
/// </summary>
/// <param name="Code">The code itself, without its quiet zone.</param>
/// <param name="Module">Size of one module in printer dots: always a whole number, so every bar and
/// square has the same width and the code scans.</param>
/// <param name="Text">What is left for the label text.</param>
/// <param name="Caption">Under a barcode: where its digits or text are printed. Empty for a QR code.</param>
internal readonly record struct CodeLayout(Rectangle Code, int Module, Rectangle Text, Rectangle Caption);

/// <summary>Renders a label to a 1:1 bitmap at the printer's native resolution (203 dpi).</summary>
public static class LabelRenderer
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
                    DrawPicture(g, c.Picture, pictureDots, k, c.Dither, c.Invert);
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
    /// Places a code on the canvas (all in printer dots), choosing the largest whole-dot module that fits.
    /// <list type="bullet">
    /// <item>A QR code goes on the left, as tall as the label allows (at most 60 % of the width when there
    /// is text), with the text to its right. Alone, it is centred.</item>
    /// <item>A barcode goes along the bottom, centred, with its digits under it and the text above.
    /// Alone, it takes the whole height.</item>
    /// </list>
    /// The quiet zone is kept on every side; at the edges, <paramref name="quietCredit"/> dots of the label's
    /// margin count towards it (all of it, unless a border line runs through it).
    /// Returns null if the code would need modules smaller than <see cref="MinModuleDots"/>.
    /// </summary>
    internal static CodeLayout? LayoutCode(BarcodeMatrix m, CodeType type, Size canvas, int pad, bool hasText,
        int? quietCredit = null)
    {
        int credit = Math.Min(pad, quietCredit ?? pad);
        int quietModules = BarcodeEncoder.QuietZoneModules(type);
        int availW = canvas.Width - 2 * pad;
        int availH = canvas.Height - 2 * pad;

        if (!m.IsLinear)
        {
            int maxSide = Math.Min(availH, hasText ? availW * 6 / 10 : availW);
            for (int module = maxSide / m.Width; module >= MinModuleDots; module--)
            {
                int side = m.Width * module;
                int quiet = quietModules * module;
                int edge = Math.Max(0, quiet - credit);     // quiet zone beyond the label margin
                int width = hasText ? edge + side + quiet : edge + side + edge;
                if (side + 2 * edge > availH || width > availW) continue;

                int x = hasText ? pad + edge : (canvas.Width - side) / 2;
                var code = new Rectangle(x, (canvas.Height - side) / 2, side, side);
                var text = hasText
                    ? Rectangle.FromLTRB(code.Right + quiet, pad, canvas.Width - pad, canvas.Height - pad)
                    : Rectangle.Empty;
                return new CodeLayout(code, module, text, Rectangle.Empty);
            }
            return null;
        }

        int captionH = MmToDots(2.8f);   // digits under the bars
        int captionGap = MmToDots(0.4f);
        int textGap = MmToDots(1f);      // between the label text and the bars
        for (int module = availW / m.Width; module >= MinModuleDots; module--)
        {
            int width = m.Width * module;
            int edge = Math.Max(0, quietModules * module - credit);
            if (width + 2 * edge > availW) continue;

            int barsSpace = availH - captionH - captionGap;
            int barsH = hasText ? Math.Max(MmToDots(6f), barsSpace * 45 / 100) : barsSpace;
            if (barsH < MmToDots(4f) || barsH > barsSpace) return null; // label too low for readable bars

            int top = canvas.Height - pad - captionH - captionGap - barsH;
            var code = new Rectangle((canvas.Width - width) / 2, top, width, barsH);
            var caption = new Rectangle(code.X, code.Bottom + captionGap, width, captionH);
            var text = hasText ? Rectangle.FromLTRB(pad, pad, canvas.Width - pad, top - textGap) : Rectangle.Empty;
            return new CodeLayout(code, module, text, caption);
        }
        return null;
    }

    /// <summary>
    /// Places a picture in <paramref name="area"/> (printer dots), as large as its proportions allow.
    /// With text it goes on the left, at most 45 % of the width, centred top to bottom, and the text gets
    /// what is right of it; alone it is centred. Returns an empty picture rectangle if there is no room.
    /// </summary>
    internal static (Rectangle Picture, Rectangle Text) LayoutPicture(Size picture, Rectangle area, bool hasText)
    {
        int gap = MmToDots(1f);
        var max = hasText ? new Size(area.Width * 45 / 100, area.Height) : area.Size;
        if (max.Width < 4 || max.Height < 4) return (Rectangle.Empty, area);

        var size = ImageDithering.FitSize(picture, max);
        int x = hasText ? area.X : area.X + (area.Width - size.Width) / 2;
        var placed = new Rectangle(x, area.Y + (area.Height - size.Height) / 2, size.Width, size.Height);
        var text = hasText ? Rectangle.FromLTRB(placed.Right + gap, area.Top, area.Right, area.Bottom) : Rectangle.Empty;
        return (placed, text);
    }

    // The last picture converted to dots. Converting is slow next to drawing text, and the preview redraws
    // on every key press while the picture stays the same; a list prints the same picture on every label.
    private static readonly Lock PictureLock = new();
    private static (Image Source, Size Size, bool Dither, Bitmap Dots)? _pictureCache;

    /// <summary>
    /// Draws the picture as printer dots in <paramref name="dots"/>, scaled by <paramref name="k"/> without
    /// smoothing, so the preview shows exactly the dots that will print. Inverted labels get it inverted too.
    /// </summary>
    private static void DrawPicture(Graphics g, Image picture, Rectangle dots, float k, bool dither, bool invert)
    {
        // Renders can run at the same time (preview and a print in the background); GDI+ images are not
        // safe to share between threads, so the cached picture is used under a lock.
        lock (PictureLock)
        {
            if (_pictureCache is not { } c || !ReferenceEquals(c.Source, picture) || c.Size != dots.Size || c.Dither != dither)
            {
                _pictureCache?.Dots.Dispose();
                Bitmap converted;
                lock (picture) converted = ImageDithering.ToDots(picture, dots.Size, dither);
                _pictureCache = c = (picture, dots.Size, dither, converted);
            }

            var interpolation = g.InterpolationMode;
            var offset = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half; // whole pixels map to whole pixels, no half-dot blur at the edges
            using var attributes = new ImageAttributes();
            if (invert)
                attributes.SetColorMatrix(new ColorMatrix([
                    [-1, 0, 0, 0, 0], [0, -1, 0, 0, 0], [0, 0, -1, 0, 0], [0, 0, 0, 1, 0], [1, 1, 1, 0, 1],
                ]));
            var target = Rectangle.FromLTRB((int)MathF.Round(dots.Left * k), (int)MathF.Round(dots.Top * k),
                (int)MathF.Round(dots.Right * k), (int)MathF.Round(dots.Bottom * k));
            g.DrawImage(c.Dots, target, 0, 0, c.Dots.Width, c.Dots.Height, GraphicsUnit.Pixel, attributes);
            g.InterpolationMode = interpolation;
            g.PixelOffsetMode = offset;
        }
    }

    /// <summary>
    /// Draws the modules as solid rectangles without anti-aliasing, scaled by <paramref name="k"/>
    /// (pixels per printer dot), plus a barcode's caption.
    /// </summary>
    private static void DrawCode(Graphics g, BarcodeMatrix m, CodeLayout l, float k, Color fg)
    {
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        using var brush = new SolidBrush(fg);

        // Edges are rounded from printer dots, so every module is the same size in the printout.
        float Px(int dots) => MathF.Round(dots * k);
        for (int y = 0; y < m.Height; y++)
        {
            for (int x = 0; x < m.Width; x++)
            {
                if (!m[x, y]) continue;
                int x0 = l.Code.X + x * l.Module;
                int y0 = m.IsLinear ? l.Code.Y : l.Code.Y + y * l.Module;
                int y1 = m.IsLinear ? l.Code.Bottom : y0 + l.Module;
                g.FillRectangle(brush, Px(x0), Px(y0), Px(x0 + l.Module) - Px(x0), Px(y1) - Px(y0));
            }
        }
        g.SmoothingMode = smoothing;

        if (m.HumanReadable is string caption && !l.Caption.IsEmpty)
        {
            using var font = new Font("Arial", l.Caption.Height * k * 0.95f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            var area = new RectangleF(l.Caption.X * k, l.Caption.Y * k, l.Caption.Width * k, l.Caption.Height * k);
            area.Inflate(MmToDots(3f) * k, 0); // let a long caption run a little past the bars
            g.DrawString(caption, font, brush, area, fmt);
        }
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
