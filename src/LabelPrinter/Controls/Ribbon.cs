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
        page.FitTo(inner);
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
