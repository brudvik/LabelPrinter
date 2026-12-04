namespace LabelPrinter;

/// <summary>Put in a tab's <c>Tag</c>: whether it is the shown one (drawn underlined by <see cref="ModernRenderer"/>).</summary>
public sealed class RibbonTab
{
    public bool Selected { get; set; }

    /// <summary>A contextual tab: shown only while something it edits is chosen, its name in the accent colour.</summary>
    public bool Contextual { get; init; }
}

/// <summary>
/// An Office-style ribbon: a row of tabs (a menu bar, so a File menu sits first and works as menus do) over
/// a rounded panel that shows the chosen tab's page, its commands in named groups side by side. When the
/// window is narrow, groups wrap to a further row rather than hiding. Its height follows what it shows.
/// </summary>
public sealed class Ribbon : Control
{
    private readonly List<(ToolStripMenuItem Tab, RibbonPage Page)> _pages = [];
    private int _shown = -1;

    public Ribbon(Font font, Size iconSize)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint, true);
        Font = font;
        BackColor = Theme.Surface;
        Dock = DockStyle.Top;
        Tabs = new MenuStrip
        {
            ImageScalingSize = iconSize, Font = font, BackColor = Theme.Surface, Dock = DockStyle.None,
            Padding = new Padding(LogicalToDeviceUnits(6), LogicalToDeviceUnits(2), 0, 0),
        };
        Controls.Add(Tabs);
    }

    /// <summary>The tab row: a menu bar. Put a File menu in it first with <see cref="AddMenu"/>.</summary>
    public MenuStrip Tabs { get; }

    /// <summary>The shown page's place, from 0.</summary>
    public int Shown => _shown;

    /// <summary>The tabs, in order (some may be hidden: a contextual tab while nothing is chosen).</summary>
    public IReadOnlyList<ToolStripMenuItem> PageTabs => [.. _pages.Select(p => p.Tab)];

    /// <summary>The commands on the shown page, group by group, left to right.</summary>
    public IEnumerable<ToolStripItem> ShownCommands => _shown < 0 ? []
        : _pages[_shown].Page.Controls.OfType<RibbonGroup>().Where(g => g.Visible)
            .SelectMany(g => g.Strip.Items.Cast<ToolStripItem>());

    /// <summary>A menu in the tab row (File), before the tabs.</summary>
    public void AddMenu(ToolStripMenuItem menu) => Tabs.Items.Add(menu);

    /// <summary>
    /// A new tab and its empty page; the first one added is shown. A <paramref name="contextual"/> tab is
    /// hidden until <see cref="ShowContextual"/> names it (as Office's Shape Format tab).
    /// </summary>
    public RibbonPage AddPage(string name, bool contextual = false)
    {
        var page = new RibbonPage(Font) { Visible = false };
        var tab = new ToolStripMenuItem(name) { Tag = new RibbonTab { Contextual = contextual }, Visible = !contextual };
        int index = _pages.Count;
        tab.Click += (_, _) => Show(index);
        _pages.Add((tab, page));
        Tabs.Items.Add(tab);
        Controls.Add(page);
        // A group that grows or shrinks (a field shown or hidden) can change the page's height.
        page.Layout += (_, e) => { if (e.AffectedControl != page) PerformLayout(); };
        if (_shown < 0) Show(0);
        return page;
    }

    /// <summary>Shows page <paramref name="index"/> under its tab.</summary>
    public void Show(int index)
    {
        if (index < 0 || index >= _pages.Count) return;
        _shown = index;
        for (int i = 0; i < _pages.Count; i++)
        {
            ((RibbonTab)_pages[i].Tab.Tag!).Selected = i == index;
            _pages[i].Page.Visible = i == index;
        }
        Tabs.Invalidate();
        PerformLayout();
        Invalidate();
    }

    /// <summary>Shows <paramref name="page"/> under its tab (a contextual one only while its tab is shown).</summary>
    public void Show(RibbonPage page)
    {
        int index = _pages.FindIndex(p => p.Page == page);
        if (index >= 0 && _pages[index].Tab.Visible) Show(index);
    }

    /// <summary>
    /// Shows the contextual tab of <paramref name="page"/> named <paramref name="name"/>, or hides it with
    /// null; a hidden tab that was shown gives way to the first tab.
    /// </summary>
    public void ShowContextual(RibbonPage page, string? name)
    {
        int index = _pages.FindIndex(p => p.Page == page);
        if (index < 0) return;
        var tab = _pages[index].Tab;
        if (name is not null) tab.Text = name;
        if (tab.Visible == (name is not null)) return;
        tab.Visible = name is not null;
        if (name is null && _shown == index) Show(0);
    }

    /// <summary>The room between the window's sides and the ribbon's panel, in logical pixels (the card column lines up with it).</summary>
    public const int SideGap = 8;

    private int Gap => LogicalToDeviceUnits(SideGap);
    private int Radius => LogicalToDeviceUnits(6);

    /// <summary>Where the rounded panel is: under the tabs, a little in from the window's sides.</summary>
    private Rectangle PanelArea(int pageHeight)
    {
        int top = Tabs.Bottom + LogicalToDeviceUnits(2);
        return new Rectangle(Gap, top, Math.Max(0, Width - 2 * Gap), pageHeight + 2 * Radius);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Tabs is null) return; // setting the font in the constructor lays out before the tabs exist
        Tabs.Bounds = new Rectangle(0, 0, Width, Tabs.GetPreferredSize(new Size(Width, 0)).Height);
        if (_shown < 0) return;
        var page = _pages[_shown].Page;
        int inner = Math.Max(0, Width - 2 * Gap - 2 * Radius);
        int height = page.GetPreferredSize(new Size(inner, 0)).Height;
        var panel = PanelArea(height);
        page.Bounds = new Rectangle(panel.X + Radius, panel.Y + Radius, inner, height);
        int wanted = panel.Bottom + Gap / 2;
        if (Height != wanted) Height = wanted;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using (var back = new SolidBrush(Theme.Surface)) e.Graphics.FillRectangle(back, ClientRectangle);
        if (_shown < 0 || Tabs is null) return;
        var panel = PanelArea(_pages[_shown].Page.Height);
        var box = new RectangleF(panel.X, panel.Y, panel.Width - 1, panel.Height - 1);
        Theme.FillRounded(e.Graphics, Theme.Card, box, Radius);
        Theme.DrawRounded(e.Graphics, Theme.Border, box, Radius);
    }
}

/// <summary>One tab's page of the ribbon: its groups side by side (wrapping when the window is narrow).</summary>
public sealed class RibbonPage : FlowLayoutPanel
{
    public RibbonPage(Font font)
    {
        Font = font;
        BackColor = Theme.Card;
        WrapContents = true;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
    }

    /// <summary>The height a group's row of commands has (big buttons: icon over text), so captions line up.</summary>
    public int RowHeight => Math.Max(LogicalToDeviceUnits(48), Font.Height * 2 + LogicalToDeviceUnits(18));

    /// <summary>A named group of commands; returns its toolbar (items can be added later).</summary>
    public ToolStrip AddGroup(string name, params ToolStripItem[] items)
    {
        var group = new RibbonGroup(name, RowHeight, Font);
        group.Strip.Items.AddRange(items);
        group.Fit();
        Controls.Add(group);
        return group.Strip;
    }
}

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
