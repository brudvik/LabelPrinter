namespace LabelPrinter;

/// <summary>A group on a ribbon page: a row of commands, its name under them, a thin line at its right.</summary>
internal sealed class RibbonGroup : Control
{
    private readonly string _name;
    private readonly int _row;

    public RibbonGroup(string name, int row, Font font)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
        _name = name;
        _row = row;
        Font = font;
        BackColor = Theme.Card;
        Margin = Padding.Empty;
        Strip = new ToolStrip
        {
            // Not docked (a ToolStrip docks at the top by default): Fit places it, centred in the group. Docked, it
            // filled the group from its left edge, and its row moved each time a command was clicked.
            Dock = DockStyle.None,
            LayoutStyle = ToolStripLayoutStyle.Flow, GripStyle = ToolStripGripStyle.Hidden, AutoSize = false,
            BackColor = Theme.Card, Font = font, Padding = Padding.Empty, Tag = ModernRenderer.RibbonTag,
            ImageScalingSize = new Size(LogicalToDeviceUnits(16), LogicalToDeviceUnits(16)),
        };
        Controls.Add(Strip);
        Strip.ItemAdded += (_, e) => { if (e.Item is { } item) Roomy(item); Fit(); };
        Strip.LayoutCompleted += (_, _) => { if (Strip.Width != StripWidth()) Fit(); };
    }

    public ToolStrip Strip { get; }

    private bool _compact;

    /// <summary>The big buttons that may show only their icon: not the main action (Print), which keeps its name.</summary>
    private IEnumerable<ToolStripItem> Shrinkable => Strip.Items.Cast<ToolStripItem>().Where(i => i.Available && i.Image is not null
        && i.TextImageRelation == TextImageRelation.ImageAboveText && !Equals(i.Tag, ModernRenderer.AccentTag));

    /// <summary>How wide the group is, or would be, with its big buttons whole or as icons only.</summary>
    public int WidthWhen(bool compact)
    {
        if (compact == _compact) return Width;
        int change = 0;
        foreach (var item in Shrinkable)
        {
            int now = item.GetPreferredSize(Size.Empty).Width;
            using var probe = new ToolStripButton(item.Text, item.Image)
            {
                Font = item.Font, Padding = item.Padding, ImageScaling = item.ImageScaling,
                TextImageRelation = item.TextImageRelation,
                DisplayStyle = compact ? ToolStripItemDisplayStyle.Image : ToolStripItemDisplayStyle.ImageAndText,
            };
            change += probe.GetPreferredSize(Size.Empty).Width - now;
        }
        int strip = StripWidth() + change;
        int caption = TextRenderer.MeasureText(_name, Font).Width + LogicalToDeviceUnits(8);
        return Math.Max(strip, caption) + 2 * Side + 1;
    }

    /// <summary>Big buttons (icon over name) as their icon only, to save room; their name is still the tip.</summary>
    public void SetCompact(bool compact)
    {
        if (compact == _compact) return;
        _compact = compact;
        foreach (var item in Shrinkable)
        {
            if (string.IsNullOrEmpty(item.ToolTipText)) item.ToolTipText = item.Text;
            item.DisplayStyle = compact ? ToolStripItemDisplayStyle.Image : ToolStripItemDisplayStyle.ImageAndText;
        }
        Strip.PerformLayout(); // the buttons' new sizes, before Fit centres them on the row
        Fit();
    }

    /// <summary>
    /// Gives a small command room round its icon and a little space from its neighbours, so a chosen one
    /// (bold, an alignment) shows as a comfortable rounded patch rather than a tight box. Commands that
    /// set their own padding (the big ones) keep it.
    /// </summary>
    private void Roomy(ToolStripItem item)
    {
        if (item is not (ToolStripButton or ToolStripDropDownButton or ToolStripSplitButton) || item.Padding != Padding.Empty) return;
        // Kept small at the sides: a wider button would push the last groups to a second row on a normal window.
        item.Padding = new Padding(LogicalToDeviceUnits(3), LogicalToDeviceUnits(3), LogicalToDeviceUnits(3), LogicalToDeviceUnits(3));
    }

    private int Side => LogicalToDeviceUnits(8);
    private int CaptionHeight => Font.Height + LogicalToDeviceUnits(4);

    private int StripWidth() => Strip.Items.Cast<ToolStripItem>().Where(i => i.Available)
        .Sum(i => i.GetPreferredSize(Size.Empty).Width + i.Margin.Horizontal) + LogicalToDeviceUnits(2);

    /// <summary>Sizes the group to its commands (all in one row, each centred on it) and its name.</summary>
    public void Fit()
    {
        foreach (ToolStripItem item in Strip.Items)
        {
            int free = Math.Max(0, _row - item.GetPreferredSize(Size.Empty).Height);
            item.Margin = new Padding(item.Margin.Left, free / 2, item.Margin.Right, free - free / 2);
        }
        int strip = StripWidth();
        int caption = TextRenderer.MeasureText(_name, Font).Width + LogicalToDeviceUnits(8);
        int width = Math.Max(strip, caption);
        Strip.Bounds = new Rectangle(Side + (width - strip) / 2, 0, strip, _row);
        Size = new Size(width + 2 * Side + 1, _row + CaptionHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var back = new SolidBrush(BackColor)) g.FillRectangle(back, ClientRectangle);
        var caption = new Rectangle(0, _row, Width - 1, CaptionHeight);
        TextRenderer.DrawText(g, _name, Font, caption, Theme.TextSecondary,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        using var pen = new Pen(Theme.Divider);
        int pad = LogicalToDeviceUnits(6);
        g.DrawLine(pen, Width - 1, pad, Width - 1, Height - pad);
    }
}
