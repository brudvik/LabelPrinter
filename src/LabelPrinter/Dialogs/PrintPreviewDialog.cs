using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// Shows every label a print job will make, in a grid, each with its number (and list row and counter).
/// Closes with OK when the user chooses to print from here.
/// </summary>
public sealed class PrintPreviewDialog : AppDialog
{
    public PrintPreviewDialog(PrintRun run) : base(Strings.PreviewTitle)
    {
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };
        layout.Controls.Add(new Label
        {
            AutoSize = true, Margin = new Padding(0, 0, 0, S(8)),
            Text = string.Format(Strings.PreviewSummary, run.Total),
        });
        var grid = new LabelGrid(run) { Size = new Size(S(820), S(500)), Margin = Padding.Empty };
        layout.Controls.Add(grid);
        SetContent(layout);

        AddButton(Strings.Print, DialogResult.OK);
        AddButton(Strings.Close, DialogResult.Cancel);
    }

    /// <summary>
    /// The grid: draws only the labels in view, as they scroll into it, so a list of hundreds of rows opens
    /// at once. Drawn labels are kept for scrolling back; a run whose copies are all the same draws one.
    /// </summary>
    private sealed class LabelGrid : Panel
    {
        private readonly PrintRun _run;
        private readonly Dictionary<int, Bitmap> _thumbs = [];
        private readonly Size _thumb;       // a label's picture in the grid, in pixels
        private readonly int _gap;
        private readonly int _captionHeight;

        public LabelGrid(PrintRun run)
        {
            _run = run;
            // Sizes first: turning on scrolling below lays the grid out, which needs them.
            int width = LogicalToDeviceUnits(Math.Clamp((int)(run.WidthMm * 5), 120, 260));
            _thumb = new Size(width, Math.Max(1, (int)(width * run.HeightMm / run.WidthMm)));
            _gap = LogicalToDeviceUnits(14);
            _captionHeight = Font.Height + LogicalToDeviceUnits(4);

            DoubleBuffered = true;
            BackColor = Theme.Canvas;
            AutoScroll = true;
        }

        private int Columns => Math.Max(1, (ClientSize.Width - _gap) / (_thumb.Width + _gap));
        private Size Cell => new(_thumb.Width + _gap, _thumb.Height + _captionHeight + _gap);

        protected override void OnLayout(LayoutEventArgs e)
        {
            int rows = (_run.Total + Columns - 1) / Columns;
            AutoScrollMinSize = new Size(0, rows * Cell.Height + _gap);
            base.OnLayout(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            PerformLayout(); // the number of columns may change
            Invalidate();
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            int top = -AutoScrollPosition.Y;
            int firstRow = Math.Max(0, (top - _gap) / Cell.Height);
            int lastRow = (top + ClientSize.Height) / Cell.Height;
            int columns = Columns;
            int left = Math.Max(_gap, (ClientSize.Width - columns * Cell.Width + _gap) / 2); // centre the grid

            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int col = 0; col < columns; col++)
                {
                    int index = row * columns + col;
                    if (index >= _run.Total) return;
                    var at = new Point(left + col * Cell.Width, _gap + row * Cell.Height - top);
                    var picture = new Rectangle(at, _thumb);

                    // As in the main window: a die-cut label with rounded corners on a soft shadow.
                    float radius = Math.Min(LogicalToDeviceUnits(5), Math.Min(picture.Width, picture.Height) / 4f);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    for (int i = LogicalToDeviceUnits(5); i >= 1; i--)
                    {
                        var r = RectangleF.Inflate(picture, i, i);
                        r.Offset(0, LogicalToDeviceUnits(2));
                        using var shadowPath = Theme.RoundedRect(r, radius + i);
                        using var shadow = new SolidBrush(Color.FromArgb(Theme.IsDark ? 18 : 10, 0, 0, 0));
                        g.FillPath(shadow, shadowPath);
                    }
                    using (var brush = new TextureBrush(Thumb(index)) { WrapMode = WrapMode.Clamp })
                    using (var path = Theme.RoundedRect(picture, radius))
                    {
                        brush.TranslateTransform(picture.X, picture.Y);
                        g.FillPath(brush, path);
                    }

                    var caption = new Rectangle(at.X, picture.Bottom + LogicalToDeviceUnits(4), _thumb.Width, _captionHeight);
                    TextRenderer.DrawText(g, Caption(index), Font, caption, Theme.TextSecondary,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
        }

        /// <summary>"3", with the list row and counter when there are any: "3 · rad 2 · nr 13".</summary>
        private string Caption(int index)
        {
            var parts = new List<string> { (index + 1).ToString() };
            if (_run.FromList) parts.Add(string.Format(Strings.PreviewRow, index / _run.Copies + 1));
            if (_run.UsesCounter) parts.Add(string.Format(Strings.PreviewCounter, _run.FirstCounter + index));
            return string.Join(" · ", parts);
        }

        /// <summary>Label <paramref name="index"/> drawn as it prints (printer dots), scaled to the grid.</summary>
        private Bitmap Thumb(int index)
        {
            int key = _run.Varies ? index : 0;
            if (_thumbs.TryGetValue(key, out var thumb)) return thumb;

            using var label = _run.Render(index);
            thumb = new Bitmap(_thumb.Width, _thumb.Height);
            using (var g = Graphics.FromImage(thumb))
            {
                // Smooth scaling: the dots blend to grey rather than flicker in and out at this size.
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(label, new Rectangle(Point.Empty, _thumb));
            }
            return _thumbs[key] = thumb;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var b in _thumbs.Values) b.Dispose();
                _thumbs.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
