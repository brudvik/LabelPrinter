namespace LabelPrinter;

/// <summary>
/// The turning handle on the label: a round handle above what is chosen, on a short stem. Dragging it turns
/// one element round its centre (caught at the quarter turns, in 15° steps with Shift; a code only in
/// quarter turns, as it is printed), or several together round the middle of the box around them. The
/// angle is shown by the pointer while turning.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>The angle shown while turning, or null.</summary>
    private float? _turnShown;

    /// <summary>How far (screen pixels) the turning handle sits above the box.</summary>
    private int TurnHandleGap => Px(22);

    /// <summary>
    /// The box the handles are on: the one chosen element's own (turned with it), or the straight box
    /// around several.
    /// </summary>
    private static RectangleF ChosenFrame(LabelDocument doc, List<int> chosen, out float rotation)
    {
        rotation = chosen.Count == 1 ? (float)doc.Elements[chosen[0]].Rotation : 0;
        return chosen.Count == 1 ? doc.Elements[chosen[0]].Bounds : SelectionBox.Around(chosen.Select(i => doc.Elements[i]));
    }

    /// <summary>Where the turning handle is on the label (mm), above the middle of the box's top side.</summary>
    private PointF TurnHandleAt(RectangleF box, float rotation) =>
        ElementFrame.ToLabel(box, rotation, new PointF(0, -box.Height / 2 - TurnHandleGap / PixelsPerMm));

    /// <summary>The chosen elements turned to follow the pointer at <paramref name="p"/>, by place in the list.</summary>
    private Dictionary<int, LabelElement> TurnTo(CanvasDrag drag, PointF p, Keys modifiers)
    {
        float step = (modifiers & Keys.Shift) != 0 ? 15 : 0;
        var placed = new Dictionary<int, LabelElement>();
        if (drag.Items.Count == 1)
        {
            var (index, start) = drag.Items[0];
            var pivot = ElementFrame.Centre(start.Bounds);
            float angle = ElementTurn.Turned((float)start.Rotation, ElementTurn.AngleOf(pivot, drag.StartMm), ElementTurn.AngleOf(pivot, p), step);
            if (start is CodeElement) angle = ElementTurn.Normalize(MathF.Round(angle / 90) * 90);
            placed[index] = start.Placed(start.Bounds, angle);
            _turnShown = angle;
        }
        else
        {
            var pivot = ElementFrame.Centre(drag.StartBox);
            float delta = ElementTurn.Turned(0, ElementTurn.AngleOf(pivot, drag.StartMm), ElementTurn.AngleOf(pivot, p), step);
            foreach (var (index, start) in drag.Items) placed[index] = ElementTurn.TurnAbout(start, pivot, delta);
            _turnShown = delta;
        }
        return placed;
    }

    /// <summary>The stem and round handle above the box, and the angle by the handle while turning.</summary>
    private void PaintTurnHandle(Graphics g, RectangleF box, float rotation, Func<PointF, PointF> screen)
    {
        var top = screen(ElementFrame.HandleAt(box, rotation, Grip.N));
        var at = screen(TurnHandleAt(box, rotation));
        using var stem = new Pen(SelectionColor, Math.Max(1, Px(1)));
        g.DrawLine(stem, top, at);
        float r = Px(5);
        using var fill = new SolidBrush(Color.White);
        using var border = new Pen(SelectionColor, Math.Max(1f, Px(1) * 1.5f));
        g.FillEllipse(fill, at.X - r, at.Y - r, 2 * r, 2 * r);
        g.DrawEllipse(border, at.X - r, at.Y - r, 2 * r, 2 * r);
        if (_turnShown is not float angle) return;
        string text = $"{angle:0.#}°";
        var size = g.MeasureString(text, Font);
        var tag = new RectangleF(at.X + r + Px(4), at.Y - size.Height / 2, size.Width + Px(6), size.Height);
        using var back = new SolidBrush(SelectionColor);
        g.FillRectangle(back, tag);
        TextRenderer.DrawText(g, text, Font, Rectangle.Round(tag), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
