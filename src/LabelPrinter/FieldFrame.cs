namespace LabelPrinter;

/// <summary>
/// Gives a borderless text box the Windows 11 field look: a rounded frame with a hairline border and an
/// accent line along the bottom while the box has focus. The text box itself stays as it is (its text,
/// events and placeholder are used directly); the frame only draws around it and sizes to its font.
/// </summary>
public sealed class FieldFrame : Panel
{
    private readonly TextBox _box;

    public FieldFrame(TextBox box)
    {
        _box = box;
        DoubleBuffered = true;
        box.BorderStyle = BorderStyle.None;
        box.Dock = DockStyle.Fill;
        box.Margin = Padding.Empty;
        Margin = Padding.Empty;
        Controls.Add(box);
        box.GotFocus += (_, _) => Invalidate();
        box.LostFocus += (_, _) => Invalidate();
        box.EnabledChanged += (_, _) => { UpdateColours(); Invalidate(); };
        box.FontChanged += (_, _) => FitHeight();
        // A click on the frame's padding puts the cursor in the box.
        MouseDown += (_, _) => box.Focus();
        UpdateColours();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        FitHeight();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        FitHeight();
    }

    /// <summary>Padding around the text and a height that fits the font.</summary>
    private void FitHeight()
    {
        int padX = LogicalToDeviceUnits(10), padY = LogicalToDeviceUnits(6);
        Padding = new Padding(padX, padY, padX, padY + LogicalToDeviceUnits(1));
        Height = _box.PreferredHeight + Padding.Vertical;
    }

    private void UpdateColours()
    {
        var back = _box.Enabled ? Theme.Input : (Theme.IsDark ? Color.FromArgb(40, 40, 40) : Color.FromArgb(243, 243, 243));
        BackColor = back;
        _box.BackColor = back;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var parent = new SolidBrush(Parent?.BackColor ?? Theme.Card))
            g.FillRectangle(parent, ClientRectangle);
        var r = new RectangleF(0, 0, Width, Height);
        float radius = LogicalToDeviceUnits(4);
        Theme.FillRounded(g, BackColor, r, radius);
        Theme.DrawRounded(g, Theme.Border, r, radius);
        if (_box.Focused)
        {
            int line = Math.Max(2, LogicalToDeviceUnits(2));
            using var path = Theme.RoundedRect(r, radius);
            var clip = g.Clip;
            g.SetClip(path);
            using var accent = new SolidBrush(Theme.Accent);
            g.FillRectangle(accent, 0, Height - line, Width, line);
            g.Clip = clip;
        }
    }
}
