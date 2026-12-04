namespace LabelPrinter;

/// <summary>
/// Shows every label a print job will make, in a grid, each with its number (and list row and counter).
/// Closes with OK when the user chooses to print from here. To print a job again (<c>choose</c>), the
/// labels can be picked by clicking them, so only those that came out wrong are printed again.
/// </summary>
public sealed class PrintPreviewDialog : AppDialog
{
    private readonly LabelGrid _grid;

    /// <param name="run">The labels to show.</param>
    /// <param name="choose">Printing a job again: every label starts chosen and a click takes it out or puts it back.</param>
    public PrintPreviewDialog(PrintRun run, bool choose = false) : base(choose ? Strings.ReprintTitle : Strings.PreviewTitle)
    {
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };
        layout.Controls.Add(new Label
        {
            AutoSize = true, Margin = new Padding(0, 0, 0, S(8)),
            Text = choose ? string.Format(Strings.ReprintSummary, run.Total) : string.Format(Strings.PreviewSummary, run.Total),
        });
        _grid = new LabelGrid(run, choose) { Size = new Size(S(820), S(500)), Margin = Padding.Empty };
        layout.Controls.Add(_grid);
        SetContent(layout);

        var print = AddButton(Strings.Print, DialogResult.OK);
        if (choose)
        {
            // The button says how many will print, and is off when none are chosen.
            void Count() { print.Text = string.Format(Strings.PrintCount, _grid.Chosen.Count); print.Enabled = _grid.Chosen.Count > 0; }
            _grid.ChosenChanged += Count;
            Count();
            var all = AddButton(Strings.ChooseNone, DialogResult.None);
            all.Click += (_, _) =>
            {
                _grid.ChooseAll(_grid.Chosen.Count == 0);
                all.Text = _grid.Chosen.Count == 0 ? Strings.ChooseAll : Strings.ChooseNone;
            };
        }
        AddButton(Strings.Close, DialogResult.Cancel);
    }

    /// <summary>The labels chosen to print (indexes into the run, in order); all of them unless choosing.</summary>
    public IReadOnlyList<int> Chosen => _grid.Chosen;

    /// <summary>
    /// The grid: draws only the labels in view, as they scroll into it, so a list of hundreds of rows opens
    /// at once. Drawn labels are kept for scrolling back; a run whose copies are all the same draws one.
    /// </summary>
    private sealed class LabelGrid : Panel
    {
        private readonly PrintRun _run;
        private readonly bool _choose;
        private readonly SortedSet<int> _chosen;
        private readonly Dictionary<int, Bitmap> _thumbs = [];
        private readonly Size _thumb;       // a label's picture in the grid, in pixels
        private readonly int _gap;
        private readonly int _captionHeight;

        public LabelGrid(PrintRun run, bool choose)
        {
            _run = run;
            _choose = choose;
            _chosen = [.. Enumerable.Range(0, run.Total)];
            // Sizes first: turning on scrolling below lays the grid out, which needs them.
            int width = LogicalToDeviceUnits(Math.Clamp((int)(run.WidthMm * 5), 120, 260));
            _thumb = new Size(width, Math.Max(1, (int)(width * run.HeightMm / run.WidthMm)));
            _gap = LogicalToDeviceUnits(14);
            _captionHeight = Font.Height + LogicalToDeviceUnits(4);

            DoubleBuffered = true;
            BackColor = Theme.Canvas;
            AutoScroll = true;
        }

        /// <summary>The chosen labels, in print order.</summary>
        public IReadOnlyList<int> Chosen => [.. _chosen];

        /// <summary>A label was taken out of the choice or put back.</summary>
        public event Action? ChosenChanged;

        /// <summary>Chooses every label, or none.</summary>
        public void ChooseAll(bool all)
        {
            _chosen.Clear();
            if (all) _chosen.UnionWith(Enumerable.Range(0, _run.Total));
            Invalidate();
            ChosenChanged?.Invoke();
        }

        private int Columns => Math.Max(1, (ClientSize.Width - _gap) / (_thumb.Width + _gap));
        private int GridLeft => Math.Max(_gap, (ClientSize.Width - Columns * Cell.Width + _gap) / 2); // the grid centred

        /// <summary>The label whose picture is at <paramref name="p"/> (in the panel), or −1.</summary>
        private int LabelAt(Point p)
        {
            int x = p.X - GridLeft, y = p.Y - AutoScrollPosition.Y - _gap;
            if (x < 0 || y < 0) return -1;
            int col = x / Cell.Width, row = y / Cell.Height;
            if (col >= Columns || x % Cell.Width > _thumb.Width || y % Cell.Height > _thumb.Height + _captionHeight) return -1;
            int index = row * Columns + col;
            return index < _run.Total ? index : -1;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_choose || e.Button != MouseButtons.Left || LabelAt(e.Location) is not (>= 0 and var index)) return;
            if (!_chosen.Remove(index)) _chosen.Add(index);
            Invalidate();
            ChosenChanged?.Invoke();
        }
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
            int left = GridLeft;

            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int col = 0; col < columns; col++)
                {
                    int index = row * columns + col;
                    if (index >= _run.Total) return;
                    var at = new Point(left + col * Cell.Width, _gap + row * Cell.Height - top);
                    var picture = new Rectangle(at, _thumb);

                    // As in the main window: a die-cut label with rounded corners on a soft shadow.
                    LabelCard.Draw(g, Thumb(index), picture, DeviceDpi / 96f);
                    if (_choose) DrawChoice(g, picture, _chosen.Contains(index));

                    var caption = new Rectangle(at.X, picture.Bottom + LogicalToDeviceUnits(4), _thumb.Width, _captionHeight);
                    TextRenderer.DrawText(g, Caption(index), Font, caption, Theme.TextSecondary,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
        }

        /// <summary>A chosen label gets a tick in an accent circle; one left out is faded.</summary>
        private void DrawChoice(Graphics g, Rectangle picture, bool chosen)
        {
            if (!chosen)
            {
                using var fade = new SolidBrush(Theme.Canvas.WithAlpha(170));
                g.FillRectangle(fade, picture);
                return;
            }
            int d = LogicalToDeviceUnits(22), m = LogicalToDeviceUnits(6);
            var circle = new Rectangle(picture.Right - d - m, picture.Y + m, d, d);
            var smoothing = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(Theme.Accent)) g.FillEllipse(fill, circle);
            using var pen = new Pen(Theme.OnAccent, Math.Max(1.5f, d / 10f)) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
            g.DrawLines(pen, [new PointF(circle.X + d * 0.28f, circle.Y + d * 0.52f), new PointF(circle.X + d * 0.44f, circle.Y + d * 0.68f),
                new PointF(circle.X + d * 0.73f, circle.Y + d * 0.35f)]);
            g.SmoothingMode = smoothing;
        }

        /// <summary>"3", with the list row and counter when there are any: "3 · rad 2 · nr 13".</summary>
        private string Caption(int index)
        {
            var parts = new List<string> { (index + 1).ToString() };
            if (_run.ListRows is { } rows) parts.Add(string.Format(Strings.PreviewRow, rows[index] + 1));
            if (_run.UsesCounter) parts.Add(string.Format(Strings.PreviewCounter, _run.FirstCounter + index));
            return string.Join(" · ", parts);
        }

        /// <summary>Label <paramref name="index"/> drawn as it prints (printer dots), scaled to the grid.</summary>
        private Bitmap Thumb(int index)
        {
            int key = _run.Varies ? index : 0;
            if (_thumbs.TryGetValue(key, out var thumb)) return thumb;

            using var label = _run.Render(index);
            return _thumbs[key] = LabelCard.Thumbnail(label, _thumb);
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
