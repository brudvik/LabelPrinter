namespace LabelPrinter;

/// <summary>
/// Turning elements with the turning handle, all in millimetres and degrees clockwise (on screen, y down):
/// the angle the pointer makes around the centre, the new angle as the pointer moves (caught at the
/// quarter turns, or in 15° steps), and several elements turned together around one point.
/// </summary>
public static class ElementTurn
{
    /// <summary>How near (degrees) a quarter turn catches the angle when not stepping.</summary>
    public const float QuarterReach = 3f;

    /// <summary>The direction from <paramref name="centre"/> to <paramref name="p"/>, in degrees clockwise from "up".</summary>
    public static float AngleOf(PointF centre, PointF p) =>
        Normalize(MathF.Atan2(p.X - centre.X, centre.Y - p.Y) * 180 / MathF.PI);

    /// <summary>An angle as 0 ≤ a &lt; 360.</summary>
    public static float Normalize(float degrees)
    {
        float a = degrees % 360;
        if (a < 0) a += 360;
        return a >= 360 - 0.0001f ? 0 : a;
    }

    /// <summary>
    /// The angle an element turned from <paramref name="start"/> by the pointer going from
    /// <paramref name="fromAngle"/> to <paramref name="toAngle"/> around its centre: in steps of
    /// <paramref name="step"/> degrees when given (Shift), else caught at a quarter turn when near one.
    /// </summary>
    public static float Turned(float start, float fromAngle, float toAngle, float step = 0)
    {
        float a = Normalize(start + toAngle - fromAngle);
        if (step > 0) return Normalize(MathF.Round(a / step) * step);
        float quarter = MathF.Round(a / 90) * 90;
        return Math.Abs(a - quarter) <= QuarterReach ? Normalize(quarter) : a;
    }

    /// <summary>The element turned by <paramref name="delta"/> degrees around <paramref name="pivot"/>: its centre swings round, its own angle grows.</summary>
    public static LabelElement TurnAbout(LabelElement e, PointF pivot, float delta)
    {
        var box = e.Bounds;
        var c = ElementFrame.Centre(box);
        var v = ElementFrame.Turn(new PointF(c.X - pivot.X, c.Y - pivot.Y), delta);
        var moved = new RectangleF(pivot.X + v.X - box.Width / 2, pivot.Y + v.Y - box.Height / 2, box.Width, box.Height);
        return e.Placed(moved, Normalize((float)e.Rotation + delta));
    }
}
