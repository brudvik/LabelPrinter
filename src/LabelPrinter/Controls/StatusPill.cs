namespace LabelPrinter;

/// <summary>
/// A status bar field drawn as a small coloured pill: a dot and a short word ("Ready", "Lid open") on a
/// light tint of the same colour, so the printer's state reads at a glance. The full details go in the
/// tooltip. The colour comes from <see cref="Theme"/> (success, caution, critical, or neutral).
/// </summary>
public sealed class StatusPill : ToolStripStatusLabel
{
    private Color _color = Theme.TextSecondary;

    /// <summary>The state's colour: dot, text and (as a tint) background.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color PillColor
    {
        get => _color;
        set { _color = value; Invalidate(); }
    }

    public StatusPill()
    {
        AutoSize = true;
        // Room for the dot at the left and the rounded ends.
        Padding = new Padding(22, 0, 10, 0);
        Margin = new Padding(4, 3, 4, 3);
    }

    public override Size GetPreferredSize(Size constrainingSize)
    {
        float dpi = (Owner?.DeviceDpi ?? 96) / 96f;
        var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        return new Size(text.Width + (int)(32 * dpi), Math.Max(text.Height + (int)(6 * dpi), (int)(22 * dpi)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float dpi = (Owner?.DeviceDpi ?? 96) / 96f;
        var r = new RectangleF(0, 0, Width, Height);
        Theme.FillRounded(g, _color.WithAlpha(Theme.IsDark ? 46 : 30), r, r.Height / 2);

        float d = 8 * dpi;
        float dotX = 10 * dpi;
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var dot = new SolidBrush(_color))
            g.FillEllipse(dot, dotX, (Height - d) / 2, d, d);
        g.SmoothingMode = smoothing;

        var textArea = new Rectangle((int)(dotX + d + 6 * dpi), 0, Width - (int)(dotX + d + 6 * dpi), Height);
        TextRenderer.DrawText(g, Text, Font, textArea, Theme.IsDark ? Theme.Text : Darken(_color),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }

    /// <summary>The colour a little deeper, for text on its own tint in light mode (better contrast).</summary>
    private static Color Darken(Color c) => Theme.IsGrey(c) ? Theme.Text : Color.FromArgb((int)(c.R * 0.8), (int)(c.G * 0.8), (int)(c.B * 0.8));
}
