using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LabelPrinter;

/// <summary>
/// How each kind of item is drawn in its box: text as large as fits, a code on whole printer dots so it
/// scans, a picture converted to dots once (photos dithered, logos thresholded) and kept while it is reused.
/// </summary>
public static partial class LabelRenderer
{
    /// <summary>
    /// A shape in its box (pixels): a line across the middle, a frame inside the box's edge, or an ellipse,
    /// <paramref name="stroke"/> pixels thick or filled. The outline lies inside the box, so the box shows
    /// exactly what is drawn.
    /// </summary>
    private static void DrawShape(Graphics g, SceneShape shape, RectangleF px, float stroke, Color fg)
    {
        using var brush = new SolidBrush(fg);
        switch (shape.Shape)
        {
            case ShapeKind.Line:
                g.FillRectangle(brush, px.X, px.Y + (px.Height - stroke) / 2, px.Width, stroke);
                break;
            case ShapeKind.Rectangle when shape.Filled:
                g.FillRectangle(brush, px);
                break;
            case ShapeKind.Rectangle:
                // Four bars rather than a pen: crisp on whole dots, and never wider than the box.
                float t = Math.Min(stroke, Math.Min(px.Width, px.Height) / 2);
                g.FillRectangle(brush, px.X, px.Y, px.Width, t);
                g.FillRectangle(brush, px.X, px.Bottom - t, px.Width, t);
                g.FillRectangle(brush, px.X, px.Y + t, t, px.Height - 2 * t);
                g.FillRectangle(brush, px.Right - t, px.Y + t, t, px.Height - 2 * t);
                break;
            case ShapeKind.Ellipse:
                var smoothing = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (shape.Filled) g.FillEllipse(brush, px);
                else
                {
                    using var pen = new Pen(fg, stroke);
                    g.DrawEllipse(pen, px.X + stroke / 2, px.Y + stroke / 2, Math.Max(0, px.Width - stroke), Math.Max(0, px.Height - stroke));
                }
                g.SmoothingMode = smoothing;
                break;
        }
    }

    /// <summary>
    /// Draws one item in its box. An unturned item is drawn in place; a turned one in a frame turned about the
    /// box's centre, with its own top left corner at (0, 0). Codes and pictures are placed in printer dots
    /// either way, so a code turned by a quarter still has every module on whole dots and scans.
    /// </summary>
    /// <returns>Why a code could not be drawn, or null.</returns>
    private static string? DrawItem(Graphics g, SceneItem item, float dpi, Color fg, bool invert, bool forPrinter)
    {
        const float dotsPerMm = Dpi / 25.4f;
        float k = dpi / Dpi; // pixels per printer dot
        var b = item.BoundsMm;
        float rotation = item is SceneCode ? MathF.Round(item.Rotation / 90f) * 90f : item.Rotation;
        rotation = (rotation % 360 + 360) % 360;

        Rectangle dots;  // the box in printer dots, for codes and pictures
        RectangleF px;   // the box in pixels, for text
        var state = g.Save();
        try
        {
            if (rotation == 0)
            {
                dots = Rectangle.FromLTRB((int)MathF.Round(b.Left * dotsPerMm), (int)MathF.Round(b.Top * dotsPerMm),
                    (int)MathF.Round(b.Right * dotsPerMm), (int)MathF.Round(b.Bottom * dotsPerMm));
                px = new RectangleF(b.X * dotsPerMm * k, b.Y * dotsPerMm * k, b.Width * dotsPerMm * k, b.Height * dotsPerMm * k);
            }
            else
            {
                var size = new Size((int)MathF.Round(b.Width * dotsPerMm), (int)MathF.Round(b.Height * dotsPerMm));
                g.TranslateTransform((b.X + b.Width / 2) * dotsPerMm * k, (b.Y + b.Height / 2) * dotsPerMm * k);
                g.RotateTransform(rotation);
                g.TranslateTransform(-size.Width * k / 2f, -size.Height * k / 2f);
                dots = new Rectangle(Point.Empty, size);
                px = new RectangleF(0, 0, b.Width * dotsPerMm * k, b.Height * dotsPerMm * k);
            }

            switch (item)
            {
                case SceneText text:
                    DrawText(g, text, px, fg);
                    return null;
                case SceneCode code:
                    return DrawCodeItem(g, code, dots, k, fg);
                case ScenePicture picture when dots.Width > 0 && dots.Height > 0:
                    DrawPicture(g, picture.Picture, FitPicture(picture.Picture.Size, dots), k, picture.Dither, invert,
                        smooth: !forPrinter && !picture.Dither);
                    return null;
                case SceneShape shape:
                    DrawShape(g, shape, px, Math.Max(k, shape.StrokeMm * dotsPerMm * k), fg);
                    return null;
                default:
                    return null;
            }
        }
        finally
        {
            g.Restore(state);
        }
    }

    /// <summary>The text in its box (pixels): as large as fits, or at its own size, aligned as set.</summary>
    private static void DrawText(Graphics g, SceneText t, RectangleF area, Color fg)
    {
        if (string.IsNullOrEmpty(t.Text) || area.Width <= 4 || area.Height <= 4) return;
        using var fmt = new StringFormat { Alignment = t.HAlign, LineAlignment = t.VAlign, Trimming = StringTrimming.None };
        var style = t.Bold ? FontStyle.Bold : FontStyle.Regular;
        float sizePt = t.AutoFit ? FindFittingSize(g, t.Text, t.FontFamily, style, area, fmt) : t.FontSizePt;
        using var font = CreateFont(t.FontFamily, sizePt, style);
        using var brush = new SolidBrush(fg);
        g.DrawString(t.Text, font, brush, area, fmt);
    }

    /// <summary>
    /// A code as large as its box (printer dots) allows with whole-dot modules, centred; a barcode fills the
    /// box's width with its digits along the bottom. Returns why it cannot be drawn, or null.
    /// </summary>
    private static string? DrawCodeItem(Graphics g, SceneCode c, Rectangle box, float k, Color fg)
    {
        var (m, problem) = BarcodeEncoder.Encode(c.CodeType, c.Data);
        if (m is null) return problem;
        if (!m.IsLinear)
        {
            int module = Math.Min(box.Width, box.Height) / m.Width;
            if (module < MinModuleDots) return Strings.CodeDoesNotFit;
            int side = m.Width * module;
            var code = new Rectangle(box.X + (box.Width - side) / 2, box.Y + (box.Height - side) / 2, side, side);
            DrawCode(g, m, new CodeLayout(code, module, Rectangle.Empty, Rectangle.Empty), k, fg);
            return null;
        }

        int captionH = MmToDots(2.8f), captionGap = MmToDots(0.4f);
        int barModule = box.Width / m.Width;
        int barsH = box.Height - captionH - captionGap;
        if (barModule < MinModuleDots || barsH < MmToDots(3f)) return Strings.CodeDoesNotFit;
        int width = m.Width * barModule;
        var bars = new Rectangle(box.X + (box.Width - width) / 2, box.Y, width, barsH);
        var caption = new Rectangle(bars.X, bars.Bottom + captionGap, width, captionH);
        DrawCode(g, m, new CodeLayout(bars, barModule, Rectangle.Empty, caption), k, fg);
        return null;
    }

    /// <summary>
    /// Where a picture goes in its box: as large as its proportions allow, centred. A box already of the
    /// picture's proportions (within a dot, as the automatic layout makes them) is used as it is.
    /// </summary>
    private static Rectangle FitPicture(Size picture, Rectangle box)
    {
        var size = ImageDithering.FitSize(picture, box.Size);
        if (box.Width - size.Width <= 1 && box.Height - size.Height <= 1) return box;
        return new Rectangle(box.X + (box.Width - size.Width) / 2, box.Y + (box.Height - size.Height) / 2, size.Width, size.Height);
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
                // Paper shows through: the white of a picture does not cover what lies under it.
                converted.MakeTransparent(Color.White);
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
        // Ink as coverage: every pixel is drawn in the ink colour (black, or white on an inverted label), as
        // opaque as the picture is dark there, with the contrast raised: the printer turns dark grey into
        // black and light grey into white, so only the edges stay soft. Paper, and the picture's own
        // transparent parts, cover nothing, so the picture can lie over other things on the label.
        // Coverage = c·(alpha − luminance) + (0.5 − c/2): black 1, white 0, transparent 0.
        const float c = 1.4f;
        float ink = invert ? 1 : 0;
        float[][] grey =
        [
            [0, 0, 0, -c * 0.299f, 0], [0, 0, 0, -c * 0.587f, 0], [0, 0, 0, -c * 0.114f, 0],
            [0, 0, 0, c, 0], [ink, ink, ink, 0.5f - c / 2, 1],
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
