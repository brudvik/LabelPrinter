using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// What is drawn over the label while working on it: the grid (when on), the chosen element's outline and
/// handles, and the guides while dragging. Also the commands that go with it: the grid toggle and
/// Format › Arrange automatically, which gives the layout back to the app.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>The grid's step: one millimetre, a line every five drawn stronger.</summary>
    private const float GridMm = 1f;

    // Fixed colours, because the label is white in both themes: a clear blue for the chosen element and
    // magenta for guides, as drawing programs use.
    private static readonly Color SelectionColor = Color.FromArgb(0, 103, 192);
    private static readonly Color GuideColor = Color.FromArgb(220, 0, 150);

    private readonly Toggle _snapGrid;
    private ToolStripItem? _autoArrangeItem;

    /// <summary>Design › Arrange automatically: the app places text, code and picture again, as on a new label.</summary>
    private ToolStripButton AutoArrangeButton()
    {
        var button = new ToolStripButton(Strings.AutoArrange, _icons.Glyph(Icons.FitToBox))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText, ToolTipText = Strings.AutoArrangeTip,
        };
        button.Click += (_, _) =>
        {
            _arrangement = (_arrangement with { AutoArrange = true }).Arranged();
            UpdateArrangeCommands();
            UpdatePreview();
            UpdateTitle();
        };
        _autoArrangeItem = button;
        return button;
    }

    /// <summary>
    /// Arranging by hand turns off what only the app's layout uses: "turn a quarter" turns the whole layout,
    /// which means nothing once every element has its own place.
    /// </summary>
    private void UpdateArrangeCommands()
    {
        bool auto = _arrangement.AutoArrange;
        if (_autoArrangeItem is not null) _autoArrangeItem.Enabled = !auto;
        _rotate.Button.Enabled = _rotate.MenuItem.Enabled = auto;
    }

    private void PaintCanvasOverlay(Graphics g, Rectangle label)
    {
        float k = PixelsPerMm;
        PointF Screen(PointF mm) => new(label.X + mm.X * k, label.Y + mm.Y * k);
        var smoothing = g.SmoothingMode;

        if (_snapGrid.Checked) PaintGrid(g, label, k, Px(1));

        var doc = CurrentDocument();
        var chosen = SelectedIndices(doc);

        // An element with nothing in it yet (an empty text or code) draws nothing: a faint outline shows
        // where it is, so it can be found and clicked.
        using (var faint = new Pen(Color.FromArgb(110, 128, 128, 128), Math.Max(1, Px(1))) { DashStyle = DashStyle.Dot })
            foreach (var e in doc.Elements)
                if (e is TextElement { Text: var t } && string.IsNullOrWhiteSpace(t) || e is CodeElement { Data: var d } && string.IsNullOrWhiteSpace(d))
                    g.DrawPolygon(faint, ElementFrame.Corners(e.Bounds, (float)e.Rotation).Select(Screen).ToArray());

        if (chosen.Count > 0)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // One element: its own outline and handles. Several: a thin outline round each, and the handles
            // on the box around them all, which sizes them together.
            // The frame and handles go round what may move; only when all of it is locked, round all of it.
            var framed = chosen.Where(i => !doc.Elements[i].Locked).ToList() is { Count: > 0 } movable ? movable : chosen;
            var box = ChosenFrame(doc, framed, out float rotation);
            if (chosen.Count > 1)
            {
                using var thin = new Pen(SelectionColor.WithAlpha(150), Math.Max(1, Px(1)));
                foreach (int i in chosen)
                    g.DrawPolygon(thin, ElementFrame.Corners(doc.Elements[i].Bounds, (float)doc.Elements[i].Rotation).Select(Screen).ToArray());
            }
            using var outline = new Pen(SelectionColor, Math.Max(1f, Px(1) * 1.5f));
            if (!_preview.Focused || chosen.Count > 1) outline.DashStyle = DashStyle.Dash; // keys elsewhere, or the box round several
            g.DrawPolygon(outline, ElementFrame.Corners(box, rotation).Select(Screen).ToArray());
            bool locked = chosen.All(i => doc.Elements[i].Locked); // locked in place: no handles to take
            if (!locked) PaintTurnHandle(g, box, rotation, Screen);
            int size = Px(8);
            using var fill = new SolidBrush(Color.White);
            using var border = new Pen(SelectionColor, Math.Max(1f, Px(1) * 1.5f));
            foreach (var h in locked ? [] : ElementFrame.Handles)
            {
                var at = Screen(ElementFrame.HandleAt(box, rotation, h));
                var square = new RectangleF(at.X - size / 2f, at.Y - size / 2f, size, size);
                g.FillRectangle(fill, square);
                g.DrawRectangle(border, square.X, square.Y, square.Width, square.Height);
            }
        }

        if (_bandStart is { } bandStart)
        {
            var band = SelectionBox.Between(Screen(bandStart), Screen(_bandEnd));
            using var bandFill = new SolidBrush(SelectionColor.WithAlpha(30));
            using var bandPen = new Pen(SelectionColor, Math.Max(1, Px(1))) { DashStyle = DashStyle.Dash };
            g.FillRectangle(bandFill, band);
            g.DrawRectangle(bandPen, band.X, band.Y, band.Width, band.Height);
        }

        if (_guides.Length > 0)
        {
            g.SmoothingMode = SmoothingMode.None;
            using var pen = new Pen(GuideColor, Math.Max(1, Px(1)));
            foreach (var guide in _guides)
            {
                if (guide.Vertical)
                {
                    float x = label.X + guide.Position * k;
                    g.DrawLine(pen, x, label.Top - Px(6), x, label.Bottom + Px(6));
                }
                else
                {
                    float y = label.Y + guide.Position * k;
                    g.DrawLine(pen, label.Left - Px(6), y, label.Right + Px(6), y);
                }
            }
        }
        PaintGaps(g, label, k);
        PaintDragBadge(g, label, k);
        g.SmoothingMode = smoothing;
    }

    /// <summary>Small dots where the grid lines cross, every millimetre (when they are not too close), stronger every five.</summary>
    private static void PaintGrid(Graphics g, Rectangle label, float pxPerMm, int onePixel)
    {
        float step = pxPerMm * GridMm < 6 ? 5 : GridMm;
        using var light = new SolidBrush(Color.FromArgb(120, 0, 103, 192));
        using var strong = new SolidBrush(Color.FromArgb(220, 0, 103, 192));
        float widthMm = label.Width / pxPerMm, heightMm = label.Height / pxPerMm;
        for (float y = step; y < heightMm - 0.05f; y += step)
            for (float x = step; x < widthMm - 0.05f; x += step)
            {
                bool five = MathF.Round(x) % 5 == 0 && MathF.Round(y) % 5 == 0;
                float r = (five ? 2.5f : 1.5f) * onePixel;
                g.FillRectangle(five ? strong : light, label.X + x * pxPerMm - r / 2, label.Y + y * pxPerMm - r / 2, r, r);
            }
    }
}
