namespace LabelPrinter;

/// <summary>A guide shown while dragging: a line across the label where an edge or centre lines up, in mm.</summary>
/// <param name="Vertical">A vertical line at x = <paramref name="Position"/>; otherwise horizontal at y.</param>
public readonly record struct Guide(bool Vertical, float Position);

/// <summary>
/// The lines a dragged element lines up with, in mm: the label's edges, its margin and its middle, and the
/// edges and middles of every other element (around their turned boxes).
/// </summary>
public sealed record SnapTargets(IReadOnlyList<float> Xs, IReadOnlyList<float> Ys)
{
    /// <summary>The other elements' boxes, for equal spacing (see <see cref="Spacing"/>).</summary>
    public IReadOnlyList<RectangleF> Boxes { get; init; } = [];

    public static SnapTargets For(SizeF label, float margin, IEnumerable<RectangleF> others)
    {
        var xs = new List<float> { 0, margin, label.Width / 2, label.Width - margin, label.Width };
        var ys = new List<float> { 0, margin, label.Height / 2, label.Height - margin, label.Height };
        var boxes = others.ToList();
        foreach (var o in boxes)
        {
            xs.AddRange([o.Left, o.X + o.Width / 2, o.Right]);
            ys.AddRange([o.Top, o.Y + o.Height / 2, o.Bottom]);
        }
        return new SnapTargets(xs, ys) { Boxes = boxes };
    }
}

/// <summary>
/// Lining up while dragging: an edge or the middle of the dragged element comes to rest on a target line
/// when within reach (a few screen pixels, given in mm), and a guide shows it. With a grid, an element that
/// lines up with nothing comes to rest on the grid instead. Holding Alt drags freely (the window's choice).
/// </summary>
public static class Snapping
{
    /// <summary>
    /// The move <paramref name="delta"/> adjusted so the moved box (<paramref name="start"/>: around the
    /// turned element) lines up, and the guides and equal gaps to show. <paramref name="grid"/>: grid step in
    /// mm, or 0. Lining up with an edge or a middle wins over an equal gap, which wins over the grid.
    /// </summary>
    public static (SizeF Delta, Guide[] Guides, GapMark[] Gaps) Move(RectangleF start, SizeF delta, SnapTargets targets, float reach, float grid)
    {
        var moved = ElementDrag.Move(start, delta);
        var guides = new List<Guide>();
        var gaps = new List<GapMark>();
        float Along(bool across, float[] own, IReadOnlyList<float> lines, float gridLine)
        {
            int before = guides.Count;
            float d = Axis(own, lines, reach, gridLine, grid, across, guides);
            if (guides.Count > before || Spacing.Equalize(moved, targets.Boxes, reach, across) is not var (shift, marks)) return d;
            gaps.AddRange(marks);
            return shift;
        }
        float dx = Along(true, [moved.Left, moved.X + moved.Width / 2, moved.Right], targets.Xs, moved.Left);
        float dy = Along(false, [moved.Top, moved.Y + moved.Height / 2, moved.Bottom], targets.Ys, moved.Top);
        return (new SizeF(delta.Width + dx, delta.Height + dy), [.. guides], [.. gaps]);
    }

    /// <summary>
    /// A straight box being sized by <paramref name="h"/>: the sides the handle moves line up with a target
    /// (or the grid), the others stay. Returns the box and the guides to show.
    /// </summary>
    public static (RectangleF Box, Guide[] Guides) Resize(RectangleF box, Grip h, SnapTargets targets, float reach, float grid)
    {
        var u = ElementFrame.Unit(h);
        var guides = new List<Guide>();
        float left = box.Left, right = box.Right, top = box.Top, bottom = box.Bottom;
        if (u.X < 0) left += Axis([left], targets.Xs, reach, left, grid, true, guides);
        if (u.X > 0) right += Axis([right], targets.Xs, reach, right, grid, true, guides);
        if (u.Y < 0) top += Axis([top], targets.Ys, reach, top, grid, false, guides);
        if (u.Y > 0) bottom += Axis([bottom], targets.Ys, reach, bottom, grid, false, guides);
        // Never past the opposite side: a snap that would turn the box inside out is not taken.
        if (right - left < ElementDrag.MinSizeMm || bottom - top < ElementDrag.MinSizeMm) return (box, []);
        return (RectangleF.FromLTRB(left, top, right, bottom), [.. guides]);
    }

    /// <summary>
    /// How far to shift along one axis: to the nearest target any of <paramref name="own"/> lines is within
    /// reach of (adding its guide), else to the grid line nearest <paramref name="gridLine"/>, else nothing.
    /// </summary>
    private static float Axis(float[] own, IReadOnlyList<float> targets, float reach, float gridLine, float grid, bool vertical, List<Guide> guides)
    {
        float best = float.MaxValue, target = 0;
        foreach (float o in own)
            foreach (float t in targets)
                if (Math.Abs(t - o) <= reach && Math.Abs(t - o) < Math.Abs(best)) { best = t - o; target = t; }
        if (best != float.MaxValue)
        {
            guides.Add(new Guide(vertical, target));
            return best;
        }
        return grid > 0 ? MathF.Round(gridLine / grid) * grid - gridLine : 0;
    }
}
