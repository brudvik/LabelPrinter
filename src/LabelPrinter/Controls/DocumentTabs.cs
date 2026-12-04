namespace LabelPrinter;

/// <summary>
/// The row of open labels above the canvas, as tabs in a browser: click one to show it, its × (or a middle
/// click) to close it, + for a new label. The row is in the window's surface colour and the shown tab in the
/// canvas's, so it runs into the canvas below it (with curved feet, as a browser tab); a label with unsaved
/// changes shows a dot after its name. Drawn in the app's style; tabs narrow when many are open.
/// </summary>
public sealed class DocumentTabs : Control
{
    /// <summary>A tab: the name shown, whether it has unsaved changes, and a tooltip (its file).</summary>
    public sealed record Tab(string Title, bool Modified, string? Tip);

    private IReadOnlyList<Tab> _tabs = [];
    private int _active, _hover = -1;
    private bool _hoverClose, _hoverAdd;
    private readonly ToolTip _tip = new();
    private string? _tipShown;

    public DocumentTabs()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
        Dock = DockStyle.Top;
    }

    /// <summary>A tab was clicked (its place, from 0).</summary>
    public event Action<int>? TabClicked;

    /// <summary>A tab's × was clicked, or the tab was middle-clicked.</summary>
    public event Action<int>? CloseClicked;

    /// <summary>The + after the tabs was clicked.</summary>
    public event Action? AddClicked;

    /// <summary>Shows <paramref name="tabs"/>, the one at <paramref name="active"/> as the shown label.</summary>
    public void SetTabs(IReadOnlyList<Tab> tabs, int active)
    {
        if (active == _active && tabs.SequenceEqual(_tabs)) return;
        _tabs = tabs;
        _active = active;
        Invalidate();
    }

    private int Px(int v) => LogicalToDeviceUnits(v);
    private int TabHeight => Font.Height + Px(14);

    /// <summary>The room above the tabs, in logical pixels: the card column starts as far down, so the tops line up.</summary>
    public const int TopGap = 8;
    private int CloseSize => Px(16);

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        Height = TabHeight + Px(TopGap);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Height = TabHeight + Px(TopGap);
    }

    /// <summary>Each tab's box, and the + button's, left to right; tabs share the width when many.</summary>
    private (Rectangle[] Tabs, Rectangle Add) TabBoxes()
    {
        // The first tab's curved foot stays clear of the canvas's rounded corner below (8 px, MainForm.CanvasCorner).
        int left = Px(16), top = Height - TabHeight, add = TabHeight;
        int room = Math.Max(0, Width - left - add - Px(16));
        int each = _tabs.Count == 0 ? 0 : Math.Clamp(room / _tabs.Count, Px(90), Px(200));
        var boxes = new Rectangle[_tabs.Count];
        for (int i = 0; i < boxes.Length; i++) boxes[i] = new Rectangle(left + i * each, top, each, TabHeight);
        int x = boxes.Length > 0 ? boxes[^1].Right + Px(4) : left;
        return (boxes, new Rectangle(x, top + Px(2), add - Px(4), TabHeight - Px(4)));
    }

    private Rectangle CloseBox(Rectangle tab) =>
        new(tab.Right - CloseSize - Px(8), tab.Y + (tab.Height - CloseSize) / 2, CloseSize, CloseSize);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var back = new SolidBrush(Theme.Surface)) g.FillRectangle(back, ClientRectangle);
        var (boxes, add) = TabBoxes();
        for (int i = 0; i < boxes.Length; i++)
        {
            var box = boxes[i];
            bool active = i == _active, hover = i == _hover;
            if (active || hover)
            {
                // The shown tab: the canvas's colour, rounded at the top and curving out at its feet into the
                // canvas below; a tab under the pointer is only shaded.
                using var path = new System.Drawing.Drawing2D.GraphicsPath();
                int r = Px(7), f = active ? Px(6) : 0;
                if (f > 0) path.AddArc(box.X - 2 * f, box.Bottom - 2 * f, 2 * f, 2 * f, 90, -90);
                path.AddArc(box.X, box.Y, 2 * r, 2 * r, 180, 90);
                path.AddArc(box.Right - 2 * r, box.Y, 2 * r, 2 * r, 270, 90);
                if (f > 0) path.AddArc(box.Right, box.Bottom - 2 * f, 2 * f, 2 * f, 180, -90);
                else path.AddLine(box.Right, box.Bottom, box.X, box.Bottom);
                path.CloseFigure();
                using var fill = new SolidBrush(active ? Theme.Canvas : Theme.Hover);
                g.FillPath(fill, path);
            }
            else if (i + 1 != _active && i + 1 < boxes.Length)
            {
                using var divider = new Pen(Theme.Divider);
                g.DrawLine(divider, box.Right - 1, box.Y + Px(8), box.Right - 1, box.Bottom - Px(8));
            }
            var tab = _tabs[i];
            var close = CloseBox(box);
            var text = new Rectangle(box.X + Px(12), box.Y, close.X - box.X - Px(16), box.Height);
            string title = tab.Modified ? tab.Title + " •" : tab.Title;
            using var font = active ? new Font(Font, FontStyle.Bold) : new Font(Font, FontStyle.Regular);
            TextRenderer.DrawText(g, title, font, text, active ? Theme.Text : Theme.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            if (active || hover)
            {
                if (hover && _hoverClose) Theme.FillRounded(g, Theme.Pressed, close, Px(3));
                DrawCross(g, close, Px(4));
            }
        }
        if (_hoverAdd) Theme.FillRounded(g, Theme.Hover, add, Px(4));
        using var plus = new Pen(Theme.TextSecondary, Math.Max(1, Px(1)));
        int c = Px(5);
        var mid = new Point(add.X + add.Width / 2, add.Y + add.Height / 2);
        g.DrawLine(plus, mid.X - c, mid.Y, mid.X + c, mid.Y);
        g.DrawLine(plus, mid.X, mid.Y - c, mid.X, mid.Y + c);
    }

    private void DrawCross(Graphics g, Rectangle box, int inset)
    {
        using var pen = new Pen(Theme.TextSecondary, Math.Max(1, Px(1)));
        g.DrawLine(pen, box.X + inset, box.Y + inset, box.Right - inset, box.Bottom - inset);
        g.DrawLine(pen, box.Right - inset, box.Y + inset, box.X + inset, box.Bottom - inset);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var (boxes, add) = TabBoxes();
        int hover = Array.FindIndex(boxes, b => b.Contains(e.Location));
        bool overClose = hover >= 0 && CloseBox(boxes[hover]).Contains(e.Location);
        bool overAdd = add.Contains(e.Location);
        if (hover != _hover || overClose != _hoverClose || overAdd != _hoverAdd)
        {
            (_hover, _hoverClose, _hoverAdd) = (hover, overClose, overAdd);
            Invalidate();
        }
        string? tip = hover >= 0 ? _tabs[hover].Tip ?? _tabs[hover].Title : null;
        if (tip != _tipShown)
        {
            _tipShown = tip;
            _tip.SetToolTip(this, tip);
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        (_hover, _hoverClose, _hoverAdd) = (-1, false, false);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        var (boxes, add) = TabBoxes();
        int at = Array.FindIndex(boxes, b => b.Contains(e.Location));
        if (e.Button == MouseButtons.Middle && at >= 0) CloseClicked?.Invoke(at);
        if (e.Button != MouseButtons.Left) return;
        if (add.Contains(e.Location)) AddClicked?.Invoke();
        else if (at >= 0 && CloseBox(boxes[at]).Contains(e.Location)) CloseClicked?.Invoke(at);
        else if (at >= 0) TabClicked?.Invoke(at);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
