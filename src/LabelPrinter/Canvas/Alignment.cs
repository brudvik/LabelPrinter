namespace LabelPrinter;

/// <summary>Which side or middle Format › Align lines things up by.</summary>
public enum AlignTo { Left, Center, Right, Top, Middle, Bottom }

/// <summary>
/// Lining things up and spacing them evenly, in millimetres. Each thing is a box as drawn (a group is one
/// box round its members), and the answer is how far each must move, in the order given, so the caller
/// moves every element of a thing by the same step.
/// </summary>
public static class Alignment
{
    /// <summary>How far each box must move so its side or middle lies on <paramref name="reference"/>'s.</summary>
    public static SizeF[] Align(IReadOnlyList<RectangleF> boxes, RectangleF reference, AlignTo how) =>
        [.. boxes.Select(b => how switch
        {
            AlignTo.Left => new SizeF(reference.Left - b.Left, 0),
            AlignTo.Center => new SizeF(reference.X + reference.Width / 2 - (b.X + b.Width / 2), 0),
            AlignTo.Right => new SizeF(reference.Right - b.Right, 0),
            AlignTo.Top => new SizeF(0, reference.Top - b.Top),
            AlignTo.Middle => new SizeF(0, reference.Y + reference.Height / 2 - (b.Y + b.Height / 2)),
            _ => new SizeF(0, reference.Bottom - b.Bottom),
        })];

    /// <summary>
    /// How far each box must move so the gaps between them are equal, across (<paramref name="horizontal"/>)
    /// or down: the first and last stay, the rest spread between them in the order they lie. Fewer than
    /// three: nothing moves.
    /// </summary>
    public static SizeF[] Distribute(IReadOnlyList<RectangleF> boxes, bool horizontal)
    {
        var moves = new SizeF[boxes.Count];
        if (boxes.Count < 3) return moves;
        float Start(RectangleF b) => horizontal ? b.Left : b.Top;
        float Length(RectangleF b) => horizontal ? b.Width : b.Height;
        var order = Enumerable.Range(0, boxes.Count).OrderBy(i => Start(boxes[i]) + Length(boxes[i]) / 2).ToList();
        float first = Start(boxes[order[0]]);
        float end = order.Max(i => Start(boxes[i]) + Length(boxes[i]));
        float gap = (end - first - order.Sum(i => Length(boxes[i]))) / (boxes.Count - 1);
        float at = first;
        foreach (int i in order)
        {
            float d = at - Start(boxes[i]);
            moves[i] = horizontal ? new SizeF(d, 0) : new SizeF(0, d);
            at += Length(boxes[i]) + gap;
        }
        return moves;
    }

    /// <summary>
    /// The moves changed so no box ends up off the label (<paramref name="label"/>): one that would stick out
    /// is moved back just enough, as far as it fits. Lining up must never push something off the label.
    /// </summary>
    public static SizeF[] KeepOn(IReadOnlyList<RectangleF> boxes, SizeF[] moves, RectangleF label)
    {
        var kept = new SizeF[moves.Length];
        for (int i = 0; i < moves.Length; i++)
        {
            var b = boxes[i];
            float x = b.X + moves[i].Width, y = b.Y + moves[i].Height;
            if (b.Width <= label.Width) x = Math.Clamp(x, label.Left, label.Right - b.Width);
            if (b.Height <= label.Height) y = Math.Clamp(y, label.Top, label.Bottom - b.Height);
            kept[i] = new SizeF(x - b.X, y - b.Y);
        }
        return kept;
    }
}
