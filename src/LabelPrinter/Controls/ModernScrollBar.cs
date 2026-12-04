using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// A vertical scroll bar drawn in the app's style, in place of Windows' own (which cannot be rounded): a
/// rounded track with a rounded thumb that widens under the pointer, as in Windows 11. It counts as
/// <see cref="VScrollBar"/> does (Maximum is the content's height less one, LargeChange the part in view),
/// so code written for one works with the other. Drag the thumb, click the track to page, or use the wheel.
/// </summary>
public sealed class ModernScrollBar : Control
{
    private int _value, _maximum = 99, _largeChange = 10;
    private bool _hover;
    private int? _dragFrom; // the pointer's offset into the thumb while it is dragged

    public ModernScrollBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
        SetStyle(ControlStyles.Selectable, false); // the wheel and the pointer scroll it; it never takes focus
        TabStop = false;
        Width = LogicalToDeviceUnits(12);
    }

    /// <summary>The value changed (by the user or by code).</summary>
    public event EventHandler? ValueChanged;

    /// <summary>The highest value plus <see cref="LargeChange"/> less one: the content's height less one.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Maximum { get => _maximum; set { _maximum = Math.Max(0, value); Value = _value; Invalidate(); } }

    /// <summary>How much is in view, and how far a click on the track moves.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int LargeChange { get => _largeChange; set { _largeChange = Math.Max(1, value); Value = _value; Invalidate(); } }

    /// <summary>How far a wheel notch moves (the wheel moves three of them).</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int SmallChange { get; set; } = 1;

    /// <summary>How far down the content is scrolled, from 0 to <see cref="Maximum"/> − <see cref="LargeChange"/> + 1.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, 0, Last);
            if (v == _value) return;
            _value = v;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The highest value: the content's bottom at the bottom of the view.</summary>
    private int Last => Math.Max(0, _maximum - _largeChange + 1);

    /// <summary>Scrolls by a wheel turn of <paramref name="delta"/> (as MouseEventArgs.Delta gives it).</summary>
    public void Wheel(int delta) => Value -= delta / 120 * 3 * SmallChange;

    private int Inset => LogicalToDeviceUnits(2);

    /// <summary>The track (inside the bar, rounded at both ends) and the thumb on it.</summary>
    private (RectangleF Track, RectangleF Thumb) Parts()
    {
        var track = new RectangleF(Inset, Inset, Width - 2 * Inset, Height - 2 * Inset);
        float content = _maximum + 1;
        float length = Math.Max(track.Width * 2, track.Height * Math.Min(1, _largeChange / content));
        float room = track.Height - length;
        float at = Last == 0 ? 0 : room * _value / Last;
        // A thin thumb, wider while the pointer is over the bar or dragging it.
        float w = _hover || _dragFrom is not null ? track.Width - 2 : Math.Max(2, track.Width / 2 - 1);
        var thumb = new RectangleF(track.X + (track.Width - w) / 2, track.Y + at, w, length);
        return (track, thumb);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var back = new SolidBrush(Parent?.BackColor ?? Theme.Surface)) g.FillRectangle(back, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var (track, thumb) = Parts();
        Theme.FillRounded(g, Theme.Card, track, track.Width / 2);
        Theme.FillRounded(g, _hover || _dragFrom is not null ? Theme.TextSecondary : Theme.Divider, thumb, thumb.Width / 2);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        var (_, thumb) = Parts();
        if (thumb.Contains(e.Location)) _dragFrom = (int)(e.Y - thumb.Y);
        else Value += e.Y < thumb.Y ? -_largeChange : _largeChange; // a click on the track pages
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_hover) { _hover = true; Invalidate(); }
        if (_dragFrom is not int from) return;
        var (track, thumb) = Parts();
        float room = track.Height - thumb.Height;
        if (room > 0) Value = (int)Math.Round((e.Y - from - track.Y) / room * Last);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragFrom = null;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Wheel(e.Delta);
    }
}
