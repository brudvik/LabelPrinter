namespace LabelPrinter;

/// <summary>
/// The corners of the shapes drawn as polygons (triangle, diamond, star, arrow), fitted to a box: one place
/// for their geometry, so what is drawn and what a click touches are the same shape.
/// </summary>
public static class ShapeOutline
{
    /// <summary>Whether a kind is drawn as a polygon from <see cref="Points"/>.</summary>
    public static bool IsPolygon(ShapeKind kind) => kind is ShapeKind.Triangle or ShapeKind.Diamond or ShapeKind.Star or ShapeKind.Arrow;

    /// <summary>The shape's corners, in order round it, stretched to fill <paramref name="box"/> exactly.</summary>
    public static PointF[] Points(ShapeKind kind, RectangleF box)
    {
        var unit = Unit(kind);
        // Stretched by the corners' own extent, so a star's lower points reach the bottom of the box too.
        float minX = unit.Min(p => p.X), maxX = unit.Max(p => p.X), minY = unit.Min(p => p.Y), maxY = unit.Max(p => p.Y);
        float sx = box.Width / Math.Max(1e-6f, maxX - minX), sy = box.Height / Math.Max(1e-6f, maxY - minY);
        return [.. unit.Select(p => new PointF(box.X + (p.X - minX) * sx, box.Y + (p.Y - minY) * sy))];
    }

    /// <summary>The corners in a unit square (y down).</summary>
    private static PointF[] Unit(ShapeKind kind) => kind switch
    {
        ShapeKind.Triangle => [new(0.5f, 0), new(1, 1), new(0, 1)],
        ShapeKind.Diamond => [new(0.5f, 0), new(1, 0.5f), new(0.5f, 1), new(0, 0.5f)],
        ShapeKind.Arrow => [new(0, 0.3f), new(0.6f, 0.3f), new(0.6f, 0), new(1, 0.5f), new(0.6f, 1), new(0.6f, 0.7f), new(0, 0.7f)],
        ShapeKind.Star => Star(),
        _ => [new(0, 0), new(1, 0), new(1, 1), new(0, 1)],
    };

    /// <summary>Ten corners: five points on a circle and five between them on a smaller one, the first straight up.</summary>
    private static PointF[] Star()
    {
        var points = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            double angle = -Math.PI / 2 + i * Math.PI / 5;
            float r = i % 2 == 0 ? 0.5f : 0.2f;
            points[i] = new PointF(0.5f + r * (float)Math.Cos(angle), 0.5f + r * (float)Math.Sin(angle));
        }
        return points;
    }

    /// <summary>How far <paramref name="p"/> is from the nearest edge of the polygon (0 on an edge).</summary>
    public static float DistanceToEdge(PointF[] polygon, PointF p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < polygon.Length; i++)
        {
            PointF a = polygon[i], b = polygon[(i + 1) % polygon.Length];
            float dx = b.X - a.X, dy = b.Y - a.Y, length = dx * dx + dy * dy;
            float t = length == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / length, 0, 1);
            float ex = a.X + t * dx - p.X, ey = a.Y + t * dy - p.Y;
            best = Math.Min(best, MathF.Sqrt(ex * ex + ey * ey));
        }
        return best;
    }
}
