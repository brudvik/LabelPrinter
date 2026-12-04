namespace LabelPrinter;

/// <summary>
/// The sums for dragging on the label, in millimetres: moving a box, and sizing it by a handle. Sizing
/// happens in the box's own frame, so a turned element grows along its own sides and the side or corner
/// opposite the handle stays where it is.
/// </summary>
public static class ElementDrag
{
    /// <summary>The smallest an element may be made, in mm (one millimetre is still easy to grab).</summary>
    public const float MinSizeMm = 1f;

    /// <summary>The box moved by <paramref name="delta"/>.</summary>
    public static RectangleF Move(RectangleF box, SizeF delta) => new(box.X + delta.Width, box.Y + delta.Height, box.Width, box.Height);

    /// <summary>
    /// The box after its handle <paramref name="h"/> was dragged from <paramref name="from"/> to
    /// <paramref name="to"/> (points on the label). With <paramref name="keepAspect"/> a corner keeps the
    /// box's proportions (pictures always do; others with Shift). Never smaller than <see cref="MinSizeMm"/>.
    /// </summary>
    public static RectangleF Resize(RectangleF box, float rotation, Handle h, PointF from, PointF to, bool keepAspect)
    {
        var u = ElementFrame.Unit(h);
        if (u == PointF.Empty) return box;
        var a = ElementFrame.ToLocal(box, rotation, from);
        var b = ElementFrame.ToLocal(box, rotation, to);
        float dx = b.X - a.X, dy = b.Y - a.Y;

        // The box's sides in its own frame; the handle's sides follow the pointer, the others stay.
        float left = -box.Width / 2, right = box.Width / 2, top = -box.Height / 2, bottom = box.Height / 2;
        if (u.X < 0) left = Math.Min(left + dx, right - MinSizeMm);
        if (u.X > 0) right = Math.Max(right + dx, left + MinSizeMm);
        if (u.Y < 0) top = Math.Min(top + dy, bottom - MinSizeMm);
        if (u.Y > 0) bottom = Math.Max(bottom + dy, top + MinSizeMm);

        if (keepAspect && u.X != 0 && u.Y != 0 && box.Width > 0 && box.Height > 0)
        {
            // The larger of the two changes wins, the opposite corner stays put.
            float scale = Math.Max((right - left) / box.Width, (bottom - top) / box.Height);
            float w = box.Width * scale, hgt = box.Height * scale;
            if (u.X < 0) left = right - w; else right = left + w;
            if (u.Y < 0) top = bottom - hgt; else bottom = top + hgt;
        }

        // The new centre, from the box's frame back on the label; the size is the sides' distance.
        var centre = ElementFrame.ToLabel(box, rotation, new PointF((left + right) / 2, (top + bottom) / 2));
        float width = right - left, height = bottom - top;
        return new RectangleF(centre.X - width / 2, centre.Y - height / 2, width, height);
    }
}
