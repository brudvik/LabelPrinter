using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// The part of the renderer that fills shapes with a pattern. A thermal printer has only black and white, so
/// a lighter fill must be made of marks: diagonal stripes, a grid of them, dots, or grey (every other
/// printer dot). The marks are sized in millimetres and whole printer dots, so they print the same at any
/// zoom, and are cut to the shape's outline.
/// </summary>
public static partial class LabelRenderer
{
    /// <summary>
    /// Fills <paramref name="outline"/> whole or with <paramref name="pattern"/>; <paramref name="mm"/> is one
    /// millimetre in pixels.
    /// </summary>
    private static void FillWith(Graphics g, Brush ink, GraphicsPath outline, FillPattern pattern, float mm)
    {
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (pattern == FillPattern.Solid)
        {
            g.FillPath(ink, outline);
            g.SmoothingMode = smoothing;
            return;
        }
        float dot = mm * 25.4f / Dpi; // one printer dot in pixels
        var state = g.Save();
        g.SetClip(outline, CombineMode.Intersect);
        var box = outline.GetBounds();
        switch (pattern)
        {
            case FillPattern.Stripes:
                Stripes(g, ink, box, mm, dot, rising: true);
                break;
            case FillPattern.Grid:
                Stripes(g, ink, box, mm, dot, rising: true);
                Stripes(g, ink, box, mm, dot, rising: false);
                break;
            case FillPattern.Dots:
                // Dots 0.5 mm across, 1.2 mm apart, every other row shifted half a step.
                float step = 1.2f * mm, d = Math.Max(dot * 2, 0.5f * mm);
                for (int row = 0; box.Y + row * step - step < box.Bottom; row++)
                    for (float x = box.X + (row % 2 == 0 ? 0 : step / 2) - step; x < box.Right + step; x += step)
                        g.FillEllipse(ink, x - d / 2, box.Y + row * step - d / 2, d, d);
                break;
            case FillPattern.Grey:
                // Every other printer dot, as a chequer: prints as an even grey.
                g.SmoothingMode = SmoothingMode.None;
                int columns = (int)Math.Ceiling(box.Width / dot) + 1;
                for (int row = 0; row * dot < box.Height + dot; row++)
                    for (int col = row % 2; col < columns; col += 2)
                        g.FillRectangle(ink, box.X + col * dot, box.Y + row * dot, dot, dot);
                break;
        }
        g.Restore(state);
        g.SmoothingMode = smoothing;
    }

    /// <summary>Diagonal stripes over <paramref name="box"/>, 1.5 mm apart, a third of a millimetre (and at least two dots) wide.</summary>
    private static void Stripes(Graphics g, Brush ink, RectangleF box, float mm, float dot, bool rising)
    {
        float step = 1.5f * mm, width = Math.Max(2 * dot, mm / 3);
        using var pen = new Pen(ink, width);
        for (float x = box.X - box.Height; x < box.Right + step; x += step)
        {
            if (rising) g.DrawLine(pen, x, box.Bottom, x + box.Height, box.Y);
            else g.DrawLine(pen, x, box.Y, x + box.Height, box.Bottom);
        }
    }
}
