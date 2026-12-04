using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LabelPrinter;

/// <summary>
/// Where a code and the text go on a label, in printer dots (203 dpi) on the unrotated canvas.
/// </summary>
/// <param name="Code">The code itself, without its quiet zone.</param>
/// <param name="Module">Size of one module in printer dots: always a whole number, so every bar and
/// square has the same width and the code scans.</param>
/// <param name="Text">What is left for the label text.</param>
/// <param name="Caption">Under a barcode: where its digits or text are printed. Empty for a QR code.</param>
internal readonly record struct CodeLayout(Rectangle Code, int Module, Rectangle Text, Rectangle Caption);

/// <summary>
/// Where a code and a picture go on a label, and how they are drawn: a code on whole printer dots so it
/// scans, a picture converted to dots once (photos dithered, logos thresholded) and kept while it is reused.
/// </summary>
public static partial class LabelRenderer
{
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
    /// smoothing, so the "show printer dots" preview shows exactly the dots that will print. Inverted labels get
    /// it inverted too. With <paramref name="smooth"/> (the ordinary preview of a motif or logo) it is drawn
    /// smoothly instead: the dots are a fifth of a millimetre, too small to see on paper, so the printed motif
    /// looks smooth, while the dots enlarged on screen would look jagged. Photos keep their dither pattern.
    /// </summary>
    private static void DrawPicture(Graphics g, Image picture, Rectangle dots, float k, bool dither, bool invert, bool smooth = false)
    {
        if (smooth)
        {
            DrawSmoothPicture(g, picture, dots, k, invert);
            return;
        }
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

    /// <summary>The picture in grey tones, scaled with high-quality smoothing (see <see cref="DrawPicture"/>).</summary>
    private static void DrawSmoothPicture(Graphics g, Image picture, Rectangle dots, float k, bool invert)
    {
        // Luminance to grey, with the contrast raised: the printer turns dark grey into black and light grey
        // into white, so the motif's dark grey shows black, as on paper, and only the edges stay soft.
        // Then inverted for an inverted label.
        const float contrast = 1.4f;
        float s = invert ? -contrast : contrast, o = invert ? 0.5f + contrast / 2 : 0.5f - contrast / 2;
        float[][] grey =
        [
            [0.299f * s, 0.299f * s, 0.299f * s, 0, 0], [0.587f * s, 0.587f * s, 0.587f * s, 0, 0],
            [0.114f * s, 0.114f * s, 0.114f * s, 0, 0], [0, 0, 0, 1, 0], [o, o, o, 0, 1],
        ];
        using var attributes = new ImageAttributes();
        attributes.SetColorMatrix(new ColorMatrix(grey));
        attributes.SetWrapMode(WrapMode.TileFlipXY); // no grey fringe from outside the picture at its edges
        var target = new RectangleF(dots.Left * k, dots.Top * k, dots.Width * k, dots.Height * k);
        var interpolation = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        lock (picture)
            g.DrawImage(picture, [target.Location, new PointF(target.Right, target.Top), new PointF(target.Left, target.Bottom)],
                new RectangleF(0, 0, picture.Width, picture.Height), GraphicsUnit.Pixel, attributes);
        g.InterpolationMode = interpolation;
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
}
