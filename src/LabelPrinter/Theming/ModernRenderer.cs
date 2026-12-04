using System.Drawing.Drawing2D;

namespace LabelPrinter;

/// <summary>
/// Draws toolbars, menus and the status bar in the style of Windows 11: flat surfaces without gradients or
/// borders, rounded hover and pressed highlights, an accent tint for toggles that are on, rounded menus with
/// rounded item highlights, and thin separators. Colours come from <see cref="Theme"/>, so the same renderer
/// serves light and dark mode.
/// <para>
/// A button marked with <see cref="AccentTag"/> in its <c>Tag</c> is the main action (Print): it is drawn
/// filled with the accent colour, with its text and icon in the colour that reads on it.
/// </para>
/// </summary>
public sealed class ModernRenderer : ToolStripProfessionalRenderer
{
    /// <summary>Put in a button's <c>Tag</c> to draw it as the main action.</summary>
    public const string AccentTag = "accent";

    /// <summary>A ribbon group's toolbar (its <c>Tag</c>): drawn on the ribbon's card colour.</summary>
    public const string RibbonTag = "ribbon";

    public ModernRenderer() : base(new Colors())
    {
        RoundedEdges = false;
    }

    /// <summary>The corner radius of highlights, in pixels for the given item (follows its DPI).</summary>
    private static float Radius(ToolStripItem item) => 4f * (item.Owner?.DeviceDpi ?? 96) / 96f;

    private static bool IsAccent(ToolStripItem item) => Equals(item.Tag, AccentTag);

    /// <summary>Menus and drop-down lists get Windows 11's rounded corners once they have a window.</summary>
    protected override void Initialize(ToolStrip toolStrip)
    {
        base.Initialize(toolStrip);
        if (toolStrip is ToolStripDropDown dropDown)
        {
            if (dropDown.IsHandleCreated) WindowStyling.RoundPopup(dropDown.Handle);
            dropDown.HandleCreated += (_, _) => WindowStyling.RoundPopup(dropDown.Handle);
        }
    }

    /// <summary>
    /// Menu items get more height, like Windows 11 menus (about 32 px rows at 100 %). Called for every item
    /// added to a menu that uses this renderer, also items added later (recent files, list columns).
    /// </summary>
    protected override void InitializeItem(ToolStripItem item)
    {
        base.InitializeItem(item);
        if (item is ToolStripMenuItem && item.Owner is ToolStripDropDownMenu owner)
        {
            int pad = (int)Math.Round(4 * owner.DeviceDpi / 96f);
            item.Padding = new Padding(item.Padding.Left, pad, item.Padding.Right, pad);
        }
    }

    // ---------- backgrounds ----------

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        // Menus and drop-down panels a shade lighter than the window, like Windows 11 flyouts.
        var color = e.ToolStrip is ToolStripDropDown ? Theme.Flyout : Equals(e.ToolStrip.Tag, RibbonTag) ? Theme.Card : Theme.Surface;
        using var brush = new SolidBrush(color);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip is ToolStripDropDown)
        {
            // A thin outline around menus and drop-down panels.
            var r = new Rectangle(Point.Empty, e.ToolStrip.Size);
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
        }
        else if (e.ToolStrip is StatusStrip)
        {
            // A hairline above the status bar, separating it from the content.
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawLine(pen, 0, 0, e.ToolStrip.Width, 0);
        }
        // Toolbars and the menu bar: no border, like Windows 11 command bars.
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
        // Menus keep one surface colour; no grey column behind the icons.
    }

    // ---------- buttons ----------

    protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
    {
        var item = e.Item;
        var bounds = new RectangleF(1, 1, item.Width - 2, item.Height - 2);
        if (IsAccent(item))
        {
            var fill = !item.Enabled ? Theme.Accent.WithAlpha(110)
                : item.Pressed ? ControlPaint.Dark(Theme.Accent, 0.05f)
                : item.Selected ? Blend(Theme.Accent, Theme.IsDark ? Color.Black : Color.White, 0.12f)
                : Theme.Accent;
            Theme.FillRounded(e.Graphics, fill, bounds, Radius(item));
            return;
        }
        bool isChecked = item is ToolStripButton { Checked: true };
        Color? color = item.Pressed ? Theme.Pressed
            : isChecked ? Theme.Checked
            : item.Selected && item.Enabled ? Theme.Hover
            : null;
        if (color is Color c) Theme.FillRounded(e.Graphics, c, bounds, Radius(item));
        if (isChecked && item.Selected) Theme.FillRounded(e.Graphics, Theme.Hover, bounds, Radius(item));
    }

    protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e)
    {
        var item = e.Item;
        var bounds = new RectangleF(1, 1, item.Width - 2, item.Height - 2);
        Color? color = item.Pressed ? Theme.Pressed : item.Selected && item.Enabled ? Theme.Hover : null;
        if (color is Color c) Theme.FillRounded(e.Graphics, c, bounds, Radius(item));
    }

    protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e) =>
        OnRenderDropDownButtonBackground(e);

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var item = e.Item;
        if (item.Tag is RibbonTab { Selected: true })
        {
            // The shown ribbon tab: an accent bar under its name, as in Office.
            float k = item.Owner!.DeviceDpi / 96f, w = Math.Max(16 * k, item.Width - 20 * k);
            Theme.FillRounded(e.Graphics, Theme.Accent, new RectangleF((item.Width - w) / 2, item.Height - 4 * k, w, 3 * k), 1.5f * k);
        }
        if (!item.Selected && !item.Pressed) return;
        if (!item.Enabled && item.IsOnDropDown) return;
        // Top-level menu items get a rounded highlight; items in a menu one inset from the panel's edges.
        float inset = item.IsOnDropDown ? 4f * item.Owner!.DeviceDpi / 96f : 1f;
        var bounds = new RectangleF(inset, 1, item.Width - 2 * inset, item.Height - 2);
        Theme.FillRounded(e.Graphics, item.Pressed && !item.IsOnDropDown ? Theme.Pressed : Theme.Hover, bounds, Radius(item));
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        // A checked menu item: a small accent tint behind the check (or the item's icon).
        var r = e.ImageRectangle;
        r.Inflate(2, 2);
        Theme.FillRounded(e.Graphics, Theme.Checked, r, Radius(e.Item));
        if (e.Image is not null && e.Item.Image is null)
        {
            // The plain check mark: draw it in the accent colour, a tick made of two lines.
            using var pen = new Pen(Theme.Accent, Math.Max(1.5f, r.Height / 9f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var g = e.Graphics;
            var smoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float x = r.X + r.Width * 0.25f, y = r.Y + r.Height * 0.52f;
            g.DrawLines(pen, [new PointF(x, y), new PointF(r.X + r.Width * 0.43f, r.Y + r.Height * 0.7f), new PointF(r.X + r.Width * 0.76f, r.Y + r.Height * 0.32f)]);
            g.SmoothingMode = smoothing;
        }
        else if (e.Image is not null)
        {
            e.Graphics.DrawImage(e.Image, e.ImageRectangle);
        }
    }

    // ---------- text, arrows, separators ----------

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = IsAccent(e.Item) ? Theme.OnAccent
            : !e.Item.Enabled ? Theme.TextDisabled
            : e.Item.Tag is RibbonTab { Contextual: true } ? Theme.Accent
            : e.Item.Owner is StatusStrip && e.Item.ForeColor != SystemColors.ControlText && e.Item.ForeColor != Theme.Text ? e.Item.ForeColor
            // A menu item's shortcut (the text at the right that is not the item's name) in the quieter colour.
            : e.Item is ToolStripMenuItem { IsOnDropDown: true } m && e.Text != m.Text ? Theme.TextSecondary
            : Theme.Text;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        // A thin chevron instead of the solid triangle.
        var g = e.Graphics;
        var r = e.ArrowRectangle;
        float s = Math.Min(r.Width, r.Height) * 0.28f;
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
        using var pen = new Pen(e.Item?.Enabled == false ? Theme.TextDisabled : Theme.TextSecondary, Math.Max(1f, s / 3f))
        {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round,
        };
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        PointF[] points = e.Direction switch
        {
            ArrowDirection.Right => [new(cx - s / 2, cy - s), new(cx + s / 2, cy), new(cx - s / 2, cy + s)],
            ArrowDirection.Left => [new(cx + s / 2, cy - s), new(cx - s / 2, cy), new(cx + s / 2, cy + s)],
            ArrowDirection.Up => [new(cx - s, cy + s / 2), new(cx, cy - s / 2), new(cx + s, cy + s / 2)],
            _ => [new(cx - s, cy - s / 2), new(cx, cy + s / 2), new(cx + s, cy - s / 2)],
        };
        g.DrawLines(pen, points);
        g.SmoothingMode = smoothing;
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        var item = e.Item;
        using var pen = new Pen(Theme.Divider);
        if (e.Vertical)
        {
            // A short vertical line between toolbar groups, not the full height.
            int x = item.Width / 2, pad = item.Height / 4;
            e.Graphics.DrawLine(pen, x, pad, x, item.Height - pad);
        }
        else
        {
            int y = item.Height / 2, pad = (int)(8 * item.Owner!.DeviceDpi / 96f);
            e.Graphics.DrawLine(pen, pad, y, item.Width - pad, y);
        }
    }

    protected override void OnRenderLabelBackground(ToolStripItemRenderEventArgs e)
    {
        // Labels sit directly on the surface.
    }

    protected override void OnRenderToolStripStatusLabelBackground(ToolStripItemRenderEventArgs e)
    {
        // Status bar fields too (the base draws them in the control colour, a lighter box in dark mode).
    }

    protected override void OnRenderStatusStripSizingGrip(ToolStripRenderEventArgs e)
    {
        // No grip dots: Windows 11 windows resize from their edges.
    }

    private static Color Blend(Color a, Color b, float amount) => Color.FromArgb(
        a.A,
        (int)(a.R + (b.R - a.R) * amount),
        (int)(a.G + (b.G - a.G) * amount),
        (int)(a.B + (b.B - a.B) * amount));

    /// <summary>The colours used by the parts of the base renderer that are not overridden above.</summary>
    private sealed class Colors : ProfessionalColorTable
    {
        public Colors() => UseSystemColors = true;
        public override Color ToolStripDropDownBackground => Theme.Flyout;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color SeparatorDark => Theme.Divider;
        public override Color SeparatorLight => Color.Transparent;
        public override Color ImageMarginGradientBegin => Theme.Flyout;
        public override Color ImageMarginGradientMiddle => Theme.Flyout;
        public override Color ImageMarginGradientEnd => Theme.Flyout;
        public override Color ToolStripBorder => Theme.Surface;
        public override Color StatusStripGradientBegin => Theme.Surface;
        public override Color StatusStripGradientEnd => Theme.Surface;
        public override Color MenuStripGradientBegin => Theme.Surface;
        public override Color MenuStripGradientEnd => Theme.Surface;
    }
}
