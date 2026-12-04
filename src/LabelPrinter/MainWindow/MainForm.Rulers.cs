namespace LabelPrinter;

/// <summary>
/// Rulers along the label's top and left edges, in millimetres from its corner (View › Rulers): a tick each
/// millimetre when there is room, longer every five, numbered every ten (or five, when zoomed in). What is
/// chosen shows as a band on them, and the pointer as a thin line, so a place can be read off exactly.
/// </summary>
public sealed partial class MainForm
{
    private readonly Toggle _showRulers;
    private PointF? _pointerMm;

    /// <summary>Room for the numbers over the ticks, at any text size.</summary>
    private int RulerThickness => Math.Max(Px(16), (int)(Font.Height * 0.78f) + Px(7));
    private int RulerGap => Px(3);

    /// <summary>Draws both rulers beside <paramref name="label"/> (its place on screen).</summary>
    private void PaintRulers(Graphics g, Rectangle label)
    {
        if (!_showRulers.Checked || label.Width <= 0) return;
        float k = PixelsPerMm;
        int t = RulerThickness;
        var top = new Rectangle(label.X, label.Y - RulerGap - t, label.Width, t);
        var left = new Rectangle(label.X - RulerGap - t, label.Y, t, label.Height);
        var doc = CurrentDocument();
        var chosen = SelectedIndices(doc);
        RectangleF? band = chosen.Count == 0 ? null
            : chosen.Select(i => ElementFrame.AxisBounds(doc.Elements[i].Bounds, (float)doc.Elements[i].Rotation))
                .Aggregate(RectangleF.Union);
        PaintRuler(g, top, k, horizontal: true, band is { } b ? (b.Left, b.Right) : null, _pointerMm?.X);
        PaintRuler(g, left, k, horizontal: false, band is { } c ? (c.Top, c.Bottom) : null, _pointerMm?.Y);
    }

    private void PaintRuler(Graphics g, Rectangle area, float k, bool horizontal, (float From, float To)? band, float? pointer)
    {
        var box = new RectangleF(area.X, area.Y, area.Width - 1, area.Height - 1);
        Theme.FillRounded(g, Theme.Card, box, Px(3));
        float length = (horizontal ? area.Width : area.Height) / k;
        float Along(float mm) => (horizontal ? area.X : area.Y) + mm * k;

        if (band is var (from, to))
        {
            from = Math.Clamp(from, 0, length);
            to = Math.Clamp(to, 0, length);
            using var tint = new SolidBrush(Theme.Accent.WithAlpha(Theme.IsDark ? 90 : 50));
            if (to > from)
                g.FillRectangle(tint, horizontal ? RectangleF.FromLTRB(Along(from), area.Y, Along(to), area.Bottom)
                    : RectangleF.FromLTRB(area.X, Along(from), area.Right, Along(to)));
        }

        using var tick = new Pen(Theme.TextSecondary);
        using var font = new Font(Font.FontFamily, Font.Size * 0.78f);
        int numberEvery = k * 10 < 28 ? 20 : k * 5 >= 40 ? 5 : 10;
        bool everyMm = k >= 4;
        int end = (int)Math.Floor(length + 0.001f);
        for (int mm = 0; mm <= end; mm++)
        {
            bool five = mm % 5 == 0, numbered = mm % numberEvery == 0;
            if (!five && !everyMm) continue;
            float depth = horizontal ? area.Height : area.Width;
            float size = depth * (numbered ? 0.4f : five ? 0.3f : 0.18f); // the numbers sit above the ticks
            float p = Along(mm);
            if (horizontal) g.DrawLine(tick, p, area.Bottom - 1, p, area.Bottom - 1 - size);
            else g.DrawLine(tick, area.Right - 1, p, area.Right - 1 - size, p);
            if (!numbered || mm == 0) continue;
            string text = mm.ToString(System.Globalization.CultureInfo.CurrentCulture);
            var sz = TextRenderer.MeasureText(text, font);
            var at = horizontal ? new Point((int)p + Px(2), area.Y) : new Point(area.X, (int)p + Px(1));
            if (horizontal ? at.X + sz.Width > area.Right : at.Y + sz.Height > area.Bottom) continue;
            TextRenderer.DrawText(g, text, font, at, Theme.TextSecondary, TextFormatFlags.NoPadding);
        }

        if (pointer is float mmAt && mmAt >= 0 && mmAt <= length)
        {
            using var line = new Pen(Theme.Accent, Math.Max(1, Px(1)));
            float p = Along(mmAt);
            if (horizontal) g.DrawLine(line, p, area.Y, p, area.Bottom);
            else g.DrawLine(line, area.X, p, area.Right, p);
        }
    }

    /// <summary>The pointer moved over the canvas: its place on the rulers follows (null when it left).</summary>
    private void TrackPointer(Point? at)
    {
        _pointerMm = at is Point p ? ToMm(p) : null;
        if (!_showRulers.Checked) return;
        var label = LabelOnScreen();
        int reach = RulerGap + RulerThickness;
        _preview.Invalidate(new Rectangle(label.X, label.Y - reach, label.Width, reach));
        _preview.Invalidate(new Rectangle(label.X - reach, label.Y, reach, label.Height));
    }
}
