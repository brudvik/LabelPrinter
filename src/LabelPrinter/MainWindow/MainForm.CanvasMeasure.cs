using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// What the label shows while something is dragged, besides the guides: the equal gaps it came to rest at
/// (a line with ends and its length in mm), and a small badge under it with where it is, how big, or its
/// angle, so it can be placed exactly without looking away at the fields.
/// </summary>
public sealed partial class MainForm
{
    private GapMark[] _gaps = [];

    /// <summary>A pink unlike the guides' colour, as equal spacing is marked in drawing programs.</summary>
    private static readonly Color GapColor = Color.FromArgb(232, 62, 140);

    private void PaintGaps(Graphics g, Rectangle label, float k)
    {
        if (_gaps.Length == 0) return;
        using var pen = new Pen(GapColor, Math.Max(1, Px(1)));
        using var font = new Font(Font.FontFamily, Font.Size * 0.8f);
        int tick = Px(4);
        foreach (var gap in _gaps)
        {
            float a = gap.From * k, b = gap.To * k, at = gap.At * k;
            PointF from = gap.Across ? new(label.X + a, label.Y + at) : new(label.X + at, label.Y + a);
            PointF to = gap.Across ? new(label.X + b, label.Y + at) : new(label.X + at, label.Y + b);
            g.DrawLine(pen, from, to);
            foreach (var end in new[] { from, to })
                if (gap.Across) g.DrawLine(pen, end.X, end.Y - tick, end.X, end.Y + tick);
                else g.DrawLine(pen, end.X - tick, end.Y, end.X + tick, end.Y);
            var mid = new PointF((from.X + to.X) / 2, (from.Y + to.Y) / 2);
            PaintBadge(g, font, gap.Length.ToString("0.#"), mid, GapColor, Color.White);
        }
    }

    /// <summary>Under what is being dragged: X and Y when moving, width × height when sizing, the angle when turning.</summary>
    private void PaintDragBadge(Graphics g, Rectangle label, float k)
    {
        if (_drag is not { Started: true } drag) return;
        var doc = _arrangement;
        if (drag.Items.Any(x => x.Index >= doc.Elements.Count)) return;
        var elements = drag.Items.Select(x => doc.Elements[x.Index]).ToList();
        var box = SelectionBox.Around(elements);
        string text = drag.Grip switch
        {
            Grip.Rotate => $"{elements[0].Rotation:0.#}°",
            Grip.Body => $"X {box.X:0.0}   Y {box.Y:0.0} mm",
            _ => elements.Count == 1
                ? $"{elements[0].Width:0.0} × {elements[0].Height:0.0} mm"
                : $"{box.Width:0.0} × {box.Height:0.0} mm",
        };
        using var font = new Font(Font.FontFamily, Font.Size * 0.85f);
        var under = new PointF(label.X + (box.X + box.Width / 2) * k, label.Y + box.Bottom * k + Px(22));
        // Dark in both themes: it sits on the label, which is always white.
        PaintBadge(g, font, text, under, Color.FromArgb(235, 32, 32, 32), Color.White);
    }

    /// <summary>A small rounded label with <paramref name="text"/>, centred on <paramref name="centre"/>.</summary>
    private void PaintBadge(Graphics g, Font font, string text, PointF centre, Color back, Color fore)
    {
        var size = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding);
        var box = new RectangleF(centre.X - size.Width / 2f - Px(5), centre.Y - size.Height / 2f - Px(2), size.Width + Px(10), size.Height + Px(4));
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.FillRounded(g, back, box, box.Height / 2);
        g.SmoothingMode = smoothing;
        TextRenderer.DrawText(g, text, font, Rectangle.Round(box), fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}
