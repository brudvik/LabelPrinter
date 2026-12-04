namespace LabelPrinter;

/// <summary>
/// The layers list: one row per thing on the label, the topmost first, each with its kind's icon, a name
/// a lock that keeps it in place on the label, and an eye that shows or hides it; a group's row has an arrow that folds it open or shut, its members
/// indented under it. A click on a row chooses it; dragging a row up or down moves it in front of or behind
/// the others (a line shows where it will go). Rows are drawn in the app's style.
/// </summary>
public sealed class LayerList : Control
{
    /// <summary>
    /// One row as shown: <paramref name="Hidden"/> greys it and crosses out the eye; <paramref name="Indent"/>
    /// steps it in (a group's member); <paramref name="Expanded"/> is set only on a group's own row (open or shut);
    /// <paramref name="Locked"/> shows its lock (an open lock shows only under the pointer, to lock it).
    /// </summary>
    public sealed record Row(Image Icon, string Name, bool Hidden, bool Selected, int Indent = 0, bool? Expanded = null, bool Locked = false);

    private readonly Image _eye, _eyeOff, _open, _shut;

    /// <summary>The lock icons: closed (locked) and open (shown on the row under the pointer).</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public (Image Closed, Image Open)? Locks { get; set; }

    /// <summary>A row's lock was clicked.</summary>
    public event Action<int>? LockClicked;
    private IReadOnlyList<Row> _rows = [];
    private int _hover = -1, _pressed = -1, _dropAt = -1;
    private Point _pressPoint;
    private bool _dragging;

    /// <summary>A row was clicked (its place in the list, 0 = top).</summary>
    public event Action<int>? RowClicked;

    /// <summary>A row's eye was clicked.</summary>
    public event Action<int>? EyeClicked;

    /// <summary>A row was right-clicked, at this point in the list (for a menu).</summary>
    public event Action<int, Point>? RowRightClicked;

    /// <summary>A group row's arrow was clicked (fold it open or shut).</summary>
    public event Action<int>? ChevronClicked;

    /// <summary>A row was dragged: from its place (0 = top) into the gap above a row (the row count: the bottom).</summary>
    public event Action<int, int>? RowMoved;

    public LayerList(Image eye, Image eyeOff, Image open, Image shut)
    {
        _eye = eye;
        _eyeOff = eyeOff;
        _open = open;
        _shut = shut;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        AccessibleRole = AccessibleRole.List;
    }

    private int RowHeight => Math.Max(LogicalToDeviceUnits(28), Font.Height + LogicalToDeviceUnits(10));

    /// <summary>One row's height in pixels, for scrolling by rows.</summary>
    public int RowHeightPx => RowHeight;

    /// <summary>The rows to show, topmost layer first. The list grows to fit them.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<Row> Rows
    {
        get => _rows;
        set
        {
            if (_rows.SequenceEqual(value)) return;
            _rows = value;
            Height = Math.Max(1, _rows.Count) * RowHeight;
            AccessibleDescription = string.Join(", ", _rows.Select(r => r.Name));
            Invalidate();
        }
    }

    public override Size GetPreferredSize(Size proposedSize) => new(proposedSize.Width, Math.Max(1, _rows.Count) * RowHeight);

    private int RowAt(Point p) => p.Y < 0 || _rows.Count == 0 ? -1 : Math.Min(_rows.Count - 1, p.Y / RowHeight);

    private Rectangle EyeArea(int row) => new(Width - RowHeight, row * RowHeight, RowHeight, RowHeight);

    private Rectangle LockArea(int row) => Locks is null ? Rectangle.Empty : new(Width - 2 * RowHeight, row * RowHeight, RowHeight, RowHeight);

    private int IndentStep => LogicalToDeviceUnits(18);

    /// <summary>Where a group row's arrow is (before its icon); empty for other rows.</summary>
    private Rectangle ChevronArea(int row) => _rows[row].Expanded is null ? Rectangle.Empty
        : new(LogicalToDeviceUnits(2), row * RowHeight, IndentStep, RowHeight);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        int row = RowAt(e.Location);
        if (row < 0) return;
        if (EyeArea(row).Contains(e.Location)) { EyeClicked?.Invoke(row); return; }
        if (LockArea(row).Contains(e.Location)) { LockClicked?.Invoke(row); return; }
        if (ChevronArea(row).Contains(e.Location)) { ChevronClicked?.Invoke(row); return; }
        _pressed = row;
        _pressPoint = e.Location;
        RowClicked?.Invoke(row);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_pressed >= 0 && !_dragging && Math.Abs(e.Y - _pressPoint.Y) >= SystemInformation.DragSize.Height)
            _dragging = true;
        if (_dragging)
        {
            // Where the row would go: the gap nearest the pointer, 0 … count.
            _dropAt = Math.Clamp((int)MathF.Round(e.Y / (float)RowHeight), 0, _rows.Count);
            Cursor = Cursors.SizeNS;
            Invalidate();
            return;
        }
        int hover = RowAt(e.Location);
        if (hover != _hover) { _hover = hover; Invalidate(); }
        Cursor = hover >= 0 && (EyeArea(hover).Contains(e.Location) || LockArea(hover).Contains(e.Location) || ChevronArea(hover).Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Right && RowAt(e.Location) is var row and >= 0)
        {
            RowRightClicked?.Invoke(row, e.Location);
            return;
        }
        // Dropped in the gap just above or below itself, a row stays where it was.
        if (_dragging && _pressed >= 0 && _dropAt >= 0 && _dropAt != _pressed && _dropAt != _pressed + 1)
            RowMoved?.Invoke(_pressed, _dropAt);
        _pressed = _dropAt = -1;
        _dragging = false;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int h = RowHeight, pad = LogicalToDeviceUnits(6);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix
            | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var area = new Rectangle(0, i * h, Width, h);
            if (row.Selected || i == _hover)
            {
                using var fill = new SolidBrush(row.Selected ? Theme.Checked : Theme.Hover);
                g.FillRectangle(fill, area);
            }
            // A group's row starts with its arrow; members are stepped in under it.
            int left = pad + row.Indent * IndentStep;
            if (row.Expanded is bool open)
            {
                var arrow = open ? _open : _shut;
                var c = ChevronArea(i);
                g.DrawImage(arrow, c.X + (c.Width - arrow.Width) / 2, c.Y + (h - arrow.Height) / 2, arrow.Width, arrow.Height);
                left = c.Right + pad / 2;
            }
            g.DrawImage(row.Icon, left, area.Y + (h - row.Icon.Height) / 2, row.Icon.Width, row.Icon.Height);
            int x = left + pad + row.Icon.Width;
            var text = new Rectangle(x, area.Y, Math.Max(0, Width - x - h * (Locks is null ? 1 : 2)), h);
            TextRenderer.DrawText(g, row.Name, Font, text, row.Hidden ? Theme.TextSecondary : Theme.Text, flags);
            var eye = row.Hidden ? _eyeOff : _eye;
            var eyeArea = EyeArea(i);
            g.DrawImage(eye, eyeArea.X + (eyeArea.Width - eye.Width) / 2, eyeArea.Y + (h - eye.Height) / 2, eye.Width, eye.Height);
            if (Locks is var (closed, opened) && (row.Locked || i == _hover))
            {
                var lockImage = row.Locked ? closed : opened;
                var lockArea = LockArea(i);
                g.DrawImage(lockImage, lockArea.X + (lockArea.Width - lockImage.Width) / 2, lockArea.Y + (h - lockImage.Height) / 2, lockImage.Width, lockImage.Height);
            }
        }
        if (_dragging && _dropAt >= 0)
        {
            using var pen = new Pen(Theme.Accent, LogicalToDeviceUnits(2));
            int y = Math.Clamp(_dropAt * h, 1, Math.Max(1, Height - 1));
            g.DrawLine(pen, 0, y, Width, y);
        }
    }
}
