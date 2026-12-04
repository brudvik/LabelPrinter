using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>How shapes are drawn: a line, a frame (straight or with rounded corners) and an ellipse.</summary>
public static partial class LabelRenderer
{
    /// <summary>The radius of a frame's rounded corners, in millimetres (less on a small frame).</summary>
    public const float CornerMm = 2f;

    /// <summary>
    /// A shape in its box (pixels): a line across the middle, a frame inside the box's edge, or an ellipse,
    /// <paramref name="stroke"/> pixels thick or filled. The outline lies inside the box, so the box shows
    /// exactly what is drawn. A rounded frame's corners have radius <paramref name="corner"/> pixels.
    /// </summary>
    private static void DrawShape(Graphics g, SceneShape shape, RectangleF px, float stroke, float corner, Color fg)
    {
        using var brush = new SolidBrush(fg);
        switch (shape.Shape)
        {
            case ShapeKind.Line:
                g.FillRectangle(brush, px.X, px.Y + (px.Height - stroke) / 2, px.Width, stroke);
                break;
            case ShapeKind.Rectangle when shape.Rounded:
                DrawRoundedFrame(g, brush, px, shape.Filled ? 0 : stroke, Math.Min(corner, Math.Min(px.Width, px.Height) / 3));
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
    /// A frame with rounded corners: the ring between the outer outline and one <paramref name="stroke"/>
    /// inside it (filled whole when the stroke is 0), so the line is equally thick all round.
    /// </summary>
    private static void DrawRoundedFrame(Graphics g, Brush brush, RectangleF px, float stroke, float radius)
    {
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath(FillMode.Alternate);
        AddRounded(path, px, radius);
        var inner = RectangleF.Inflate(px, -stroke, -stroke);
        if (stroke > 0 && inner.Width > 0 && inner.Height > 0) AddRounded(path, inner, Math.Max(0, radius - stroke));
        g.FillPath(brush, path);
        g.SmoothingMode = smoothing;
    }

    private static void AddRounded(GraphicsPath path, RectangleF r, float radius)
    {
        if (radius <= 0.5f)
        {
            path.AddRectangle(r);
            return;
        }
        float d = radius * 2;
        path.StartFigure();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
    }
}
