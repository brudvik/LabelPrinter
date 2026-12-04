namespace LabelPrinter;

/// <summary>
/// The template picker's grid: one card per template (a thumbnail of the label as it prints, the name, and
/// the group or size under it). Click or arrow keys choose, a double-click or Enter uses the template;
/// typing goes to the search box. Thumbnails are drawn once and kept while the dialog is open.
/// </summary>
public sealed partial class TemplateDialog
{
    private sealed class TemplateGrid : Panel
    {
        private IReadOnlyList<LabelTemplate> _items = [];
        private readonly Func<LabelTemplate, Bitmap> _render;   // a template drawn as it prints
        private readonly Dictionary<string, Bitmap> _thumbs = [];
        private readonly Size _box;   // room for a thumbnail; a label keeps its own shape inside it
        private int _selected = -1, _hover = -1;

        /// <summary>The template under the selection changed (null when the grid is empty).</summary>
        public event Action? SelectionChanged;

        /// <summary>A template was double-clicked: use it.</summary>
        public event Action? Activated;

        /// <summary>A character was typed while the grid had focus: it belongs in the search box.</summary>
        public event Action<char>? Typed;

        /// <summary>What the grid says when it has no templates to show.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string EmptyText { get; set; } = "";

        /// <param name="labelMm">The window's label size, which built-in templates take: it sets the cards' shape.</param>
        public TemplateGrid(Func<LabelTemplate, Bitmap> render, SizeF labelMm, float scale)
        {
            _render = render;
            int width = (int)(150 * scale);
            _box = new Size(width, Math.Clamp((int)(width * labelMm.Height / labelMm.Width), (int)(60 * scale), width));
            DoubleBuffered = true;
            BackColor = Theme.Canvas;
            AutoScroll = true;
            TabStop = true;
            SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        }

        public LabelTemplate? Selected => _selected >= 0 && _selected < _items.Count ? _items[_selected] : null;

        /// <summary>Shows other templates (a new search or group), choosing the first.</summary>
        public void SetItems(IReadOnlyList<LabelTemplate> items)
        {
            _items = items;
            _hover = -1;
            AutoScrollPosition = Point.Empty;
            PerformLayout();
            Select(items.Count > 0 ? 0 : -1);
        }

        private int Gap => LogicalToDeviceUnits(12);
        private int Pad => LogicalToDeviceUnits(10);   // inside a card, around the thumbnail
        private Size Cell => new(_box.Width + 2 * Pad, _box.Height + 2 * Pad + 2 * Font.Height + LogicalToDeviceUnits(6));
        private int Columns => Math.Max(1, (ClientSize.Width - Gap) / (Cell.Width + Gap));
        private int FirstColumnX => Math.Max(Gap, (ClientSize.Width - Columns * (Cell.Width + Gap) + Gap) / 2);

        /// <summary>Where card <paramref name="index"/> is, in scrolled client coordinates.</summary>
        private Rectangle CellAt(int index) => new(
            FirstColumnX + index % Columns * (Cell.Width + Gap),
            Gap + index / Columns * (Cell.Height + Gap) + AutoScrollPosition.Y, Cell.Width, Cell.Height);

        private int IndexAt(Point p)
        {
            for (int i = 0; i < _items.Count; i++)
                if (CellAt(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            int rows = (_items.Count + Columns - 1) / Columns;
            AutoScrollMinSize = new Size(0, rows * (Cell.Height + Gap) + Gap);
            base.OnLayout(levent);
        }

        private void Select(int index)
        {
            _selected = _items.Count == 0 ? -1 : Math.Clamp(index, 0, _items.Count - 1);
            if (_selected >= 0) ScrollIntoView(CellAt(_selected));
            Invalidate();
            SelectionChanged?.Invoke();
        }

        private void ScrollIntoView(Rectangle cell)
        {
            int y = -AutoScrollPosition.Y;
            if (cell.Top < Gap) y += cell.Top - Gap;
            else if (cell.Bottom > ClientSize.Height - Gap) y += cell.Bottom - ClientSize.Height + Gap;
            AutoScrollPosition = new Point(0, Math.Max(0, y));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            if (_items.Count == 0)
            {
                TextRenderer.DrawText(g, EmptyText, Font, Rectangle.Inflate(ClientRectangle, -Gap * 2, -Gap * 2), Theme.TextSecondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            float scale = DeviceDpi / 96f;
            for (int i = 0; i < _items.Count; i++)
            {
                var cell = CellAt(i);
                if (cell.Bottom < 0 || cell.Top > ClientSize.Height) continue;
                bool chosen = i == _selected;

                // The card: a quiet fill under the mouse, the selection in the accent colour (as Windows 11 lists).
                if (chosen || i == _hover)
                    Theme.FillRounded(g, chosen ? Theme.Checked : Theme.Hover, cell, LogicalToDeviceUnits(6));
                if (chosen)
                    Theme.DrawRounded(g, Focused ? Theme.Accent : Theme.Border, cell, LogicalToDeviceUnits(6), Math.Max(2, LogicalToDeviceUnits(2)));

                var thumb = Thumb(_items[i]);
                var picture = new Rectangle(cell.X + Pad + (_box.Width - thumb.Width) / 2,
                    cell.Y + Pad + (_box.Height - thumb.Height) / 2, thumb.Width, thumb.Height);
                LabelCard.Draw(g, thumb, picture, scale);

                int textTop = cell.Y + Pad + _box.Height + LogicalToDeviceUnits(6);
                var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g, _items[i].Name, Font, new Rectangle(cell.X + 4, textTop, cell.Width - 8, Font.Height), Theme.Text, flags);
                TextRenderer.DrawText(g, Subtitle(_items[i]), Font, new Rectangle(cell.X + 4, textTop + Font.Height, cell.Width - 8, Font.Height),
                    Theme.TextSecondary, flags);
            }
        }

        /// <summary>Under the name: the group, or the size for a template of the user's own.</summary>
        private static string Subtitle(LabelTemplate t) => t.IsUser ? t.Description : LabelTemplate.CategoryName(t.Category);

        /// <summary>The template's thumbnail, fitted in the box with the label's own shape; drawn once.</summary>
        private Bitmap Thumb(LabelTemplate t)
        {
            if (_thumbs.TryGetValue(t.Id, out var thumb)) return thumb;
            using var label = _render(t);
            float k = Math.Min((float)_box.Width / label.Width, (float)_box.Height / label.Height);
            return _thumbs[t.Id] = LabelCard.Thumbnail(label, new Size((int)(label.Width * k), (int)(label.Height * k)));
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int to = e.KeyCode switch
            {
                Keys.Left => _selected - 1,
                Keys.Right => _selected + 1,
                Keys.Up => _selected - Columns,
                Keys.Down => _selected + Columns,
                Keys.Home => 0,
                Keys.End => _items.Count - 1,
                _ => int.MinValue,
            };
            if (to == int.MinValue || _items.Count == 0) return;
            if (to >= 0 && to < _items.Count) Select(to);
            e.Handled = true;
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (!char.IsControl(e.KeyChar)) { Typed?.Invoke(e.KeyChar); e.Handled = true; }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            int i = IndexAt(e.Location);
            if (i >= 0) Select(i);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (IndexAt(e.Location) is int i and >= 0 && i == _selected) Activated?.Invoke();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = IndexAt(e.Location);
            if (i != _hover) { _hover = i; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = -1; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }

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
