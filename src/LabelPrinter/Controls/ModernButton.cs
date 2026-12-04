using System.ComponentModel;

namespace LabelPrinter;

/// <summary>
/// A push button in the Windows 11 style: rounded, a quiet fill with a hairline border, a lighter or darker
/// shade under the mouse and when pressed, and an optional icon before the text. With <see cref="Accent"/>
/// set it is filled with the accent colour, for the main choice in a dialog.
/// Sizes itself to its text and the font, so larger text (Windows' text size setting) never cuts it off.
/// </summary>
public sealed class ModernButton : Button
{
    private bool _hover, _pressed;

    public ModernButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        UseVisualStyleBackColor = false;
        BackColor = Color.Transparent;
    }

    /// <summary>Draws the button filled with the accent colour (the main choice).</summary>
    [DefaultValue(false)]
    public bool Accent { get; set; }

    /// <summary>No fill or border until the mouse is over it, like a toolbar button (for a toolbar of its own).</summary>
    [DefaultValue(false)]
    public bool Subtle { get; set; }

    /// <summary>
    /// The narrowest the button can be with its icon and text still shown whole (less room at the sides than
    /// it would take on its own): what a grid of equal buttons needs to fit it in a column.
    /// </summary>
    public int SnugWidth
    {
        get
        {
            var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            int icon = Image is null ? 0 : Image.Width + (string.IsNullOrEmpty(Text) ? 0 : LogicalToDeviceUnits(8));
            return text.Width + icon + 2 * LogicalToDeviceUnits(8);
        }
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        int icon = Image is null ? 0 : Image.Width + (string.IsNullOrEmpty(Text) ? 0 : LogicalToDeviceUnits(8));
        int padX = LogicalToDeviceUnits(string.IsNullOrEmpty(Text) ? 8 : 14);
        int height = Math.Max(LogicalToDeviceUnits(32), Font.Height + LogicalToDeviceUnits(14));
        int width = Math.Max(string.IsNullOrEmpty(Text) ? height : LogicalToDeviceUnits(72), text.Width + icon + 2 * padX);
        // This replaces Control's own sizing, which is also where MinimumSize is applied: apply it here.
        return new Size(Math.Max(width, MinimumSize.Width), Math.Max(height, MinimumSize.Height));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var back = new SolidBrush(Parent?.BackColor ?? Theme.Card))
            g.FillRectangle(back, ClientRectangle);

        var r = new RectangleF(0, 0, Width, Height);
        float radius = LogicalToDeviceUnits(4);
        Color fill, border, fore;
        if (Accent)
        {
            fill = !Enabled ? Theme.Accent.WithAlpha(110) : _pressed ? Theme.Accent.WithAlpha(200) : _hover ? Theme.Accent.WithAlpha(230) : Theme.Accent;
            border = fill;
            fore = Theme.OnAccent;
        }
        else if (Subtle)
        {
            var under = Parent?.BackColor ?? Theme.Card;
            fill = !Enabled ? under : _pressed ? Blend(under, Theme.Pressed) : _hover ? Blend(under, Theme.Hover) : under;
            border = fill;
            fore = Enabled ? Theme.Text : Theme.TextDisabled;
        }
        else
        {
            fill = Theme.IsDark
                ? (_pressed ? Color.FromArgb(39, 39, 39) : _hover ? Color.FromArgb(50, 50, 50) : Color.FromArgb(45, 45, 45))
                : (_pressed ? Color.FromArgb(245, 245, 245) : _hover ? Color.FromArgb(246, 246, 246) : Color.FromArgb(251, 251, 251));
            if (!Enabled) fill = Theme.IsDark ? Color.FromArgb(42, 42, 42) : Color.FromArgb(245, 245, 245);
            border = Theme.IsDark ? Color.FromArgb(60, 60, 60) : Color.FromArgb(220, 220, 220);
            fore = Enabled ? (_pressed ? Theme.TextSecondary : Theme.Text) : Theme.TextDisabled;
        }
        Theme.FillRounded(g, fill, r, radius);
        Theme.DrawRounded(g, border, r, radius);

        // Icon and text, centred together.
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Left;
        var textSize = string.IsNullOrEmpty(Text) ? Size.Empty : TextRenderer.MeasureText(g, Text, Font, Size.Empty, flags);
        int gap = Image is not null && textSize.Width > 0 ? LogicalToDeviceUnits(8) : 0;
        int total = (Image?.Width ?? 0) + gap + textSize.Width;
        int x = (Width - total) / 2;
        if (Image is not null)
        {
            if (Enabled) g.DrawImage(Image, x, (Height - Image.Height) / 2, Image.Width, Image.Height);
            else ControlPaint.DrawImageDisabled(g, Image, x, (Height - Image.Height) / 2, fill);
            x += Image.Width + gap;
        }
        if (textSize.Width > 0)
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, textSize.Width + 2, Height), fore, flags);

        if (Focused && ShowFocusCues)
        {
            // Keyboard focus: an outline outside the button's own border, as in Windows 11.
            Theme.DrawRounded(g, Theme.Text, r, radius + 1, Math.Max(2, LogicalToDeviceUnits(2)));
        }
    }

    /// <summary>A translucent shade laid over a solid colour, as one solid colour.</summary>
    private static Color Blend(Color under, Color over)
    {
        float a = over.A / 255f;
        return Color.FromArgb((int)(under.R + (over.R - under.R) * a), (int)(under.G + (over.G - under.G) * a), (int)(under.B + (over.B - under.B) * a));
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = _pressed = false; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _pressed = false;
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
}
