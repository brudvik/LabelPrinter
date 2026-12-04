namespace LabelPrinter;

/// <summary>
/// The layers list: one row per thing on the label, the topmost first, each with its kind's icon, a name
/// and an eye that shows or hides it. A click on a row chooses it; dragging a row up or down moves it in
/// front of or behind the others (a line shows where it will go). Rows are drawn in the app's style.
/// </summary>
public sealed class LayerList : Control
{
    /// <summary>One row as shown: <paramref name="Hidden"/> greys it and crosses out the eye.</summary>
    public sealed record Row(Image Icon, string Name, bool Hidden, bool Selected);

    private readonly Image _eye, _eyeOff;
    private IReadOnlyList<Row> _rows = [];
    private int _hover = -1, _pressed = -1, _dropAt = -1;
    private Point _pressPoint;
    private bool _dragging;

    /// <summary>A row was clicked (its place in the list, 0 = top).</summary>
    public event Action<int>? RowClicked;

    /// <summary>A row's eye was clicked.</summary>
    public event Action<int>? EyeClicked;

    /// <summary>A row was dragged from one place to another (both 0 = top; the second is where it ends up).</summary>
    public event Action<int, int>? RowMoved;

    public LayerList(Image eye, Image eyeOff)
    {
        _eye = eye;
        _eyeOff = eyeOff;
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

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        int row = RowAt(e.Location);
        if (row < 0) return;
        if (EyeArea(row).Contains(e.Location)) { EyeClicked?.Invoke(row); return; }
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
        Cursor = hover >= 0 && EyeArea(hover).Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragging && _pressed >= 0 && _dropAt >= 0)
        {
            int to = _dropAt > _pressed ? _dropAt - 1 : _dropAt; // the gap below a row it leaves counts one less
            if (to != _pressed) RowMoved?.Invoke(_pressed, to);
        }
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
            g.DrawImage(row.Icon, pad, area.Y + (h - row.Icon.Height) / 2, row.Icon.Width, row.Icon.Height);
            int x = pad * 2 + row.Icon.Width;
            var text = new Rectangle(x, area.Y, Math.Max(0, Width - x - h), h);
            TextRenderer.DrawText(g, row.Name, Font, text, row.Hidden ? Theme.TextSecondary : Theme.Text, flags);
            var eye = row.Hidden ? _eyeOff : _eye;
            var eyeArea = EyeArea(i);
            g.DrawImage(eye, eyeArea.X + (eyeArea.Width - eye.Width) / 2, eyeArea.Y + (h - eye.Height) / 2, eye.Width, eye.Height);
        }
        if (_dragging && _dropAt >= 0)
        {
            using var pen = new Pen(Theme.Accent, LogicalToDeviceUnits(2));
            int y = Math.Clamp(_dropAt * h, 1, Math.Max(1, Height - 1));
            g.DrawLine(pen, 0, y, Width, y);
        }
    }
}
