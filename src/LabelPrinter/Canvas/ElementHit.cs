namespace LabelPrinter;

/// <summary>
/// Whether a click touches an element as it is drawn: an unfilled frame, ellipse or polygon only along its
/// outline, so what lies inside it can still be clicked, however the elements are stacked.
/// </summary>
public static class ElementHit
{
    /// <summary>
    /// True when <paramref name="p"/> (mm) touches <paramref name="e"/>. With <paramref name="outlineOnly"/>
    /// false, any point inside an unfilled shape's box counts too (the second try, when nothing was hit,
    /// so an empty frame can still be taken by its inside).
    /// </summary>
    public static bool Touches(LabelElement e, PointF p, float reach, bool outlineOnly = true)
    {
        if (e.Hidden || e.Locked) return false; // switched off or locked in the layers list: clicks go through
        var box = e.Bounds;
        float rotation = (float)e.Rotation;
        if (ElementFrame.HitTest(box, rotation, p, reach, handles: false) != Grip.Body) return false;
        if (!outlineOnly || e is not ShapeElement { Filled: false, Shape: not ShapeKind.Line } shape) return true;

        var local = ElementFrame.ToLocal(box, rotation, p);
        float band = (float)shape.StrokeMm + reach;
        float hw = box.Width / 2, hh = box.Height / 2;
        if (ShapeOutline.IsPolygon(shape.Shape))
            return ShapeOutline.DistanceToEdge(ShapeOutline.Points(shape.Shape, new RectangleF(-hw, -hh, box.Width, box.Height)), local) <= band;
        if (shape.Shape == ShapeKind.Rectangle)
            return Math.Min(hw - Math.Abs(local.X), hh - Math.Abs(local.Y)) <= band;
        if (hw <= 0 || hh <= 0) return true;
        // Distance from the ellipse, roughly: how far from 1 the point's scaled radius is, times the half axes.
        float r = MathF.Sqrt(local.X * local.X / (hw * hw) + local.Y * local.Y / (hh * hh));
        return Math.Abs(r - 1) * Math.Min(hw, hh) <= band;
    }

    /// <summary>
    /// The topmost element <paramref name="p"/> touches (its index), or −1: first along outlines, then, if
    /// nothing was touched, inside the boxes of unfilled shapes.
    /// </summary>
    public static int Topmost(IReadOnlyList<LabelElement> elements, PointF p, float reach)
    {
        foreach (bool outlineOnly in new[] { true, false })
            for (int i = elements.Count - 1; i >= 0; i--)
                if (Touches(elements[i], p, reach, outlineOnly)) return i;
        return -1;
    }
}
