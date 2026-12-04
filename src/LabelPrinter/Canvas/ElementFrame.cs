namespace LabelPrinter;

/// <summary>What a point on the label touches: an element's body, one of its eight handles, the turning handle, or nothing.</summary>
public enum Grip
{
    None,
    Body,
    N,
    NE,
    E,
    SE,
    S,
    SW,
    W,
    NW,
    Rotate,
}

/// <summary>
/// The geometry of an element's box on the label, all in millimetres: where its handles are, what a point
/// touches, and turning points into the box's own frame (its centre at 0, 0, unturned), so moving a handle
/// works the same for a turned element as for a straight one.
/// </summary>
public static class ElementFrame
{
    /// <summary>Every handle, corners and edges, in the order they are drawn.</summary>
    public static readonly Grip[] Handles = [Grip.NW, Grip.N, Grip.NE, Grip.E, Grip.SE, Grip.S, Grip.SW, Grip.W];

    /// <summary>Where on the box's sides a handle sits: −0.5 (left/top) … 0.5 (right/bottom).</summary>
    public static PointF Unit(Grip h) => h switch
    {
        Grip.NW => new(-0.5f, -0.5f), Grip.N => new(0, -0.5f), Grip.NE => new(0.5f, -0.5f),
        Grip.E => new(0.5f, 0), Grip.SE => new(0.5f, 0.5f), Grip.S => new(0, 0.5f),
        Grip.SW => new(-0.5f, 0.5f), Grip.W => new(-0.5f, 0),
        _ => PointF.Empty,
    };

    public static PointF Centre(RectangleF box) => new(box.X + box.Width / 2, box.Y + box.Height / 2);

    /// <summary>A point on the label in the box's frame: relative to its centre, turned back.</summary>
    public static PointF ToLocal(RectangleF box, float rotation, PointF p)
    {
        var c = Centre(box);
        return Turn(new PointF(p.X - c.X, p.Y - c.Y), -rotation);
    }

    /// <summary>A point in the box's frame back on the label.</summary>
    public static PointF ToLabel(RectangleF box, float rotation, PointF local)
    {
        var c = Centre(box);
        var t = Turn(local, rotation);
        return new PointF(c.X + t.X, c.Y + t.Y);
    }

    /// <summary>Turns a vector clockwise (on screen, y down) by <paramref name="degrees"/>.</summary>
    public static PointF Turn(PointF v, float degrees)
    {
        double a = degrees * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
        return new PointF((float)(v.X * cos - v.Y * sin), (float)(v.X * sin + v.Y * cos));
    }

    /// <summary>Where a handle is on the label.</summary>
    public static PointF HandleAt(RectangleF box, float rotation, Grip h)
    {
        var u = Unit(h);
        return ToLabel(box, rotation, new PointF(u.X * box.Width, u.Y * box.Height));
    }

    /// <summary>The box's four corners on the label, clockwise from the top left.</summary>
    public static PointF[] Corners(RectangleF box, float rotation) =>
        [HandleAt(box, rotation, Grip.NW), HandleAt(box, rotation, Grip.NE), HandleAt(box, rotation, Grip.SE), HandleAt(box, rotation, Grip.SW)];

    /// <summary>The smallest straight rectangle around the turned box.</summary>
    public static RectangleF AxisBounds(RectangleF box, float rotation)
    {
        var c = Corners(box, rotation);
        float l = c.Min(p => p.X), t = c.Min(p => p.Y), r = c.Max(p => p.X), b = c.Max(p => p.Y);
        return RectangleF.FromLTRB(l, t, r, b);
    }

    /// <summary>
    /// What <paramref name="p"/> touches: a handle within <paramref name="reach"/> mm (handles take
    /// precedence, so a small element can still be sized), the body, or nothing.
    /// </summary>
    public static Grip HitTest(RectangleF box, float rotation, PointF p, float reach, bool handles = true)
    {
        if (handles)
        {
            Grip best = Grip.None;
            float bestDistance = reach;
            foreach (var h in Handles)
            {
                var at = HandleAt(box, rotation, h);
                float d = MathF.Sqrt((at.X - p.X) * (at.X - p.X) + (at.Y - p.Y) * (at.Y - p.Y));
                if (d <= bestDistance) { best = h; bestDistance = d; }
            }
            if (best != Grip.None) return best;
        }
        var local = ToLocal(box, rotation, p);
        return Math.Abs(local.X) <= box.Width / 2 && Math.Abs(local.Y) <= box.Height / 2 ? Grip.Body : Grip.None;
    }

    /// <summary>
    /// The direction a handle points on the label, in degrees clockwise from "up" (0 = N, 90 = E), for the
    /// matching sizing cursor of a turned element.
    /// </summary>
    public static float Direction(Grip h, float rotation)
    {
        var u = Unit(h);
        float baseAngle = MathF.Atan2(u.X, -u.Y) * 180 / MathF.PI;
        return ((baseAngle + rotation) % 360 + 360) % 360;
    }
}
