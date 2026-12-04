using System.ComponentModel;
using System.Globalization;

namespace LabelPrinter;

/// <summary>
/// A number field drawn like the app's drop-downs (a rounded Windows 11 field, a shade lighter under the
/// mouse, an accent line along the bottom while typing in it), with small up and down arrows at the right
/// in place of NumericUpDown's old spin buttons. The number is typed in a borderless text box and taken
/// on Enter or on leaving the field (Esc puts the old one back); the arrows, the Up and Down keys and the
/// mouse wheel step it. The same members as NumericUpDown where the app uses them.
/// </summary>
public sealed class NumberBox : Control
{
    private readonly TextBox _box = new() { BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Right };
    private readonly System.Windows.Forms.Timer _repeat = new();
    private decimal _value, _minimum, _maximum = 100;
    private int _decimals;
    private int _hover;   // 0 none, 1 the field, 2 the up arrow, 3 the down arrow
    private int _pressed; // +1 up or −1 down while an arrow is held

    public NumberBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
        Controls.Add(_box);
        _box.GotFocus += (_, _) => Invalidate();
        _box.LostFocus += (_, _) => { Commit(); Invalidate(); };
        _box.KeyDown += BoxKeyDown;
        _box.MouseWheel += (_, e) => Step(Math.Sign(e.Delta));
        _box.MouseEnter += (_, _) => SetHover(1);
        _box.MouseLeave += (_, _) => SetHover(0);
        _repeat.Tick += (_, _) => { _repeat.Interval = 60; Step(_pressed); };
        ShowValue();
    }

    /// <summary>Raised when the number changes: stepped, set, or typed and taken.</summary>
    public event EventHandler? ValueChanged;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Minimum { get => _minimum; set { _minimum = value; if (_maximum < value) _maximum = value; Value = _value; } }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Maximum { get => _maximum; set { _maximum = value; if (_minimum > value) _minimum = value; Value = _value; } }

    /// <summary>How much an arrow, a key or a wheel notch changes the number.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Increment { get; set; } = 1;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int DecimalPlaces { get => _decimals; set { _decimals = value; Value = _value; ShowValue(); } }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public HorizontalAlignment TextAlign { get => _box.TextAlign; set => _box.TextAlign = value; }

    /// <summary>The number, always within <see cref="Minimum"/>…<see cref="Maximum"/> (shown with <see cref="DecimalPlaces"/> decimals).</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Value
    {
        get => _value;
        set
        {
            decimal v = Math.Clamp(value, _minimum, _maximum);
            if (v == _value) { ShowValue(); return; }
            _value = v;
            ShowValue();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The height that fits the font with room around it, as the drop-downs have.</summary>
    public int FittingHeight => Math.Max(LogicalToDeviceUnits(28), Font.Height + LogicalToDeviceUnits(10));

    public override Size GetPreferredSize(Size proposedSize) => new(Width, FittingHeight);

    private int ArrowWidth => LogicalToDeviceUnits(16);

    private void ShowValue() => _box.Text = _value.ToString("F" + _decimals, CultureInfo.CurrentCulture);

    /// <summary>Takes the typed number (a comma or a point as the decimal mark); anything else puts the old one back.</summary>
    private void Commit()
    {
        string text = _box.Text.Trim().Replace(" ", "").Replace(' '.ToString(), "");
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal typed)
            || decimal.TryParse(text.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out typed))
            Value = Math.Round(typed, _decimals);
        else ShowValue();
    }

    private void Step(int direction)
    {
        if (direction == 0 || !Enabled) return;
        Commit();
        Value = _value + direction * Increment;
        _box.SelectAll();
    }

    private void BoxKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Up: Step(1); e.Handled = true; break;
            case Keys.Down: Step(-1); e.Handled = true; break;
            case Keys.Enter: Commit(); _box.SelectAll(); e.Handled = e.SuppressKeyPress = true; break;
            case Keys.Escape: ShowValue(); _box.SelectAll(); e.Handled = e.SuppressKeyPress = true; break;
        }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int pad = LogicalToDeviceUnits(6);
        int h = _box.PreferredHeight;
        _box.Bounds = new Rectangle(pad, Math.Max(0, (Height - h) / 2), Math.Max(4, Width - pad - ArrowWidth - LogicalToDeviceUnits(2)), h);
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        _box.Font = Font;
        Height = FittingHeight;
        PerformLayout();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Height = FittingHeight;
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        _box.Focus();
    }

    /// <summary>Which part is under <paramref name="p"/>: 2 the up arrow, 3 the down arrow, 1 the rest.</summary>
    private int PartAt(Point p) => p.X < Width - ArrowWidth - LogicalToDeviceUnits(2) ? 1 : p.Y < Height / 2 ? 2 : 3;

    private void SetHover(int part)
    {
        if (_hover == part) return;
        _hover = part;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); SetHover(PartAt(e.Location)); }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SetHover(0); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _box.Focus();
        if (e.Button != MouseButtons.Left || PartAt(e.Location) == 1) return;
        _pressed = PartAt(e.Location) == 2 ? 1 : -1;
        Step(_pressed);
        _repeat.Interval = 400; // held: repeats after a moment, then quickly
        _repeat.Start();
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _repeat.Stop();
        _pressed = 0;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Step(Math.Sign(e.Delta)); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var parentBack = new SolidBrush(Parent?.BackColor ?? Theme.Surface))
            g.FillRectangle(parentBack, ClientRectangle); // the corners outside the rounding
        bool focused = Enabled && _box.Focused;
        var back = !Enabled ? (Theme.IsDark ? Color.FromArgb(40, 40, 40) : Color.FromArgb(243, 243, 243))
            : _hover != 0 && !focused ? Blend(Theme.Input, Theme.Text, 0.04f) : Theme.Input;
        if (_box.BackColor != back) _box.BackColor = back;
        var fore = Enabled ? Theme.Text : Theme.TextDisabled;
        if (_box.ForeColor != fore) _box.ForeColor = fore;

        float radius = LogicalToDeviceUnits(4);
        var box = new RectangleF(0, 0, Width, Height);
        Theme.FillRounded(g, back, box, radius);
        Theme.DrawRounded(g, Theme.Border, box, radius);
        if (focused)
        {
            int line = Math.Max(2, LogicalToDeviceUnits(2));
            var clip = g.Clip;
            using var path = Theme.RoundedRect(box, radius);
            g.SetClip(path);
            using var accent = new SolidBrush(Theme.Accent);
            g.FillRectangle(accent, 0, Height - line, Width, line);
            g.Clip = clip;
        }

        // The arrows: a small chevron up over one down, each half lit under the mouse or while held.
        int w = ArrowWidth, x = Width - w - LogicalToDeviceUnits(2), m = LogicalToDeviceUnits(3);
        var up = new Rectangle(x, m, w, Height / 2 - m);
        var down = new Rectangle(x, Height / 2, w, Height / 2 - m);
        foreach (var (area, part, dir) in new[] { (up, 2, 1), (down, 3, -1) })
        {
            if (Enabled && (_hover == part || _pressed == dir))
            {
                using var lit = new SolidBrush(Blend(back, Theme.Text, _pressed == dir ? 0.14f : 0.08f));
                g.FillRectangle(lit, area);
            }
            DrawChevron(g, area, dir > 0, Enabled ? Theme.TextSecondary : Theme.TextDisabled);
        }
    }

    private void DrawChevron(Graphics g, Rectangle area, bool up, Color color)
    {
        float cx = area.X + area.Width / 2f, cy = area.Y + area.Height / 2f;
        float half = LogicalToDeviceUnits(4), h = LogicalToDeviceUnits(2) * (up ? 1 : -1);
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var pen = new Pen(color, Math.Max(1f, LogicalToDeviceUnits(1) * 1.2f));
        g.DrawLines(pen, [new PointF(cx - half, cy + h), new PointF(cx, cy - h), new PointF(cx + half, cy + h)]);
        g.SmoothingMode = smoothing;
    }

    private static Color Blend(Color a, Color b, float amount) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));

    protected override void Dispose(bool disposing)
    {
        if (disposing) _repeat.Dispose();
        base.Dispose(disposing);
    }
}
