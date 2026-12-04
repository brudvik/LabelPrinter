namespace LabelPrinter;

/// <summary>
/// Several elements chosen at once (or a group), in millimetres: the straight box around them all, which
/// is moved and sized as one, sizing every element in it in step; and which elements a dragged selection
/// rectangle catches.
/// </summary>
public static class SelectionBox
{
    /// <summary>The straight box around all <paramref name="elements"/> as drawn (turned ones included), or empty.</summary>
    public static RectangleF Around(IEnumerable<LabelElement> elements)
    {
        RectangleF? box = null;
        foreach (var e in elements)
        {
            var b = ElementFrame.AxisBounds(e.Bounds, (float)e.Rotation);
            box = box is { } r ? RectangleF.Union(r, b) : b;
        }
        return box ?? RectangleF.Empty;
    }

    /// <summary>
    /// <paramref name="e"/> as it lies in the box <paramref name="to"/> once <paramref name="from"/> was sized
    /// to it: its centre keeps its place relative to the box, its size scales with the box (along its own
    /// sides, so a quarter-turned element takes the other scale for each), its turn stays.
    /// </summary>
    public static LabelElement Scale(LabelElement e, RectangleF from, RectangleF to)
    {
        float sx = from.Width > 0 ? to.Width / from.Width : 1, sy = from.Height > 0 ? to.Height / from.Height : 1;
        var c = ElementFrame.Centre(e.Bounds);
        var centre = new PointF(to.X + (c.X - from.X) * sx, to.Y + (c.Y - from.Y) * sy);
        float turn = (((float)e.Rotation % 180) + 180) % 180;
        bool sideways = turn is > 45 and < 135;
        float w = (float)e.Width * (sideways ? sy : sx), h = (float)e.Height * (sideways ? sx : sy);
        w = Math.Max(ElementDrag.MinSizeMm, w);
        h = Math.Max(ElementDrag.MinSizeMm, h);
        return e.Placed(new RectangleF(centre.X - w / 2, centre.Y - h / 2, w, h), (float)e.Rotation);
    }

    /// <summary>The indices of the shown elements a selection rectangle <paramref name="band"/> touches.</summary>
    public static List<int> Caught(IReadOnlyList<LabelElement> elements, RectangleF band) =>
        [.. Enumerable.Range(0, elements.Count).Where(i => !elements[i].Hidden && !elements[i].Locked
            && ElementFrame.AxisBounds(elements[i].Bounds, (float)elements[i].Rotation).IntersectsWith(band))];

    /// <summary>The rectangle between two points, whichever way it was dragged.</summary>
    public static RectangleF Between(PointF a, PointF b) =>
        RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
}
