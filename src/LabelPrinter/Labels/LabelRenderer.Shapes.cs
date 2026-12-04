using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// How shapes are drawn: a line (whole, dashed or dotted, with or without arrowheads), a frame (straight or
/// with rounded corners), an ellipse, and the polygons (triangle, diamond, star, arrow), as an outline or
/// filled, whole or with a pattern (see LabelRenderer.Patterns.cs).
/// </summary>
public static partial class LabelRenderer
{
    /// <summary>The radius of a frame's rounded corners, in millimetres (less on a small frame).</summary>
    public const float CornerMm = 2f;

    /// <summary>
    /// A shape in its box (pixels): a line across the middle, a frame inside the box's edge, or an ellipse,
    /// <paramref name="stroke"/> pixels thick or filled. The outline lies inside the box, so the box shows
    /// exactly what is drawn. <paramref name="mm"/> is one millimetre in pixels.
    /// </summary>
    private static void DrawShape(Graphics g, SceneShape shape, RectangleF px, float stroke, float mm, Color fg)
    {
        using var brush = new SolidBrush(fg);
        float corner = CornerMm * mm;
        bool patterned = shape.Filled && shape.Shape != ShapeKind.Line && shape.Pattern != FillPattern.Solid;
        bool dashed = shape.Dash != LineDash.Solid && !(shape.Filled && shape.Shape != ShapeKind.Line);
        // A pattern, and every polygon, fills by its outline; a whole frame or ellipse keeps its own crisp way.
        if (shape.Filled && shape.Shape != ShapeKind.Line && (patterned || ShapeOutline.IsPolygon(shape.Shape)))
        {
            float radius = Math.Min(corner, Math.Min(px.Width, px.Height) / 3);
            using (var outline = FillOutline(shape, px, radius)) FillWith(g, brush, outline, shape.Pattern, mm);
            if (!patterned) return;
            // A pattern has no edge of its own: the outline is drawn round it, so the shape still reads as one.
            using var edge = FillOutline(shape, RectangleF.Inflate(px, -stroke / 2, -stroke / 2), Math.Max(0, radius - stroke / 2));
            DrawDashed(g, fg, edge, stroke, shape.Dash, LineJoin.Round);
            return;
        }
        switch (shape.Shape)
        {
            case ShapeKind.Line:
                DrawLine(g, brush, shape, px, stroke, mm);
                break;
            case ShapeKind.Rectangle when dashed:
                using (var path = new GraphicsPath())
                {
                    var inset = RectangleF.Inflate(px, -stroke / 2, -stroke / 2);
                    AddRounded(path, inset, shape.Rounded ? Math.Max(0, Math.Min(corner, Math.Min(px.Width, px.Height) / 3) - stroke / 2) : 0);
                    DrawDashed(g, fg, path, stroke, shape.Dash);
                }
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
                    using var path = new GraphicsPath();
                    path.AddEllipse(px.X + stroke / 2, px.Y + stroke / 2, Math.Max(0, px.Width - stroke), Math.Max(0, px.Height - stroke));
                    DrawDashed(g, fg, path, stroke, shape.Dash);
                }
                g.SmoothingMode = smoothing;
                break;
            case var kind when ShapeOutline.IsPolygon(kind):
                // The outline inside the box: the corners pulled in by half the line, its joins rounded so a
                // star's points do not poke out.
                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(ShapeOutline.Points(kind, RectangleF.Inflate(px, -stroke / 2, -stroke / 2)));
                    DrawDashed(g, fg, path, stroke, shape.Dash, LineJoin.Round);
                }
                break;
        }
    }

    /// <summary>The outline a filled shape fills: its frame (rounded or not), ellipse or polygon.</summary>
    private static GraphicsPath FillOutline(SceneShape shape, RectangleF px, float corner)
    {
        var path = new GraphicsPath();
        if (ShapeOutline.IsPolygon(shape.Shape)) path.AddPolygon(ShapeOutline.Points(shape.Shape, px));
        else if (shape.Shape == ShapeKind.Ellipse) path.AddEllipse(px);
        else AddRounded(path, px, shape.Rounded ? corner : 0);
        return path;
    }

    /// <summary>
    /// A line across the middle of its box: a bar, or dashes or dots along it, with a filled arrowhead at
    /// either end if asked (the bar then stops where the arrowhead begins).
    /// </summary>
    private static void DrawLine(Graphics g, Brush brush, SceneShape shape, RectangleF px, float stroke, float mm)
    {
        float y = px.Y + px.Height / 2;
        float head = Math.Max(stroke * 3.5f, 1.4f * mm), half = Math.Max(stroke * 1.6f, 0.7f * mm);
        float from = px.X + (shape.StartArrow ? head * 0.8f : 0), to = px.Right - (shape.EndArrow ? head * 0.8f : 0);
        if (shape.Dash == LineDash.Solid) g.FillRectangle(brush, from, y - stroke / 2, Math.Max(0, to - from), stroke);
        else
        {
            // Dashes three strokes long with gaps of two; dots one stroke square with a gap of one.
            float on = shape.Dash == LineDash.Dashed ? stroke * 3 : stroke, off = shape.Dash == LineDash.Dashed ? stroke * 2 : stroke;
            for (float x = from; x < to; x += on + off)
                g.FillRectangle(brush, x, y - stroke / 2, Math.Min(on, to - x), stroke);
        }
        if (!shape.StartArrow && !shape.EndArrow) return;
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (shape.EndArrow)
            g.FillPolygon(brush, [new PointF(px.Right, y), new PointF(px.Right - head, y - half), new PointF(px.Right - head, y + half)]);
        if (shape.StartArrow)
            g.FillPolygon(brush, [new PointF(px.X, y), new PointF(px.X + head, y - half), new PointF(px.X + head, y + half)]);
        g.SmoothingMode = smoothing;
    }

    /// <summary>An outline along <paramref name="path"/>, whole, dashed or dotted, <paramref name="stroke"/> pixels thick.</summary>
    private static void DrawDashed(Graphics g, Color fg, GraphicsPath path, float stroke, LineDash dash, LineJoin join = LineJoin.Miter)
    {
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(fg, stroke) { LineJoin = join };
        if (dash == LineDash.Dashed) pen.DashPattern = [3f, 2f];
        else if (dash == LineDash.Dotted) pen.DashPattern = [1f, 1f];
        g.DrawPath(pen, path);
        g.SmoothingMode = smoothing;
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
