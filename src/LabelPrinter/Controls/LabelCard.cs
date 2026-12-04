using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// Draws a small picture of a label as a die-cut label: rounded corners on a soft shadow, as the main
/// window's preview shows it. Shared by the print preview's grid and the template picker, so a label looks
/// the same everywhere in the app.
/// </summary>
public static class LabelCard
{
    /// <summary>
    /// Draws <paramref name="picture"/> (already scaled to <paramref name="area"/>'s size) as a label card.
    /// </summary>
    /// <param name="scale">The screen's scaling (1 at 100 %), for the corner radius and shadow width.</param>
    public static void Draw(Graphics g, Bitmap picture, Rectangle area, float scale)
    {
        float radius = Math.Min(5 * scale, Math.Min(area.Width, area.Height) / 4f);
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // The shadow: a few widening, very faint rounded rectangles, a little below the label.
        int spread = Math.Max(1, (int)Math.Round(5 * scale));
        using (var shadow = new SolidBrush(Color.FromArgb(Theme.IsDark ? 18 : 10, 0, 0, 0)))
        {
            for (int i = spread; i >= 1; i--)
            {
                var r = RectangleF.Inflate(area, i, i);
                r.Offset(0, 2 * scale);
                using var shadowPath = Theme.RoundedRect(r, radius + i);
                g.FillPath(shadow, shadowPath);
            }
        }

        // The label itself, clipped to its rounded shape.
        using (var brush = new TextureBrush(picture) { WrapMode = WrapMode.Clamp })
        using (var path = Theme.RoundedRect(area, radius))
        {
            brush.TranslateTransform(area.X, area.Y);
            g.FillPath(brush, path);
        }
        g.SmoothingMode = smoothing;
    }

    /// <summary>
    /// A label drawn as it prints (one pixel per printer dot), scaled down to <paramref name="size"/> for a
    /// thumbnail. Smooth scaling: at this size the dots blend to grey rather than flicker in and out.
    /// </summary>
    public static Bitmap Thumbnail(Bitmap label, Size size)
    {
        var thumb = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height));
        using var g = Graphics.FromImage(thumb);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(label, new Rectangle(Point.Empty, thumb.Size));
        return thumb;
    }
}
