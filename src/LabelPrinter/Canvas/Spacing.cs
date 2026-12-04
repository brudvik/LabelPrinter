namespace LabelPrinter;

/// <summary>
/// A gap shown while dragging, in mm: along x from <paramref name="From"/> to <paramref name="To"/> at height
/// <paramref name="At"/> when <paramref name="Across"/>, otherwise along y at x = <paramref name="At"/>.
/// </summary>
public readonly record struct GapMark(bool Across, float From, float To, float At)
{
    /// <summary>How long the gap is, in mm (shown on its mark).</summary>
    public float Length => To - From;
}

/// <summary>
/// Equal spacing while dragging, as in Figma and PowerPoint: an element moved between two others comes to
/// rest in the middle, or at the same distance from its neighbour as other elements in the same row (or
/// column) are from each other; the equal gaps are shown. Only elements side by side with it count.
/// </summary>
public static class Spacing
{
    /// <summary>
    /// How far to shift <paramref name="moved"/> across (or down, when not <paramref name="across"/>) so a
    /// gap evens out, if one is within <paramref name="reach"/>; with the gaps to mark. Null: nothing near.
    /// </summary>
    public static (float Shift, GapMark[] Marks)? Equalize(RectangleF moved, IReadOnlyList<RectangleF> others, float reach, bool across)
    {
        // Worked out across; down is the same with x and y swapped.
        var m = across ? moved : Swap(moved);
        var row = others.Select(o => across ? o : Swap(o)).Where(o => o.Top < m.Bottom && o.Bottom > m.Top).ToList();
        float mid = m.X + m.Width / 2;
        var lefts = row.Where(o => o.Right <= mid && o.X + o.Width / 2 < mid).ToList();
        var rights = row.Where(o => o.Left >= mid && o.X + o.Width / 2 > mid).ToList();
        RectangleF? a = lefts.Count > 0 ? lefts.MaxBy(o => o.Right) : null;
        RectangleF? b = rights.Count > 0 ? rights.MinBy(o => o.Left) : null;

        var candidates = new List<(float X, List<(RectangleF U, RectangleF V)> Pairs)>();
        RectangleF At(float x) => new(x, m.Y, m.Width, m.Height);
        if (a is { } l && b is { } r && r.Left - l.Right >= m.Width)
        {
            float x = (l.Right + r.Left - m.Width) / 2;
            candidates.Add((x, [(l, At(x)), (At(x), r)]));
        }
        // The gaps between the other elements in the row, each as it lies.
        var ordered = row.OrderBy(o => o.Left).ToList();
        for (int i = 0; i + 1 < ordered.Count; i++)
        {
            var (p, q) = (ordered[i], ordered[i + 1]);
            float g = q.Left - p.Right;
            if (g <= 0 || q.Top >= p.Bottom || q.Bottom <= p.Top) continue;
            if (a is { } l2 && l2 != p) candidates.Add((l2.Right + g, [(l2, At(l2.Right + g)), (p, q)]));
            if (b is { } r2 && r2 != q) candidates.Add((r2.Left - g - m.Width, [(At(r2.Left - g - m.Width), r2), (p, q)]));
        }

        var best = candidates.Where(c => Math.Abs(c.X - m.X) <= reach).OrderBy(c => Math.Abs(c.X - m.X)).FirstOrDefault();
        if (best.Pairs is null) return null;
        var marks = best.Pairs.Select(pair =>
        {
            float at = (Math.Max(pair.U.Top, pair.V.Top) + Math.Min(pair.U.Bottom, pair.V.Bottom)) / 2;
            return new GapMark(across, pair.U.Right, pair.V.Left, at);
        }).ToArray();
        return (best.X - m.X, marks);
    }

    private static RectangleF Swap(RectangleF r) => new(r.Y, r.X, r.Height, r.Width);
}
